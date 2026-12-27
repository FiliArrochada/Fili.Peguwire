using Fili.Peguwire.Shell;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>A shell started as an administrator's: what is typed into it, and when nothing is.</summary>
public sealed partial class MainViewModelTests
{
    [Fact]
    public async Task A_shell_already_listed_has_sudo_typed_at_once_and_a_failed_send_says_why()
    {
        _terminals.Sync(new Dictionary<string, Terminal> { ["t9"] = T("t9") with { Argv = ["/bin/bash", "-l"] } });
        _actions.Starts = "t9";
        _actions.SendFails = "terminal busy";

        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(new TerminalRunOptions(), null, AsAdministrator: true)));

        await Eventually.WaitAsync(() => _vm.Notices.HasNotice);
        Assert.Equal([("t9", "sudo -s")], _actions.Sent);
        Assert.Equal("terminal busy", _vm.Notices.Notice);
    }

    [Fact]
    public async Task A_shell_never_listed_has_nothing_typed_and_says_its_kind_is_unknown()
    {
        _actions.Starts = "t9";

        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(new TerminalRunOptions(), null, AsAdministrator: true)));

        for (var i = 0; i < 160 && !_vm.Notices.HasNotice; i++)
            await Task.Delay(50, TestContext.Current.CancellationToken); // its computer's list is waited for 5 s
        Assert.Equal(Tr.NewTerminal_AsAdministratorUnknown, _vm.Notices.Notice);
        Assert.Empty(_actions.Sent);
    }

    [Theory]
    [InlineData("/usr/bin/pwsh", "sudo pwsh")]            // pwsh by name, wherever it is
    [InlineData("/opt/tools/cmd", "sudo cmd")]
    [InlineData("tools\\bash", "sudo bash")]              // a backslash
    [InlineData("bash.EXE", "sudo bash")]                 // an .exe, any case
    [InlineData("C:/tools/bash", "sudo bash")]            // a drive, with forward slashes
    [InlineData("b", "sudo -s")]                          // one letter: no drive
    [InlineData("/bin/sh", "sudo -s")]
    public void A_shell_is_taken_for_windows_by_its_path_or_name(string shell, string line) =>
        Assert.Equal(line, NewTerminalFlow.AdministratorLine(shell));
}
