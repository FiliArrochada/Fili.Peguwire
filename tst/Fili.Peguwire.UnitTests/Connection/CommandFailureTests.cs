using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using HerdrNet;
using Microsoft.Extensions.Options;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A saved connection's command that ended before Herdr Core answered says why, from ssh's or the
/// shell's own last words, and what to check (hosts and accounts here are invented).
/// </summary>
public sealed class CommandFailureTests
{
    static HerdrCommandException Failed(string output, int? exitCode = 255) =>
        new("The command closed before answering hello.", output, exitCode);

    [Theory]
    [InlineData("zoe@box.example: Permission denied (publickey).", CommandFailure.Cause.KeyRefused)]
    [InlineData("Permission denied (publickey,password).", CommandFailure.Cause.KeyRefused)]
    [InlineData("@@@ WARNING: REMOTE HOST IDENTIFICATION HAS CHANGED! @@@", CommandFailure.Cause.HostKeyChanged)]
    [InlineData("Host key verification failed.", CommandFailure.Cause.HostKeyChanged)]
    [InlineData("ssh: Could not resolve hostname box.example: No such host is known.", CommandFailure.Cause.NoSuchName)]
    [InlineData("ssh: connect to host 192.0.2.7 port 22: Connection timed out", CommandFailure.Cause.NoAnswer)]
    [InlineData("ssh: connect to host 192.0.2.7 port 22: Connection refused", CommandFailure.Cause.Refused)]
    [InlineData("ssh: connect to host 192.0.2.7 port 22: No route to host", CommandFailure.Cause.NoRoute)]
    [InlineData("ssh: connect to host 192.0.2.7 port 22: Network is unreachable", CommandFailure.Cause.NoRoute)]
    [InlineData("bash: line 1: hc: command not found", CommandFailure.Cause.NoHc)]
    [InlineData("sh: 1: hc: not found", CommandFailure.Cause.NoHc)]
    [InlineData("'hc' is not recognized as an internal or external command,", CommandFailure.Cause.NoHc)]
    [InlineData("kex_exchange_identification: read: Connection reset", CommandFailure.Cause.Other)]
    [InlineData("", CommandFailure.Cause.Other)]
    public void What_the_command_said_names_the_cause(string output, CommandFailure.Cause cause) =>
        Assert.Equal(cause, CommandFailure.CauseOf(Failed(output)));

    [Fact]
    public void The_newest_line_that_names_a_cause_wins_and_127_is_a_missing_hc()
    {
        // ssh tried an address that timed out, then one that refused: the refusal is what stopped it.
        Assert.Equal(CommandFailure.Cause.Refused, CommandFailure.CauseOf(Failed(
            "ssh: connect to host 192.0.2.7 port 22: Connection timed out\nssh: connect to host 198.51.100.7 port 22: Connection refused")));
        Assert.Equal(CommandFailure.Cause.NoHc, CommandFailure.CauseOf(Failed("", 127)));
        // "not found" about something other than hc is not hc missing.
        Assert.Equal(CommandFailure.Cause.Other, CommandFailure.CauseOf(Failed("Warning: Identity file id_box not found.")));
    }

    [Fact]
    public void It_says_why_what_to_check_and_the_commands_last_line_on_one_line()
    {
        var banner = CommandFailure.Explain(Failed("Warning: Permanently added 'box.example'.\nzoe@box.example: Permission denied (publickey).\u001b[31m"), "box");

        Assert.Equal("box turned the key away. Is the public half of the key ssh uses in that account's authorized_keys there "
            + "(administrators_authorized_keys for an administrator on Windows)? "
            + "The command said: “zoe@box.example: Permission denied (publickey).?[31m”", banner);
    }

    [Fact]
    public void A_command_with_no_known_cause_gives_its_exit_code_or_says_it_did_not_answer()
    {
        Assert.Equal("The command for box ended with exit code 1 before Herdr Core answered.", CommandFailure.Explain(Failed("", 1), "box"));
        Assert.Equal("The command for box gave no answer in time. The command said: “Enter passphrase for key:”",
            CommandFailure.Explain(Failed("Enter passphrase for key:", null), "box"));
    }

    [Fact]
    public void The_banner_of_a_saved_connection_says_it_instead_of_the_raw_message()
    {
        var options = new HerdrOptions { Command = ["ssh", "box.example", "hc", "connect"] };
        var dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"));
        var vm = new ConnectionViewModel(new ConnectionSupervisor(options), Options.Create(options), new SettingsStore(Path.Combine(dir, "settings.json")),
            new InlineDispatcher(), new ActiveConnection(new ConnectionProfile("box", "ssh box.example hc connect")));
        var failure = new HerdrCommandException("ssh (a command) closed before answering hello. ssh (a command) said: sh: 1: hc: not found", "sh: 1: hc: not found", 127);

        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connecting, failure, 1, TimeSpan.FromSeconds(5)));

        Assert.Equal("The command reached box, but hc was not found there. Name hc by its path in the command (.local/bin/hc connect): "
            + "a login that runs a command does not read the profile that puts it on the PATH. The command said: “sh: 1: hc: not found” Next try in 5 s.",
            vm.Banner);
    }
}
