using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace LimitTesting;

sealed class ChatGptProvider : IUsageProvider
{
    private const string UsageUrl = "https://chatgpt.com/backend-api/wham/usage";

    private static string AuthPath
    {
        get
        {
            var codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
            var folder = string.IsNullOrWhiteSpace(codexHome) ? Path.Combine(AppInfo.Home, ".codex") : codexHome;
            return Path.Combine(folder, "auth.json");
        }
    }

    public Task<bool> HasCredentialsAsync() => Task.FromResult(ReadTokens() is not null);

    public async Task<ProviderSnapshot> FetchAsync()
    {
        var tokens = ReadTokens() ?? throw new ProviderException(ProviderErrorKind.NotSignedIn);
        var headers = new Dictionary<string, string> { ["Authorization"] = $"Bearer {tokens.AccessToken}" };
        if (tokens.AccountId is not null) headers["ChatGPT-Account-Id"] = tokens.AccountId;
        try
        {
            var json = await Http.GetAsync(UsageUrl, headers).ConfigureAwait(false);
            return ChatGptParser.Snapshot(json, DateTimeOffset.Now);
        }
        catch (HttpError error) when (error.Kind is HttpErrorKind.Unauthorized or HttpErrorKind.Forbidden)
        {
            throw new ProviderException(ProviderErrorKind.SignInExpired);
        }
    }

    private static (string AccessToken, string? AccountId)? ReadTokens()
    {
        var tokens = Json.Object(Json.ReadFile(AuthPath)?["tokens"]);
        if (tokens is null || Json.Str(tokens["access_token"]) is not string access) return null;
        return (access, Json.Str(tokens["account_id"]));
    }
}

static class ChatGptParser
{
    private sealed record Window(double Used, DateTimeOffset? ResetsAt, double? Length);

    public static ProviderSnapshot Snapshot(JsonObject json, DateTimeOffset now)
    {
        var rateLimit = Json.Object(json["rate_limit"]);
        var windows = new[] { "primary_window", "secondary_window" }
            .Select(key => ReadWindow(rateLimit?[key], now))
            .OfType<Window>()
            .ToList();

        var extras = new List<SubMeter>();
        var additional = Json.Array(json["additional_rate_limits"]);
        if (additional is not null)
        {
            for (var index = 0; index < additional.Count; index++)
            {
                if (additional[index] is not JsonObject entry) continue;
                var name = Json.Str(entry, "limit_name", "metered_feature") ?? $"Model {index + 1}";
                var limits = Json.Object(entry["rate_limit"]);
                var window = ReadWindow(limits?["secondary_window"], now) ?? ReadWindow(limits?["primary_window"], now);
                if (window is not null) extras.Add(new SubMeter($"extra-{index}", Format.Words(name), window.Used));
            }
        }
        if (ReadWindow(Json.Object(json["code_review_rate_limit"])?["primary_window"], now) is Window review)
        {
            extras.Add(new SubMeter("code-review", "Code review", review.Used));
        }

        var meters = windows.Select((window, index) => new Meter(
            $"window-{index}", Title(window, index), window.Used, window.ResetsAt, null, Array.Empty<SubMeter>())).ToList();
        if (extras.Count > 0 && meters.Count > 0)
        {
            meters[^1] = meters[^1] with { SubMeters = extras };
        }

        var offers = new List<Offer>();
        var available = Json.Number(Json.Object(json["rate_limit_reset_credits"])?["available_count"]);
        if (available is >= 1)
        {
            var count = (int)available.Value;
            offers.Add(new Offer("banked-resets", count == 1 ? "1 banked reset" : $"{count} banked resets",
                "Redeem it in Codex to clear your current limit.", null));
        }
        offers.AddRange(OfferScanner.Find(new JsonNode?[] { json }, now));

        return new ProviderSnapshot(
            Json.Str(json["plan_type"]) is string plan ? PlanName(plan) : null,
            null,
            meters,
            Credits(Json.Object(json["credits"])),
            offers,
            now);
    }

    private static Window? ReadWindow(JsonNode? node, DateTimeOffset now)
    {
        if (node is not JsonObject obj || Json.Number(obj["used_percent"]) is not double used) return null;
        var resetsAt = Json.Date(obj["reset_at"]);
        if (resetsAt is null && Json.Number(obj["reset_after_seconds"]) is double after) resetsAt = now.AddSeconds(after);
        return new Window(used, resetsAt, Json.Number(obj["limit_window_seconds"]));
    }

    private static string Title(Window window, int index)
    {
        if (window.Length is not double length) return index == 0 ? "Current session" : "This week";
        return (int)length switch
        {
            18_000 => "Current session",
            86_400 => "Today",
            604_800 => "This week",
            _ => Math.Round(length / 3600) >= 24 ? $"{(int)Math.Round(length / 86400)}-day window" : $"{(int)Math.Round(length / 3600)}-hour window"
        };
    }

    private static IReadOnlyList<InfoRow> Credits(JsonObject? credits)
    {
        if (credits is null) return Array.Empty<InfoRow>();
        if (Json.Bool(credits["unlimited"]) == true) return new[] { new InfoRow("credits", "Credits", "Unlimited") };
        if (Json.Bool(credits["has_credits"]) == false) return Array.Empty<InfoRow>();
        if (Json.Number(credits["balance"]) is double balance) return new[] { new InfoRow("credits", "Credits", $"{Format.Number(balance)} left") };
        if (Json.Str(credits["balance"]) is string text) return new[] { new InfoRow("credits", "Credits", text) };
        return Array.Empty<InfoRow>();
    }

    private static string PlanName(string raw) => raw.ToLowerInvariant() switch
    {
        "free" => "Free",
        "go" => "Go",
        "plus" => "Plus",
        "pro" => "Pro",
        "team" => "Team",
        "business" => "Business",
        "enterprise" => "Enterprise",
        "edu" => "Edu",
        _ => Format.Words(raw)
    };
}
