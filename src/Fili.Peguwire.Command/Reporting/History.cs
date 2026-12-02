using System.Text.Json;
using System.Text.Json.Serialization;
using HerdrNet;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// One agent session in core document <see cref="History.Document"/> (design 22 step 5, D14): what
/// it came to, kept with no viewer running so comparisons can be made later. Numbers and ids only;
/// the names are frozen once published. Fields another build wrote are kept (<see cref="Extra"/>).
/// </summary>
internal sealed record HistoryEntry
{
    public string? Agent { get; set; }

    /// <summary>The agent's own session id: with <see cref="Agent"/>, the entry's identity.</summary>
    public string? Session { get; set; }

    public string? Model { get; set; }

    /// <summary>The first turn's end seen, Unix ms.</summary>
    public long Start { get; set; }

    /// <summary>The last turn's end seen, Unix ms.</summary>
    public long End { get; set; }

    public int Turns { get; set; }

    /// <summary>The session's tokens as the agent last said them (its own running totals).</summary>
    public TokenCounts? Tokens { get; set; }

    public double? Cost { get; set; }

    public double? Premium { get; set; }

    public int Compactions { get; set; }

    /// <summary>
    /// Tokens in the context at the first turn's end (what a request re-read then): this agent's measured
    /// "fresh" size, against which a long session's context is weighed (design 22 D21).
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

    /// <summary>The session a fresh start replaced, <c>&lt;agent&gt;:&lt;session&gt;</c>: the pair a before and after is read from.</summary>
    public string? From { get; set; }

    /// <summary>When the reporter first saw the session, Unix ms (<see cref="Start"/> is its first turn's end).</summary>
    public long? Began { get; set; }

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
    public Dictionary<string, int>? Models { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>The document: a version and the entries, oldest first. Unknown fields are kept.</summary>
internal sealed record HistoryDocument
{
    public int V { get; set; } = 1;

    public List<HistoryEntry> Entries { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HistoryDocument))]
internal sealed partial class HistoryJson : JsonSerializerContext;

/// <summary>
/// The history document's rules: each turn's end updates its session's entry, and the document stays
/// under <see cref="Budget"/> by dropping the sessions that ended longest ago (the app keeps every
/// entry it saw, D14). Pure, so the rules are tested without a core.
/// </summary>
internal static class History
{
    /// <summary>The core document's name, frozen once published.</summary>
    public const string Document = "peguwire.history";

    /// <summary>Well under the core's 1 MiB per document, so one more entry always fits.</summary>
    public const int Budget = 768 * 1024;

    /// <summary>
    /// The document read (JSON null or absent: empty; another shape: null, left alone), parsed. A newer
    /// version this build does not know is not written over either.
    /// </summary>
    public static HistoryDocument? Read(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return new HistoryDocument();
        try
        {
            var doc = value.Deserialize(HistoryJson.Default.HistoryDocument);
            if (doc is null || doc.V != 1)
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

    /// <summary>
    /// Updates <paramref name="record"/>'s session entry for a turn that ended at <paramref name="now"/>,
    /// <paramref name="turnMs"/> after its prompt when that is known, then keeps the document under <paramref name="budget"/>.
    /// </summary>
    public static HistoryDocument Apply(HistoryDocument doc, AgentRecord record, long now, long? turnMs = null, int budget = Budget)
    {
        var entry = doc.Entries.FirstOrDefault(e => e.Agent == record.Agent && e.Session == record.Session);
        if (entry is null)
        {
            entry = new HistoryEntry { Agent = record.Agent, Session = record.Session, Start = now };
            doc.Entries.Add(entry);
        }
        entry.Model = record.Model ?? entry.Model;
        entry.Origin ??= record.Origin;
        entry.From ??= record.From;
        entry.Began = entry.Began is { } began && record.Began is { } seen ? Math.Min(began, seen) : entry.Began ?? record.Began;
        entry.BaseCtx ??= record.BaseCtx;
        if (record.Ctx?.Used is { } ctx)
        {
            entry.CtxSum = (entry.CtxSum ?? 0) + ctx;
            entry.CtxTurns = (entry.CtxTurns ?? 0) + 1;
        }
        if (turnMs is { } ms)
            entry.Active = (entry.Active ?? 0) + ms;
        if (record.Model is { } model)
        {
            entry.Models ??= [];
            entry.Models[model] = entry.Models.GetValueOrDefault(model) + 1;
        }
        entry.End = Math.Max(entry.End, now);
        // The first turn's context is the session's "fresh" size, only for a session seen from its start
        // and at its first turn: a resumed one, or one set up mid-way, has none rather than a long one's
        // passed off as fresh.
        if (record is { FromStart: true, Turns: 1, Ctx.Used: { } first })
            entry.FirstCtx = first;
        entry.Turns++;
        entry.LastCtx = record.Ctx?.Used ?? entry.LastCtx;
        entry.LastTurnCost = record.TurnCost ?? entry.LastTurnCost;
        entry.Tokens = record.Tokens ?? entry.Tokens;
        entry.Cost = record.Cost ?? entry.Cost;
        entry.Premium = record.Premium ?? entry.Premium;
        entry.Compactions = Math.Max(entry.Compactions, record.Compactions);
        if (record.RateLimitedAt is { } limited && limited != entry.LastLimit)
        {
            entry.LimitHits++;
            entry.LastLimit = limited;
        }
        Rotate(doc, entry, budget);
        return doc;
    }

    /// <summary>Drops the sessions that ended longest ago until the document fits; never <paramref name="keep"/>.</summary>
    static void Rotate(HistoryDocument doc, HistoryEntry keep, int budget)
    {
        var size = Size(doc);
        if (size <= budget)
            return;
        // Oldest first; each one's own size taken off, so the document is serialized only twice.
        foreach (var old in doc.Entries.Where(e => !ReferenceEquals(e, keep)).OrderBy(e => e.End).ToList())
        {
            if (size <= budget)
                break;
            size -= EntrySize(old) + 1; // the comma
            doc.Entries.Remove(old);
        }
        while (Size(doc) > budget && doc.Entries.Count > 1)
            doc.Entries.Remove(doc.Entries.Where(e => !ReferenceEquals(e, keep)).MinBy(e => e.End)!);
    }

    public static int Size(HistoryDocument doc) => JsonSerializer.SerializeToUtf8Bytes(doc, HistoryJson.Default.HistoryDocument).Length;

    static int EntrySize(HistoryEntry e) =>
        JsonSerializer.SerializeToUtf8Bytes(new HistoryDocument { Entries = [e] }, HistoryJson.Default.HistoryDocument).Length
        - JsonSerializer.SerializeToUtf8Bytes(new HistoryDocument(), HistoryJson.Default.HistoryDocument).Length;
}

/// <summary>Writes a turn's end into the history document.</summary>
internal interface IHistorySink
{
    /// <summary>A turn of <paramref name="record"/>'s session ended at <paramref name="now"/>, <paramref name="turnMs"/> after its prompt when known.</summary>
    void Record(AgentRecord record, long now, long? turnMs = null);
}

/// <summary>
/// The history document on the core of the inherited <c>HC_SESSION</c>, reached directly through its
/// socket or pipe (<c>hc</c> has no document command): read, update, write if nobody wrote since,
/// else read again, a few times. Never more than a few seconds of the agent's time; any failure
/// leaves the document as it was.
/// </summary>
internal sealed class CoreHistory(string? session) : IHistorySink
{
    const int Attempts = 5;

    public void Record(AgentRecord record, long now, long? turnMs = null)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            RecordAsync(record, now, turnMs, deadline.Token).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is HerdrException or IOException or OperationCanceledException or TimeoutException or UnauthorizedAccessException)
        {
        }
    }

    async Task RecordAsync(AgentRecord record, long now, long? turnMs, CancellationToken cancel)
    {
        await using var core = await HerdrConnection.ConnectAsync(session, cancellationToken: cancel).ConfigureAwait(false);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var got = await core.Documents.GetAsync(History.Document, cancel).ConfigureAwait(false);
            if (History.Read(got.Value) is not { } doc)
                return; // not a history this build can write: left alone
            var next = History.Apply(doc, record, now, turnMs);
            try
            {
                await core.Documents.SetAsync(History.Document, JsonSerializer.SerializeToElement(next, HistoryJson.Default.HistoryDocument), got.Version, cancel)
                    .ConfigureAwait(false);
                return;
            }
            catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Conflict)
            {
                // Another agent's turn ended at the same moment: read theirs and add ours again.
                await Task.Delay(Random.Shared.Next(5, 40), cancel).ConfigureAwait(false);
            }
        }
    }
}
