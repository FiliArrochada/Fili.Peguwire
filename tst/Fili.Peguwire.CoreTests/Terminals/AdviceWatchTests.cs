using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>Peguwire's own advice seen starting and stopping, and what followed (design 28, D29).</summary>
public sealed class AdviceWatchTests
{
    sealed class Clock : TimeProvider
    {
        public long Ms { get; set; } = 1_000_000;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(Ms);
    }

    readonly Clock _clock = new();
    readonly AdviceWatch _watch;

    public AdviceWatchTests() => _watch = new AdviceWatch(_clock);

    static AgentReport Report(string session = "s1", int sameFails = 0, double? ctx = 62.4, int turns = 4, double? cost = 1.5) => new()
    {
        Agent = "claude", Session = session, Model = "opus", ContextPercent = ctx, Compactions = 1, SameFails = sameFails, Turns = turns, Cost = cost,
    };

    static AdviceWatch.Seen Idle(AgentReport? report = null, bool fresh = false) => new("pc/t1", "core1", report ?? Report(), false, fresh, false, null);

    static AdviceWatch.Seen Stuck(int fails = 3) => new("pc/t1", "core1", Report(sameFails: fails), true, false, true, null);

    static AdviceWatch.Seen Working(AgentReport? report = null) => new("pc/t1", "core1", report ?? Report(), true, false, false, null);

    IReadOnlyList<(string CoreId, AdviceEntry Entry)> Look(params AdviceWatch.Seen[] seen)
    {
        _clock.Ms += 1000;
        return _watch.Look(seen);
    }

    [Fact]
    public void Advice_showing_at_the_first_look_was_not_seen_starting_and_is_not_logged()
    {
        Assert.Empty(Look(Stuck()));
        Assert.Empty(Look(Stuck()));
        Assert.Equal(0, _watch.OpenCount);
    }

    [Fact]
    public void May_be_stuck_seen_starting_is_logged_with_the_numbers_it_fired_on_and_never_a_name()
    {
        Look(Working());

        var (core, entry) = Assert.Single(Look(Stuck(fails: 4)));

        Assert.Equal("core1", core);
        Assert.Equal(AdviceKinds.Stuck, entry.Advice);
        Assert.Equal(("claude", "s1", "opus"), (entry.Agent, entry.Session, entry.Model));
        Assert.Equal(new AdviceFacts { Context = 62, Compactions = 1, SameFails = 4, Turns = 4, Cost = 1.5 }, entry.Facts);
        Assert.Null(entry.Cleared);
        Assert.DoesNotContain("pc/t1", entry.ToJson().ToJsonString()); // the terminal is not kept, only ids
    }

    [Fact]
    public void A_stuck_turn_that_ends_clears_it_and_a_later_one_is_a_new_entry()
    {
        Look(Working());
        var shown = Look(Stuck()).Single().Entry;

        var (_, ended) = Assert.Single(Look(Idle()));
        Assert.Equal(AdviceEvents.TurnEnded, ended.Cleared);
        Assert.Equal(ended.ClearedAt, ended.After[AdviceEvents.TurnEnded]);
        Assert.Equal(shown.At + 1000, ended.ClearedAt);
        Assert.Equal(0, _watch.OpenCount);

        Look(Working());
        var again = Assert.Single(Look(Stuck())).Entry;
        Assert.NotEqual(shown.At, again.At);
    }

    [Fact]
    public void Start_fresh_comes_and_goes_each_turn_but_is_one_entry_for_the_session()
    {
        Look(Idle());
        var shown = Assert.Single(Look(Idle(fresh: true))).Entry;
        Assert.Equal(AdviceKinds.Fresh, shown.Advice);

        // A prompt: the cue is not offered while the agent works.
        var cleared = Assert.Single(Look(Working())).Entry;
        Assert.Equal(AdviceEvents.Working, cleared.Cleared);

        // The turn ends and the cue shows again: the same entry, which notes the turn's end.
        var turn = Assert.Single(Look(Idle(fresh: true))).Entry;
        Assert.Equal(shown.At, turn.At);
        Assert.True(turn.After.ContainsKey(AdviceEvents.TurnEnded));
        Assert.Equal(AdviceEvents.Working, turn.Cleared); // the first time it went
        Assert.Equal(1, _watch.OpenCount);
    }

    [Fact]
    public void Another_session_in_the_terminal_ends_the_entry_and_its_own_cue_starts_a_new_one()
    {
        Look(Idle());
        Look(Idle(fresh: true));

        var changed = Look(Idle(Report(session: "s2"), fresh: true));

        Assert.Equal(2, changed.Count);
        Assert.Equal(AdviceEvents.NewSession, changed[0].Entry.Cleared);
        Assert.True(changed[0].Entry.After.ContainsKey(AdviceEvents.NewSession));
        Assert.Equal("s2", changed[1].Entry.Session);
        Assert.Null(changed[1].Entry.Cleared);
    }

    [Fact]
    public void A_terminal_that_ends_ends_its_entries()
    {
        Look(Idle());
        Look(Idle(fresh: true));

        var (_, entry) = Assert.Single(Look());

        Assert.Equal(AdviceEvents.SessionEnded, entry.Cleared);
        Assert.True(entry.After.ContainsKey(AdviceEvents.SessionEnded));
        Assert.Equal(0, _watch.OpenCount);
    }

    [Fact]
    public void A_shared_tree_is_logged_with_how_many_shared_and_clears_when_they_part()
    {
        var other = new SharedTrees.Member("pc/t2", "web", "codex", "pc", "abc", true);
        var share = new SharedTrees.Share([other], BothWorking: true);
        Look(Working());

        var shown = Assert.Single(Look(Working() with { Share = share })).Entry;
        Assert.Equal(AdviceKinds.SharedTree, shown.Advice);
        Assert.Equal((1, true), (shown.Facts.Shared, shown.Facts.BothWorking));

        var parted = Assert.Single(Look(Working())).Entry;
        Assert.Equal(AdviceEvents.Apart, parted.Cleared);
        Assert.True(parted.After.ContainsKey(AdviceEvents.Apart));
    }

    [Fact]
    public void Opening_the_terminal_acts_on_its_advice_once_and_a_fresh_start_only_on_start_fresh_and_over_an_opening()
    {
        Look(Idle());
        Look(Idle(fresh: true) with { Stuck = true, Working = false, Agent = Report(sameFails: 3) });
        Assert.Equal(2, _watch.OpenCount);

        var opened = _watch.Acted("pc/t1", AdviceEvents.Opened);
        Assert.Equal(2, opened.Count);
        Assert.All(opened, o => Assert.Equal(AdviceEvents.Opened, o.Entry.Acted));
        Assert.Empty(_watch.Acted("pc/t1", AdviceEvents.Opened)); // once
        Assert.Empty(_watch.Acted("pc/t9", AdviceEvents.Opened)); // another terminal

        var fresh = Assert.Single(_watch.Acted("pc/t1", AdviceEvents.StartedFresh)).Entry;
        Assert.Equal((AdviceKinds.Fresh, AdviceEvents.StartedFresh), (fresh.Advice, fresh.Acted));
    }

    [Fact]
    public void After_the_log_is_cleared_nothing_open_is_written_again()
    {
        Look(Idle());
        Look(Idle(fresh: true));

        _watch.Forget();

        Assert.Empty(Look(Working()));
        Assert.Empty(_watch.Acted("pc/t1", AdviceEvents.StartedFresh));
    }
}
