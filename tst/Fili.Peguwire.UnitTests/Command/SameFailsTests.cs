using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>The same tool call failing again in a turn (design 27, D28): counted under a key, never labelled as it was.</summary>
public class SameFailsTests
{
    const string Prompt = """{"session_id":"s-1","prompt":"go on"}""";

    /// <summary>Claude's failure event as 2.1.335 sends it (field names seen live; values made up).</summary>
    static string Failed(string command = "dotnet test", string description = "Run the tests", bool interrupt = false) =>
        $$"""{"session_id":"s-1","hook_event_name":"PostToolUseFailure","tool_name":"Bash","tool_input":{"command":"{{command}}","description":"{{description}}"},"tool_use_id":"t-{{description.Length}}","error":"Exit code 1","is_interrupt":{{(interrupt ? "true" : "false")}},"duration_ms":900}""";

    sealed class Run
    {
        public FakeFiles Files { get; } = new();
        public FakeStore Store { get; } = new();
        public FakeLabels Labels { get; } = new();
        readonly Reporter _reporter;
        long _now;

        public Run() => _reporter = new Reporter(Files, Store, Labels, new FakeStatus());

        public Run Claude(string @event, string json)
        {
            _reporter.Report(new ClaudeAdapter(), Call.Of(@event, json, now: ++_now));
            return this;
        }

        public Run Gemini(string @event, string json)
        {
            _reporter.Report(new GeminiAdapter(), Call.Of(@event, json, now: ++_now));
            return this;
        }

        public int? SameFails => Store.Records["scratch-t7"].SameFails;
    }

    [Fact]
    public void The_same_call_failing_again_in_a_turn_is_counted_however_the_agent_worded_it()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt).Claude("PostToolUseFailure", Failed());
        Assert.Null(run.SameFails); // once is no repetition
        Assert.DoesNotContain("sameFails", run.Labels.LastJson);

        run.Claude("PostToolUseFailure", Failed(description: "Run the tests again"));
        Assert.Equal(2, run.SameFails);
        run.Claude("PostToolUseFailure", Failed(description: "Retry the test run"));
        Assert.Equal(3, run.SameFails);
        Assert.Contains("\"sameFails\":3", run.Labels.LastJson);
    }

    [Fact]
    public void Different_calls_each_count_alone_and_the_most_repeated_is_said()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt)
            .Claude("PostToolUseFailure", Failed("dotnet test"))
            .Claude("PostToolUseFailure", Failed("dotnet build"))
            .Claude("PostToolUseFailure", Failed("dotnet test --no-build"));
        Assert.Null(run.SameFails);

        run.Claude("PostToolUseFailure", Failed("dotnet build")).Claude("PostToolUseFailure", Failed("dotnet build"));
        Assert.Equal(3, run.SameFails);
    }

    [Fact]
    public void A_new_turn_or_a_new_session_starts_counting_again()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt)
            .Claude("PostToolUseFailure", Failed()).Claude("PostToolUseFailure", Failed());
        Assert.Equal(2, run.SameFails);

        run.Claude("UserPromptSubmit", Prompt);
        Assert.Null(run.SameFails);
        run.Claude("PostToolUseFailure", Failed());
        Assert.Null(run.SameFails); // the first of this turn

        run.Claude("PostToolUseFailure", Failed().Replace("\"s-1\"", "\"s-2\""));
        Assert.Null(run.SameFails); // another session's first
    }

    [Fact]
    public void A_call_the_person_interrupted_is_not_a_failure()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt);
        for (var i = 0; i < 3; i++)
            run.Claude("PostToolUseFailure", Failed(interrupt: true));

        Assert.Null(run.SameFails);
        Assert.Empty(run.Files.Keyed);
    }

    [Fact]
    public void What_the_call_was_never_reaches_the_label_or_the_store_only_its_key()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt);
        for (var i = 0; i < 3; i++)
            run.Claude("PostToolUseFailure", Failed("cat secrets/prod.env"));

        Assert.All(run.Labels.Set, l => Assert.DoesNotContain("prod.env", Label(l.Value)));
        Assert.Contains("prod.env", Assert.Single(run.Files.Keyed.Distinct()));
        Assert.DoesNotContain("Run the tests", run.Files.Keyed[0]); // the description is Claude's wording
        Assert.All(run.Store.Fails["scratch-t7"]!.Keys, k => Assert.DoesNotContain("prod", k));
    }

    [Fact]
    public void A_first_failure_is_kept_without_relabelling_and_a_success_writes_nothing()
    {
        var run = new Run().Claude("UserPromptSubmit", Prompt);
        var (labels, writes) = (run.Labels.Set.Count, run.Store.Writes);

        run.Claude("PostToolUseFailure", Failed());
        Assert.Equal(labels, run.Labels.Set.Count); // nothing a viewer sees changed
        Assert.Equal(writes + 1, run.Store.Writes); // but the failure is kept

        run.Gemini("AfterTool", """{"session_id":"s-1","tool_name":"read_file","tool_input":{"path":"a"},"tool_response":{"llmContent":"x","returnDisplay":"x"}}""");
        // Gemini's every call: another agent here, so it starts its own record; then a success of its own changes nothing.
        writes = run.Store.Writes;
        run.Gemini("AfterTool", """{"session_id":"s-1","tool_name":"read_file","tool_input":{"path":"a"},"tool_response":{"llmContent":"x","returnDisplay":"x"}}""");
        Assert.Equal(writes, run.Store.Writes);
    }

    [Theory]
    [InlineData("""{"llmContent":"x","error":{"message":"not found","type":"FILE_NOT_FOUND"}}""", true)]
    [InlineData("""{"llmContent":"x","error":"not found"}""", true)]
    [InlineData("""{"llmContent":"x"}""", false)]
    [InlineData("""{"llmContent":"x","error":null}""", false)]
    [InlineData("""{"llmContent":"x","error":""}""", false)]
    public void Gemini_counts_a_call_only_when_its_response_states_an_error(string response, bool failed)
    {
        var call = Call.Of("AfterTool", $$"""{"session_id":"g","tool_name":"read_file","tool_input":{"path":"a.txt"},"tool_response":{{response}}}""");

        Assert.Equal(failed, new GeminiAdapter().FailedCall(call) is not null);
    }

    [Fact]
    public void Gemini_s_same_call_counts_as_one_however_the_model_described_it()
    {
        // As 0.71.1 sends a failing call (field names seen live on the test machine; values made up).
        string Failed(string description) =>
            """{"session_id":"g","hook_event_name":"AfterTool","timestamp":"2026-12-03T20:00:00Z","tool_name":"run_shell_command","tool_input":{"command":"ls missing","description":"WORDS"},"tool_response":{"llmContent":"x","returnDisplay":"x","error":{"message":"m","type":"t"}}}"""
                .Replace("WORDS", description);
        var a = new GeminiAdapter();

        Assert.Equal(a.FailedCall(Call.Of("AfterTool", Failed("List it"))), a.FailedCall(Call.Of("AfterTool", Failed("Try listing again"))));
    }

    [Fact]
    public void Codex_states_no_failure_so_none_is_counted()
    {
        var call = Call.Of("PostToolUse", """{"session_id":"c","tool_name":"Bash","tool_input":{"command":"false"},"tool_response":"exit 1"}""");

        Assert.Null(((IAgentAdapter)new CodexAdapter()).FailedCall(call));
    }

    [Fact]
    public void The_store_file_keeps_the_turns_failures_beside_the_record_and_an_older_file_has_none()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"peguwire-fails-{Guid.NewGuid():N}");
        try
        {
            var store = new RecordStore(folder);
            store.Update("k", _ => new Kept(new AgentRecord { Agent = "claude", Seq = 1 }, new Dictionary<string, int> { ["a1"] = 2 }));
            Kept? seen = null;
            store.Update("k", k => { seen = k; return null; });
            Assert.Equal(2, seen!.Fails!["a1"]);

            File.WriteAllText(Path.Combine(folder, "old.json"), """{"record":{"v":1,"seq":4,"agent":"claude"},"labelled":4}""");
            Assert.Null(RecordStore.ReadKept(Path.Combine(folder, "old.json")).Fails);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    static string Label(string value) => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(value));
}
