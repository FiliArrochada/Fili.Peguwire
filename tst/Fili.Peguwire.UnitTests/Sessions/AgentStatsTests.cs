using Fili.Peguwire.Agents;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

/// <summary>The *Agents* window's comparisons (design 25): measured, with how many sessions each comes from, never a saving.</summary>
public sealed class AgentStatsTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(100_000_000_000);
    static readonly long Day = (long)TimeSpan.FromDays(1).TotalMilliseconds;

    /// <summary>A session that ended <paramref name="daysAgo"/> days ago.</summary>
    static ArchivedEntry E(string agent, string session, int turns = 10, long? ctxSum = null, int? ctxTurns = null, double daysAgo = 1,
        string core = "c1", string? project = null, Dictionary<string, int>? models = null, string? origin = null, string? from = null,
        long? lastCtx = null, long? baseCtx = null, double? cost = null, int compactions = 0, long? active = null, long start = 0)
    {
        var end = Now.ToUnixTimeMilliseconds() - (long)(daysAgo * Day);
        return new(core, new HistoryEntry
        {
            Agent = agent, Session = session, Turns = turns, CtxSum = ctxSum, CtxTurns = ctxTurns, Start = start == 0 ? end - 1000 : start,
            End = end, Project = project, Models = models, Origin = origin, From = from, LastCtx = lastCtx, BaseCtx = baseCtx, Cost = cost,
            Compactions = compactions, Active = active,
        });
    }

    static IEnumerable<ArchivedEntry> Many(string agent, int count, Func<int, ArchivedEntry>? make = null) =>
        Enumerable.Range(0, count).Select(i => make?.Invoke(i) ?? E(agent, $"{agent}{i}", turns: 10 + i));

    static Stat Cell(StatRow row, Measure measure, IReadOnlyList<Measure> measures) => row.Cells[measures.ToList().IndexOf(measure)];

    [Fact]
    public void A_value_is_the_median_and_quartiles_of_each_session_s_own_and_says_how_many_it_comes_from()
    {
        // Turns 10..16: median 13, quartiles 11.5 and 14.5.
        var row = Assert.Single(AgentStats.ByAgent([.. Many("claude", 7)], Now));

        var turns = Cell(row, Measure.Turns, AgentStats.SessionMeasures);
        Assert.Equal(new Stat(StatKind.Value, 7, 13, 11.5, 14.5), turns);
        Assert.Equal(7, row.Sessions);
    }

    [Fact]
    public void Fewer_than_five_sessions_is_too_few_and_a_measure_nobody_reported_is_not_reported_never_zero()
    {
        var claude = Assert.Single(AgentStats.ByAgent([.. Many("claude", 4)], Now));
        Assert.Equal(new Stat(StatKind.TooFew, 4), Cell(claude, Measure.Turns, AgentStats.SessionMeasures));

        // Gemini counts no compactions: its 0 is "not counted", not "none".
        var gemini = Assert.Single(AgentStats.ByAgent([.. Many("gemini", 6)], Now));
        Assert.Equal(StatKind.NotReported, Cell(gemini, Measure.CompactionsPer100, AgentStats.SessionMeasures).Kind);
        Assert.Equal(StatKind.NotReported, Cell(gemini, Measure.CostPerTurn, AgentStats.SessionMeasures).Kind);
        var codex = Assert.Single(AgentStats.ByAgent([.. Many("codex", 6)], Now));
        Assert.Equal(new Stat(StatKind.Value, 6, 0, 0, 0), Cell(codex, Measure.CompactionsPer100, AgentStats.SessionMeasures));
    }

    [Fact]
    public void A_session_s_entries_are_added_up_and_one_still_going_or_outside_the_period_or_computer_is_left_out()
    {
        // Rotation began it again: two entries, one session of 30 turns.
        ArchivedEntry[] entries =
        [
            E("claude", "s", turns: 10, ctxSum: 100, ctxTurns: 10, start: 1), E("claude", "s", turns: 20, ctxSum: 500, ctxTurns: 20, start: 2),
            E("claude", "going", daysAgo: 0.01), E("claude", "old", daysAgo: 40), E("claude", "there", core: "c2"),
        ];

        var sessions = AgentStats.Chosen(entries, Now, TimeSpan.FromDays(30), "c1");

        var s = Assert.Single(sessions);
        Assert.Equal((30, 600L, 30), (s.Turns, s.CtxSum!.Value, s.CtxTurns));
        Assert.Equal(20.0, AgentStats.ValueOf(s, Measure.CtxPerRequest));
    }

    [Fact]
    public void Models_are_compared_within_an_agent_and_a_session_that_changed_model_is_counted_apart()
    {
        var entries = Many("claude", 5, i => E("claude", $"o{i}", models: new() { ["opus"] = 10 }))
            .Concat(Many("claude", 2, i => E("claude", $"m{i}", models: new() { ["opus"] = 3, ["sonnet"] = 7 })))
            .Append(E("claude", "before-models"));

        var rows = AgentStats.ByModel([.. entries], Now, "mixed");

        Assert.Equal([("opus", 5), ("mixed", 2)], rows.Select(r => (r.Name, r.Sessions)));
    }

    [Fact]
    public void Projects_are_named_by_their_computer_and_id_and_kept_apart_per_agent()
    {
        var entries = Many("claude", 5, i => E("claude", $"a{i}", project: "p1"))
            .Append(E("codex", "b", project: "p1")).Append(E("claude", "c", project: "p1", core: "c2")).Append(E("claude", "none"));

        var rows = AgentStats.ByProject([.. entries], Now, (core, id) => $"{core}/{id}");

        Assert.Equal([("c1/p1", "claude", 5), ("c1/p1", "codex", 1), ("c2/p1", "claude", 1)], rows.Select(r => (r.Name, r.Agent, r.Sessions)));
        Assert.Equal(("c1", "p1"), rows[0].Project);
    }

    [Fact]
    public void A_fresh_start_is_shown_beside_the_session_it_replaced_on_the_same_computer()
    {
        // Five fresh starts, each replacing a session that last carried 80k per request; fresh ones average 20k + i.
        var entries = Enumerable.Range(0, 5).SelectMany(i => new[]
        {
            E("claude", $"old{i}", lastCtx: 80_000, daysAgo: 2),
            E("claude", $"new{i}", origin: Origins.Handoff, from: $"claude:old{i}", ctxSum: (20_000 + i) * 4L, ctxTurns: 4, turns: 4, baseCtx: 15_000),
        })
        // Not a pair: no such session here, a session on another computer, and one not started from a handoff.
        .Append(E("claude", "lost", origin: Origins.Handoff, from: "claude:gone"))
        .Append(E("claude", "far", origin: Origins.Handoff, from: "claude:old0", core: "c2"))
        .Append(E("claude", "plain", from: "claude:old1"));

        var row = Assert.Single(AgentStats.FreshStarts([.. entries], Now));

        Assert.Equal(5, row.Sessions);
        Assert.Equal(new Stat(StatKind.Value, 5, 80_000, 80_000, 80_000), Cell(row, Measure.Before, AgentStats.FreshMeasures));
        Assert.Equal(new Stat(StatKind.Value, 5, 20_002, 20_001, 20_003), Cell(row, Measure.After, AgentStats.FreshMeasures));
        Assert.Equal(15_000, Cell(row, Measure.FirstRequest, AgentStats.FreshMeasures).Median);
        // The old sessions may have ended before the period: still found.
        Assert.Equal(5, AgentStats.PairCount([.. entries], Now, TimeSpan.FromDays(1.5)));
    }
}
