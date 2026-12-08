using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace LimitTesting;

sealed record ClaudeCredentials(string AccessToken, DateTimeOffset? ExpiresAt, string? SubscriptionType, string? RateLimitTier)
{
    public bool IsExpired => ExpiresAt is not null && ExpiresAt <= DateTimeOffset.UtcNow.AddSeconds(30);
}

sealed class ClaudeProvider : IUsageProvider
{
    private const string BaseUrl = "https://api.anthropic.com/api/oauth/";
    private const string BetaHeader = "oauth-2025-04-20";
    private static readonly TimeSpan ProfileLifetime = TimeSpan.FromHours(6);

    private JsonObject? cachedProfile;
    private DateTimeOffset profileFetchedAt;

    private static string CredentialsPath
    {
        get
        {
            var configDir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            var folder = string.IsNullOrWhiteSpace(configDir) ? Path.Combine(AppInfo.Home, ".claude") : configDir;
            return Path.Combine(folder, ".credentials.json");
        }
    }

    public Task<bool> HasCredentialsAsync() => Task.FromResult(File.Exists(CredentialsPath));

    public async Task<ProviderSnapshot> FetchAsync()
    {
        var credentials = LoadCredentials();
        var headers = new Dictionary<string, string>
        {
            ["Authorization"] = $"Bearer {credentials.AccessToken}",
            ["anthropic-beta"] = BetaHeader
        };
        var profile = await CurrentProfileAsync(headers).ConfigureAwait(false);
        JsonObject usage;
        try
        {
            usage = await Http.GetAsync(BaseUrl + "usage", headers).ConfigureAwait(false);
        }
        catch (HttpError error) when (error.Kind is HttpErrorKind.Unauthorized or HttpErrorKind.Forbidden)
        {
            throw new ProviderException(ProviderErrorKind.SignInExpired);
        }
        return ClaudeParser.Snapshot(usage, profile, credentials, Settings.RenewalDay, DateTimeOffset.Now);
    }

    private static ClaudeCredentials LoadCredentials()
    {
        var root = Json.ReadFile(CredentialsPath);
        var oauth = Json.Object(root?["claudeAiOauth"]);
        var token = oauth is null ? null : Json.Str(oauth["accessToken"]);
        if (oauth is null || token is null) throw new ProviderException(ProviderErrorKind.NotSignedIn);
        var credentials = new ClaudeCredentials(
            token,
            Json.Date(oauth["expiresAt"]),
            Json.Str(oauth["subscriptionType"]),
            Json.Str(oauth["rateLimitTier"]));
        if (credentials.IsExpired) throw new ProviderException(ProviderErrorKind.SignInExpired);
        return credentials;
    }

    private async Task<JsonObject?> CurrentProfileAsync(IReadOnlyDictionary<string, string> headers)
    {
        if (cachedProfile is not null && DateTimeOffset.UtcNow - profileFetchedAt < ProfileLifetime)
        {
            return cachedProfile;
        }
        try
        {
            cachedProfile = await Http.GetAsync(BaseUrl + "profile", headers).ConfigureAwait(false);
            profileFetchedAt = DateTimeOffset.UtcNow;
        }
        catch (Exception error) when (error is HttpError or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
        }
        return cachedProfile;
    }
}

static class ClaudeParser
{
    private const string WeeklyModelPrefix = "seven_day_";
    private static readonly HashSet<string> ExcludedModelKeys = new() { "oauth_apps" };
    private static readonly HashSet<string> RenewalKeys = new()
    {
        "current_period_end", "next_billing_date", "next_billing_at", "renews_at",
        "renewal_date", "next_renewal_at", "next_charge_date", "billing_period_end", "period_end"
    };
    private static readonly HashSet<string> SubscriptionStartKeys = new()
    {
        "subscription_created_at", "subscription_started_at", "subscription_start_date"
    };

    public static ProviderSnapshot Snapshot(JsonObject usage, JsonObject? profile, ClaudeCredentials credentials, int? renewalDay, DateTimeOffset now)
    {
        var meters = new List<Meter>();
        if (Window(usage["five_hour"]) is { } session)
        {
            meters.Add(new Meter("session", "Current session", session.Used, session.ResetsAt,
                session.ResetsAt is null ? "Starts with your next message" : null, Array.Empty<SubMeter>()));
        }
        if (Window(usage["seven_day"]) is { } week)
        {
            meters.Add(new Meter("week", "This week", week.Used, week.ResetsAt, null, ModelMeters(usage)));
        }
        var renewal = RenewalDate(profile, renewalDay, now);
        return new ProviderSnapshot(
            PlanName(profile, credentials),
            renewal is { } r ? new DateTile("Renews on", r.Date, r.IsEstimate) : null,
            meters,
            Array.Empty<InfoRow>(),
            OfferScanner.Find(new JsonNode?[] { usage, profile }, now),
            now);
    }

    private static (double Used, DateTimeOffset? ResetsAt)? Window(JsonNode? node)
    {
        if (node is not JsonObject obj || Json.Number(obj["utilization"]) is not double used) return null;
        return (used, Json.Date(obj["resets_at"]));
    }

    private static IReadOnlyList<SubMeter> ModelMeters(JsonObject usage) =>
        usage
            .Where(pair => pair.Key.StartsWith(WeeklyModelPrefix, StringComparison.Ordinal))
            .Select(pair => (Suffix: pair.Key[WeeklyModelPrefix.Length..], Key: pair.Key, Window: Window(pair.Value)))
            .Where(item => !ExcludedModelKeys.Contains(item.Suffix) && item.Window is not null)
            .Select(item => new SubMeter(item.Key, Format.Words(item.Suffix), item.Window!.Value.Used))
            .OrderBy(meter => meter.Title, StringComparer.Ordinal)
            .ToList();

    private static string PlanName(JsonObject? profile, ClaudeCredentials credentials)
    {
        var organization = Json.Object(profile?["organization"]);
        var tier = ((organization is null ? null : Json.Str(organization["rate_limit_tier"])) ?? credentials.RateLimitTier ?? "").ToLowerInvariant();
        var type = ((organization is null ? null : Json.Str(organization["organization_type"])) ?? credentials.SubscriptionType ?? "").ToLowerInvariant();
        if (tier.Contains("20x")) return "Max 20x";
        if (tier.Contains("5x")) return "Max 5x";
        var combined = $"{type} {tier}";
        foreach (var (needle, name) in new[] { ("enterprise", "Enterprise"), ("team", "Team"), ("max", "Max"), ("pro", "Pro"), ("free", "Free") })
        {
            if (combined.Contains(needle)) return name;
        }
        return type.Length == 0 ? "Unknown plan" : Format.Words(type);
    }

    private static (DateTimeOffset Date, bool IsEstimate)? RenewalDate(JsonObject? profile, int? renewalDay, DateTimeOffset now)
    {
        if (renewalDay is int day && NextMonthly(day, now) is DateTimeOffset chosen) return (chosen, false);
        if (profile is null) return null;
        if (Json.FirstDate(profile, RenewalKeys) is DateTimeOffset end && end > now) return (end, false);
        if (Json.FirstDate(profile, SubscriptionStartKeys) is DateTimeOffset started
            && NextMonthly(started.ToLocalTime().Day, now) is DateTimeOffset estimate)
        {
            return (estimate, true);
        }
        return null;
    }

    public static DateTimeOffset? NextMonthly(int anchorDay, DateTimeOffset now)
    {
        var today = now.ToLocalTime().Date;
        var firstOfMonth = new DateTime(today.Year, today.Month, 1);
        for (var offset = 0; offset <= 1; offset++)
        {
            var month = firstOfMonth.AddMonths(offset);
            var day = Math.Min(anchorDay, DateTime.DaysInMonth(month.Year, month.Month));
            var candidate = new DateTime(month.Year, month.Month, day);
            if (candidate > today) return new DateTimeOffset(candidate, TimeZoneInfo.Local.GetUtcOffset(candidate));
        }
        return null;
    }
}
