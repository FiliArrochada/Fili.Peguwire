namespace Fili.Peguwire.Sessions;

/// <summary>
/// The *Advice* tab of the *Agents* window (design 28 §4): per piece of advice, the times it was shown, split by
/// whether the person acted on it through Peguwire, with how long it showed and how its session went after it,
/// joined from the archive. Measured numbers each with its count, never an effect: people choose when to act,
/// so the two groups are not comparable (22b §(c) 3), and the tab says so.
/// </summary>
public static class AdviceStats
{
    /// <summary>The measures of the tab, in column order.</summary>
    public static readonly IReadOnlyList<Measure> Measures = [Measure.Showed, Measure.TurnsAfter, Measure.CostAfter, Measure.CompactionsAfter];

    /// <summary>A *may be stuck* turn that ended this soon after it was shown, with nothing done, may have been a false alarm (§4).</summary>
    public static readonly TimeSpan Quick = TimeSpan.FromMinutes(5);

    /// <summary>One row: an advice, acted or not, and the entries it counts.</summary>
    public sealed record Row(string Advice, bool Acted, int Shown, IReadOnlyList<Stat> Cells);

    /// <summary>The entries shown in the period (by when shown) on the computer chosen (null: every one).</summary>
    internal static List<(string CoreId, AdviceEntry Entry)> Chosen(IEnumerable<(string CoreId, AdviceEntry Entry)> advice,
        DateTimeOffset now, TimeSpan? period, string? coreId)
    {
        var since = period is { } p ? (now - p).ToUnixTimeMilliseconds() : long.MinValue;
        return [.. advice.Where(a => a.Entry.At >= since && (coreId is null || a.CoreId == coreId))];
    }

    /// <summary>
    /// The rows: for each advice with entries, acted then not acted (a group with none is left out). The
    /// session's numbers after it come from <paramref name="archive"/>, once that session is over.
    /// </summary>
    public static IReadOnlyList<Row> Rows(IEnumerable<(string CoreId, AdviceEntry Entry)> advice, IEnumerable<ArchivedEntry> archive,
        DateTimeOffset now, TimeSpan? period = null, string? coreId = null)
    {
        var over = now.ToUnixTimeMilliseconds() - (long)AgentStats.Over.TotalMilliseconds;
        var sessions = AgentStats.Sessions(archive).Where(s => s.End <= over).ToDictionary(s => (s.CoreId, s.Agent, s.Id));
        var rows = new List<Row>();
        foreach (var kind in AdviceKinds.All)
            foreach (var acted in new[] { true, false })
            {
                var group = Chosen(advice, now, period, coreId).Where(a => a.Entry.Advice == kind && a.Entry.Acted is not null == acted).ToList();
                if (group.Count == 0)
                    continue;
                rows.Add(new Row(kind, acted, group.Count, [.. Measures.Select(m => AgentStats.Cell([.. group
                    .Select(a => ValueOf(a.Entry, a.Entry.Agent is { } agent && a.Entry.Session is { } id ? sessions.GetValueOrDefault((a.CoreId, agent, id)) : null, m))
                    .OfType<double>()]))]));
            }
        return rows;
    }

    /// <summary>An entry's own value of <paramref name="m"/>; null when not known (still showing, its session not over or not archived).</summary>
    internal static double? ValueOf(AdviceEntry e, AgentStats.Session? s, Measure m) => m switch
    {
        Measure.Showed => e.ClearedAt is { } cleared && cleared >= e.At ? cleared - e.At : null,
        Measure.TurnsAfter => s is not null ? Math.Max(0, s.Turns - e.Facts.Turns) : null,
        Measure.CostAfter => s?.Cost is { } cost && e.Facts.Cost is { } before ? Math.Max(0, cost - before) : null,
        Measure.CompactionsAfter => s is not null && AgentStats.CountsCompactions.Contains(s.Agent) ? Math.Max(0, s.Compactions - e.Facts.Compactions) : null,
        _ => null,
    };

    /// <summary>
    /// The false-alarm side of *may be stuck* (§4): of its entries not acted on, how many there are and how many
    /// had their turn end within <see cref="Quick"/>.
    /// </summary>
    public static (int Quick, int NotActed) StuckEndedSoon(IEnumerable<(string CoreId, AdviceEntry Entry)> advice,
        DateTimeOffset now, TimeSpan? period = null, string? coreId = null)
    {
        var stuck = Chosen(advice, now, period, coreId).Where(a => a.Entry is { Advice: AdviceKinds.Stuck, Acted: null }).ToList();
        var quick = stuck.Count(a => a.Entry.After.TryGetValue(AdviceEvents.TurnEnded, out var ended)
            && ended - a.Entry.At <= (long)Quick.TotalMilliseconds);
        return (quick, stuck.Count);
    }
}
