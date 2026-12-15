using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>
/// The clock fields BR6's tools add (ADR-0032): S1 found a small model cannot turn Unix milliseconds into a time,
/// so beside every Unix-ms time a result gains <c>&lt;name&gt;Clock</c> (<c>HH:mm</c> in this device's zone), beside
/// <c>waitingSeconds</c> a <c>waitingMinutes</c>, and the result a <c>nowClock</c>. Only added: the frozen names stay.
/// </summary>
public static class ClockFields
{
    public static string Add(string json, long now, TimeZoneInfo zone)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return json;
        }
        if (node is not JsonObject root)
            return json;
        Walk(root, zone);
        root["nowClock"] = FactCheck.Clock(now, zone);
        return root.ToJsonString();
    }

    static void Walk(JsonNode? node, TimeZoneInfo zone)
    {
        if (node is JsonObject o)
        {
            foreach (var (key, value) in o.ToList())
            {
                if (value is JsonValue v && v.TryGetValue<long>(out var ms) && ms > 1_000_000_000_000 && ms < 100_000_000_000_000)
                    o[key + "Clock"] = FactCheck.Clock(ms, zone);
                else
                    Walk(value, zone);
            }
            if (o["waitingSeconds"] is JsonValue w && w.TryGetValue<long>(out var seconds))
                o["waitingMinutes"] = seconds / 60;
        }
        else if (node is JsonArray a)
        {
            foreach (var child in a)
                Walk(child, zone);
        }
    }
}

/// <summary>
/// The tools as BR6 sees them: the app's own, with <see cref="ClockFields"/> added to each result, and every result
/// kept for the turn's fact check. One per turn; nothing is kept past it.
/// </summary>
public sealed class CheckedTools(ICompanionTools inner, long now, TimeZoneInfo zone) : ICompanionTools
{
    readonly List<string> _results = [];

    /// <summary>The results the brain read this turn, as it read them.</summary>
    public IReadOnlyList<string> Results => _results;

    public IReadOnlyList<ToolSpec> List => inner.List;

    public async ValueTask<ToolResult> CallAsync(ToolId tool, JsonElement? arguments, CompanionTurn turn, CancellationToken cancel)
    {
        var result = await inner.CallAsync(tool, arguments, turn, cancel).ConfigureAwait(false);
        var text = ClockFields.Add(result.Text, now, zone);
        lock (_results)
            _results.Add(text);
        return result with { Text = text };
    }
}
