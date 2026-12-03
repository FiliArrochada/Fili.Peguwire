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

    /// <summary>
    /// A failed tool call as one text to key (design 27): the tool's name and its input with members in
    /// name order, leaving out <paramref name="worded"/> (what the agent words anew each call, such as
    /// Claude's <c>description</c> of a command), so the same call is the same text however it was written.
    /// Null without a tool name.
    /// </summary>
    public static string? Call(JsonElement root, string tool, string input, params string[] worded)
    {
        if (Str(root, tool) is not { Length: > 0 } name)
            return null;
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            if (At(root, input) is { ValueKind: JsonValueKind.Object } o)
            {
                w.WriteStartObject();
                foreach (var p in o.EnumerateObject().Where(p => !worded.Contains(p.Name)).OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    w.WritePropertyName(p.Name);
                    p.Value.WriteTo(w);
                }
                w.WriteEndObject();
            }
            else if (At(root, input) is { } other)
                other.WriteTo(w);
            else
                w.WriteNullValue();
        }
        return name + "\n" + System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }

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
