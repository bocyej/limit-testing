using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LimitTesting;

sealed class GeminiProvider : IUsageProvider
{
    private const string CodeAssistBase = "https://cloudcode-pa.googleapis.com/v1internal:";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private static readonly TimeSpan ProjectLifetime = TimeSpan.FromHours(6);
    private static readonly HashSet<string> UnsupportedAuthTypes = new() { "gemini-api-key", "vertex-ai", "cloud-shell", "compute-default-credentials" };

    private string? refreshedToken;
    private DateTimeOffset refreshedExpiry;
    private (string? ProjectId, string? Tier, DateTimeOffset FetchedAt)? projectInfo;
    private GeminiCliLocator.OAuthClient? oauthClient;

    private static string GeminiFolder => Path.Combine(AppInfo.Home, ".gemini");

    public Task<bool> HasCredentialsAsync()
    {
        if (ReadStored() is null) return Task.FromResult(false);
        return Task.FromResult(!UnsupportedAuthTypes.Contains(SelectedAuthType() ?? ""));
    }

    public async Task<ProviderSnapshot> FetchAsync()
    {
        var token = await AccessTokenAsync().ConfigureAwait(false);
        try
        {
            var info = await ProjectInfoAsync(token).ConfigureAwait(false);
            var body = new JsonObject();
            if (info.ProjectId is not null) body["project"] = info.ProjectId;
            var quota = await CallAsync("retrieveUserQuota", token, body).ConfigureAwait(false);
            return GeminiParser.Snapshot(quota, info.Tier, DateTimeOffset.Now);
        }
        catch (HttpError error) when (error.Kind == HttpErrorKind.Unauthorized)
        {
            refreshedToken = null;
            throw new ProviderException(ProviderErrorKind.SignInExpired);
        }
    }

    private static (string AccessToken, string? RefreshToken, DateTimeOffset? ExpiresAt)? ReadStored()
    {
        var root = Json.ReadFile(Path.Combine(GeminiFolder, "oauth_creds.json"));
        if (root is null || Json.Str(root["access_token"]) is not string access) return null;
        return (access, Json.Str(root["refresh_token"]), Json.Date(root["expiry_date"]));
    }

    private static string? SelectedAuthType()
    {
        var settings = Json.ReadFile(Path.Combine(GeminiFolder, "settings.json"));
        if (settings is null) return null;
        return Json.Str(settings["selectedAuthType"])
            ?? Json.Str(Json.Object(Json.Object(settings["security"])?["auth"])?["selectedType"]);
    }

    private async Task<string> AccessTokenAsync()
    {
        var stored = ReadStored() ?? throw new ProviderException(ProviderErrorKind.NotSignedIn);
        var soon = DateTimeOffset.UtcNow.AddSeconds(60);
        if (stored.ExpiresAt is null || stored.ExpiresAt > soon) return stored.AccessToken;
        if (refreshedToken is not null && refreshedExpiry > soon) return refreshedToken;

        oauthClient ??= GeminiCliLocator.FindOAuthClient();
        if (stored.RefreshToken is null || oauthClient is null) throw new ProviderException(ProviderErrorKind.SignInExpired);

        try
        {
            var json = await Http.PostFormAsync(TokenUrl, new Dictionary<string, string>
            {
                ["client_id"] = oauthClient.Id,
                ["client_secret"] = oauthClient.Secret,
                ["refresh_token"] = stored.RefreshToken,
                ["grant_type"] = "refresh_token"
            }).ConfigureAwait(false);
            var token = Json.Str(json["access_token"]) ?? throw new ProviderException(ProviderErrorKind.SignInExpired);
            refreshedToken = token;
            refreshedExpiry = DateTimeOffset.UtcNow.AddSeconds(Json.Number(json["expires_in"]) ?? 3000);
            return token;
        }
        catch (HttpError)
        {
            throw new ProviderException(ProviderErrorKind.SignInExpired);
        }
    }

    private async Task<(string? ProjectId, string? Tier, DateTimeOffset FetchedAt)> ProjectInfoAsync(string token)
    {
        if (projectInfo is { } cached && DateTimeOffset.UtcNow - cached.FetchedAt < ProjectLifetime) return cached;
        var body = new JsonObject
        {
            ["metadata"] = new JsonObject
            {
                ["ideType"] = "IDE_UNSPECIFIED",
                ["platform"] = "PLATFORM_UNSPECIFIED",
                ["pluginType"] = "GEMINI"
            }
        };
        var json = await CallAsync("loadCodeAssist", token, body).ConfigureAwait(false);
        var project = Json.Str(json["cloudaicompanionProject"]) ?? Json.Str(Json.Object(json["cloudaicompanionProject"])?["id"]);
        var info = (project, GeminiParser.TierName(json), DateTimeOffset.UtcNow);
        projectInfo = info;
        return info;
    }

    private static Task<JsonObject> CallAsync(string method, string token, JsonObject body) =>
        Http.PostJsonAsync(CodeAssistBase + method, new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" }, body);
}

static class GeminiParser
{
    public static ProviderSnapshot Snapshot(JsonObject quota, string? tier, DateTimeOffset now)
    {
        var models = new Dictionary<string, (double Remaining, DateTimeOffset? ResetsAt)>();
        foreach (var node in Json.Array(quota["buckets"]) ?? new JsonArray())
        {
            if (node is not JsonObject bucket
                || Json.Str(bucket["modelId"]) is not string modelId
                || Json.Number(bucket["remainingFraction"]) is not double remaining)
            {
                continue;
            }
            var key = modelId.Split('_')[0];
            var resetsAt = Json.Date(bucket["resetTime"]);
            models[key] = models.TryGetValue(key, out var existing)
                ? (Math.Min(existing.Remaining, remaining), Earliest(existing.ResetsAt, resetsAt))
                : (remaining, resetsAt);
        }

        var subMeters = models
            .Select(pair => new SubMeter(pair.Key, Format.Words(pair.Key), (1 - Math.Clamp(pair.Value.Remaining, 0, 1)) * 100))
            .OrderBy(meter => meter.Title, StringComparer.Ordinal)
            .ToList();

        var meters = new List<Meter>();
        if (subMeters.Count > 0)
        {
            var resetsAt = models.Values.Select(value => value.ResetsAt).Where(value => value is not null).Min();
            meters.Add(new Meter("today", "Today", subMeters.Max(meter => meter.Utilization), resetsAt, null, subMeters));
        }

        return new ProviderSnapshot(tier, null, meters, Array.Empty<InfoRow>(), OfferScanner.Find(new JsonNode?[] { quota }, now), now);
    }

    public static string? TierName(JsonObject json)
    {
        if (Json.Object(json["paidTier"]) is JsonObject paid && Json.Str(paid["name"]) is string paidName) return paidName;
        if (Json.Object(json["currentTier"]) is not JsonObject current) return null;
        return Json.Str(current["id"]) switch
        {
            "free-tier" => "Free",
            "standard-tier" => "Standard",
            "legacy-tier" => "Legacy",
            _ => Json.Str(current, "name", "id") is string name ? Format.Words(name) : null
        };
    }

    private static DateTimeOffset? Earliest(DateTimeOffset? first, DateTimeOffset? second)
    {
        if (first is null) return second;
        if (second is null) return first;
        return first < second ? first : second;
    }
}

static class GeminiCliLocator
{
    public sealed record OAuthClient(string Id, string Secret);

    private static readonly string CorePath = Path.Combine("@google", "gemini-cli-core", "dist", "src", "code_assist", "oauth2.js");
    private static readonly Regex IdPattern = new(@"OAUTH_CLIENT_ID\s*=\s*['""]([^'""]+)['""]", RegexOptions.Compiled);
    private static readonly Regex SecretPattern = new(@"OAUTH_CLIENT_SECRET\s*=\s*['""]([^'""]+)['""]", RegexOptions.Compiled);

    public static OAuthClient? FindOAuthClient()
    {
        foreach (var file in CandidateFiles())
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > 40_000_000) continue;
                var text = File.ReadAllText(file);
                var id = IdPattern.Match(text);
                var secret = SecretPattern.Match(text);
                if (id.Success && secret.Success) return new OAuthClient(id.Groups[1].Value, secret.Groups[1].Value);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        return null;
    }

    private static IEnumerable<string> CandidateFiles()
    {
        var roots = new List<string>
        {
            Path.Combine(AppInfo.RoamingAppData, "npm", "node_modules"),
            Path.Combine(AppInfo.Home, ".bun", "install", "global", "node_modules"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node_modules")
        };
        var nvm = Path.Combine(AppInfo.RoamingAppData, "nvm");
        if (Directory.Exists(nvm))
        {
            roots.AddRange(Directory.EnumerateDirectories(nvm, "v*").Select(dir => Path.Combine(dir, "node_modules")));
        }
        foreach (var root in roots.Where(Directory.Exists))
        {
            yield return Path.Combine(root, "@google", "gemini-cli", "node_modules", CorePath);
            yield return Path.Combine(root, CorePath);
            yield return Path.Combine(root, "@google", "gemini-cli", "bundle", "gemini.js");
        }
    }
}
