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
        // As it was started: the command hc run found claude.EXE by.
        Assert.Equal(["claude", "--settings", "h.json", "say ready"], program.Argv);
        Assert.Equal(@"D:\work", program.Cwd);
        // So Start again runs it directly and types nothing into it.
        Assert.True(Fili.Peguwire.Common.AgentSessions.RunsItself(ClaudeItself(), program));
    }

    // As Herdr Core 0.1.21 on Linux reported `hc run -- codex -c x=y` (seen live, 2026-12-12): npm's codex
    // runs a vendored binary, which is the foreground, under another process number.
    static Terminal CodexItself() => T("t1") with
    {
        Pid = 400,
        Argv = ["codex", "-c", "x=y"],
        Reported = true,
        Status = new TerminalStatus { State = "done", App = "codex" },
        Foreground = new ForegroundProcess
        {
            Pid = 401,
            Name = "codex",
            Argv = ["/home/u/.local/node/lib/node_modules/@openai/codex/node_modules/@openai/codex-linux-x64/vendor/x86_64-unknown-linux-musl/bin/codex", "-c", "x=y"],
            Cwd = "/home/u/work",
        },
    };

    [Fact]
    public void An_agent_that_is_the_terminals_own_program_is_recorded_as_started_not_by_the_binary_under_it()
    {
        var program = MainViewModel.AgentProgram(CodexItself())!;
        Assert.Equal(["codex", "-c", "x=y"], program.Argv);
        Assert.Equal("/home/u/work", program.Cwd);
        // A shell's own program is still never taken for the agent.
        var shell = CodexItself() with { Argv = ["/bin/bash"] };
        Assert.Equal(CodexItself().Foreground!.Argv, MainViewModel.AgentProgram(shell)!.Argv);
    }

    [Theory]
    // As Herdr Core 0.1.21 on Linux reported them (seen live, 2026-12-12): the terminal's own process, which
    // Kimi retitles kimi-code and which for Qwen is node in a thread called MainThread.
    [InlineData("kimi", "kimi-code", "kimi-code", "kimi-code")]
    [InlineData("qwen", "MainThread", "node|/home/u/.local/node/bin/qwen", "qwen-code")]
    public void An_agent_that_is_the_terminals_own_process_is_recorded_by_the_command_it_was_started_with(
        string started, string name, string argv, string app)
    {
        var terminal = T("t1") with
        {
            Pid = 400,
            Argv = [started],
            Reported = true,
            Status = new TerminalStatus { State = "done", App = app },
            Foreground = new ForegroundProcess { Pid = 400, Name = name, Argv = argv.Split('|'), Cwd = "/home/u/work" },
        };
        Assert.Equal([started], MainViewModel.AgentProgram(terminal)!.Argv);
    }

    [Fact]
    public void An_agent_reporting_under_another_name_than_its_command_is_recorded_by_its_command()
    {
        // As hc run -- agy … ran on Linux (seen live, 2026-12-12): Antigravity reports itself as antigravity.
        string[] argv = ["agy", "--model", "Gemini 3.6 Flash (Low)"];
        var terminal = T("t1") with
        {
            Pid = 400,
            Argv = argv,
            Reported = true,
            Status = new TerminalStatus { State = "done", App = "antigravity" },
            Foreground = new ForegroundProcess { Pid = 400, Name = "agy", Argv = argv, Cwd = "/home/u/work" },
        };
        Assert.Equal(argv, MainViewModel.AgentProgram(terminal)!.Argv);
    }

    [Fact]
    public void Pi_is_recorded_by_its_two_letter_name_and_only_a_known_agents_short_name_counts()
    {
        // As `hc run -- pi` ran on Linux (seen live, 2026-12-12): node …/bin/pi, its app reported as pi.
        Terminal Of(string[] argv, string app, string[] foreground) => T("t1") with
        {
            Pid = 400,
            Argv = argv,
            Reported = true,
            Status = new TerminalStatus { State = "done", App = app },
            Foreground = new ForegroundProcess { Pid = 400, Name = "node", Argv = foreground, Cwd = "/home/u/work" },
        };
        var pi = Of(["pi"], "pi", ["node", "/home/u/.local/node/bin/pi"]);
        Assert.Equal(["pi"], MainViewModel.AgentProgram(pi)!.Argv);
        // Two letters inside another name are not Pi: a shell running pip, a node api server.
        Assert.Null(MainViewModel.AgentProgram(Of(["bash"], "pi", ["pip", "install", "x"]) with
        {
            Foreground = new ForegroundProcess { Pid = 401, Name = "pip", Argv = ["pip", "install", "x"], Cwd = "/w" },
        }));
        Assert.Null(MainViewModel.AgentProgram(Of(["bash"], "pi", ["node", "/srv/api/server.js"]) with
        {
            Foreground = new ForegroundProcess { Pid = 401, Name = "node", Argv = ["node", "/srv/api/server.js"], Cwd = "/w" },
        }));
        // A short name no agent has is nothing.
        Assert.Null(MainViewModel.AgentProgram(Of(["xy"], "xy", ["xy"])));
    }

    [Fact]
    public void An_agent_whose_process_the_core_cannot_read_is_still_recorded_by_its_command_in_its_folder()
    {
        // As Herdr Core 0.1.21 reported `hc run -- cursor-agent --trust` (seen live, 2026-12-12): no foreground.
        var terminal = T("t1") with
        {
            Pid = 400,
            Argv = ["cursor-agent", "--trust"],
            Cwd = "/home/u/work",
            Reported = true,
            Status = new TerminalStatus { State = "done", App = "cursor" },
            Foreground = null,
        };
        var program = MainViewModel.AgentProgram(terminal)!;
        Assert.Equal(["cursor-agent", "--trust"], program.Argv);
        Assert.Equal("/home/u/work", program.Cwd);
        // A shell, though, says nothing without one.
        Assert.Null(MainViewModel.AgentProgram(terminal with { Argv = ["/bin/bash"] }));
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
        Assert.Equal(expected.Split('|').Select(a => a == "ID" ? AgentSessionsTests.Guid1 : a), AgentSessions.Resuming(argv.Split('|'), AgentSessionsTests.Guid1));
}
