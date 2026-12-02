using System.Text.Json;
using HerdrNet;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// The history document's rules: each turn's end updates its session's entry, and the document stays
/// under <see cref="Budget"/> by dropping the sessions that ended longest ago (the app keeps every
/// entry it saw, D14). Pure, so the rules are tested without a core.
/// </summary>
internal static class History
{
    /// <summary>Well under the core's 1 MiB per document, so one more entry always fits.</summary>
    public const int Budget = 768 * 1024;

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
        entry.Project ??= record.Project;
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

    public static int Size(HistoryDocument doc) => JsonSerializer.SerializeToUtf8Bytes(doc, AgentJson.Default.HistoryDocument).Length;

    static int EntrySize(HistoryEntry e) =>
        JsonSerializer.SerializeToUtf8Bytes(new HistoryDocument { Entries = [e] }, AgentJson.Default.HistoryDocument).Length
        - JsonSerializer.SerializeToUtf8Bytes(new HistoryDocument(), AgentJson.Default.HistoryDocument).Length;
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
            var got = await core.Documents.GetAsync(HistoryDocument.Name, cancel).ConfigureAwait(false);
            if (HistoryDocument.Read(got.Value) is not { } doc)
                return; // not a history this build can write: left alone
            var next = History.Apply(doc, record, now, turnMs);
            try
            {
                await core.Documents.SetAsync(HistoryDocument.Name, JsonSerializer.SerializeToElement(next, AgentJson.Default.HistoryDocument), got.Version, cancel)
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
