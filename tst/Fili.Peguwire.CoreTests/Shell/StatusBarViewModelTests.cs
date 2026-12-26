using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public sealed class StatusBarViewModelTests
{
    [Fact]
    public void The_status_bar_counts_what_the_window_shows_for_the_bar_and_the_badge()
    {
        var bar = new StatusBarViewModel();
        TerminalItemViewModel[] all =
        [
            new(T("t1", status: "working")), new(T("t2", status: "blocked")), new(T("t3", turn: 2, seen: "1", reported: true)),
            new(T("t4")), new(T("t5", state: TerminalStates.Finished)),
        ];
        Assert.Equal(TerminalDisplayState.Done, all[2].State);

        bar.Sync(all);

        Assert.Equal((4, 1, 1, 1), (bar.LiveCount, bar.WorkingCount, bar.NeedsYouCount, bar.DoneCount));
        Assert.Equal(("4 terminals · 1 working", "1 needs action", true), (bar.Summary, bar.NeedsYouText, bar.HasNeedsYou));

        bar.Sync([new TerminalItemViewModel(T("t1"))]);

        Assert.Equal((1, 0, 0, 0), (bar.LiveCount, bar.WorkingCount, bar.NeedsYouCount, bar.DoneCount));
        Assert.Equal(("1 terminal", "", false), (bar.Summary, bar.NeedsYouText, bar.HasNeedsYou));
    }
}
