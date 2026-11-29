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
    }

    [Fact]
    public void A_handoff_is_asked_written_checked_then_the_same_agent_starts_fresh_and_reads_it()
    {
        var core = new Core();

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome("t9", "t9 started fresh with the handoff.", false), outcome);
        Assert.Equal(
        [
            $"ask t4: Write a handoff for a fresh session into the file {File} in this folder: what the task is, what is done, the decisions made and why, what is open, and the next steps, with the files involved. Write only that file and start no other work.",
            "check",
            "run",
            "type t9: claude --model opus", // its old conversation is not brought back
            "wait t9",
            $"type t9: Read the handoff in {File} and continue from where it stopped.",
        ], core.Calls);
        Assert.Equal((File, "C:/src/app/web", null), core.Checked); // where the agent ran, not the shell's first folder
    }

    [Fact]
    public void The_new_terminal_is_the_shell_in_the_agents_folder_and_workspace_and_nothing_else_of_the_old()
    {
        var core = new Core();

        _ = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        var run = Assert.Single(core.Runs);
        Assert.Equal(["pwsh"], run.Argv);
        Assert.Equal(("C:/src/app/web", null, true, null), (run.Cwd, run.Name, run.Keep, run.On)); // the old one keeps its name
        Assert.Equal(new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w1" }, run.Labels); // not its sheep, pin or reports
    }

    [Fact]
    public void Another_machines_agent_is_checked_and_started_on_that_machine()
    {
        var core = new Core { Starts = "vm/t9" };

        _ = StartFresh.RunAsync(core, Agent("vm/t4"), "api", Claude, At).Result;

        Assert.Equal("vm", core.Checked!.Value.On);
        Assert.Equal("vm", Assert.Single(core.Runs).On);
    }

    [Fact]
    public void An_agent_that_declines_starts_nothing()
    {
        // S4: a session with nothing done said so and wrote no file.
        var core = new Core { FileThere = false };

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, $"api did not write {File}, so nothing was started. Its answer is in its terminal.", true), outcome);
        Assert.Empty(core.Runs);
    }

    [Fact]
    public void A_file_that_cannot_be_checked_starts_nothing()
    {
        var core = new Core { FileThere = null };

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.True(outcome.Failed);
        Assert.Empty(core.Runs);
    }

    [Fact]
    public void An_agent_still_writing_when_time_is_up_starts_nothing_and_is_not_checked()
    {
        var core = new Core { TurnEnds = (false, null) };

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, "api is still working on its handoff, so nothing was started. Try again once it has finished.", true), outcome);
        Assert.Single(core.Calls); // asked, nothing more
    }

    [Fact]
    public void A_request_the_core_refused_is_said_and_starts_nothing()
    {
        var core = new Core { TurnEnds = (false, "blocked: it is asking something") };

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome(null, "blocked: it is asking something", true), outcome);
        Assert.Single(core.Calls);
    }

    [Theory]
    [InlineData(null)] // never came up in time
    [InlineData("blocked")] // asking the person something first (a folder's trust)
    public void A_fresh_agent_not_ready_is_not_typed_into(string? word)
    {
        var core = new Core { ComesUp = word };

        var outcome = StartFresh.RunAsync(core, Agent(), "api", Claude, At).Result;

        Assert.Equal(new StartFresh.Outcome("t9", $"t9 started, but its agent did not come up in time: ask it to read {File}.", false), outcome);
        Assert.Equal("wait t9", core.Calls[^1]);
    }

    [Fact]
    public void An_agent_that_is_the_terminals_own_program_starts_as_the_program()
    {
        var core = new Core();
        var direct = Agent() with { Argv = ["claude", "-r", "abc-123"] };

        _ = StartFresh.RunAsync(core, direct, "api", program: null, At).Result;

        Assert.Equal(["claude"], Assert.Single(core.Runs).Argv);
        Assert.Equal(("C:/src/app", "wait t9"), (core.Checked!.Value.Cwd, core.Calls[3])); // nothing typed before the read
    }

    [Fact]
    public void Nothing_known_to_start_says_so_and_asks_nothing()
    {
        var core = new Core();

        var outcome = StartFresh.RunAsync(core, Agent() with { Argv = [] }, "api", program: null, At).Result;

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
