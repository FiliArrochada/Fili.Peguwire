using System.Text.Json;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Companion.Tools;

/// <summary>
/// A tool's arguments checked against its own schema in <see cref="ToolCatalog"/> (FR-34): an object or
/// nothing, no field the schema does not name, required fields present, strings within their
/// <c>maxLength</c> and the character rule, integers within <c>minimum</c> and <c>maximum</c>, and ids in
/// their shape. The schema is read, not restated, so what a brain is told and what is enforced are one.
/// A problem is fixed wording that never repeats what the brain sent.
/// </summary>
public static partial class ToolArgs
{
    /// <summary>Fields holding an id: computer and core ids, terminal addresses, project ids, agent names.</summary>
    static readonly HashSet<string> IdFields = ["computer", "terminal", "project", "agent"];

    [GeneratedRegex("^[A-Za-z0-9._:@-]{1,128}$")]
    private static partial Regex IdShape();

    /// <summary>Whether <paramref name="value"/> has an id's shape: what a result may carry in an id field.</summary>
    public static bool IsId(string? value) => value is not null && IdShape().IsMatch(value);

    /// <summary>Checked arguments: each field the brain gave, as a string or a number.</summary>
    public sealed class Checked
    {
        internal readonly Dictionary<string, string> Strings = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, long> Numbers = new(StringComparer.Ordinal);

        public string? String(string name) => Strings.GetValueOrDefault(name);

        public long? Number(string name) => Numbers.TryGetValue(name, out var n) ? n : null;
    }

    /// <summary>Null and the checked arguments, or a problem in fixed wording.</summary>
    public static string? Check(ToolId tool, JsonElement? args, out Checked result)
    {
        result = new Checked();
        using var schema = JsonDocument.Parse(ToolCatalog.Of(tool).InputSchema);
        var properties = schema.RootElement.GetProperty("properties");

        if (args is not { } given || given.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return Required(schema.RootElement, result);
        if (given.ValueKind != JsonValueKind.Object)
            return "The arguments must be an object.";

        foreach (var field in given.EnumerateObject())
        {
            if (!properties.TryGetProperty(field.Name, out var rule))
                return "The arguments name a field this tool does not have.";
            var type = rule.GetProperty("type").GetString();
            if (type == "string")
            {
                if (field.Value.ValueKind != JsonValueKind.String)
                    return $"Field {field.Name} must be a string.";
                var s = field.Value.GetString()!;
                if (rule.TryGetProperty("maxLength", out var max) && s.Length > max.GetInt32())
                    return $"Field {field.Name} is too long.";
                if (!SafeText.Passes(s))
                    return $"Field {field.Name} holds characters that are not allowed.";
                if (IdFields.Contains(field.Name) && !IdShape().IsMatch(s))
                    return $"Field {field.Name} is not an id.";
                result.Strings[field.Name] = s;
            }
            else if (type == "integer")
            {
                if (field.Value.ValueKind != JsonValueKind.Number || !field.Value.TryGetInt64(out var n))
                    return $"Field {field.Name} must be a whole number.";
                if ((rule.TryGetProperty("minimum", out var lo) && n < lo.GetInt64())
                    || (rule.TryGetProperty("maximum", out var hi) && n > hi.GetInt64()))
                    return $"Field {field.Name} is out of range.";
                result.Numbers[field.Name] = n;
            }
            else
            {
                return "The tool's schema has a field of an unknown type.";
            }
        }
        return Required(schema.RootElement, result);
    }

    static string? Required(JsonElement schema, Checked result)
    {
        if (!schema.TryGetProperty("required", out var required))
            return null;
        foreach (var name in required.EnumerateArray())
            if (name.GetString() is { } n && !result.Strings.ContainsKey(n) && !result.Numbers.ContainsKey(n))
                return $"Field {n} is required.";
        return null;
    }
}
