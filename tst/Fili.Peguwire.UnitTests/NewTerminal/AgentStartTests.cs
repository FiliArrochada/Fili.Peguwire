using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.NewTerminal;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Starting an agent from its built-in template (design 33 §4): the line its computer's shell runs, word for
/// word, and the task file a task that cannot go on that line is written to.
/// </summary>
public sealed class AgentStartTests
{
    static readonly DateTimeOffset Opened = new(2026, 12, 12, 17, 45, 0, TimeSpan.Zero);

    static AgentTemplate Of(string agent) => AgentStart.All.Single(t => t.Row.Agent == agent);

    static (AgentStartPlan? Plan, string? Error) Plan(string agent, string options = "", string task = "", bool windows = false, bool hasFolder = true) =>
        AgentStart.Plan(Of(agent), options, task, windows, hasFolder, Opened);

    [Fact]
    public void Every_agent_with_a_session_row_has_a_template_and_only_those_proved_live_take_a_task()
    {
        Assert.Equal(AgentSessions.Rows.Select(r => r.Agent), AgentStart.All.Select(t => t.Row.Agent));
        // Design 33 §5.1: started with a task through its argument, and stayed open after it.
        Assert.Equal(["claude", "copilot", "gemini", "codex", "opencode", "kilo", "droid", "grok", "vibe", "cursor", "kiro", "pi", "antigravity", "openhands", "qwen"],
            AgentStart.All.Where(t => t.TakesTask).Select(t => t.Row.Agent).ToList());
    }

    [Theory]
    // On a POSIX shell (sh -c): the program, the options as typed, the task quoted after its flag or alone.
    [InlineData("claude", "--model opus", "Fix the bug in x.cs", false, "claude --model opus 'Fix the bug in x.cs'")]
    [InlineData("codex", "-c approval_policy=on-request", "it's broken", false, "codex -c approval_policy=on-request 'it'\\''s broken'")]
    [InlineData("gemini", "", "go", false, "gemini -i go")]
    [InlineData("opencode", "", "add tests", false, "opencode --prompt 'add tests'")]
    // On Windows (%COMSPEC% /d /s /c): cmd reads & and ; inside quotes as text (proved live, 2026-12-12).
    [InlineData("copilot", "", "Reply only with PONG; then stop & wait.", true, "copilot -i \"Reply only with PONG; then stop & wait.\"")]
    [InlineData("claude", "  --model opus  ", "", true, "claude --model opus")]
    // Without a task, any agent; with its first word, where it takes one.
    [InlineData("droid", "--auto high", "", false, "droid --auto high")]
    [InlineData("goose", "", "", false, "goose session")]
    [InlineData("kiro", "--agent x", "", true, "kiro-cli chat --agent x")]
    [InlineData("antigravity", "", "", false, "agy")]
    public void An_agent_runs_its_program_then_the_options_as_typed_then_its_task_quoted_for_that_shell(
        string agent, string options, string task, bool windows, string line)
    {
        var (plan, error) = Plan(agent, options, task, windows);
        Assert.Null(error);
        Assert.Equal(line, plan!.Line);
        Assert.Null(plan.File);
    }

    [Theory]
    // cmd expands % and ! even inside quotes, and " ends them: never on its line.
    [InlineData("say \"hi\"", true)]
    [InlineData("100% sure", true)]
    [InlineData("wow!", true)]
    // A line break would end the line; a leading - would be read as an option.
    [InlineData("first\nsecond", false)]
    [InlineData("--help me", false)]
    public void A_task_its_shell_would_read_goes_into_a_file_the_agent_is_asked_to_read(string task, bool windows)
    {
        var (plan, error) = Plan("copilot", task: task, windows: windows);

        Assert.Null(error);
        Assert.Equal(new TaskFile(AgentStart.FileName(Opened), task + "\n"), plan!.File);
        Assert.StartsWith(".peguwire/task-", plan.File!.Path);
        var read = Fmt(Tr.NewTerminal_ReadTask, plan.File.Path);
        Assert.Equal(windows ? $"copilot -i \"{read}\"" : $"copilot -i '{read}'", plan.Line);
    }

    [Fact]
    public void A_task_too_long_for_windows_line_goes_into_a_file_and_one_that_fits_does_not()
    {
        var fits = new string('a', AgentStart.MaxLine - "claude ".Length);
        Assert.Null(Plan("claude", task: fits, windows: true).Plan!.File);
        Assert.NotNull(Plan("claude", task: fits + "a", windows: true).Plan!.File);
    }

    [Fact]
    public void A_task_file_needs_a_folder_and_options_one_line()
    {
        Assert.Equal((null, Tr.NewTerminal_AgentNeedsFolder), Plan("claude", task: "a\nb", hasFolder: false));
        Assert.Null(Plan("claude", task: "one line", hasFolder: false).Error);
        Assert.Equal((null, Tr.NewTerminal_AgentOptionsOneLine), Plan("claude", options: "--a\n--b"));
    }

    [Fact]
    public void An_agent_not_proved_with_a_task_is_given_none()
    {
        var (plan, error) = Plan("kimi", task: "do X");
        Assert.Null(plan);
        Assert.Equal(Fmt(Tr.NewTerminal_AgentNoTask, "Kimi Code"), error);
    }

    // ---- the dialog ----

    static NewTerminalViewModel Dialog(Func<NewTerminal.NewTerminalRequest, Task<string?>>? start = null) =>
        new([], start ?? (_ => Task.FromResult<string?>(null)), clock: new FixedClock(Opened)) { IsAgent = true };

    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Nothing_starts_until_the_computer_said_which_shell_it_runs_a_line_in()
    {
        var dialog = Dialog();
        Assert.True(dialog.AgentChecking);
        Assert.Null(dialog.Build());
        Assert.Equal("", dialog.AgentLine);

        dialog.SetAgents(new HashSet<string> { "claude" }, windows: false);

        Assert.False(dialog.AgentChecking);
        Assert.Equal("claude", dialog.Build()!.Options.Line);
    }

    [Fact]
    public void The_agents_the_computer_has_come_first_and_the_others_say_so()
    {
        var dialog = Dialog();
        dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "codex");

        dialog.SetAgents(new HashSet<string> { "codex", "goose" }, windows: true);

        Assert.Equal(["codex", "goose"], dialog.Agents.Take(2).Select(a => a.Template.Row.Agent).Order());
        Assert.All(dialog.Agents.Skip(2), a => Assert.False(a.Found));
        Assert.Equal(Fmt(Tr.NewTerminal_AgentNotFound, "Claude Code"), dialog.Agents.Single(a => a.Template.Row.Agent == "claude").Label);
        Assert.Equal("codex", dialog.Agent.Template.Row.Agent); // still the one chosen
    }

    [Fact]
    public void What_it_shows_is_what_start_runs_and_writes()
    {
        var dialog = Dialog();
        dialog.SetAgents(null, windows: true);
        dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "copilot");
        dialog.Folder = @"C:\work";
        dialog.AgentOptions = "--model gpt-6";
        dialog.AgentTask = "100% done";

        var request = dialog.Build()!;

        Assert.Equal(dialog.AgentLine, request.Options.Line);
        Assert.Equal(new TaskFile(AgentStart.FileName(Opened), "100% done\n"), request.File);
        Assert.Equal(Fmt(Tr.NewTerminal_AgentTaskFile, request.File!.Path), dialog.AgentFileNote);
        Assert.Equal(@"C:\work", request.Options.Cwd);
        Assert.Null(request.Options.Argv);
    }

    [Fact]
    public void A_long_task_without_a_folder_says_why_and_starts_nothing()
    {
        var dialog = Dialog();
        dialog.SetAgents(null, windows: false);
        dialog.Folder = "";
        dialog.AgentTask = "line one\nline two";

        Assert.Null(dialog.Build());
        Assert.Equal(Tr.NewTerminal_AgentNeedsFolder, dialog.AgentProblem);
    }

    [Fact]
    public void An_agent_that_takes_no_task_starts_without_the_one_typed_for_another()
    {
        var dialog = Dialog();
        dialog.SetAgents(null, windows: false);
        dialog.AgentTask = "do X";
        dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "kimi");

        Assert.False(dialog.AgentTakesTask);
        Assert.Equal(Fmt(Tr.NewTerminal_AgentNoTask, "Kimi Code"), dialog.AgentNoTaskNote);
        Assert.Equal("kimi", dialog.Build()!.Options.Line);
    }

    [Fact]
    public void Edit_as_a_command_hands_the_line_over_unless_a_task_file_goes_with_it()
    {
        var dialog = Dialog();
        dialog.SetAgents(null, windows: false);
        dialog.AgentTask = "fix it";

        dialog.EditAsCommandCommand.Execute(null);

        Assert.True(dialog.IsCommand);
        Assert.Equal("claude 'fix it'", dialog.CommandLine);

        dialog.IsAgent = true;
        dialog.AgentTask = "one\ntwo";
        Assert.False(dialog.EditAsCommandCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_started_agent_is_remembered_without_its_task_and_filled_in_again_next_time()
    {
        Settings.AgentStartMemory? remembered = null;
        var dialog = Dialog();
        dialog.AgentStarted += m => remembered = m;
        dialog.SetAgents(null, windows: false);
        dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "codex");
        dialog.AgentOptions = " -c a=b ";
        dialog.AgentTask = "secret plans";
        dialog.Folder = "/srv/shop-api";

        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Equal(new Settings.AgentStartMemory("codex", "-c a=b", "/srv/shop-api"), remembered);

        var next = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null));
        Assert.True(next.IsShell);
        next.Recall(remembered, choose: true);
        Assert.True(next.IsAgent);
        Assert.Equal(("codex", "-c a=b", "/srv/shop-api", ""), (next.Agent.Template.Row.Agent, next.AgentOptions, next.Folder, next.AgentTask));
    }

    [Fact]
    public async Task Only_an_agent_start_is_remembered_and_recalling_on_another_computer_keeps_the_program()
    {
        var remembered = 0;
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null)) { IsShell = true };
        dialog.AgentStarted += _ => remembered++;
        await dialog.StartCommand.ExecuteAsync(null);
        Assert.Equal(0, remembered);

        dialog.Recall(new Settings.AgentStartMemory("gemini", null, null), choose: false);
        Assert.True(dialog.IsShell);
        Assert.Equal("gemini", dialog.Agent.Template.Row.Agent);
        dialog.Recall(new Settings.AgentStartMemory("no-such-agent", "-x", "/y"), choose: true);
        Assert.True(dialog.IsShell); // an agent this build does not know changes nothing
    }

    [Fact]
    public void A_computer_that_did_not_say_its_system_stops_looking_and_says_why_nothing_starts()
    {
        var dialog = Dialog();
        dialog.AgentNoAnswer = true;

        Assert.False(dialog.AgentChecking);
        Assert.Equal(Tr.NewTerminal_AgentNoAnswer, dialog.AgentProblem);
        Assert.Null(dialog.Build());
    }

    [Fact]
    public void Another_computer_is_asked_again()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("a", "A", false), new("b", "B", true)], computer: "a") { IsAgent = true };
        dialog.SetAgents(new HashSet<string> { "claude" }, windows: true);
        dialog.AgentNoAnswer = true;

        dialog.Computer = dialog.Computers[1];

        Assert.True(dialog.AgentChecking);
        Assert.Equal("", dialog.AgentProblem);
        Assert.All(dialog.Agents, a => Assert.Null(a.Found));
        Assert.Null(dialog.Build());
    }
}
