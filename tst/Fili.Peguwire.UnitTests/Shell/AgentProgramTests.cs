using Fili.Peguwire.Common;
using Fili.Peguwire.Shell;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>What a terminal whose own program is the agent records for <i>Start again</i> (design 22 D22).</summary>
public sealed class AgentProgramTests
{
    // As Herdr Core 0.1.21 on Windows reported `hc run -- claude --settings h.json "say ready"`: the
    // terminal's own process is the foreground, and Claude's 7501 names its app claude-code.
    static Terminal ClaudeItself(string app = "claude-code") => T("t2") with
    {
        Pid = 300,
        Argv = ["claude", "--settings", "h.json", "say ready"],
        Cwd = @"D:\work",
        Reported = true,
        Status = new TerminalStatus { State = "done", App = app },
        Foreground = new ForegroundProcess
        {
            Pid = 300,
            Name = "claude.EXE",
            Argv = [@"C:\Users\me\.local\bin\claude.EXE", "--settings", "h.json", "say ready"],
            Cwd = @"D:\work",
        },
    };

    [Fact]
    public void A_terminal_whose_own_program_is_the_agent_records_that_command_not_the_app_name()
    {
        var program = MainViewModel.AgentProgram(ClaudeItself())!;
        Assert.Equal([@"C:\Users\me\.local\bin\claude.EXE", "--settings", "h.json", "say ready"], program.Argv);
        Assert.Equal(@"D:\work", program.Cwd);
        // So Start again runs it directly and types nothing into it.
        Assert.True(MainViewModel.RunsItself(ClaudeItself(), program));
    }

    [Theory]
    // A starting prompt right after claude would be sent again into the resumed conversation.
    [InlineData("claude|say ready", "claude|--resume|ID")]
    [InlineData("claude|--continue|say ready", "claude|--resume|ID")]
    [InlineData("claude|--session-id|x|say ready", "claude|--resume|ID")]
    // Further along it may be an option's value (some take several): kept.
    [InlineData("claude|--model|opus", "claude|--model|opus|--resume|ID")]
    [InlineData("claude|--settings|h.json|say ready", "claude|--settings|h.json|say ready|--resume|ID")]
    [InlineData("claude|-p", "claude|-p|--resume|ID")]
    [InlineData("claude", "claude|--resume|ID")]
    public void Resuming_drops_a_starting_prompt_only_where_it_cannot_be_an_options_value(string argv, string expected) =>
        Assert.Equal(expected.Split('|'), ClaudeSessions.Resuming(argv.Split('|'), "ID"));
}
