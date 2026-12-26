using Fili.Peguwire.NewTerminal;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

public sealed partial class MainViewModelTests
{
    [Fact]
    public async Task An_agents_task_file_is_written_into_its_folder_before_it_starts()
    {
        _actions.Starts = "t9";
        var request = new NewTerminalRequest(new TerminalRunOptions { Line = "claude 'Read .peguwire/task-1.md'", Cwd = "/w" }, null,
            File: new TaskFile(".peguwire/task-1.md", "do X\n"));

        Assert.Null(await _vm.StartTerminalAsync(request));

        Assert.Equal((".peguwire/task-1.md", "do X\n", (string?)"/w", 0), Assert.Single(_actions.Written));
        Assert.Single(_actions.Runs);
    }

    [Fact]
    public async Task An_agent_whose_task_file_could_not_be_written_is_not_started()
    {
        _actions.Starts = "t9";
        _actions.WriteFails = "no room";
        var request = new NewTerminalRequest(new TerminalRunOptions { Line = "claude", Cwd = "/w" }, null,
            File: new TaskFile(".peguwire/task-1.md", "do X\n"));

        Assert.Equal(Fmt(Tr.NewTerminal_AgentFileFailed, "no room"), await _vm.StartTerminalAsync(request));

        Assert.Empty(_actions.Runs);
    }
}
