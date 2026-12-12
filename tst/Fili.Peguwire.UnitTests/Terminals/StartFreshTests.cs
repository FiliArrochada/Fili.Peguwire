using Fili.Peguwire.Templates;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>*Start fresh with handoff* (docs/design/22 D19, spike S4), against a scripted core.</summary>
public class StartFreshTests
{
    static readonly DateTimeOffset At = new(2026, 11, 29, 23, 15, 0, TimeSpan.Zero);
    static readonly string File = StartFresh.FileName(At);

    // A Claude typed into PowerShell in t4, in workspace w1, pinned, with its sheep.
    static Terminal Agent(string address = "t4") => WithReport(T(address, status: "done") with
    {
        Argv = ["pwsh"],
        Cwd = "C:/src/app",
        Name = "api",
        Keep = true,
        Labels = new Dictionary<string, string>
        {
            [WorkspaceDocument.WorkspaceLabel] = "w1",
            [TerminalDisplayRules.PinnedLabel] = "1",
            ["peguwire.sheep"] = "s9",
        },
    }, Full);

    static readonly TerminalProgram Claude = new() { Argv = ["claude", "--resume", "abc-123", "--model", "opus"], Cwd = "C:/src/app/web" };

    [Fact]
    public void The_fresh_terminal_names_the_session_it_replaces_for_the_reporter()
    {
        var env = StartFresh.RunOptions(Agent(), "C:/src/app").Env;

        Assert.Equal(new Dictionary<string, string> { ["PEGUWIRE_FROM"] = "claude:s-1" }, env);
        // The reporter reads the same name.
    }

    [Theory]
    [InlineData(null)]                            // no report
    [InlineData("""{"v":1,"agent":"claude"}""")] // no session said
    [InlineData("""{"v":1,"agent":"claude","session":"a:b"}""")]
    public void Without_a_plain_session_to_name_the_fresh_terminal_names_none(string? report)
    {
        var from = Agent() with { Labels = new Dictionary<string, string>() };
        Assert.Null(StartFresh.RunOptions(WithReport(from, report), "C:/src/app").Env);
    }

    /// <summary>Scripted answers; records every call in order.</summary>
    sealed class Core : ITerminalActions
    {
        public List<string> Calls { get; } = [];
        public (bool Ended, string? Error) TurnEnds { get; set; } = (true, null);
        public bool? FileThere { get; set; } = true;
        public string? Starts { get; set; } = "t9";
        public string? ComesUp { get; set; } = "idle";
        public List<TerminalRunOptions> Runs { get; } = [];
        public (string Path, string? Cwd, string? On)? Checked { get; private set; }

        public Task<(bool Ended, string? Error)> SendAndWaitAsync(string address, string line, TimeSpan limit, CancellationToken cancellationToken = default)
        {
            Calls.Add($"ask {address}: {line}");
            return Task.FromResult(TurnEnds);
        }

        public Task<bool?> FileExistsAsync(string path, string? cwd, string? on)
        {
            Calls.Add("check");
            Checked = (path, cwd, on);
            return Task.FromResult(FileThere);
        }

        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options)
        {
            Calls.Add("run");
            Runs.Add(options);
            return Task.FromResult<(string?, string?)>(Starts is { } s ? (s, null) : (null, "refused"));
        }

        public Task<string?> SendAsync(string address, string line)
        {
            Calls.Add($"type {address}: {line}");
            return Task.FromResult<string?>(null);
        }

        public Task<string?> WaitNotWorkingAsync(string address, TimeSpan limit, CancellationToken cancellationToken = default)
        {
            Calls.Add($"wait {address}");
            return Task.FromResult(ComesUp);
        }

        public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels) => Fail();
        public Task<string?> KeepAsync(string address, bool keep) => Fail();
        public Task<string?> EndAsync(string address) => Fail(); // nothing ends (ADR-0009)
        public Task<string?> RemoveAsync(string address) => Fail();
        public Task<IReadOnlyList<TemplateInfo>> TemplatesAsync() => Task.FromResult<IReadOnlyList<TemplateInfo>>([]);
        public Task<(string? Folder, string? Error)> TemplateFolderAsync() => Task.FromResult<(string?, string?)>((null, "none"));
        public Task<(TemplateDocument? Template, string? Error)> ReadTemplateAsync(string name) => Task.FromResult<(TemplateDocument?, string?)>((null, "none"));
        public Task<string?> SaveTemplateAsync(TemplateDocument template) => Task.FromResult<string?>("none");

        Task<string?> Fail([System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
            throw new InvalidOperationException($"Start fresh must not call {name}");

        /// <summary>Stands in for a pause: recorded among the calls, never waited.</summary>
        public Task Pause(TimeSpan length, CancellationToken cancellationToken)
        {
            Calls.Add($"pause {length.TotalSeconds:0}s");
            return Task.CompletedTask;
        }
    }

    static Task<StartFresh.Outcome> Fresh(Core core, Terminal from, string title, TerminalProgram? program, DateTimeOffset at) =>
        StartFresh.RunAsync(core, from, title, program, at, delay: core.Pause);

    [Fact]
    public void A_handoff_is_asked_written_checked_then_the_same_agent_starts_fresh_and_reads_it()
    {
        var core = new Core();

        var outcome = Fresh(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome("t9", "t9 started fresh with the handoff.", false, Ready: true), outcome);
        Assert.Equal(
        [
            $"ask t4: Write a handoff for a fresh session into the file {File} in this folder: what the task is, what is done, the decisions made and why, what is open, and the next steps, with the files involved. Write only that file and start no other work.",
            "check",
            "run",
            // Its old conversation not brought back; the request to read is its first prompt, so nothing is
            // typed into the agent itself (one asking something first runs it once answered).
            "type t9: " + Fili.Peguwire.Shell.MainViewModel.CommandLine(["claude", "--model", "opus", Read], "pwsh"),
        ], core.Calls);
        Assert.Equal((File, "C:/src/app/web", null), core.Checked); // where the agent ran, not the shell's first folder
    }

    static readonly string Read = $"Read the handoff in {File} and continue from where it stopped.";

    [Theory]
    [InlineData(false)] // the read request is the fresh agent's first prompt
    [InlineData(true)]  // an agent that takes none: it is typed once the agent is up
    public void The_confirmation_shows_word_for_word_everything_that_is_then_typed(bool noFirstPrompt)
    {
        var core = new Core();
        var plan = StartFresh.PlanFor(Agent(), noFirstPrompt ? Aider : Claude, At)!;
        var shown = StartFresh.Shown(plan, "api");

        StartFresh.RunAsync(core, Agent(), "api", plan, delay: core.Pause).Wait();

        var typed = core.Calls.Where(c => c.StartsWith("ask ") || c.StartsWith("type ")).Select(c => c[(c.IndexOf(": ", StringComparison.Ordinal) + 2)..]).ToList();
        Assert.Equal(noFirstPrompt ? 3 : 2, typed.Count);
        // Each is one of the shown texts exactly, not merely somewhere in the dialog's words.
        Assert.All(typed, t => Assert.Contains(shown, s => s.Text == t));
    }

    [Fact]
    public void A_plan_whose_command_cannot_be_typed_safely_does_nothing_at_all()
    {
        var core = new Core();
        // An option's value, which a fresh start keeps (a lone word after claude is its old prompt, dropped).
        var forged = new TerminalProgram { Argv = ["claude", "--model", "a\rcalc"], Cwd = "C:/src/app/web" };
        var plan = StartFresh.PlanFor(Agent(), forged, At)!;

        var outcome = StartFresh.RunAsync(core, Agent(), "api", plan, delay: core.Pause).Result;

        Assert.True(plan.Unsafe);
        Assert.True(outcome.Failed);
        Assert.Empty(core.Calls); // not even the request to write the handoff
    }

    static readonly TerminalProgram Aider = new() { Argv = ["aider", "--model", "x"], Cwd = "C:/src/app/web" };

    [Fact]
    public void An_agent_that_takes_no_first_prompt_is_asked_to_read_once_it_is_up_and_settled()
    {
        var core = new Core();

        var outcome = Fresh(core, Agent(), "api", Aider, At).Result;

        Assert.Equal(new StartFresh.Outcome("t9", "t9 started fresh with the handoff.", false, Ready: true), outcome);
        Assert.Equal(
        [
            "run",
            "type t9: aider --model x",
            "wait t9",
            "pause 3s", // up is not yet taking keys (OpenCode, measured): a request typed at once is lost
            $"type t9: {Read}",
        ], core.Calls.Skip(2));
    }

    [Theory]
    [InlineData("claude --model opus", "claude|--model|opus|R")]
    [InlineData("/usr/bin/codex -m gpt-6", "/usr/bin/codex|-m|gpt-6|R")]
    [InlineData("copilot", "copilot|-i|R")]
    [InlineData("gemini", "gemini|-i|R")]
    [InlineData("qwen", "qwen|-i|R")]
    [InlineData("opencode", "opencode|--prompt|R")]
    [InlineData(@"C:\tools\Claude.exe", @"C:\tools\Claude.exe|R")]
    [InlineData("aider --model x", null)] // takes none that we know of: typed once up
    [InlineData("node cli.js", null)]
    public void Each_agent_takes_the_request_as_its_first_prompt_its_own_way(string argv, string? expected) =>
        Assert.Equal(expected?.Split('|').Select(a => a == "R" ? "read it" : a), StartFresh.WithFirstPrompt(argv.Split(' '), "read it"));

    [Fact]
    public void The_new_terminal_is_the_shell_in_the_agents_folder_and_workspace_and_nothing_else_of_the_old()
    {
        var core = new Core();

        _ = Fresh(core, Agent(), "api", Claude, At).Result;

        var run = Assert.Single(core.Runs);
        Assert.Equal(["pwsh"], run.Argv);
        Assert.Equal(("C:/src/app/web", null, true, null), (run.Cwd, run.Name, run.Keep, run.On)); // the old one keeps its name
        Assert.Equal(new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w1" }, run.Labels); // not its sheep, pin or reports
    }

    [Fact]
    public void Another_machines_agent_is_checked_and_started_on_that_machine()
    {
        var core = new Core { Starts = "vm/t9" };

        _ = Fresh(core, Agent("vm/t4"), "api", Claude, At).Result;

        Assert.Equal("vm", core.Checked!.Value.On);
        Assert.Equal("vm", Assert.Single(core.Runs).On);
    }

    [Fact]
    public void An_agent_that_declines_starts_nothing()
    {
        // S4: a session with nothing done said so and wrote no file.
        var core = new Core { FileThere = false };

        var outcome = Fresh(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, $"api did not write {File}, so nothing was started. Its answer is in its terminal.", true), outcome);
        Assert.Empty(core.Runs);
    }

    [Fact]
    public void A_file_that_cannot_be_checked_starts_nothing()
    {
        var core = new Core { FileThere = null };

        var outcome = Fresh(core, Agent(), "api", Claude, At).Result;

        Assert.True(outcome.Failed);
        Assert.Empty(core.Runs);
    }

    [Fact]
    public void An_agent_still_writing_when_time_is_up_starts_nothing_and_is_not_checked()
    {
        var core = new Core { TurnEnds = (false, null) };

        var outcome = Fresh(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, "api is still working on its handoff, so nothing was started. Try again once it has finished.", true), outcome);
        Assert.Single(core.Calls); // asked, nothing more
    }

    [Fact]
    public void A_request_the_core_refused_is_said_and_starts_nothing()
    {
        var core = new Core { TurnEnds = (false, "blocked: it is asking something") };

        var outcome = Fresh(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, "blocked: it is asking something", true), outcome);
        Assert.Single(core.Calls);
    }

    [Theory]
    [InlineData(null)] // never came up in time
    [InlineData("blocked")] // asking the person something first (a folder's trust)
    public void A_fresh_agent_not_ready_is_not_typed_into(string? word)
    {
        var core = new Core { ComesUp = word };

        var outcome = Fresh(core, Agent(), "api", Aider, At).Result;

        Assert.Equal(new StartFresh.Outcome("t9", $"t9 started, but its agent did not come up in time: ask it to read {File}.", false), outcome);
        Assert.Equal("wait t9", core.Calls[^1]);
    }

    [Fact]
    public void An_agent_that_is_the_terminals_own_program_starts_as_the_program()
    {
        var core = new Core();
        var direct = Agent() with { Argv = ["claude", "-r", "abc-123"] };

        _ = Fresh(core, direct, "api", program: null, At).Result;

        Assert.Equal(["claude", Read], Assert.Single(core.Runs).Argv);
        Assert.Equal(("C:/src/app", "run"), (core.Checked!.Value.Cwd, core.Calls[^1])); // nothing typed at all
    }

    [Fact]
    public void An_agent_recorded_as_the_terminals_own_program_is_started_as_it_and_never_typed_into_itself()
    {
        // Seen on a Linux core (2026-11-30): `hc run codex` records codex as what ran; typed into the fresh
        // codex, "codex" became its first message.
        var core = new Core();
        var direct = Agent() with { Argv = ["/usr/bin/codex", "resume", "--last"] };
        var recorded = new TerminalProgram { Argv = ["codex", "resume", "--last", "-m", "gpt-6"], Cwd = "/home/dev/app" };

        _ = Fresh(core, direct, "api", recorded, At).Result;

        Assert.Equal(["codex", "-m", "gpt-6", Read], Assert.Single(core.Runs).Argv); // as recorded, fresh, the read its first prompt
        Assert.Equal("/home/dev/app", core.Runs[0].Cwd);
        Assert.Equal("run", core.Calls[^1]); // nothing typed
    }

    [Theory]
    [InlineData("pwsh", "claude", false)]                       // typed into its shell
    [InlineData("/bin/bash", "codex", false)]
    [InlineData("/usr/bin/codex", "codex", true)]               // the terminal's own program
    [InlineData(@"C:\Users\u\.local\bin\claude.exe", "claude", true)]
    [InlineData("CODEX", "codex", true)]
    // The core names the agent; its process is node running npm's bin link (seen live on Linux, 2026-12-12).
    [InlineData("gemini|--approval-mode|default", "node|/home/dev/.local/node/bin/gemini|--approval-mode|default", true)]
    [InlineData("/bin/bash", "node|/home/dev/.local/node/bin/gemini", false)]
    [InlineData("gemini", "codex", false)]
    public void An_agent_runs_itself_when_it_is_the_terminals_own_program(string own, string recorded, bool itself) =>
        Assert.Equal(itself, Fili.Peguwire.Shell.MainViewModel.RunsItself(
            Agent() with { Argv = own.Split('|') }, new TerminalProgram { Argv = recorded.Split('|') }));

    [Theory]
    [InlineData(true, "done", true)]
    [InlineData(true, "idle", true)]
    [InlineData(true, null, true)]       // ended without a word (its program quit): over
    [InlineData(true, "blocked", false)] // asking the person (Copilot's permission, mid-handoff): it goes on
    [InlineData(false, "working", false)]
    public void A_turn_is_over_when_its_wait_ends_unless_the_agent_is_asking_something(bool ended, string? status, bool over) =>
        Assert.Equal(over, CoreTerminalActions.TurnOver(ended, status));

    [Fact]
    public void Nothing_known_to_start_says_so_and_asks_nothing()
    {
        var core = new Core();

        var outcome = Fresh(core, Agent() with { Argv = [] }, "api", program: null, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, "Peguwire doesn't know what runs in api, so it can't start it fresh.", true), outcome);
        Assert.Empty(core.Calls);
    }

    [Theory]
    [InlineData("claude --resume abc --model opus", "claude --model opus")]
    [InlineData("claude -r abc", "claude")]
    [InlineData("claude --resume=abc -c", "claude")]
    [InlineData("claude --continue --verbose", "claude --verbose")]
    [InlineData("claude --resume", "claude")] // the picker: no id
    [InlineData("claude --resume --model opus", "claude --model opus")]
    [InlineData("codex resume 0199-ab --search", "codex --search")]
    [InlineData("codex resume --last", "codex")]
    [InlineData("gemini --resume latest", "gemini")]
    [InlineData("resume --x", "resume --x")] // a program called resume keeps its name
    public void A_fresh_start_drops_what_brings_the_old_conversation_back(string argv, string fresh) =>
        Assert.Equal(fresh.Split(' '), StartFresh.FreshArgv(argv.Split(' ')));

    [Fact]
    public void The_file_is_new_each_time_named_by_the_computers_time()
    {
        var name = StartFresh.FileName(At);

        Assert.Equal(".peguwire/handoff-" + At.ToLocalTime().ToString("yyyyMMdd-HHmmss") + ".md", name);
        Assert.NotEqual(name, StartFresh.FileName(At.AddSeconds(1)));
    }

    [Fact]
    public void It_is_offered_only_to_a_live_reporting_agent_between_turns()
    {
        Assert.True(StartFresh.Offered(new TerminalItemViewModel(Agent())));
        Assert.True(StartFresh.Offered(new TerminalItemViewModel(WithReport(T("t1", status: "idle"), Full))));
        Assert.False(StartFresh.Offered(new TerminalItemViewModel(WithReport(T("t1", status: "working"), Full)))); // mid-turn
        Assert.False(StartFresh.Offered(new TerminalItemViewModel(WithReport(T("t1", status: "blocked"), Full)))); // asking the person
        Assert.False(StartFresh.Offered(new TerminalItemViewModel(T("t1", status: "done")))); // no reports: its turn's end is not known
        Assert.False(StartFresh.Offered(new TerminalItemViewModel(WithReport(T("t1", status: "done", state: TerminalStates.Finished), Full))));
    }
}
