using Fili.Peguwire.Agents;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary><c>peguwire again</c> (design 36, D88–D93): ended terminals started again in their own place.</summary>
public sealed class AgainVerbTests
{
    readonly MemoryLayoutCore _core = new();
    readonly StringWriter _out = new(), _err = new();
    static readonly string Claude = Path.Join("C:", "bin", "claude.exe");

    public AgainVerbTests()
    {
        // t1 the asking agent; t2 a Claude that ended in a restart, in a workspace and on screen; t3 a live helper.
        _core.Terminals.Add(new Terminal { Address = "t1", Name = "lead", State = "live" });
        _core.Terminals.Add(new Terminal
        {
            Address = "t2", Name = "api", State = "finished", Reason = "stopped_by_restart", Reported = true, Cwd = "D:/api",
            Argv = ["pwsh.exe"], Keep = true,
            Labels = new Dictionary<string, string> { ["herdr.seen"] = "3", [AgentRecord.Label] = "{}", ["peguwire.role"] = "worker" },
        });
        _core.Terminals.Add(new Terminal { Address = "t3", Name = "helper", State = "live" });
    }

    LayoutVerbs Verbs(Func<string, IReadOnlyList<string>?> findProgram) =>
        new(_core, _out, _err, "t1", json: false, () => 1234, findProgram) { StartSettleFor = TimeSpan.FromMilliseconds(30) };

    Task<int> Run(params string[] args) => Verbs(name => name == "claude" ? [Claude] : null).RunAsync(args, default);

    /// <summary>t2's recorded Claude, resumable, and t2 shown in workspace Api's pane.</summary>
    async Task<string> RecordAndShow(string argv0 = "claude")
    {
        Assert.Equal(LayoutVerbs.Done, await Run("workspace", "new", "Api"));
        var w = _out.ToString().Trim().Split('\n')[^1].Trim();
        Assert.Equal(LayoutVerbs.Done, await Run("move", "t2", w));
        Assert.Equal(LayoutVerbs.Done, await Run("place", "t2"));
        var layout = _core.Layout with
        {
            Programs = new Dictionary<string, TerminalProgram>
            {
                ["t2"] = new() { Argv = [argv0, "--resume", AgentSessionsTests.Guid1], Cwd = "D:/api/src" },
            },
        };
        _core.Documents[WorkspaceDocument.Name] = (layout.ToJson(), _core.Documents[WorkspaceDocument.Name].Version + 1);
        _out.GetStringBuilder().Clear();
        return w;
    }

    [Fact]
    public async Task An_ended_agent_resumes_in_its_place_as_its_own_program_and_its_ended_record_goes()
    {
        var w = await RecordAndShow();

        Assert.Equal(LayoutVerbs.Done, await Run("again", "api"));

        var started = Assert.Single(_core.Started);
        // Its recorded line, the program found by path (a Windows core cannot start a bare "claude"), never typed.
        Assert.Equal([Claude, "--resume", AgentSessionsTests.Guid1], started.Argv);
        Assert.Null(started.Line);
        Assert.Equal("D:/api/src", started.Cwd);
        Assert.Equal("api", started.Name);
        Assert.True(started.Keep);
        Assert.True(started.NoParent);
        // Its labels, the role and workspace kept; the read mark and the old report left behind.
        Assert.Equal(w, started.Labels![WorkspaceDocument.WorkspaceLabel]);
        Assert.Equal("worker", started.Labels["peguwire.role"]);
        Assert.False(started.Labels.ContainsKey("herdr.seen"));
        Assert.False(started.Labels.ContainsKey(AgentRecord.Label));
        // In t2's pane now, and t2's record is gone (D88), with its notes.
        var fresh = _core.Terminals[^1].Address;
        Assert.Equal(0, _core.Layout.Find(w)!.Tabs[0].PaneHolding(fresh));
        Assert.Equal(["t2"], _core.Removed);
        Assert.False(_core.Layout.Programs?.ContainsKey("t2") ?? false);
        Assert.Contains($"started again as {fresh}", _out.ToString());
    }

    [Fact]
    public async Task Restarted_takes_only_what_a_restart_ended()
    {
        await RecordAndShow();
        _core.Terminals.Add(new Terminal { Address = "t9", Name = "quit", State = "finished", Reason = "exited", Argv = ["pwsh.exe"] });

        Assert.Equal(LayoutVerbs.Done, await Run("again", "--restarted"));

        Assert.Equal(["t2"], _core.Removed);
        Assert.Contains(_core.Terminals, t => t.Address == "t9");
    }

    [Fact]
    public async Task An_agent_with_no_resumable_session_is_refused_and_left_as_it_was()
    {
        // It reported, but nothing was recorded: started again it would begin a new session.
        Assert.Equal(LayoutVerbs.NotDone, await Run("again", "t2"));
        Assert.Contains("resume", _err.ToString());
        Assert.Empty(_core.Started);
        Assert.Empty(_core.Removed);
    }

    [Theory]
    [InlineData("t1", "still running")]
    [InlineData("desk/t4", "another computer")]
    public async Task A_live_or_another_computers_terminal_is_refused(string address, string why)
    {
        if (address.Contains('/'))
            _core.Terminals.Add(new Terminal { Address = address, State = "finished", Reason = "stopped_by_restart" });
        Assert.Equal(LayoutVerbs.NotDone, await Run("again", address));
        Assert.Contains(why, _err.ToString());
        Assert.Empty(_core.Started);
        Assert.Empty(_core.Removed);
    }

    [Fact]
    public async Task A_program_not_found_from_here_or_a_failed_start_leaves_the_ended_terminal()
    {
        await RecordAndShow(argv0: "gemini");
        Assert.Equal(LayoutVerbs.NotDone, await Run("again", "t2"));
        Assert.Contains("not found", _err.ToString());

        await RecordAndShow();
        _core.RunRefusal = "spawn failed";
        Assert.Equal(LayoutVerbs.NotDone, await Run("again", "t2"));
        Assert.Contains("spawn failed", _err.ToString());
        Assert.Empty(_core.Removed);
        Assert.Contains(_core.Terminals, t => t.Address == "t2");
    }

    [Theory]
    [InlineData("again")]
    [InlineData("again", "t2", "--restarted")]
    [InlineData("again", "--workspace", "Api", "--restarted")]
    public async Task Exactly_one_way_of_choosing_is_taken(params string[] args)
    {
        Assert.Equal(LayoutVerbs.Usage, await Run(args));
        Assert.Empty(_core.Started);
    }

    [Theory]
    [InlineData("claude", true, @"C:\a;C:\b", @"C:\b", "claude.exe")]
    [InlineData("claude.exe", true, @"C:\b", @"C:\b", "claude.exe")]
    [InlineData("gemini", true, @"C:\b", @"C:\b", "gemini.cmd")]
    [InlineData("claude", false, "/usr/bin:/home/dev/.local/bin", "/home/dev/.local/bin", "claude")]
    [InlineData("codex", false, "/usr/bin", null, null)]
    public void A_program_is_found_as_a_shell_finds_it(string program, bool windows, string path, string? folder, string? file)
    {
        string[] there = [Path.Join(@"C:\b", "claude.exe"), Path.Join(@"C:\b", "gemini.cmd"), Path.Join("/home/dev/.local/bin", "claude")];
        var found = ProgramPath.Find(program, path, windows, ".COM;.EXE;.BAT;.CMD", there.Contains);
        Assert.Equal(folder is null ? null : Path.Join(folder, file), found);
    }

    [Fact]
    public void A_path_is_kept_only_when_its_file_is_there() =>
        Assert.Null(ProgramPath.Find(@"C:\old\claude.exe", @"C:\b", true, null, _ => false));

    // Seen live (2026-12-29, Linux test machine): a core started with a bare PATH ran codex, a `#!/usr/bin/env node`
    // script, by its full path, and env found no node there ("env: 'node': No such file or directory", exit 127).
    const string Bin = "/home/dev/.local/node/bin";
    static readonly string Codex = Path.Join(Bin, "codex"), Node = Path.Join(Bin, "node"), Copilot = Path.Join(Bin, "copilot"),
        Claude2 = Path.Join(Bin, "claude"), Tool = Path.Join(Bin, "tool"), Odd = Path.Join(Bin, "odd");

    static IReadOnlyList<string>? CommandOf(string program, string path = "/usr/bin:" + Bin, bool windows = false)
    {
        var lines = new Dictionary<string, string?>
        {
            [Codex] = "#!/usr/bin/env node", [Copilot] = "#!/usr/bin/env -S node --no-warnings", [Claude2] = null,
            [Tool] = "#!/bin/sh", [Odd] = "#!/usr/bin/env FOO=1 node", [Node] = null,
        };
        return ProgramPath.Command(program, path, windows, null, lines.ContainsKey, f => lines.GetValueOrDefault(f));
    }

    [Fact]
    public void A_script_run_through_env_starts_with_its_interpreter_found_on_the_callers_path()
    {
        Assert.Equal([Node, Codex], CommandOf("codex"));
        Assert.Equal([Node, "--no-warnings", Copilot], CommandOf("copilot"));
        Assert.Equal([Claude2], CommandOf("claude"));   // a program, not a script
        Assert.Equal([Tool], CommandOf("tool"));        // an interpreter by path: the system finds it
        Assert.Null(CommandOf("codex", path: "/usr/bin"));                   // codex nowhere
        Assert.Null(CommandOf(Codex, path: "/usr/bin"));                     // its node nowhere: refused, never guessed
        Assert.Null(CommandOf("odd"));                                       // env given more than a program: not guessed
        Assert.Equal([Path.Join(@"C:\b", "codex.cmd")],
            ProgramPath.Command("codex", @"C:\b", true, ".CMD", f => f == Path.Join(@"C:\b", "codex.cmd"), _ => "#!/usr/bin/env node"));
    }

    [Fact]
    public async Task An_agent_resumed_through_its_interpreter_is_started_by_it()
    {
        await RecordAndShow();

        Assert.Equal(LayoutVerbs.Done, await Verbs(name => name == "claude" ? [Node, Claude2] : null).RunAsync(["again", "api"], default));

        Assert.Equal([Node, Claude2, "--resume", AgentSessionsTests.Guid1], Assert.Single(_core.Started).Argv);
    }

    [Fact]
    public async Task A_start_that_ends_at_once_keeps_the_ended_record_and_its_place_and_says_why()
    {
        var w = await RecordAndShow();
        _core.EndsAtOnce = 127;

        Assert.Equal(LayoutVerbs.NotDone, await Run("again", "api"));

        var fresh = _core.Terminals[^1].Address;
        Assert.Contains($"ended at once (exit 127) as {fresh}", _err.ToString());
        Assert.Empty(_core.Removed);
        Assert.Contains(_core.Terminals, t => t.Address == "t2");
        Assert.Equal(0, _core.Layout.Find(w)!.Tabs[0].PaneHolding("t2"));
        Assert.True(_core.Layout.Programs?.ContainsKey("t2"));
        Assert.DoesNotContain("started again", _out.ToString());
    }
}
