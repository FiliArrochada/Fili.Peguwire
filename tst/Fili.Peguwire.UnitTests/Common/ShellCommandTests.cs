using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>Command lines typed into a terminal's own shell: each quoted as that shell reads it, or refused.</summary>
public class ShellCommandTests
{
    [Fact]
    public void A_command_is_typed_as_each_shell_reads_it()
    {
        Assert.Equal("claude --continue", ShellCommand.CommandLine(["claude", "--continue"], "pwsh.exe"));
        Assert.Equal(@"& 'C:\Program Files\x\claude.exe' 'it''s'", ShellCommand.CommandLine([@"C:\Program Files\x\claude.exe", "it's"], @"C:\x\pwsh.exe"));
        Assert.Equal("\"C:\\Program Files\\x\\claude.exe\" -p", ShellCommand.CommandLine([@"C:\Program Files\x\claude.exe", "-p"], "cmd.exe"));
        Assert.Equal(@"claude 'it'\''s here'", ShellCommand.CommandLine(["claude", "it's here"], "/bin/bash"));
        // A path from either kind of computer, read on either.
        Assert.Equal(["pwsh", "bash", "claude", ".bashrc"],
            new[] { @"C:\x\pwsh.exe", "/usr/bin/bash", "claude", ".bashrc" }.Select(ShellCommand.ProgramName));
    }

    [Theory]
    // cmd: a quote ends the quoting (what follows runs), % and ! expand even inside quotes.
    [InlineData("cmd.exe", "x\" & calc & \"")]
    [InlineData("cmd.exe", "%USERPROFILE%")]
    [InlineData("cmd.exe", "now!")]
    // Any shell: a control character ends the line early.
    [InlineData("pwsh.exe", "a\rcalc")]
    [InlineData("/bin/bash", "a\ncalc")]
    public void An_argument_a_shell_would_read_as_more_than_text_is_not_typed(string shell, string argument) =>
        Assert.Null(ShellCommand.CommandLine(["claude", argument], shell));

    [Fact]
    public void Quotes_hold_whatever_each_shell_could_mistake_for_their_end()
    {
        // PowerShell ends a single-quoted string at a typographic quote too (the French read request has one).
        Assert.Equal("claude 'là où il s’’est arrêté'", ShellCommand.CommandLine(["claude", "là où il s’est arrêté"], "pwsh.exe"));
        // cmd hands the program a backslash before the closing quote as escaping it: doubled.
        Assert.Equal("x.exe \"C:\\a b\\\\\" -p", ShellCommand.CommandLine(["x.exe", @"C:\a b\", "-p"], "cmd.exe"));
        Assert.Equal("claude \"a & b | c\"", ShellCommand.CommandLine(["claude", "a & b | c"], "cmd.exe"));
    }
}
