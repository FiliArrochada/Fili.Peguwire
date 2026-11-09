using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public class TerminalListViewModelTests
{
    static Dictionary<string, Terminal> Of(params Terminal[] terminals) => terminals.ToDictionary(t => t.Address);

    [Fact]
    public void Sorts_pinned_then_live_then_by_number()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(T("t12"), T("t2"), T("t3", state: TerminalStates.Finished), T("t9", pinned: true)));

        Assert.Equal(["t9", "t2", "t12", "t3"], list.Items.Select(i => i.Address));
    }

    [Fact]
    public void Updates_rows_in_place_and_removes_gone_ones()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        list.Sync(Of(T("t1"), T("t2")));
        var row = list.Find("t1")!;

        list.Sync(Of(T("t1", status: "working")));

        Assert.Same(row, Assert.Single(list.Items));
        Assert.Equal(("working", TerminalDisplayState.Working), (row.StateText, row.State));
    }

    [Fact]
    public void A_row_names_the_terminal_and_its_program()
    {
        var row = new TerminalItemViewModel(T() with { Name = "api-agent", Argv = ["C:\\tools\\claude.exe", "--x"] });

        Assert.Equal(("api-agent", "t7 · claude"), (row.Title, row.Detail));
        Assert.False(row.HasState); // no status reported: no chip, never "idle"
    }

    [Fact]
    public void An_ended_row_says_how()
    {
        var row = new TerminalItemViewModel(T(state: TerminalStates.Finished) with { ExitCode = 2 });

        Assert.Equal(("exited 2", true), (row.StateText, row.IsEnded));
        Assert.Equal("killed", new TerminalItemViewModel(T(state: TerminalStates.Finished) with { ExitCode = 1, Reason = "killed" }).StateText);
    }
}
