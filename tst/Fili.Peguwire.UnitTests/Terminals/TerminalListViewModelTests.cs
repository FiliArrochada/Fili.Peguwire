using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public class TerminalListViewModelTests
{
    static Dictionary<string, Terminal> Of(params Terminal[] terminals) => terminals.ToDictionary(t => t.Address);

    [Fact]
    public void Sorts_pinned_then_live_then_by_number()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(T("t12"), T("t2"), T("t3", state: TerminalStates.Finished), T("t9", pinned: true)));

        Assert.Equal(["t9", "t2", "t12", "t3"], list.Items.Select(i => i.Address));
    }

    [Fact]
    public void Clear_forgets_every_terminal_and_says_so()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        list.Sync(Of(T("t1"), T("t2")));
        var synced = 0;
        list.Synced += () => synced++;

        list.Clear(); // a phone switched computers, or forgot the one in use

        Assert.Empty(list.Items);
        Assert.Equal(1, synced);
    }

    [Fact]
    public void Updates_rows_in_place_and_removes_gone_ones()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        list.Sync(Of(T("t1"), T("t2")));
        var row = list.Find("t1")!;

        list.Sync(Of(T("t1", status: "working")));

        Assert.Same(row, Assert.Single(list.Items));
        Assert.Equal(("working", TerminalDisplayState.Working), (row.StateText, row.State));
    }

    [Fact]
    public void A_row_names_the_terminal_and_its_program()
    {
        var row = new TerminalItemViewModel(T() with { Name = "api-agent", Argv = ["C:\\tools\\claude.exe", "--x"] });

        Assert.Equal(("api-agent", "t7 · claude"), (row.Title, row.Detail));
        Assert.False(row.HasState); // no status reported: no chip, never "idle"
    }

    [Fact]
    public void A_row_prefers_what_the_program_reported_about_itself()
    {
        var row = new TerminalItemViewModel(T(status: "working") with
        {
            Argv = ["pwsh.exe"],
            Status = new TerminalStatus { State = "working", App = "claude", Message = "rate limit" },
        });

        Assert.Equal("t7 · claude · rate limit", row.Detail);
    }

    [Fact]
    public void The_status_bar_counts_live_terminals_and_who_needs_you()
    {
        var rows = new[]
        {
            T("t1"), T("t2", status: "working"), T("t3", status: "blocked"), T("t4", status: "working"),
            T("t5", state: TerminalStates.Finished),
        }.Select(t => new TerminalItemViewModel(t));

        Assert.Equal(("4 terminals · 2 working", "1 needs action"), Fili.Peguwire.Shell.StatusBarViewModel.StatusSummary(rows));
        Assert.Equal(("1 terminal", ""), Fili.Peguwire.Shell.StatusBarViewModel.StatusSummary([new TerminalItemViewModel(T())]));
        // The numbers the bar shows beside its pictures say the same as the words.
        Assert.Equal((4, 2, 1), Fili.Peguwire.Shell.StatusBarViewModel.StatusCounts(rows));
    }

    [Fact]
    public void The_app_badge_says_who_needs_you_and_who_is_done()
    {
        Assert.Equal("2 need action, 1 done", Fili.Peguwire.Shell.AppBadgeArt.Description(2, 1));
        Assert.Equal("3 done", Fili.Peguwire.Shell.AppBadgeArt.Description(0, 3));
        Assert.Equal("", Fili.Peguwire.Shell.AppBadgeArt.Description(0, 0));
        Assert.Equal("7", Fili.Peguwire.Shell.AppBadgeArt.Label(7));
        Assert.Equal("9+", Fili.Peguwire.Shell.AppBadgeArt.Label(10));
    }

    [Fact]
    public void An_agents_group_counts_its_rows()
    {
        var agents = new AgentsViewModel();
        agents.Sync([new TerminalItemViewModel(T("t2", status: "working")), new TerminalItemViewModel(T("t3", status: "working"))]);

        var working = agents.Groups.Single(g => g.State == TerminalDisplayState.Working);
        Assert.Equal((2, "Working 2"), (working.Count, working.Header));
    }

    [Fact]
    public void Agents_are_the_terminals_that_reported_a_status_grouped_most_urgent_first()
    {
        var agents = new AgentsViewModel();
        var rows = new[]
        {
            T("t1"), T("t2", status: "working"), T("t3", status: "blocked"), T("t4", status: "idle"),
            T("t5", status: "working"), T("t6", state: TerminalStates.Finished, status: "working"),
        }.Select(t => new TerminalItemViewModel(t)).ToList();

        agents.Sync(rows);

        Assert.True(agents.HasAny);
        Assert.Equal(["Needs action 1", "Working 2", "Done 0", "Idle 1"], agents.Groups.Select(g => g.Header));
        Assert.Equal(["t2", "t5"], agents.Groups[1].Items.Select(i => i.Address));
        Assert.False(agents.Groups[2].HasItems);

        agents.Sync([rows[0]]); // a plain shell is no agent
        Assert.False(agents.HasAny);
    }

    [Theory]
    [InlineData("server_stop", 1, "core stopped")] // the stop's exit code, not the program's
    [InlineData("killed", 137, "killed")]
    [InlineData("exited", 2, "exited 2")]
    [InlineData("spawn_failed", null, "spawn failed")]
    [InlineData(null, null, "ended")]
    public void An_ending_is_said_in_words(string? reason, int? code, string words) =>
        Assert.Equal(words, TerminalDisplayRules.EndedText(reason, code));

    [Fact]
    public void A_program_has_one_spelling_whether_from_its_process_or_its_command_line()
    {
        var running = new TerminalItemViewModel(T() with { Foreground = new() { Name = "pwsh.exe" } });
        var started = new TerminalItemViewModel(T() with { Argv = ["C:\\Program Files\\PowerShell\\pwsh.exe"] });

        Assert.Equal(("t7 · pwsh", "t7 · pwsh"), (running.Detail, started.Detail));
    }

    [Fact]
    public void A_last_screen_is_drawn_never_obeyed()
    {
        var bytes = Fili.Peguwire.TerminalPane.TerminalSession.LastScreenBytes("Build FAILED.\n\u001b]52;c;cHduZWQ=\u0007ok\tdone\r\n\n");

        // Lines end in CR LF; ESC and BEL are gone, so the OSC 52 clipboard write is plain text now.
        Assert.Equal("Build FAILED.\r\n]52;c;cHduZWQ=ok\tdone", System.Text.Encoding.UTF8.GetString(bytes));
        Assert.Empty(Fili.Peguwire.TerminalPane.TerminalSession.LastScreenBytes("\n\n"));
    }

    [Theory]
    [InlineData(-5, "<1m")] // the core's clock a little ahead of ours
    [InlineData(59, "<1m")]
    [InlineData(60, "1m")]
    [InlineData(3599, "59m")]
    [InlineData(7200, "2h")]
    [InlineData(3 * 86400 + 5, "3d")]
    public void An_age_is_said_short(int seconds, string words) =>
        Assert.Equal(words, TerminalDisplayRules.AgeText(TimeSpan.FromSeconds(seconds)));

    sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void A_state_is_as_old_as_the_core_says()
    {
        var clock = new Clock(DateTimeOffset.FromUnixTimeMilliseconds(1_000_000_000_000));
        var row = new TerminalItemViewModel(T(status: "working") with { StatusMs = 1_000_000_000_000 - 5 * 60_000 }, clock);

        Assert.Equal("5m", row.Age);
        clock.Now = clock.Now.AddHours(2);
        row.RefreshAge();
        Assert.Equal("2h", row.Age);
    }

    [Fact]
    public void A_word_seen_changing_is_as_old_as_its_arrival()
    {
        var clock = new Clock(DateTimeOffset.FromUnixTimeMilliseconds(1_000_000_000_000));
        var old = 1_000_000_000_000 - 3_600_000L;
        var row = new TerminalItemViewModel(T(status: "working") with { StatusMs = old }, clock);

        // The live status event carries no time: the mirror keeps the old status_ms beside the new word.
        clock.Now = clock.Now.AddMinutes(3);
        row.Update(T(status: "blocked") with { StatusMs = old });
        clock.Now = clock.Now.AddMinutes(2);
        row.RefreshAge();

        Assert.Equal("2m", row.Age);
    }

    [Fact]
    public void An_age_never_known_is_never_shown()
    {
        var row = new TerminalItemViewModel(T(status: "working")); // a core that gives no status_ms
        var ended = new TerminalItemViewModel(T(state: TerminalStates.Finished, status: "working") with { StatusMs = 1 });

        Assert.Equal(("", ""), (row.Age, ended.Age));
    }

    [Theory]
    [InlineData(40, "working · 40%")]
    [InlineData(0, "working · 0%")]
    [InlineData(null, "working")]
    [InlineData(140, "working")] // out of range: not a percentage
    public void A_working_row_shows_the_reported_progress(int? progress, string text)
    {
        var t = T("t1", status: "working");
        var row = new TerminalItemViewModel(t with { Status = t.Status! with { Progress = progress } });
        Assert.Equal(text, row.StateText);
    }

    [Fact]
    public void An_ended_row_says_how()
    {
        var row = new TerminalItemViewModel(T(state: TerminalStates.Finished) with { ExitCode = 2 });

        Assert.Equal(("exited 2", true), (row.StateText, row.IsEnded));
        Assert.Equal("killed", new TerminalItemViewModel(T(state: TerminalStates.Finished) with { ExitCode = 1, Reason = "killed" }).StateText);
    }
}
