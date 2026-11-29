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
         "cost":1.234,"compactions":2,"lastCompact":{{Ms(Now.AddHours(-1))}},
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
        Assert.Equal("context 42% · compacted 2 times", row.AgentSummary);
        Assert.Equal("api, working, context 42%, compacted 2 times, t7, shell", row.AccessibleName);
        Assert.Equal("t7 · shell\nopus\ncontext 42%\n120.5k in · 8.2k out · 90k from cache\ncompacted 2 times", row.RowTip);
    }

    [Fact]
    public void Without_a_share_there_is_no_bar_and_the_header_names_the_agent()
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "working"), """{"v":1,"agent":"gemini","ctx":{"used":5000}}"""));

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
            ("Compactions", "2, the last at 1:00 PM"),
            ("Limit 5h", "15% used, resets 3:00 PM"),
            ("Limit 7d", "46% used, resets Tue 2:00 PM"),
            ("Session", "s-1"),
            ("Last report", "1:59 PM"),
        ], AgentTexts.Details(r, new UtcClock(Now)));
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
            new QuotaLine("claude · 5h 15%", "claude, 5h 15% used, resets 4:00 PM"),
            new QuotaLine("codex · 5h 20%", "codex, 5h 20% used, resets 4:00 PM"),
        ], agents.Quotas);
    }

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

            Assert.Equal("contexte 42 % · compacté 2 fois", AgentTexts.Summary(r));
            Assert.Equal("claude · 5 h 15 % · 7 j 46 %", AgentTexts.QuotaLine(r));
            Assert.Contains(("Coût", "1,23 $ US"), AgentTexts.Details(r, new AgentReportTests.UtcClock(AgentReportTests.Now)));
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
