using System.Text.Json;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>Reads a value by dotted path from an agent's JSON; anything missing or of another type is null.</summary>
internal static class Json
{
    public static JsonElement? At(JsonElement root, string path)
    {
        var e = root;
        foreach (var part in path.Split('.'))
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(part, out e))
                return null;
        }
        return e.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : e;
    }

    public static string? Str(JsonElement root, string path) =>
        At(root, path) is { ValueKind: JsonValueKind.String } e ? e.GetString() : null;

    public static double? Num(JsonElement root, string path) =>
        At(root, path) is { ValueKind: JsonValueKind.Number } e && e.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;

    public static long? Long(JsonElement root, string path) =>
        Num(root, path) is { } d ? (long)Math.Round(d) : null;

    public static bool? Bool(JsonElement root, string path) =>
        At(root, path) is { ValueKind: JsonValueKind.True or JsonValueKind.False } e ? e.GetBoolean() : null;

    public static bool IsObject(JsonElement root, string path) =>
        At(root, path) is { ValueKind: JsonValueKind.Object };

    /// <summary>Parses one line of a JSONL file; null when it is not JSON.</summary>
    public static JsonElement? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>An epoch time that may be seconds or milliseconds, as Unix ms.</summary>
    public static long? EpochMs(double? value) => value switch
    {
        null => null,
        > 1e12 => (long)value.Value,
        _ => (long)(value.Value * 1000),
    };

    /// <summary>A window's name from its length: 300 → 5h, 10080 → 7d.</summary>
    public static string WindowName(int minutes) =>
        minutes % 1440 == 0 ? $"{minutes / 1440}d"
        : minutes % 60 == 0 ? $"{minutes / 60}h"
        : $"{minutes}m";

    public static double? Percent(long? used, long? size) =>
        used is { } u && size is > 0 ? Math.Round(u * 100.0 / size.Value, 1) : null;
}
