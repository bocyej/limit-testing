using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace LimitTesting;

sealed class CopilotProvider : IUsageProvider
{
    private const string UserUrl = "https://api.github.com/copilot_internal/user";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    private string? cachedToken;
    private DateTimeOffset tokenFoundAt;

    public async Task<bool> HasCredentialsAsync() => await Task.Run(TryToken).ConfigureAwait(false) is not null;

    public async Task<ProviderSnapshot> FetchAsync()
    {
        var token = await Task.Run(TryToken).ConfigureAwait(false) ?? throw new ProviderException(ProviderErrorKind.NotSignedIn);
        try
        {
            var json = await Http.GetAsync(UserUrl, new Dictionary<string, string>
            {
                ["Authorization"] = $"token {token}",
                ["X-GitHub-Api-Version"] = "2022-11-28"
            }).ConfigureAwait(false);
            return CopilotParser.Snapshot(json, DateTimeOffset.Now);
        }
        catch (HttpError error) when (error.Kind == HttpErrorKind.Unauthorized)
        {
            cachedToken = null;
            throw new ProviderException(ProviderErrorKind.SignInExpired);
        }
        catch (HttpError error) when (error.Kind is HttpErrorKind.Forbidden or HttpErrorKind.NotFound)
        {
            throw new ProviderException(ProviderErrorKind.NoSubscription);
        }
    }

    private string? TryToken()
    {
        if (cachedToken is not null && DateTimeOffset.UtcNow - tokenFoundAt < TokenLifetime) return cachedToken;
        cachedToken = GitHubTokenLocator.Find();
        tokenFoundAt = DateTimeOffset.UtcNow;
        return cachedToken;
    }
}

static class GitHubTokenLocator
{
    public static string? Find() =>
        FromCopilotConfig("apps.json") ?? FromCopilotConfig("hosts.json") ?? FromGitHubCli();

    private static string? FromCopilotConfig(string name)
    {
        var folders = new[]
        {
            Path.Combine(AppInfo.LocalAppData, "github-copilot"),
            Path.Combine(AppInfo.Home, ".config", "github-copilot")
        };
        foreach (var folder in folders)
        {
            var root = Json.ReadFile(Path.Combine(folder, name));
            if (root is null) continue;
            foreach (var pair in root.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (!pair.Key.StartsWith("github.com", StringComparison.OrdinalIgnoreCase)) continue;
                if (Json.Object(pair.Value) is JsonObject entry && Json.Str(entry["oauth_token"]) is string token) return token;
            }
        }
        return null;
    }

    private static string? FromGitHubCli()
    {
        var candidates = new[]
        {
            "gh",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GitHub CLI", "gh.exe"),
            Path.Combine(AppInfo.LocalAppData, "Microsoft", "WinGet", "Links", "gh.exe")
        };
        foreach (var executable in candidates)
        {
            if (executable != "gh" && !File.Exists(executable)) continue;
            var token = Run(executable);
            if (token is not null) return token;
        }
        return null;
    }

    private static string? Run(string executable)
    {
        try
        {
            var start = new ProcessStartInfo(executable, "auth token --hostname github.com")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(start);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(5000))
            {
                process.Kill();
                return null;
            }
            if (process.ExitCode != 0) return null;
            var token = output.Result.Trim();
            return token.Length == 0 ? null : token;
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}

static class CopilotParser
{
    public static ProviderSnapshot Snapshot(JsonObject json, DateTimeOffset now)
    {
        var resetDate = Json.Date(json["quota_reset_date"]) ?? Json.Date(json["limited_user_reset_date"]);
        var meters = new List<Meter>();
        var infoRows = new List<InfoRow>();
        var snapshots = Json.Object(json["quota_snapshots"]);

        var extras = new[] { ("chat", "Chat"), ("completions", "Completions") }
            .Select(item => (item.Item1, item.Item2, Quota: ReadQuota(snapshots?[item.Item1])))
            .Where(item => item.Quota is { Unlimited: false, Used: not null })
            .Select(item => new SubMeter(item.Item1, item.Item2, item.Quota!.Value.Used!.Value))
            .ToList();

        var premium = ReadQuota(snapshots?["premium_interactions"]);
        if (premium is { Unlimited: true })
        {
            infoRows.Add(new InfoRow("premium", "Premium requests", "Unlimited"));
        }
        else if (premium is { Used: double used })
        {
            meters.Add(new Meter("premium", "Premium requests", used, resetDate, "This month", extras));
        }

        if (meters.Count == 0)
        {
            var legacy = LegacyMeters(json, resetDate);
            if (legacy.Count > 0)
            {
                meters.AddRange(legacy);
            }
            else if (extras.Count > 0)
            {
                var first = extras[0];
                meters.Add(new Meter(first.Id, first.Title, first.Utilization, resetDate, "This month", extras.Skip(1).ToList()));
            }
        }

        return new ProviderSnapshot(
            PlanName(json),
            resetDate is { } date ? new DateTile("Resets on", date, false) : null,
            meters,
            infoRows,
            OfferScanner.Find(new JsonNode?[] { json }, now),
            now);
    }

    private static (bool Unlimited, double? Used)? ReadQuota(JsonNode? node)
    {
        if (node is not JsonObject obj) return null;
        var unlimited = Json.Bool(obj["unlimited"]) ?? false;
        if (Json.Number(obj["percent_remaining"]) is double percentRemaining)
        {
            return (unlimited, Math.Clamp(100 - percentRemaining, 0, 100));
        }
        if (Json.Number(obj["entitlement"]) is double entitlement && entitlement > 0 && Json.Number(obj["remaining"]) is double remaining)
        {
            return (unlimited, Math.Clamp((1 - remaining / entitlement) * 100, 0, 100));
        }
        return (unlimited, null);
    }

    private static List<Meter> LegacyMeters(JsonObject json, DateTimeOffset? resetDate)
    {
        var monthly = Json.Object(json["monthly_quotas"]);
        var left = Json.Object(json["limited_user_quotas"]);
        var result = new List<Meter>();
        if (monthly is null || left is null) return result;
        foreach (var (key, title) in new[] { ("chat", "Chat"), ("completions", "Completions") })
        {
            if (Json.Number(monthly[key]) is double total && total > 0 && Json.Number(left[key]) is double remaining)
            {
                result.Add(new Meter(key, title, Math.Clamp((1 - remaining / total) * 100, 0, 100), resetDate, "This month", Array.Empty<SubMeter>()));
            }
        }
        return result;
    }

    private static string? PlanName(JsonObject json)
    {
        var raw = $"{Json.Str(json["copilot_plan"])} {Json.Str(json["access_type_sku"])}".Trim();
        if (raw.Length == 0) return null;
        var lowered = raw.ToLowerInvariant();
        if (lowered.Contains("enterprise")) return "Enterprise";
        if (lowered.Contains("business")) return "Business";
        if (lowered.Contains("free") || lowered.Contains("limited")) return "Free";
        if (lowered.Contains("plus")) return "Pro+";
        if (lowered.Contains("pro") || lowered.Contains("individual")) return "Pro";
        return Format.Words(raw);
    }
}
