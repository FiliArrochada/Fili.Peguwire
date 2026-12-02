using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>
/// What each turn costs and how big a session was when fresh (design 22 D21): the numbers that tell
/// when a session would be cheaper started again.
/// </summary>
public class TurnCostTests
{
    static string Status(double cost, long used = 10_000) =>
        """{"session_id":"s-1","cost":{"total_cost_usd":""" + cost.ToString(System.Globalization.CultureInfo.InvariantCulture)
        + """},"context_window":{"context_window_size":200000,"current_usage":{"input_tokens":""" + used + "}}}";

    const string Prompt = """{"session_id":"s-1","prompt":"go on"}""";

    [Fact]
    public void A_turns_cost_is_the_sessions_cost_since_its_prompt()
    {
        var a = new ClaudeAdapter();
        var r = Call.Read(a, "statusline", Status(0.50));
        Assert.Null(r.TurnCost); // no prompt seen yet: nothing said of a turn

        r = Call.Read(a, "UserPromptSubmit", Prompt, r);
        Assert.Equal((0.50, 0d), (r.TurnStartCost!.Value, r.TurnCost!.Value));

        r = Call.Read(a, "statusline", Status(0.62), r);
        Assert.Equal(0.12, r.TurnCost!.Value, 9);
        r = Call.Read(a, "statusline", Status(0.70), r); // the turn goes on: it settles at its end
        Assert.Equal(0.20, r.TurnCost!.Value, 9);

        r = Call.Read(a, "Stop", """{"session_id":"s-1"}""", r);
        Assert.Equal(0.20, r.TurnCost!.Value, 9); // kept as the last turn's

        r = Call.Read(a, "UserPromptSubmit", Prompt, r); // the next counts from there
        Assert.Equal((0.70, 0d), (r.TurnStartCost!.Value, r.TurnCost!.Value));
    }

    [Fact]
    public void A_prompt_before_any_cost_counts_from_nothing()
    {
        var a = new ClaudeAdapter();
        var r = Call.Read(a, "UserPromptSubmit", Prompt);
        r = Call.Read(a, "statusline", Status(0.03), r);

        Assert.Equal(0.03, r.TurnCost!.Value, 9);
    }

    [Fact]
    public void A_cost_that_went_back_says_nothing_of_the_turn()
    {
        var a = new ClaudeAdapter();
        var r = Call.Read(a, "statusline", Status(0.90));
        r = Call.Read(a, "UserPromptSubmit", Prompt, r);
        r = Call.Read(a, "statusline", Status(0.10), r);

        Assert.Null(r.TurnCost);
    }

    [Theory]
    [InlineData("startup", true)]
    [InlineData("clear", true)]
    [InlineData("resume", null)] // carries what came before: its first turn is not fresh
    [InlineData("compact", null)]
    public void A_session_seen_from_its_start_is_marked(string source, bool? fromStart)
    {
        var store = new FakeStore();
        new Reporter(new FakeFiles(), store, new FakeLabels(), new FakeStatus())
            .Report(new ClaudeAdapter(), Call.Of("SessionStart", $$"""{"session_id":"s-1","source":"{{source}}"}"""));

        var r = store.Records["scratch-t7"];
        Assert.Equal((fromStart, source), (r.FromStart, r.Origin));
    }

    [Fact]
    public void A_start_seen_after_turns_does_not_make_the_session_fresh()
    {
        var store = new FakeStore();
        store.Records["scratch-t7"] = new AgentRecord { Agent = "claude", Session = "s-1", Turns = 3, Seq = 5 };
        new Reporter(new FakeFiles(), store, new FakeLabels(), new FakeStatus())
            .Report(new ClaudeAdapter(), Call.Of("SessionStart", """{"session_id":"s-1","source":"clear"}"""));

        Assert.Null(store.Records["scratch-t7"].FromStart);
    }

    [Fact]
    public void The_reporter_counts_each_agents_turn_ends()
    {
        var files = new FakeFiles();
        var labels = new FakeLabels();
        var reporter = new Reporter(files, new FakeStore(), labels, new FakeStatus());

        reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Status(0.1), now: 1));
        reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}""", now: 2));
        reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Status(0.2), now: 3)); // not a turn's end
        reporter.Report(new ClaudeAdapter(), Call.Of("StopFailure", """{"session_id":"s-1","error_type":"server_error"}""", now: 4));

        Assert.Contains("\"turns\":2", labels.LastJson);
    }

    static AgentRecord Turn(int turns, long used, bool? fromStart = true, double? turnCost = null) => new()
    {
        Agent = "claude", Session = "s-1", Turns = turns, FromStart = fromStart, TurnCost = turnCost,
        Ctx = new ContextUse(used, 200_000, null),
    };

    [Fact]
    public void A_fresh_sessions_first_turn_gives_its_fresh_size_and_later_turns_its_last()
    {
        var doc = History.Apply(new HistoryDocument(), Turn(1, 21_000, turnCost: 0.04), now: 100);
        doc = History.Apply(doc, Turn(2, 64_000, turnCost: 0.09), now: 200);

        var e = Assert.Single(doc.Entries);
        Assert.Equal((21_000L, 64_000L, 0.09), (e.FirstCtx!.Value, e.LastCtx!.Value, e.LastTurnCost!.Value));
    }

    [Theory]
    [InlineData(null, 1)] // resumed, or the start not seen: no fresh size
    [InlineData(true, 4)] // set up mid-way: its first turn seen is not its first
    public void A_session_not_seen_fresh_gives_no_fresh_size(bool? fromStart, int turns)
    {
        var doc = History.Apply(new HistoryDocument(), Turn(turns, 150_000, fromStart), now: 100);

        Assert.Null(Assert.Single(doc.Entries).FirstCtx);
        Assert.Equal(150_000L, doc.Entries[0].LastCtx);
    }
}
