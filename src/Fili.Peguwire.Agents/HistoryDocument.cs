using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Agents;

/// <summary>
/// One agent session in core document <see cref="HistoryDocument.Name"/> (design 22 step 5, D14): what
/// it came to, kept with no viewer running so comparisons can be made later. Numbers and ids only;
/// the names are frozen once published. Fields another build wrote are kept (<see cref="Extra"/>).
/// </summary>
public sealed record HistoryEntry
{
    public string? Agent { get; set; }

    /// <summary>The agent's own session id: with <see cref="Agent"/> and <see cref="Start"/>, the entry's identity.</summary>
    public string? Session { get; set; }

    public string? Model { get; set; }

    /// <summary>The first turn's end seen, Unix ms.</summary>
    public long Start { get; set; }

    /// <summary>The last turn's end seen, Unix ms.</summary>
    public long End { get; set; }

    public int Turns { get; set; }

    /// <summary>The session's tokens as the agent last said them (its own running totals).</summary>
    [JsonConverter(typeof(LenientObject<TokenCounts>))]
    public TokenCounts? Tokens { get; set; }

    public double? Cost { get; set; }

    public double? Premium { get; set; }

    public int Compactions { get; set; }

    /// <summary>
    /// Tokens in the context at the first turn's end (what a request re-read then), for a session seen from
    /// its start: the first measure of a "fresh" size (design 22 D21; <see cref="BaseCtx"/> is the better one).
    /// </summary>
    public long? FirstCtx { get; set; }

    /// <summary>Tokens in the context at the last turn's end seen.</summary>
    public long? LastCtx { get; set; }

    /// <summary>What the last turn seen cost, US dollars, where the agent says its cost.</summary>
    public double? LastTurnCost { get; set; }

    /// <summary>Times the agent stopped on a usage limit.</summary>
    public int LimitHits { get; set; }

    /// <summary>The last of those stops, Unix ms: the same stop seen again is not counted twice.</summary>
    public long? LastLimit { get; set; }

    /// <summary>How the session began (<see cref="AgentRecord.Origin"/>), when seen.</summary>
    public string? Origin { get; set; }

    /// <summary>The session a fresh start replaced (<see cref="SessionRef"/>): the pair a before and after is read from.</summary>
    public string? From { get; set; }

    /// <summary>When the reporter first saw the session, Unix ms (<see cref="Start"/> is its first turn's end).</summary>
    public long? Began { get; set; }

    /// <summary>The project the session worked in, as an id (<see cref="AgentRecord.Project"/>): what the *Agents* window groups a workflow by (D24).</summary>
    public string? Project { get; set; }

    /// <summary>The context at the session's first request, for a session seen from its start (<see cref="AgentRecord.BaseCtx"/>).</summary>
    public long? BaseCtx { get; set; }

    /// <summary>
    /// The context at each turn's end, summed (and <see cref="CtxTurns"/>, the turns it was known at): what
    /// the session's requests carried, turn by turn, so a session's average can be weighed against a fresh one's.
    /// </summary>
    public long? CtxSum { get; set; }

    public int? CtxTurns { get; set; }

    /// <summary>Milliseconds from each turn's prompt to its end, summed, where the agent says its prompt.</summary>
    public long? Active { get; set; }

    /// <summary>Turns by the model that ended them: a session that changed model is told apart.</summary>
    [JsonConverter(typeof(LenientObject<Dictionary<string, int>>))]
    public Dictionary<string, int>? Models { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>
    /// One entry as a reader takes it, from a document or an archive; null when it is not an object. A
    /// field not of its type reads as not reported, and one bad entry never stops the others being read.
    /// </summary>
    public static HistoryEntry? Read(JsonNode? node)
    {
        if (node is not JsonObject)
            return null;
        try
        {
            return node.Deserialize(AgentJson.Default.HistoryEntry);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>The document: a version and the entries, oldest first. Unknown fields are kept.</summary>
public sealed record HistoryDocument
{
    /// <summary>The core document's name, frozen once published.</summary>
    public const string Name = "peguwire.history";

    /// <summary>The one document version written and read.</summary>
    public const int Version = 1;

    public int V { get; set; } = Version;

    public List<HistoryEntry> Entries { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>
    /// The document as its writer reads it before changing it: JSON null or absent is empty; another
    /// shape, or a version this build does not know, is null, and must be left alone, never written over.
    /// </summary>
    public static HistoryDocument? Read(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return new HistoryDocument();
        try
        {
            var doc = value.Deserialize(AgentJson.Default.HistoryDocument);
            if (doc is null || doc.V != Version)
                return null;
            doc.Entries ??= [];
            doc.Entries.RemoveAll(e => e is null);
            return doc;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
