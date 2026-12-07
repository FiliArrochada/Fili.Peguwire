using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Briefings;

/// <summary>A usage window in the briefing: reset since the person last looked, or full until it resets.</summary>
public sealed record BriefingReset(string Agent, UsageLimit Limit, bool Passed);

/// <summary>
/// The briefing (FR-2, F1): what happened since the window was last in front, as one list in sections. Every
/// terminal and session appears once: a session whose terminal is waiting or ended is said there, not again as
/// finished. Ids are the archive's (agent, session, start) and the advice log's (kind, terminal, since).
/// </summary>
public sealed record Briefing(
    long Since,
    IReadOnlyList<TerminalSnapshot> Waiting,
    IReadOnlyList<HistoryEntry> Finished,
    IReadOnlyList<TerminalSnapshot> Ended,
    IReadOnlyList<BriefingReset> Resets,
    IReadOnlyList<AdviceSnapshot> Advice)
{
    public int Count => Waiting.Count + Finished.Count + Ended.Count + Resets.Count + Advice.Count;

    public bool IsEmpty => Count == 0;

    /// <summary>
    /// What happened since <see cref="Since"/> (FR-18's badge): a wait that began since, a turn finished since, a
    /// window reset since, advice opened since. A terminal already waiting then, or ended at an unknown time, is not news.
    /// </summary>
    public int NewCount => Waiting.Count(t => t.WaitingSince > Since) + Finished.Count + Resets.Count(r => r.Passed) + Advice.Count(a => a.Since > Since);
}

/// <summary>Builds the briefing from what the tools read (<see cref="ICompanionData"/>): code only, no brain.</summary>
public static class BriefingBuilder
{
    public static async Task<Briefing> BuildAsync(ICompanionData data, long since, CancellationToken cancel)
    {
        var terminals = await data.TerminalsAsync(cancel).ConfigureAwait(false);
        var history = await data.HistoryAsync(cancel).ConfigureAwait(false);
        var advice = await data.AdviceAsync(cancel).ConfigureAwait(false);
        return Build(terminals, history, advice, since, data.Now);
    }

    public static Briefing Build(IReadOnlyList<TerminalSnapshot> terminals, IReadOnlyList<HistoryEntry> history, IReadOnlyList<AdviceSnapshot> advice, long since, long now)
    {
        // Waiting: needing the person now, longest wait first (whatever since: it is still waiting).
        var waiting = terminals.Where(t => !t.Ended && t.State == "blocked")
            .OrderBy(t => t.WaitingSince ?? long.MaxValue).ThenBy(t => t.Computer, StringComparer.Ordinal).ThenBy(t => t.Number).ToList();
        var ended = terminals.Where(t => t.Ended).OrderBy(t => t.Computer, StringComparer.Ordinal).ThenBy(t => t.Number).ToList();

        // A session said as waiting or ended is not said again as finished.
        var said = waiting.Concat(ended).Where(t => t.Agent is { Agent: not null, Session: not null })
            .Select(t => (t.Agent!.Agent!, t.Agent.Session!)).ToHashSet();
        var finished = history.Where(h => h.End > since && h.End <= now && h.Agent is not null && h.Session is not null && !said.Contains((h.Agent, h.Session)))
            .GroupBy(h => (h.Agent, h.Session, h.Start)).Select(g => g.MaxBy(h => h.End)!)
            .OrderByDescending(h => h.End).ToList();

        // Usage: a window reset since the person looked, or full now until it resets; once per agent and window.
        var resets = new Dictionary<(string, string), BriefingReset>();
        foreach (var record in terminals.Select(t => t.Agent).OfType<AgentRecord>().Where(r => r.Agent is not null))
            foreach (var limit in record.Limits ?? [])
            {
                if (limit.ResetsAt is not { } at)
                    continue;
                var passed = at > since && at <= now;
                var full = at > now && limit.Pct >= 100;
                if ((passed || full) && !resets.ContainsKey((record.Agent!, limit.Name)))
                    resets[(record.Agent!, limit.Name)] = new BriefingReset(record.Agent!, limit, passed);
            }

        var open = advice.DistinctBy(a => (a.Kind, a.Terminal, a.Since)).OrderBy(a => a.Since).ToList();
        return new Briefing(since, waiting, finished, ended,
            [.. resets.Values.OrderBy(r => r.Limit.ResetsAt).ThenBy(r => r.Agent, StringComparer.Ordinal)], open);
    }
}
