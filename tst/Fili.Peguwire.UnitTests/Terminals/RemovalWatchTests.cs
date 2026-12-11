using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Removals Peguwire did not ask for are told apart from its own (owner, 2026-12-11).</summary>
public class RemovalWatchTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);

    static Terminal Ended(string address) => T(address, state: TerminalStates.Finished);

    [Fact]
    public void A_removal_peguwire_asked_for_is_not_unasked()
    {
        var watch = new RemovalWatch();
        watch.Requested("t1", Now);

        var (unasked, burst) = watch.Seen([Ended("t1")], Now.AddSeconds(1));

        Assert.Empty(unasked);
        Assert.Null(burst);
    }

    [Fact]
    public void One_unasked_removal_is_told_but_not_said()
    {
        var (unasked, burst) = new RemovalWatch().Seen([Ended("t1")], Now);

        Assert.Equal(["t1"], unasked.Select(t => t.Address));
        Assert.Null(burst);
    }

    [Fact]
    public void Several_unasked_removals_close_together_are_said_beside_the_one_asked_for()
    {
        var watch = new RemovalWatch();
        watch.Requested("t9", Now);

        // The reported case: the new terminal removed as asked, the ended ones going with it.
        var first = watch.Seen([Ended("t9"), Ended("t1")], Now.AddSeconds(1));
        var second = watch.Seen([Ended("t2"), Ended("t3")], Now.AddSeconds(2));

        Assert.Null(first.Burst);
        Assert.Equal(["t1", "t2", "t3"], second.Burst);
    }

    [Fact]
    public void Removals_far_apart_are_separate_bursts()
    {
        var watch = new RemovalWatch();
        watch.Seen([Ended("t1")], Now);

        var later = watch.Seen([Ended("t2")], Now + RemovalWatch.Burst + TimeSpan.FromSeconds(1));

        Assert.Null(later.Burst);
    }

    [Fact]
    public void A_request_too_old_no_longer_covers_its_terminal()
    {
        var watch = new RemovalWatch();
        watch.Requested("t1", Now);

        var (unasked, _) = watch.Seen([Ended("t1")], Now + RemovalWatch.RequestKept + TimeSpan.FromSeconds(1));

        Assert.Equal(["t1"], unasked.Select(t => t.Address));
    }

    [Fact]
    public void A_terminal_started_to_be_removed_when_it_ends_was_asked_for()
    {
        var (unasked, _) = new RemovalWatch().Seen([Ended("t1") with { Rm = true }], Now);

        Assert.Empty(unasked);
    }

    [Fact]
    public void The_list_says_which_terminals_left_it_but_not_when_cleared()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        var gone = new List<string>();
        list.Gone += g => gone.AddRange(g.Select(t => t.Address));
        list.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1"), ["t2"] = Ended("t2"), ["t3"] = Ended("t3") });

        list.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
        Assert.Equal(["t2", "t3"], gone.Order());

        gone.Clear();
        list.Clear(); // another computer now: nothing left its core
        Assert.Empty(gone);
    }

    [Fact]
    public void Ending_and_removing_are_kept_in_the_default_log()
    {
        Assert.True(CoreTerminalActions.Destructive(HerdrMethods.TerminalKill));
        Assert.True(CoreTerminalActions.Destructive(HerdrMethods.TerminalRm));
        Assert.False(CoreTerminalActions.Destructive(HerdrMethods.TerminalLabel));
    }
}
