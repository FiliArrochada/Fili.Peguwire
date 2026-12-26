using Fili.Peguwire.Agents;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

/// <summary>The *Advice* tab of the *Agents* window (design 28 §4).</summary>
public sealed class AdviceStatsTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(100_000_000_000);

    static long Ago(TimeSpan t) => (Now - t).ToUnixTimeMilliseconds();

    static (string, AdviceEntry) A(string session, string advice = AdviceKinds.Stuck, string? acted = null, double daysAgo = 2,
        TimeSpan? showed = null, TimeSpan? turnEnded = null, int turns = 4, double? cost = 1.0, int compactions = 1, string core = "c1")
    {
        var at = Ago(TimeSpan.FromDays(daysAgo));
        var after = new Dictionary<string, long>();
        if (turnEnded is { } t)
            after[AdviceEvents.TurnEnded] = at + (long)t.TotalMilliseconds;
        return (core, new AdviceEntry
        {
            Advice = advice, At = at, Agent = "claude", Session = session,
            Facts = new AdviceFacts { Turns = turns, Cost = cost, Compactions = compactions },
            Acted = acted, ActedAt = acted is null ? null : at + 1,
            After = after,
            Cleared = showed is null ? null : AdviceEvents.TurnEnded,
            ClearedAt = showed is { } s ? at + (long)s.TotalMilliseconds : null,
        });
    }

    /// <summary>A session in the archive, over a day ago unless <paramref name="endedAgo"/> says otherwise.</summary>
    static ArchivedEntry S(string session, int turns, double? cost = 3.0, int compactions = 2, TimeSpan? endedAgo = null, string agent = "claude") =>
        new("c1", new HistoryEntry
        {
            Agent = agent, Session = session, Start = 1, End = Ago(endedAgo ?? TimeSpan.FromDays(1)), Turns = turns, Cost = cost, Compactions = compactions,
        });

    [Fact]
    public void Each_advice_is_split_into_acted_on_and_not_each_with_its_count()
    {
        var rows = AdviceStats.Rows([A("a", acted: AdviceEvents.Opened), A("b"), A("c"), A("d", AdviceKinds.Fresh)], [], Now);

        Assert.Equal(["fresh/False/1", "stuck/True/1", "stuck/False/2"], rows.Select(r => $"{r.Advice}/{r.Acted}/{r.Shown}"));
    }

    [Fact]
    public void What_came_after_is_the_archived_session_s_totals_less_what_it_had_when_shown()
    {
        var shown = Enumerable.Range(0, 5).Select(i => A($"s{i}", showed: TimeSpan.FromMinutes(i + 1))).ToList();
        var archive = Enumerable.Range(0, 5).Select(i => S($"s{i}", turns: 4 + 2 * (i + 1), cost: 1.0 + 0.5 * (i + 1), compactions: 1 + i)).ToList();

        var row = Assert.Single(AdviceStats.Rows(shown, archive, Now));

        Assert.Equal(TimeSpan.FromMinutes(3).TotalMilliseconds, row.Cells[0].Median); // showed for
        Assert.Equal(6, row.Cells[1].Median); // turns after: 2, 4, 6, 8, 10
        Assert.Equal(1.5, row.Cells[2].Median, 6); // cost after: 0.5 … 2.5
        Assert.Equal(2, row.Cells[3].Median); // compactions after: 0 … 4
        Assert.All(row.Cells, c => Assert.Equal(5, c.Sessions));
    }

    [Fact]
    public void A_session_not_over_or_not_archived_says_nothing_after_and_a_count_never_goes_below_none()
    {
        var shown = new[] { A("going"), A("missing"), A("rotated", turns: 50) };
        var archive = new[] { S("going", 9, endedAgo: TimeSpan.FromMinutes(5)), S("rotated", 3) };

        var stuck = AdviceStats.Rows(shown, archive, Now).Single();

        Assert.Equal(StatKind.TooFew, stuck.Cells[1].Kind);
        Assert.Equal(1, stuck.Cells[1].Sessions); // only the one that is over and archived
        Assert.Equal(0, AdviceStats.ValueOf(shown[2].Item2, AgentStats.Sessions(archive).Single(s => s.Id == "rotated"), Measure.TurnsAfter));
        Assert.Equal(StatKind.NotReported, stuck.Cells[0].Kind); // none was seen stop
    }

    [Fact]
    public void Compactions_after_are_not_reported_for_an_agent_that_does_not_count_them()
    {
        var s = AgentStats.Sessions([S("g", 9, agent: "gemini")]).Single();

        Assert.Null(AdviceStats.ValueOf(A("g").Item2 with { Agent = "gemini" }, s, Measure.CompactionsAfter));
        Assert.Equal(5, AdviceStats.ValueOf(A("g").Item2 with { Agent = "gemini" }, s, Measure.TurnsAfter));
    }

    [Fact]
    public void Only_the_period_and_computer_chosen_count()
    {
        var advice = new[] { A("old", daysAgo: 40), A("new", daysAgo: 2), A("other", core: "c2") };

        Assert.Equal(2, AdviceStats.Rows(advice, [], Now, TimeSpan.FromDays(30)).Single().Shown);
        Assert.Equal(1, AdviceStats.Rows(advice, [], Now, TimeSpan.FromDays(30), "c1").Single().Shown);
    }

    [Fact]
    public void Stuck_turns_not_acted_on_that_ended_within_five_minutes_are_counted()
    {
        var advice = new[]
        {
            A("a", turnEnded: TimeSpan.FromMinutes(2)),
            A("b", turnEnded: TimeSpan.FromMinutes(5)),
            A("c", turnEnded: TimeSpan.FromMinutes(6)),
            A("d"),
            A("e", acted: AdviceEvents.Opened, turnEnded: TimeSpan.FromMinutes(1)), // acted on: not a false alarm's sign
            A("f", AdviceKinds.Fresh, turnEnded: TimeSpan.FromMinutes(1)),
        };

        Assert.Equal((2, 4), AdviceStats.StuckEndedSoon(advice, Now));
    }

    [Fact]
    public void The_tab_says_the_groups_are_not_comparable_and_how_many_stuck_turns_ended_soon()
    {
        var vm = new CompareViewModel([], [("c1", "This computer")], new Dictionary<string, string>(), null, Now,
            [A("a", turnEnded: TimeSpan.FromMinutes(2), showed: TimeSpan.FromMinutes(2)), A("b", showed: TimeSpan.FromMinutes(9)),
                A("c", AdviceKinds.Fresh, acted: AdviceEvents.StartedFresh)])
        {
            Tab = (int)CompareViewModel.Tabs.Advice,
        };

        Assert.Equal(["Advice", "Acted on", "Times shown", "Showed for", "Turns after", "Cost after", "Compactions after"],
            vm.Table.Headers.Select(h => h.Text));
        Assert.Equal([["Start fresh", "acted on", "1"], ["May be stuck", "not acted on", "2"]],
            vm.Table.Rows.Select(r => r.Cells.Take(3).Select(c => c.Text).ToArray()));
        Assert.Equal("Acted on and not acted on are not comparable groups: people choose when to act. "
            + "Of 2 “may be stuck” turns not acted on, 1 ended within 5 minutes.", vm.Notice);
        Assert.Equal("Only 2 of the times shown have this; a value needs 5.", vm.Table.Rows[1].Cells[3].Tip); // showed for: two seen stop
        Assert.Equal("Not reported", vm.Table.Rows[1].Cells[4].Tip); // no session archived
    }

    [Fact]
    public void With_no_stuck_turn_left_alone_the_tab_still_says_the_groups_are_not_comparable()
    {
        var vm = new CompareViewModel([], [("c1", "This computer")], new Dictionary<string, string>(), null, Now,
            [A("a", AdviceKinds.Fresh), A("b", acted: AdviceEvents.Opened)])
        {
            Tab = (int)CompareViewModel.Tabs.Advice,
        };

        Assert.Equal("Acted on and not acted on are not comparable groups: people choose when to act.", vm.Notice);
    }

    [Fact]
    public void With_no_advice_the_tab_says_so()
    {
        var vm = new CompareViewModel([], [("c1", "This computer")], new Dictionary<string, string>(), null, Now) { Tab = (int)CompareViewModel.Tabs.Advice };

        Assert.Empty(vm.Table.Rows);
        Assert.Equal("No advice shown on this device in this period yet.", vm.Notice);
    }
}
