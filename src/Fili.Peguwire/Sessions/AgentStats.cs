using Fili.Peguwire.Agents;

namespace Fili.Peguwire.Sessions;

/// <summary>What one cell of the *Agents* window measures (design 25 §2).</summary>
public enum Measure
{
    /// <summary>Turns per session.</summary>
    Turns,

    /// <summary>Milliseconds from a turn's prompt to its end.</summary>
    ActivePerTurn,

    /// <summary>Tokens each request carried, the session's average.</summary>
    CtxPerRequest,

    /// <summary>Compactions per 100 turns.</summary>
    CompactionsPer100,

    /// <summary>Usage-limit stops per 100 turns.</summary>
    LimitsPer100,

    /// <summary>US dollars per turn, where the agent says its cost.</summary>
    CostPerTurn,

    /// <summary>Premium requests per turn (Copilot).</summary>
    PremiumPerTurn,

    /// <summary>Tokens per request in the replaced session's last turns.</summary>
    Before,

    /// <summary>Tokens per request in the fresh session, its average.</summary>
    After,

    /// <summary>Turns the fresh session ran.</summary>
    FreshTurns,

    /// <summary>Tokens in the fresh session's first request.</summary>
    FirstRequest,

    /// <summary>Milliseconds a piece of advice showed before it first went (design 28).</summary>
    Showed,

    /// <summary>Turns its session ran after the advice was shown.</summary>
    TurnsAfter,

    /// <summary>US dollars its session cost after the advice was shown.</summary>
    CostAfter,

    /// <summary>Compactions in its session after the advice was shown.</summary>
    CompactionsAfter,
}

/// <summary>How a cell reads: a measured value, too few sessions to say one, or nothing reported.</summary>
public enum StatKind { Value, TooFew, NotReported }

/// <summary>
/// One cell: the median and interquartile range of a measure over <see cref="Sessions"/> sessions, each
/// session's own value counted once (D25: measured, with how many sessions it comes from).
/// </summary>
public sealed record Stat(StatKind Kind, int Sessions, double Median = 0, double Low = 0, double High = 0);

/// <summary>
/// One row: a group (an agent, a model within an agent, a project and agent) and its cells, in the
/// order of the tab's measures. <see cref="Sessions"/> is every session in the group.
/// </summary>
public sealed record StatRow(string Name, string Agent, int Sessions, IReadOnlyList<Stat> Cells)
{
    /// <summary>For a project row: the computer and the id it is named by, so it can be renamed.</summary>
    public (string CoreId, string ProjectId)? Project { get; init; }
}

/// <summary>An archived entry and the computer it came from.</summary>
public readonly record struct ArchivedEntry(string CoreId, HistoryEntry Entry);

/// <summary>
/// The comparisons of the *Agents* window (design 25), from the archived history: numbers side by side,
/// each with how many sessions it comes from, never a saving or a cause (D25). A value needs
/// <see cref="MinSessions"/> sessions that report it; fewer is "too few", none is "not reported" (Q2, Q4).
/// </summary>
public static class AgentStats
{
    /// <summary>The fewest sessions a value is shown from (design 25 Q2).</summary>
    public const int MinSessions = 5;

    /// <summary>
    /// A session still going is left out: its numbers are not yet what it came to. Past this since its last
    /// turn's end it is taken as over (an hour: the longest prompt-cache lifetime, after which a next request
    /// would start the cache again anyway).
    /// </summary>
    public static readonly TimeSpan Over = TimeSpan.FromHours(1);

    /// <summary>The measures of the *Agents*, *Models* and *Projects* tabs, in column order.</summary>
    public static readonly IReadOnlyList<Measure> SessionMeasures =
    [
        Measure.Turns, Measure.ActivePerTurn, Measure.CtxPerRequest, Measure.CompactionsPer100,
        Measure.LimitsPer100, Measure.CostPerTurn, Measure.PremiumPerTurn,
    ];

    /// <summary>The measures of the *Fresh starts* tab, in column order.</summary>
    public static readonly IReadOnlyList<Measure> FreshMeasures = [Measure.Before, Measure.After, Measure.FreshTurns, Measure.FirstRequest];

    /// <summary>
    /// The agents whose reporter counts compactions, and stops on a usage limit (<see cref="AgentKind"/>):
    /// elsewhere the history's 0 means "not counted", never "none".
    /// </summary>
    internal static readonly HashSet<string> CountsCompactions = AgentKinds.All.Where(k => k.CountsCompactions).Select(k => k.Name).ToHashSet();
    static readonly HashSet<string> CountsLimits = AgentKinds.All.Where(k => k.CountsLimits).Select(k => k.Name).ToHashSet();

    /// <summary>One agent session, its archived entries added up (a session begun again after rotation has two).</summary>
    internal sealed record Session(string CoreId, string Agent, string Id)
    {
        public long Start { get; set; } = long.MaxValue;
        public long End { get; set; }
        public int Turns { get; set; }
        public long? CtxSum { get; set; }
        public int CtxTurns { get; set; }
        public long? Active { get; set; }
        public int Compactions { get; set; }
        public int LimitHits { get; set; }
        public double? Cost { get; set; }
        public double? Premium { get; set; }
        public string? Project { get; set; }
        public string? Origin { get; set; }
        public string? From { get; set; }
        public long? BaseCtx { get; set; }
        public long? LastCtx { get; set; }
        public Dictionary<string, int> Models { get; } = new(StringComparer.Ordinal);
        public bool ModelsKnown { get; set; }
    }

    /// <summary>Each session once, its entries added up in the order they began; sessions without both ids are left out.</summary>
    internal static List<Session> Sessions(IEnumerable<ArchivedEntry> entries)
    {
        var byKey = new Dictionary<(string, string, string), Session>();
        foreach (var (core, e) in entries.Where(a => a.Entry is { Agent.Length: > 0, Session.Length: > 0 }).OrderBy(a => a.Entry.Start))
        {
            var key = (core, e.Agent!, e.Session!);
            if (!byKey.TryGetValue(key, out var s))
                byKey[key] = s = new Session(core, e.Agent!, e.Session!) { Origin = e.Origin, BaseCtx = e.BaseCtx };
            s.Start = Math.Min(s.Start, e.Start);
            if (e.End >= s.End)
            {
                // The agent's own running totals, as it last said them.
                s.End = e.End;
                s.Cost = e.Cost ?? s.Cost;
                s.Premium = e.Premium ?? s.Premium;
                s.LastCtx = e.LastCtx ?? s.LastCtx;
            }
            s.Turns += Math.Max(0, e.Turns);
            if (e.CtxSum is { } sum && e.CtxTurns is int n and > 0)
            {
                s.CtxSum = (s.CtxSum ?? 0) + sum;
                s.CtxTurns += n;
            }
            if (e.Active is { } active)
                s.Active = (s.Active ?? 0) + active;
            s.Compactions += Math.Max(0, e.Compactions);
            s.LimitHits += Math.Max(0, e.LimitHits);
            s.Project ??= e.Project;
            s.From ??= e.From;
            if (e.Models is { Count: > 0 } models)
            {
                s.ModelsKnown = true;
                foreach (var (model, turns) in models)
                    s.Models[model] = s.Models.GetValueOrDefault(model) + turns;
            }
        }
        return [.. byKey.Values];
    }

    /// <summary>The sessions to compare: over by <paramref name="now"/>, ended in the period, on the computer chosen (null: every one).</summary>
    internal static List<Session> Chosen(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, TimeSpan? period, string? coreId)
    {
        var nowMs = now.ToUnixTimeMilliseconds();
        var over = nowMs - (long)Over.TotalMilliseconds;
        var since = period is { } p ? nowMs - (long)p.TotalMilliseconds : long.MinValue;
        return [.. Sessions(entries).Where(s => s.End <= over && s.End >= since && (coreId is null || s.CoreId == coreId))];
    }

    /// <summary>A session's own value of <paramref name="measure"/>; null when its agent did not report it.</summary>
    internal static double? ValueOf(Session s, Measure measure) => measure switch
    {
        Measure.Turns => s.Turns > 0 ? s.Turns : null,
        Measure.ActivePerTurn => s.Active is { } a && s.Turns > 0 ? (double)a / s.Turns : null,
        Measure.CtxPerRequest or Measure.After => s.CtxSum is { } sum && s.CtxTurns > 0 ? (double)sum / s.CtxTurns : null,
        Measure.CompactionsPer100 => CountsCompactions.Contains(s.Agent) && s.Turns > 0 ? 100.0 * s.Compactions / s.Turns : null,
        Measure.LimitsPer100 => CountsLimits.Contains(s.Agent) && s.Turns > 0 ? 100.0 * s.LimitHits / s.Turns : null,
        Measure.CostPerTurn => s.Cost is { } c && s.Turns > 0 ? c / s.Turns : null,
        Measure.PremiumPerTurn => s.Premium is { } p && s.Turns > 0 ? p / s.Turns : null,
        Measure.FreshTurns => s.Turns > 0 ? s.Turns : null,
        Measure.FirstRequest => s.BaseCtx is long b and > 0 ? b : null,
        _ => null,
    };

    /// <summary>The cell for <paramref name="values"/>, one per session that reported the measure.</summary>
    internal static Stat Cell(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0)
            return new(StatKind.NotReported, 0);
        if (values.Count < MinSessions)
            return new(StatKind.TooFew, values.Count);
        var sorted = values.Order().ToArray();
        return new(StatKind.Value, sorted.Length, Quantile(sorted, 0.5), Quantile(sorted, 0.25), Quantile(sorted, 0.75));
    }

    /// <summary>The <paramref name="q"/> quantile of <paramref name="sorted"/>, between its two nearest values (the usual linear rule).</summary>
    internal static double Quantile(double[] sorted, double q)
    {
        var at = (sorted.Length - 1) * q;
        var below = (int)Math.Floor(at);
        var above = Math.Min(below + 1, sorted.Length - 1);
        return sorted[below] + (sorted[above] - sorted[below]) * (at - below);
    }

    static StatRow Row(string name, string agent, IReadOnlyCollection<Session> sessions, IReadOnlyList<Measure> measures) =>
        new(name, agent, sessions.Count, [.. measures.Select(m => Cell([.. sessions.Select(s => ValueOf(s, m)).OfType<double>()]))]);

    /// <summary>The *Agents* tab: one row per agent.</summary>
    public static IReadOnlyList<StatRow> ByAgent(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, TimeSpan? period = null, string? coreId = null) =>
        [.. Chosen(entries, now, period, coreId).GroupBy(s => s.Agent).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => Row(g.Key, g.Key, [.. g], SessionMeasures))];

    /// <summary>
    /// The *Models* tab: within each agent, one row per model its sessions ran on alone; sessions that
    /// changed model are one row of their own, <paramref name="mixed"/>, never split by share (design 25 §2.3).
    /// Sessions from before models were recorded are left out.
    /// </summary>
    public static IReadOnlyList<StatRow> ByModel(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, string mixed, TimeSpan? period = null, string? coreId = null) =>
        [.. Chosen(entries, now, period, coreId).Where(s => s.ModelsKnown)
            .GroupBy(s => (s.Agent, Model: s.Models.Count == 1 ? s.Models.Keys.Single() : null))
            .OrderBy(g => g.Key.Agent, StringComparer.Ordinal).ThenBy(g => g.Key.Model is null).ThenBy(g => g.Key.Model, StringComparer.Ordinal)
            .Select(g => Row(g.Key.Model ?? mixed, g.Key.Agent, [.. g], SessionMeasures))];

    /// <summary>
    /// The *Projects* tab: one row per project and agent; <paramref name="name"/> names a project by its
    /// computer and id (design 25 Q1). Sessions with no project are left out.
    /// </summary>
    public static IReadOnlyList<StatRow> ByProject(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, Func<string, string, string> name,
        TimeSpan? period = null, string? coreId = null) =>
        [.. Chosen(entries, now, period, coreId).Where(s => s.Project is { Length: > 0 })
            .GroupBy(s => (s.CoreId, Project: s.Project!, s.Agent))
            .Select(g => Row(name(g.Key.CoreId, g.Key.Project), g.Key.Agent, [.. g], SessionMeasures) with { Project = (g.Key.CoreId, g.Key.Project) })
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Agent, StringComparer.Ordinal)];

    /// <summary>
    /// The *Fresh starts* tab: per agent, the sessions Peguwire started fresh beside the ones they replaced
    /// (<see cref="HistoryEntry.From"/>, on the same computer). Two numbers side by side, never a difference
    /// (D25): the fresh session did other work than the old one would have.
    /// </summary>
    public static IReadOnlyList<StatRow> FreshStarts(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, TimeSpan? period = null, string? coreId = null)
    {
        var all = entries as IReadOnlyCollection<ArchivedEntry> ?? [.. entries];
        // The replaced session may have ended before the period: it is found among every session.
        var everyOne = Sessions(all).ToDictionary(s => (s.CoreId, s.Agent, s.Id));
        var pairs = Chosen(all, now, period, coreId)
            .Where(s => s.Origin == Origins.Handoff)
            .Select(s => (Fresh: s, Ref: SessionRef.Parse(s.From)))
            .Select(p => (p.Fresh, Old: p.Ref is { } r ? everyOne.GetValueOrDefault((p.Fresh.CoreId, r.Agent, r.Session)) : null))
            .Where(p => p.Old is not null)
            .ToList();
        return [.. pairs.GroupBy(p => p.Fresh.Agent).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new StatRow(g.Key, g.Key, g.Count(),
            [.. FreshMeasures.Select(m => Cell([.. g.Select(p => m == Measure.Before ? Before(p.Old!) : ValueOf(p.Fresh, m)).OfType<double>()]))]))];
    }

    /// <summary>What each request carried at the replaced session's last turn: what it would have gone on carrying.</summary>
    static double? Before(Session old) => old.LastCtx is long last and > 0 ? last : null;

    /// <summary>Fresh-start pairs on record, however few (the tab says how many it has, design 25 Q5).</summary>
    public static int PairCount(IEnumerable<ArchivedEntry> entries, DateTimeOffset now, TimeSpan? period = null, string? coreId = null) =>
        FreshStarts(entries, now, period, coreId).Sum(r => r.Sessions);
}
