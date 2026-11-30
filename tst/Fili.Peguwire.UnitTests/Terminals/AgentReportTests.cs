using System.Text;
using Fili.Peguwire.Localization;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Label <c>peguwire.agent</c> as the app reads and says it (docs/design/22 §I, §J).</summary>
public class AgentReportTests
{
    // 2026-11-29 14:00 UTC, and that clock's zone is UTC, so times read the same on every machine.
    internal static readonly DateTimeOffset Now = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    internal sealed class UtcClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    internal static string Label(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    static long Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds();

    // As the reporter writes it: camelCase, nulls left out.
    internal static readonly string Full = $$"""
        {"v":1,"seq":4,"at":{{Ms(Now.AddMinutes(-1))}},"agent":"claude","session":"s-1","model":"opus",
         "ctx":{"used":84000,"size":200000,"pct":42},"tokens":{"in":120500,"out":8200,"cacheRead":90000},
         "cost":1.234,"turns":3,"turnCost":0.0912,"compactions":2,"lastCompact":{{Ms(Now.AddHours(-1))}},
         "limits":[{"name":"5h","minutes":300,"pct":15,"resetsAt":{{Ms(Now.AddHours(1))}}},{"name":"7d","minutes":10080,"pct":46.4,"resetsAt":{{Ms(Now.AddDays(2))}}}]}
        """;

    internal static Terminal WithReport(Terminal t, string? json) => json is null ? t : t with
    {
        Labels = new Dictionary<string, string>(t.Labels) { [AgentReport.Label] = Label(json) },
    };

    [Fact]
    public void A_full_record_is_read_field_by_field()
    {
        var r = AgentReport.Parse(Label(Full))!;

        Assert.Equal(("claude", "s-1", "opus", 4L), (r.Agent, r.Session, r.Model, r.Seq));
        Assert.Equal((84000L, 200000L, 42d), (r.ContextUsed!.Value, r.ContextSize!.Value, r.ContextPercent!.Value));
        Assert.Equal((120500L, 8200L, 90000L), (r.TokensIn!.Value, r.TokensOut!.Value, r.TokensCacheRead!.Value));
        Assert.Equal((1.234, 2), (r.Cost!.Value, r.Compactions));
        Assert.Equal((3, 0.0912), (r.Turns, r.TurnCost!.Value));
        Assert.Equal(Now.AddHours(-1), r.LastCompact);
        Assert.Equal(Now.AddMinutes(-1), r.At);
        Assert.Equal([new AgentLimit("5h", 300, 15, Now.AddHours(1)), new AgentLimit("7d", 10080, 46.4, Now.AddDays(2))], r.Limits);
        Assert.Null(r.RateLimitedAt);
        Assert.Null(r.Premium);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("bm90IGpzb24=")] // "not json"
    public void A_label_that_is_not_a_record_gives_nothing(string? value) => Assert.Null(AgentReport.Parse(value));

    [Theory]
    [InlineData("""[1,2]""")]
    [InlineData("""{"v":2,"agent":"claude"}""")] // a version this app does not know: never half-read
    [InlineData("""{"agent":"claude"}""")]
    [InlineData("""{"v":1}""")]
    [InlineData("""{"v":1,"agent":""}""")]
    public void A_record_of_another_shape_gives_nothing(string json) => Assert.Null(AgentReport.Parse(Label(json)));

    [Fact]
    public void A_share_outside_0_to_100_is_left_out_not_drawn()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"codex","ctx":{"pct":140},"limits":[{"name":"5h","pct":-3}],"cost":"3"}"""))!;

        Assert.Null(r.ContextPercent);
        Assert.Null(r.Limits.Single().Percent);
        Assert.Null(r.Cost); // a string where a number belongs: not reported
    }

    [Fact]
    public void An_ended_terminal_has_no_report_though_its_label_stays() =>
        Assert.Null(AgentReport.Of(WithReport(T(state: TerminalStates.Finished), Full)));

    [Fact]
    public void A_live_terminal_has_its_report() => Assert.Equal("claude", AgentReport.Of(WithReport(T(status: "working"), Full))?.Agent);

    [Fact]
    public void A_row_with_no_report_shows_nothing_of_it()
    {
        var row = new TerminalItemViewModel(T(status: "working"));

        Assert.False(row.HasAgent);
        Assert.False(row.HasContext);
        Assert.Equal("", row.AgentSummary);
        Assert.Equal(row.Detail, row.RowTip);
        Assert.DoesNotContain("context", row.AccessibleName);
    }

    [Fact]
    public void A_row_shows_and_says_its_context_and_compactions()
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "working") with { Name = "api" }, Full));

        Assert.True(row.HasContext);
        Assert.Equal(42, row.ContextPercent);
        Assert.Equal("context 42% · 84k tokens per request · last turn US$0.09 · compacted 2 times", row.AgentSummary);
        Assert.Equal("api, working, context 42%, compacted 2 times, t7, shell", row.AccessibleName);
        Assert.Equal("t7 · shell\nopus\ncontext 42%\n84k tokens per request · last turn US$0.09\n120.5k in · 8.2k out · 90k from cache\ncompacted 2 times", row.RowTip);
    }

    [Theory]
    // Design 22 D21: what every request sends again, and what the latest turn cost.
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":171000},"turnCost":0.0912}""", "171k tokens per request · last turn US$0.09")]
    [InlineData("""{"v":1,"agent":"codex","ctx":{"used":52400},"turns":4}""", "52.4k tokens per request")] // no cost said
    [InlineData("""{"v":1,"agent":"claude","turnCost":0.164}""", "last turn US$0.16")]                           // no context said
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":52400},"turnCost":0}""", "52.4k tokens per request")] // a turn just begun is not free
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":52400},"turnCost":-0.5}""", "52.4k tokens per request")] // not a cost
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":0}}""", "")]
    public void The_turn_line_says_what_each_turn_re_reads_and_what_the_last_cost(string json, string expected) =>
        Assert.Equal(expected, AgentTexts.TurnLine(AgentReport.Parse(Label(json))!));

    [Fact]
    public void A_negative_turn_cost_is_not_read()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"claude","turns":-2,"turnCost":-0.5}"""))!;

        Assert.Equal((0, (double?)null), (r.Turns, r.TurnCost));
    }

    [Fact]
    public void The_details_count_turns_even_without_their_numbers()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"gemini","turns":4}"""))!;

        Assert.Contains(("Turns", "4"), AgentTexts.Details(r, new UtcClock(Now)));
    }

    [Fact]
    public void Without_a_share_there_is_no_bar_and_the_header_names_the_agent()
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "working"), """{"v":1,"agent":"gemini","ctx":{"size":1000000}}"""));

        Assert.True(row.HasAgent);
        Assert.False(row.HasContext);
        Assert.Equal("gemini", row.AgentSummary);
    }

    [Fact]
    public void A_row_follows_its_label_and_drops_it_when_the_program_ends()
    {
        var live = WithReport(T(status: "working"), """{"v":1,"agent":"codex","ctx":{"pct":10}}""");
        var row = new TerminalItemViewModel(live);

        row.Update(WithReport(live, """{"v":1,"agent":"codex","ctx":{"pct":55}}"""));
        Assert.Equal(55, row.ContextPercent);

        row.Update(row.Terminal with { State = TerminalStates.Finished });
        Assert.False(row.HasAgent);
        Assert.False(row.HasContext);
    }

    [Fact]
    public void The_details_list_every_reported_fact_and_nothing_else()
    {
        var r = AgentReport.Parse(Label(Full))!;

        Assert.Equal(
        [
            ("Agent", "claude"),
            ("Model", "opus"),
            ("Context", "84k of 200k tokens (42%)"),
            ("Tokens", "120.5k in · 8.2k out · 90k from cache"),
            ("Cost", "US$1.23"),
            ("Each request", "sends the whole conversation again: 84k tokens"),
            ("Turns", "3 · last turn US$0.09"),
            ("Compactions", "2, the last at 1:00 PM"),
            ("Limit 5h", "15% used, resets 3:00 PM · 1h0m left"),
            ("Limit 7d", "46% used, resets Tue 2:00 PM · 2d0h left"),
            ("Session", "s-1"),
            ("Last report", "1:59 PM"),
        ], AgentTexts.Details(r, new UtcClock(Now)));
    }

    [Fact]
    public void In_the_details_only_usage_windows_carry_a_bar()
    {
        var rows = AgentTexts.DetailRows(AgentReport.Parse(Label(Full))!, new UtcClock(Now));

        Assert.Equal([("Limit 5h", 15d), ("Limit 7d", 46.4)], rows.Where(d => d.Bar is not null).Select(d => (d.Label, d.Bar!.Value)));
        Assert.Equal(10, rows.Count(d => d.Bar is null));
    }

    [Fact]
    public void A_window_whose_reset_passed_says_no_time_left()
    {
        var r = AgentReport.Parse(Label($$"""{"v":1,"agent":"claude","limits":[{"name":"5h","minutes":300,"pct":99,"resetsAt":{{Ms(Now.AddMinutes(-5))}}}]}"""))!;

        Assert.Contains(("Limit 5h", "99% used, resets 1:55 PM"), AgentTexts.Details(r, new UtcClock(Now)));
    }

    [Fact]
    public void The_details_of_a_bare_record_name_the_agent_only()
    {
        var r = AgentReport.Parse(Label($$"""{"v":1,"agent":"opencode","rateLimitedAt":{{Ms(Now.AddMinutes(-30))}}}"""))!;

        Assert.Equal([("Agent", "opencode"), ("Rate limited", "since 1:30 PM")], AgentTexts.Details(r, new UtcClock(Now)));
    }

    [Theory]
    [InlineData(300, "5h", "5h")]
    [InlineData(10080, "7d", "7d")]
    [InlineData(43200, "30d", "30d")]
    [InlineData(90, "x", "x")] // not whole hours: the reporter's own name
    [InlineData(null, "weekly", "weekly")]
    public void A_window_is_named_from_its_length(int? minutes, string name, string expected) =>
        Assert.Equal(expected, AgentTexts.WindowName(new AgentLimit(name, minutes, 1, null)));

    [Theory]
    [InlineData(950, "950")]
    [InlineData(12_345, "12.3k")]
    [InlineData(200_000, "200k")]
    [InlineData(1_240_000, "1.2M")]
    public void A_token_count_is_said_short(long n, string expected) => Assert.Equal(expected, AgentTexts.Tokens(n));

    [Fact]
    public void Usage_limits_take_each_agents_newest_report()
    {
        string Record(string agent, int minutesAgo, int pct) =>
            $$"""{"v":1,"agent":"{{agent}}","at":{{Ms(Now.AddMinutes(-minutesAgo))}},"limits":[{"name":"5h","minutes":300,"pct":{{pct}},"resetsAt":{{Ms(Now.AddHours(2))}}}]}""";
        var rows = new[]
        {
            WithReport(T("t1", status: "working"), Record("codex", 1, 20)),
            WithReport(T("t2", status: "idle"), Record("claude", 30, 10)),
            WithReport(T("t3", status: "working"), Record("claude", 2, 15)),
            WithReport(T("t4", status: "working"), """{"v":1,"agent":"gemini","ctx":{"pct":3}}"""), // no limits: no line
        }.Select(t => new TerminalItemViewModel(t, new UtcClock(Now)));
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync(rows);

        Assert.True(agents.HasQuotas);
        Assert.Equal(
        [
            ("claude · 5h 15%", "claude, 5h 15% used, resets 4:00 PM"),
            ("codex · 5h 20%", "codex, 5h 20% used, resets 4:00 PM"),
        ], agents.Quotas.Select(q => (q.Text, q.Spoken)));
    }

    static string Drawn(QuotaWindow w) => $"{w.Name} {string.Concat(w.Cells.Select(c => c.Filled ? '#' : '.'))} {w.Share} {w.Left}";

    [Fact]
    public void Usage_windows_are_drawn_as_a_status_line_draws_them()
    {
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), Full), new UtcClock(Now))]);

        // Full: 5h at 15%, resetting in an hour; 7d at 46.4%, resetting in two days.
        var line = Assert.Single(agents.Quotas);
        Assert.Equal("claude", line.Agent);
        Assert.Equal(["5h #....... 15% 1h0m", "7d ####.... 46% 2d0h"], line.Windows.Select(Drawn));
    }

    sealed class MovingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void The_time_left_counts_down_on_the_windows_timer()
    {
        var clock = new MovingClock(Now);
        var agents = new AgentsViewModel(clock);
        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), Full), clock)]);

        clock.Now = Now.AddMinutes(25);
        agents.RefreshAges(); // the window's 20 s timer; no report arrived

        Assert.Equal("35m", agents.Quotas.Single().Windows[0].Left);
        clock.Now = Now.AddHours(2);
        agents.RefreshAges();
        Assert.False(agents.Quotas.Single().Windows[0].HasLeft); // past: nothing rather than a guess
    }

    [Theory]
    [InlineData(4, 0)] // as the owner's status line ([math]::Round of eighths): 4% draws no cell
    [InlineData(15, 1)]
    [InlineData(46.4, 4)] // 3.7 eighths: rounded, not cut
    [InlineData(52, 4)]
    [InlineData(6.25, 0)] // half an eighth: to even, as [math]::Round
    [InlineData(18.75, 2)]
    [InlineData(99.9, 8)]
    [InlineData(-5, 0)] // out of range: never more cells than there are, nor fewer than none
    [InlineData(140, 8)]
    public void A_share_fills_the_nearest_eighth_as_the_status_line_does(double percent, int filled)
    {
        var cells = AgentTexts.QuotaCells(percent);

        Assert.Equal(8, cells.Count);
        Assert.Equal(filled, cells.Count(c => c));
        Assert.All(cells.Take(filled), Assert.True); // filled from the left
    }

    [Theory]
    [InlineData(0, QuotaBand.Low)] // green, as the owner's status line
    [InlineData(49.9, QuotaBand.Low)]
    [InlineData(50, QuotaBand.Mid)] // yellow from 50%
    [InlineData(79.9, QuotaBand.Mid)]
    [InlineData(80, QuotaBand.High)] // red from 80%
    [InlineData(120, QuotaBand.High)]
    public void A_share_has_the_status_lines_colour(double percent, QuotaBand band) => Assert.Equal(band, AgentTexts.Band(percent));

    [Theory]
    [InlineData(42, false, false)]
    [InlineData(64, true, false)]
    [InlineData(86, false, true)]
    public void A_rows_context_bar_takes_the_same_colours(double percent, bool mid, bool high)
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "working"), $$$"""{"v":1,"agent":"claude","ctx":{"pct":{{{percent}}}}}"""));

        Assert.Equal((mid, high), (row.ContextMid, row.ContextHigh));
    }

    [Fact]
    public void A_windows_cells_take_its_band()
    {
        var json = $$"""{"v":1,"agent":"codex","limits":[{"name":"5h","minutes":300,"pct":85},{"name":"7d","minutes":10080,"pct":97},{"name":"x","pct":10}]}""";
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json), new UtcClock(Now))]);

        var windows = agents.Quotas.Single().Windows;
        // 85% red, 97% red, 10% green; the share's words take the bar's colour.
        var json2 = $$"""{"v":1,"agent":"codex","limits":[{"name":"5h","minutes":300,"pct":64},{"name":"7d","minutes":10080,"pct":97},{"name":"x","pct":10}]}""";
        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json2), new UtcClock(Now))]);
        windows = agents.Quotas.Single().Windows;
        Assert.Equal([(true, false), (false, true), (false, false)], windows.Select(w => (w.Cells[0].Mid, w.Cells[0].High)));
        Assert.Equal([(true, false), (false, true), (false, false)], windows.Select(w => (w.Mid, w.High)));
        Assert.All(windows, w => Assert.Single(w.Cells.Select(c => c.Band).Distinct())); // one colour per bar
    }

    [Theory]
    [InlineData(null, "")] // not reported
    [InlineData(-60, "")] // passed
    [InlineData(30, "<1m")]
    [InlineData(37 * 60, "37m")]
    [InlineData(4 * 3600 + 10 * 60, "4h10m")]
    [InlineData(32 * 3600, "1d8h")]
    public void The_time_left_is_said_short(int? seconds, string words) =>
        Assert.Equal(words, AgentTexts.Left(seconds is { } s ? Now.AddSeconds(s) : null, new UtcClock(Now)));

    [Fact]
    public void No_limits_reported_no_line()
    {
        var agents = new AgentsViewModel(new UtcClock(Now));
        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), """{"v":1,"agent":"claude","ctx":{"pct":3}}"""))]);

        Assert.False(agents.HasQuotas);
        Assert.Empty(agents.Quotas);
    }
}

[Collection(nameof(LanguageSwitch))]
public class AgentReportLanguageTests
{
    [Fact]
    public void Agent_facts_are_said_in_the_language_in_use()
    {
        try
        {
            Localizer.Instance.SetLanguage("fra");
            var r = AgentReport.Parse(AgentReportTests.Label(AgentReportTests.Full))!;

            Assert.Equal("contexte 42 % · 84k jetons par requête · dernier tour 0,09 $ US · compacté 2 fois", AgentTexts.Summary(r));
            Assert.Equal("claude · 5 h 15 % · 7 j 46 %", AgentTexts.QuotaLine(r));
            var at = new AgentReportTests.UtcClock(AgentReportTests.Now);
            Assert.Equal("1\u00A0j 8\u00A0h", AgentTexts.Left(AgentReportTests.Now.AddHours(32), at));
            Assert.Equal("37\u00A0min", AgentTexts.Left(AgentReportTests.Now.AddMinutes(37), at));
            Assert.Contains(("Coût", "1,23 $ US"), AgentTexts.Details(r, new AgentReportTests.UtcClock(AgentReportTests.Now)));
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
