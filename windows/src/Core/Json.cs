using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LimitTesting;

static class Json
{
    public static JsonObject? Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static JsonObject? ReadFile(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static JsonObject? Object(JsonNode? node) => node as JsonObject;

    public static JsonArray? Array(JsonNode? node) => node as JsonArray;

    public static double? Number(JsonNode? node)
    {
        if (node is not JsonValue value) return null;
        if (value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<double>(out var number)) return number;
        if (value.GetValueKind() == JsonValueKind.String
            && value.TryGetValue<string>(out var text)
            && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }
        return null;
    }

    public static bool? Bool(JsonNode? node)
    {
        if (node is not JsonValue value) return null;
        return value.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    public static string? Str(JsonNode? node)
    {
        if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.TryGetValue<string>(out var text))
        {
            var trimmed = text.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }
        return null;
    }

    public static string? Str(JsonObject obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            var text = Str(obj[key]);
            if (text is not null) return text;
        }
        return null;
    }

    public static DateTimeOffset? Date(JsonNode? node)
    {
        var text = Str(node);
        if (text is not null)
        {
            return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed
                : null;
        }
        var number = Number(node);
        if (number is > 0)
        {
            var seconds = number.Value > 10_000_000_000 ? number.Value / 1000 : number.Value;
            return DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
        }
        return null;
    }

    public static IEnumerable<KeyValuePair<string, JsonNode?>> Find(JsonNode? node, IReadOnlySet<string> keys)
    {
        if (node is JsonObject obj)
        {
            foreach (var pair in obj.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (keys.Contains(pair.Key.ToLowerInvariant()))
                {
                    yield return pair;
                }
                else
                {
                    foreach (var nested in Find(pair.Value, keys)) yield return nested;
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var child in array)
            {
                foreach (var nested in Find(child, keys)) yield return nested;
            }
        }
    }

    public static DateTimeOffset? FirstDate(JsonNode? node, IReadOnlySet<string> keys)
    {
        foreach (var pair in Find(node, keys))
        {
            var date = Date(pair.Value);
            if (date is not null) return date;
        }
        return null;
    }
}
