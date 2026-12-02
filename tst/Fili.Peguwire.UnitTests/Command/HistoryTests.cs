using System.Text.Json;
using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Core document <c>peguwire.history</c> as the reporter keeps it (design 22 step 5, D14).</summary>
public class HistoryTests
{
    static AgentRecord Claude(string session = "s-1", long? limited = null, int compactions = 0) => new()
    {
        Agent = "claude", Session = session, Model = "opus", Tokens = new TokenCounts(1000, 200, 5000, null), Cost = 0.5,
        Compactions = compactions, RateLimitedAt = limited,
    };

    [Fact]
    public void A_turns_end_starts_its_sessions_entry_with_numbers_and_ids_only()
    {
        var doc = History.Apply(new HistoryDocument(), Claude(), now: 100);

        var e = Assert.Single(doc.Entries);
        Assert.Equal(("claude", "s-1", "opus", 100L, 100L, 1), (e.Agent, e.Session, e.Model, e.Start, e.End, e.Turns));
        Assert.Equal((new TokenCounts(1000, 200, 5000, null), 0.5), (e.Tokens, e.Cost));
        Assert.Equal("""{"v":1,"entries":[{"agent":"claude","session":"s-1","model":"opus","start":100,"end":100,"turns":1,"tokens":{"in":1000,"out":200,"cacheRead":5000},"cost":0.5,"compactions":0,"limitHits":0,"models":{"opus":1}}]}""",
            JsonSerializer.Serialize(doc, AgentJson.Default.HistoryDocument));
    }

    [Fact]
    public void Later_turns_update_the_same_entry()
    {
        var doc = History.Apply(new HistoryDocument(), Claude(), now: 100);
        doc = History.Apply(doc, Claude(compactions: 2) with { Tokens = new TokenCounts(9000, 900, null, null), Model = null }, now: 500);

        var e = Assert.Single(doc.Entries);
        Assert.Equal((100L, 500L, 2, 2), (e.Start, e.End, e.Turns, e.Compactions));
        Assert.Equal(new TokenCounts(9000, 900, null, null), e.Tokens); // the agent's running totals, as it last said them
        Assert.Equal("opus", e.Model); // not said this time: kept
    }

    [Fact]
    public void Another_session_or_another_agent_has_an_entry_of_its_own()
    {
        var doc = History.Apply(new HistoryDocument(), Claude("s-1"), 100);
        doc = History.Apply(doc, Claude("s-2"), 200);
        doc = History.Apply(doc, Claude("s-1") with { Agent = "codex" }, 300);

        Assert.Equal([("claude", "s-1"), ("claude", "s-2"), ("codex", "s-1")], doc.Entries.Select(e => (e.Agent!, e.Session!)));
    }

    [Fact]
    public void A_stop_on_a_usage_limit_is_counted_once_however_often_it_is_seen()
    {
        var doc = History.Apply(new HistoryDocument(), Claude(limited: 50), 100);
        doc = History.Apply(doc, Claude(limited: 50), 200);
        doc = History.Apply(doc, Claude(limited: null), 300);
        doc = History.Apply(doc, Claude(limited: 400), 450);

        Assert.Equal((2, 400L), (doc.Entries[0].LimitHits, doc.Entries[0].LastLimit!.Value));
    }

    [Fact]
    public void Over_its_budget_the_sessions_that_ended_longest_ago_go_first_never_the_one_written()
    {
        var doc = new HistoryDocument();
        for (var i = 1; i <= 50; i++)
            doc = History.Apply(doc, Claude($"s-{i:00}"), now: i * 10, budget: int.MaxValue);
        // The oldest session ends again now: it is the newest, and stays.
        var budget = History.Size(doc) / 2;

        doc = History.Apply(doc, Claude("s-01"), now: 1000, budget: budget);

        Assert.True(History.Size(doc) <= budget);
        Assert.Contains(doc.Entries, e => e.Session == "s-01");
        var kept = doc.Entries.Where(e => e.Session != "s-01").Select(e => e.Session!).ToList();
        Assert.NotEmpty(kept);
        Assert.Equal(kept.Order(), kept); // oldest ones dropped, newest kept, order unchanged
        Assert.Equal("s-50", kept[^1]);
        Assert.DoesNotContain("s-02", kept);
    }

    [Fact]
    public void The_budget_leaves_room_under_the_cores_one_mebibyte() => Assert.True(History.Budget + 64 * 1024 < 1 << 20);

    [Fact]
    public void Nothing_written_yet_reads_as_an_empty_history()
    {
        Assert.Empty(HistoryDocument.Read(default)!.Entries);
        Assert.Empty(HistoryDocument.Read(JsonDocument.Parse("null").RootElement)!.Entries);
    }

    [Theory]
    [InlineData("""{"v":2,"entries":[]}""")] // a newer build's: never written over
    [InlineData("""[1,2]""")]
    [InlineData("""{"v":1,"entries":"x"}""")]
    public void A_document_of_another_shape_is_left_alone(string json) => Assert.Null(HistoryDocument.Read(JsonDocument.Parse(json).RootElement));

    [Fact]
    public void Fields_another_build_wrote_are_kept()
    {
        var doc = HistoryDocument.Read(JsonDocument.Parse("""{"v":1,"note":1,"entries":[{"agent":"claude","session":"s-1","start":1,"end":1,"turns":1,"outcome":{"tests":3}}]}""").RootElement)!;

        doc = History.Apply(doc, Claude(), 100);

        var json = JsonSerializer.Serialize(doc, AgentJson.Default.HistoryDocument);
        Assert.Contains("\"note\":1", json);
        Assert.Contains("\"outcome\":{\"tests\":3}", json);
    }

    // ---- The reporter ------------------------------------------------------------------------

    sealed class FakeHistory : IHistorySink
    {
        public List<(AgentRecord Record, long Now)> Recorded { get; } = [];
        public List<long?> TurnMs { get; } = [];
        public void Record(AgentRecord record, long now, long? turnMs = null)
        {
            Recorded.Add((record, now));
            TurnMs.Add(turnMs);
        }
    }

    readonly FakeHistory _history = new();

    Reporter Reporter(FakeFiles? files = null) => new(files ?? new FakeFiles(), new FakeStore(), new FakeLabels(), new FakeStatus(), _history);

    [Fact]
    public void A_turns_end_goes_into_the_history_and_nothing_else_does()
    {
        var reporter = Reporter();
        reporter.Report(new ClaudeAdapter(), Call.Of("UserPromptSubmit", """{"session_id":"s-1"}""", now: 10));
        reporter.Report(new ClaudeAdapter(), Call.Of("statusline", """{"session_id":"s-1","model":{"id":"opus"}}""", now: 20));
        reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}""", now: 30));

        var (record, now) = Assert.Single(_history.Recorded);
        Assert.Equal(("claude", "s-1", "opus", 30L), (record.Agent, record.Session, record.Model, now));
    }

    [Fact]
    public void Every_turns_end_counts_even_when_the_label_does_not_change()
    {
        var reporter = Reporter();
        reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}""", now: 30));
        reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}""", now: 60));

        Assert.Equal([30L, 60L], _history.Recorded.Select(r => r.Now));
    }

    [Fact]
    public void A_session_without_an_id_or_a_call_outside_a_terminal_is_not_kept()
    {
        Reporter().Report(new ClaudeAdapter(), Call.Of("Stop", """{}"""));
        var outside = new FakeFiles();
        outside.Vars.Remove("HC_TERMINAL_ID");
        Reporter(outside).Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}"""));

        Assert.Empty(_history.Recorded);
    }

    public static TheoryData<string, string[]> SetUpEvents => new()
    {
        { "claude", SetupPlans.ClaudeEvents },
        { "codex", SetupPlans.CodexEvents },
        { "gemini", SetupPlans.GeminiEvents },
        { "copilot", SetupPlans.CopilotEvents },
        { "opencode", SetupPlans.OpenCodeEvents },
    };

    [Theory]
    [MemberData(nameof(SetUpEvents))]
    public void Set_up_reporting_delivers_a_turns_end_for_every_agent(string agent, string[] events) =>
        Assert.Contains(Fili.Peguwire.Command.Reporting.Reporter.Adapters[agent].TurnEnds, events.Contains);
}
