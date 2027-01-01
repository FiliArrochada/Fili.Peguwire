using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The work on a farm's field (design 40, D125): the board's queue read as lanes of plots, shown only with a flock, and a
/// ready item starting an agent only by filling in New terminal.
/// </summary>
public sealed class PastureWorkTests
{
    const long Now = 1_800_000_000_000;

    static BoardDocument Board()
    {
        var board = BoardDocument.Empty.Lane("tests", "lead").Next!;
        board = board.Queue("tests", "parser", null).Next!;                 // #1
        board = board.Queue("tests", "release notes", null, [1]).Next!;     // #2 waits on #1
        board = board.Queue("tests", "cache", null).Next!;                  // #3
        board = board.Give("tests", "#1", "worker", Now).Next!;
        board = board.Block("tests", "#3", true).Next!;
        board = board.Lane("docs", null).Next!;                             // empty: not shown
        board = board.Lane("old", null).Next!.Queue("old", "done thing", null).Next!;
        return board.Done("old", "#4").Next!;                               // nothing left, one done: shown
    }

    static TerminalItemViewModel Item(string address, string name, string? role = null, string? cwd = null, string state = "live") =>
        new(new Terminal
        {
            Address = address, Name = name, State = state, Cwd = cwd ?? "",
            Labels = role is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [TerminalRoles.Label] = role },
        });

    [Fact]
    public void Each_lane_with_something_to_show_is_a_row_of_plots_with_states_holders_by_name_and_waits()
    {
        var items = new[] { Item("t1", "boss", "lead", "/src/app"), Item("t2", "api", "worker") };
        var work = PastureWork.Of(Board(), who => PastureWork.NameIn(items, who));

        Assert.Equal(["tests", "old"], work.Select(l => l.Name));
        var plots = work[0].Plots;
        Assert.Equal([1, 2, 3], plots.Select(p => p.Id));
        Assert.Equal([BoardItemState.Given, BoardItemState.Blocked, BoardItemState.Blocked], plots.Select(p => p.State));
        Assert.Equal("api", plots[0].GivenTo);                              // the role resolved to its holder's name
        Assert.Equal([1], plots[1].WaitsOn);
        Assert.Empty(plots[2].WaitsOn);
        Assert.Equal((0, 1), (work[0].Done, work[1].Done));
        Assert.Empty(work[1].Plots);

        Assert.Equal(Fmt(Tr.Board_GivenTo, "api"), plots[0].StateText);
        Assert.Equal(Fmt(Tr.Pasture_WorkWaits, "#1"), plots[1].StateText);
        Assert.Equal(Tr.Pasture_WorkBlocked, plots[2].StateText);
        Assert.Equal(Fmt(Tr.Pasture_WorkTask, 2, "tests", "release notes"), plots[1].Task);
    }

    [Fact]
    public void The_field_shows_only_while_the_farm_has_a_flock_and_an_empty_board_shows_nothing()
    {
        Assert.Empty(PastureWork.Shown(Board(), hasSheep: false, who => who));
        Assert.Equal(2, PastureWork.Shown(Board(), hasSheep: true, who => who).Count);
        Assert.Empty(PastureWork.Shown(BoardDocument.Empty, hasSheep: true, who => who));
    }

    [Fact]
    public void A_name_is_the_terminal_by_address_then_the_live_holder_of_a_role_else_as_written()
    {
        var items = new[] { Item("t1", "boss", "lead"), Item("t2", "gone", "worker", state: TerminalStates.Finished), Item("t3", "api", "worker") };
        Assert.Equal("boss", PastureWork.NameIn(items, "t1"));
        Assert.Equal("api", PastureWork.NameIn(items, "worker"));           // the ended holder is passed over
        Assert.Equal("reviewer", PastureWork.NameIn(items, "reviewer"));
    }

    [Fact]
    public void A_new_agent_on_the_work_starts_in_the_lead_folder_when_known()
    {
        Assert.Equal("/src/app", PastureWork.LeadFolder([Item("t1", "boss", "lead", "/src/app"), Item("t2", "api", "worker", "/tmp")]));
        Assert.Null(PastureWork.LeadFolder([Item("t1", "boss", "lead")]));
        Assert.Null(PastureWork.LeadFolder([Item("t2", "api", "worker", "/tmp")]));
    }

    [Fact]
    public void Starting_on_the_work_fills_in_New_terminal_on_Agent_and_starts_nothing()
    {
        var started = 0;
        var dialog = new NewTerminalViewModel([], _ => { started++; return Task.FromResult<string?>(null); });
        dialog.Folder = "/last/used";
        dialog.StartOn(new AgentTaskStart("Board item #3 (lane tests): cache", null));
        Assert.True(dialog.IsAgent);
        Assert.Equal("Board item #3 (lane tests): cache", dialog.AgentTask);
        Assert.Equal("/last/used", dialog.Folder);                          // no folder known: the last one stays

        dialog.StartOn(new AgentTaskStart("x", "/src/app"));
        Assert.Equal("/src/app", dialog.Folder);
        Assert.Equal(0, started);
    }
}
