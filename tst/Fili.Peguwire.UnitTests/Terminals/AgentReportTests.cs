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

    // A Claude session as its status line says it now: the last request split, and the prompt cache.
    static string Cached(DateTimeOffset expires) => $$$"""
        {"v":1,"agent":"claude","ctx":{"used":131329,"size":1000000,"pct":13,"cacheRead":130000,"cacheWrite":900,"out":330,"over200k":false},
         "cache":{"warm":true,"ttl":60,"expiresAt":{{{Ms(expires)}}},"requests":14,"misses":2,"hitRatio":0.91,"writes":352000,"recache":131000}}
        """;

    [Fact]
    public void The_details_split_the_last_request_and_say_the_prompt_cache()
    {
        var details = AgentTexts.Details(AgentReport.Parse(Label(Cached(Now.AddMinutes(40))))!, new UtcClock(Now));

        Assert.Contains(("Last request", "429 new · 130k from cache · 900 written to cache · 330 out"), details);
        Assert.Contains(("Prompt cache", "warm until 2:40 PM · 1h lifetime · 131k to write again once cold"), details);
        Assert.Contains(("Cache this session", "91% read from cache · 352k written · 2 misses · 14 requests"), details);
        Assert.Contains(("Context", "131.3k of 1M tokens (13%)"), details);
    }

    [Fact]
    public void The_cache_goes_cold_at_its_expiry_with_no_new_report()
    {
        var r = AgentReport.Parse(Label(Cached(Now.AddMinutes(40))))!;

        Assert.Contains(("Prompt cache", "cold since 2:40 PM · the next request writes 131k again"), AgentTexts.Details(r, new UtcClock(Now.AddHours(1))));
    }

    [Fact]
    public void A_request_over_200k_is_said_beside_the_context()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"claude","ctx":{"used":250000,"size":1000000,"pct":25,"over200k":true}}"""))!;

        Assert.Contains(("Context", "250k of 1M tokens (25%) · over 200k"), AgentTexts.Details(r, new UtcClock(Now)));
    }

    [Fact]
    public void A_cache_figure_out_of_range_is_left_out_not_shown()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"claude","cache":{"warm":false,"hitRatio":1.5,"misses":-1,"writes":-5}}"""))!;

        Assert.Equal([("Agent", "claude"), ("Prompt cache", "cold")], AgentTexts.Details(r, new UtcClock(Now)));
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

    static string Limits(string agent, params (int Minutes, double Pct, double ResetsInHours)[] windows) =>
        string.Join(",", windows.Select(w => $$"""{"name":"w","minutes":{{w.Minutes}},"pct":{{w.Pct}},"resetsAt":{{Ms(Now.AddHours(w.ResetsInHours))}}}"""));

    [Fact]
    public void Below_eighty_percent_the_status_bar_says_nothing_of_usage()
    {
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), Full), new UtcClock(Now))]); // 15% and 46%

        Assert.False(agents.HasWarnings);
        Assert.Empty(agents.Warnings);
    }

    [Fact]
    public void From_eighty_percent_one_warning_per_agent_from_its_newest_report_with_its_fullest_window()
    {
        string Record(string agent, int minutesAgo, int pct) =>
            $$"""{"v":1,"agent":"{{agent}}","at":{{Ms(Now.AddMinutes(-minutesAgo))}},"limits":[{{Limits(agent, (300, pct, 2), (10_080, 81, 30))}}]}""";
        var rows = new[]
        {
            WithReport(T("t1", status: "working"), Record("codex", 1, 20)),   // codex: 7d at 81%
            WithReport(T("t2", status: "idle"), Record("claude", 30, 10)),    // older
            WithReport(T("t3", status: "working"), Record("claude", 2, 85)),  // claude's newest: 5h at 85%
            WithReport(T("t4", status: "working"), """{"v":1,"agent":"gemini","ctx":{"pct":3}}"""),
        }.Select(t => new TerminalItemViewModel(t, new UtcClock(Now))).ToList();
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync(rows);

        Assert.True(agents.HasWarnings);
        Assert.Equal(["claude 5h 85% · 2h0m left", "codex 7d 81% · 1d6h left"], agents.Warnings.Select(w => w.Text));
        Assert.All(agents.Warnings, w => Assert.False(w.Limited));
        Assert.Same(rows[2], agents.Warnings[0].Row); // a click opens the newest report's details
    }

    [Theory]
    [InlineData(55, 50, "")]                          // below 80%, and at this pace neither fills before its reset
    [InlineData(82, 90, "claude 7d 90% · 2h0m left")] // the fullest window, wherever it is listed
    [InlineData(95, 80, "claude 5h 95% · 2h0m left")]
    public void The_warning_names_the_fullest_window_from_eighty_percent(int fiveHours, int sevenDays, string text)
    {
        var json = $$"""{"v":1,"agent":"claude","limits":[{{Limits("claude", (300, fiveHours, 2), (10_080, sevenDays, 2))}}]}""";
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json), new UtcClock(Now))]);

        Assert.Equal(text, agents.Warnings.SingleOrDefault()?.Text ?? "");
    }

    [Fact]
    public void A_window_whose_reset_passed_warns_no_more()
    {
        var json = $$"""{"v":1,"agent":"claude","limits":[{{Limits("claude", (300, 95, -0.1))}}]}""";
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json), new UtcClock(Now))]);

        Assert.False(agents.HasWarnings);
    }

    [Theory]
    [InlineData(true, "claude limited · until 3:00 PM")]
    [InlineData(false, "claude limited")] // no window resets after the stop: no time is guessed
    public void A_stop_on_a_limit_says_until_when(bool resetKnown, string text)
    {
        var window = resetKnown ? Limits("claude", (300, 100, 1)) : Limits("claude", (300, 100, -1));
        var json = $$"""{"v":1,"agent":"claude","rateLimitedAt":{{Ms(Now.AddMinutes(-10))}},"limits":[{{window}}]}""";
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "blocked"), json), new UtcClock(Now))]);

        var warning = Assert.Single(agents.Warnings);
        Assert.Equal((text, true), (warning.Text, warning.Limited));
    }

    [Fact]
    public void The_warning_says_every_window_and_the_sessions_a_fresh_start_would_shrink()
    {
        var limits = Limits("claude", (300, 85, 2), (10_080, 46, 48));
        string Session(int used, int pct) => $$"""{"v":1,"agent":"claude","ctx":{"used":{{used}},"size":200000,"pct":{{pct}}},"limits":[{{limits}}]}""";
        var rows = new[]
        {
            new TerminalItemViewModel(WithReport(T("t1", status: "done") with { Name = "api" }, Session(120_000, 60)), new UtcClock(Now)),
            new TerminalItemViewModel(WithReport(T("t2", status: "idle") with { Name = "docs" }, Session(171_000, 85)), new UtcClock(Now)),
            new TerminalItemViewModel(WithReport(T("t3", status: "working") with { Name = "busy" }, Session(180_000, 90)), new UtcClock(Now)), // mid-turn: not offered
            new TerminalItemViewModel(WithReport(T("t4", status: "idle") with { Name = "small" }, Session(30_000, 15)), new UtcClock(Now)),   // not grown
        };
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync(rows);

        // 85% three hours in: 15% more at that pace takes about 32 minutes, before the 16:00 reset.
        Assert.Equal("claude account: 5h 85% used, resets 4:00 PM; 7d 46% used, resets Tue 2:00 PM. Click for the details. "
            + "At this pace the 5h window is full at about 2:31 PM, before it resets. "
            + "Starting fresh would cut what each request sends: docs, api.", Assert.Single(agents.Warnings).Spoken);
    }

    [Theory]
    // A 5h window reported at 14:00 opened 300 min before its reset; the pace is its share over the time since.
    [InlineData(50, 3.0, 120)]   // 50% in 2h: full at 16:00, before the 17:00 reset
    [InlineData(75, 2.0, 60)]    // 75% in 3h: 25% more takes 1h → 15:00, before 16:00
    [InlineData(49, 3.0, null)]  // under 50%: a pace this early says little
    [InlineData(55, 0.5, null)]  // 55% in 4h30m: fills at 17:41, long after the 14:30 reset
    [InlineData(60, 2.0, null)]  // 60% in 3h: fills exactly at the 16:00 reset, not before it
    [InlineData(100, 1.0, null)] // already full: the limit says so, not a forecast
    public void A_window_forecasts_its_fill_at_its_pace_only_before_it_resets(double pct, double resetsInHours, int? fullInMinutes)
    {
        var limit = new AgentLimit("5h", 300, pct, Now.AddHours(resetsInHours));
        var expected = fullInMinutes is { } m ? Now.AddMinutes(m) : (DateTimeOffset?)null;

        Assert.Equal(expected, AgentTexts.FullAt(limit, Now, Now));
    }

    [Fact]
    public void A_forecast_needs_the_windows_length_and_reset_and_never_says_a_time_gone()
    {
        Assert.Null(AgentTexts.FullAt(new AgentLimit("5h", null, 75, Now.AddHours(2)), Now, Now));
        Assert.Null(AgentTexts.FullAt(new AgentLimit("5h", 300, 75, null), Now, Now));
        // Reported at 14:00 to fill at 15:00; read at 15:30 the agent has not spent since: no forecast.
        Assert.Null(AgentTexts.FullAt(new AgentLimit("5h", 300, 75, Now.AddHours(2)), Now, Now.AddMinutes(90)));
        // The pace is measured from the report's time, not the reader's: still 15:00 when read at 14:30.
        Assert.Equal(Now.AddHours(1), AgentTexts.FullAt(new AgentLimit("5h", 300, 75, Now.AddHours(2)), Now, Now.AddMinutes(30)));
    }

    [Fact]
    public void Below_eighty_percent_a_window_filling_before_its_reset_warns_with_when()
    {
        // 5h at 75% three hours in (full ≈ 15:00, reset 16:00); 7d at 52% filling after its reset.
        var json = $$"""{"v":1,"agent":"claude","at":{{Ms(Now)}},"limits":[{{Limits("claude", (300, 75, 2), (10_080, 52, 72))}}]}""";
        var agents = new AgentsViewModel(new UtcClock(Now));

        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json), new UtcClock(Now))]);

        var warning = Assert.Single(agents.Warnings);
        Assert.Equal(("claude 5h 75% · full ≈ 3:00 PM", false), (warning.Text, warning.Limited));
        Assert.Equal("claude account: 5h 75% used, resets 4:00 PM; 7d 52% used, resets Wed 2:00 PM. Click for the details. "
            + "At this pace the 5h window is full at about 3:00 PM, before it resets.", warning.Spoken);
    }

    [Fact]
    public void A_week_window_warns_at_the_last_days_pace_once_a_day_of_readings_is_kept()
    {
        // 7d resetting in 3 days: 40% a day ago, 62% now. The window's average says full Tue 10:50 PM;
        // the day's 22 points say Tue 7:27 AM (design 34).
        var dir = Directory.CreateTempSubdirectory("peguwire-pace-").FullName;
        try
        {
            var clock = new MovingClock(Now.AddHours(-24));
            var agents = new AgentsViewModel(clock) { Pace = new UsagePace(new Settings.SettingsStore(Path.Combine(dir, "settings.json"))) };
            string Report(double pct, DateTimeOffset at) => $$"""{"v":1,"agent":"claude","at":{{Ms(at)}},"limits":[{{Limits("claude", (10_080, pct, 72))}}]}""";

            agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), Report(40, clock.Now)), clock)]);
            clock.Now = Now;
            agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), Report(62, Now)), clock)]);

            Assert.Equal("claude 7d 62% · full ≈ Tue 7:27 AM", agents.Warnings.Single().Text);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    sealed class MovingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void The_time_left_counts_down_on_the_windows_timer_and_the_warning_goes_at_the_reset()
    {
        var clock = new MovingClock(Now);
        var agents = new AgentsViewModel(clock);
        var json = $$"""{"v":1,"agent":"claude","limits":[{{Limits("claude", (300, 90, 1))}}]}""";
        agents.Sync([new TerminalItemViewModel(WithReport(T(status: "working"), json), clock)]);
        Assert.Equal("claude 5h 90% · 1h0m left", agents.Warnings.Single().Text);

        clock.Now = Now.AddMinutes(25);
        agents.RefreshAges(); // the window's timer; no report arrived
        Assert.Equal("claude 5h 90% · 35m left", agents.Warnings.Single().Text);

        clock.Now = Now.AddHours(2);
        agents.RefreshAges();
        Assert.False(agents.HasWarnings); // reset: nothing to warn of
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

    [Theory]
    [InlineData(null, "")] // not reported
    [InlineData(-60, "")] // passed
    [InlineData(30, "<1m")]
    [InlineData(37 * 60, "37m")]
    [InlineData(4 * 3600 + 10 * 60, "4h10m")]
    [InlineData(32 * 3600, "1d8h")]
    public void The_time_left_is_said_short(int? seconds, string words) =>
        Assert.Equal(words, AgentTexts.Left(seconds is { } s ? Now.AddSeconds(s) : null, new UtcClock(Now)));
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
            var near = AgentReport.Parse(AgentReportTests.Label($$"""{"v":1,"agent":"claude","limits":[{"name":"5h","minutes":300,"pct":85,"resetsAt":{{AgentReportTests.Now.AddHours(2).ToUnixTimeMilliseconds()}}}]}"""))!;
            Assert.Equal("claude 5\u00A0h 85\u00A0% · encore 2\u00A0h 0\u00A0min",
                AgentTexts.UsageWarning(near, new AgentReportTests.UtcClock(AgentReportTests.Now), [])!.Value.Text);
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
