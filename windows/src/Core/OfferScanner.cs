using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace LimitTesting;

static class OfferScanner
{
    private static readonly HashSet<string> OfferKeys = new(StringComparer.Ordinal)
    {
        "free_reset", "free_resets", "available_resets", "reset_credits",
        "limit_reset_offer", "limit_reset_offers", "promotion", "promotions",
        "promo", "promos", "offer", "offers"
    };

    private static readonly string[] InactiveFlags = { "is_active", "active", "available", "is_available", "eligible", "is_eligible" };
    private static readonly string[] ConsumedFlags = { "used", "redeemed", "claimed", "expired" };

    public static List<Offer> Find(IEnumerable<JsonNode?> roots, DateTimeOffset now)
    {
        var seen = new HashSet<string>();
        var result = new List<Offer>();
        foreach (var root in roots)
        {
            foreach (var pair in Json.Find(root, OfferKeys))
            {
                foreach (var offer in FromValue(pair.Key, pair.Value, now))
                {
                    if (seen.Add(offer.Id)) result.Add(offer);
                }
            }
        }
        return result;
    }

    private static IEnumerable<Offer> FromValue(string key, JsonNode? value, DateTimeOffset now)
    {
        var isReset = key.Contains("reset", StringComparison.OrdinalIgnoreCase);
        var fallbackTitle = isReset ? "Free reset available" : "Offer available";

        if (value is JsonArray array)
        {
            return array.SelectMany((element, index) => FromValue($"{key}.{index}", element, now)).ToList();
        }

        if (Json.Bool(value) is bool flag)
        {
            return flag ? new[] { new Offer(key, fallbackTitle, null, null) } : Array.Empty<Offer>();
        }

        if (Json.Number(value) is double number)
        {
            var count = (int)number;
            if (count <= 0) return Array.Empty<Offer>();
            var title = count == 1 ? fallbackTitle : isReset ? $"{count} free resets available" : $"{count} offers available";
            return new[] { new Offer(key, title, null, null) };
        }

        if (value is JsonObject obj && obj.Count > 0)
        {
            if (InactiveFlags.Any(name => Json.Bool(obj[name]) == false)) return Array.Empty<Offer>();
            if (ConsumedFlags.Any(name => Json.Bool(obj[name]) == true)) return Array.Empty<Offer>();
            var remaining = Json.Number(obj["remaining"]) ?? Json.Number(obj["available_count"]);
            if (remaining is <= 0) return Array.Empty<Offer>();
            var expiresAt = Json.Date(obj["expires_at"]) ?? Json.Date(obj["ends_at"]) ?? Json.Date(obj["valid_until"]);
            if (expiresAt is not null && expiresAt < now) return Array.Empty<Offer>();
            var title = Json.Str(obj, "title", "headline", "name", "label") ?? fallbackTitle;
            var detail = Json.Str(obj, "description", "message", "body", "subtitle", "details");
            return new[] { new Offer($"{key}:{title}", title, detail, expiresAt) };
        }

        if (Json.Str(value) is string text)
        {
            return new[] { new Offer(key, fallbackTitle, text, null) };
        }

        return Array.Empty<Offer>();
    }
}
