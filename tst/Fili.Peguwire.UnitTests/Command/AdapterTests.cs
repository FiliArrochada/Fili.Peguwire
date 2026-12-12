using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Each adapter on JSON shaped as the agent gave it on the test machine (design 22 §C; values made up).</summary>
public class ClaudeAdapterTests
{
    const string StatusLine = """
        {"session_id":"s-1","transcript_path":"/x/t.jsonl","model":{"id":"claude-opus-5-5","display_name":"Opus"},
         "cost":{"total_cost_usd":1.25},
         "context_window":{"total_input_tokens":5000,"total_output_tokens":700,"context_window_size":200000,"used_percentage":6,
           "current_usage":{"input_tokens":10,"cache_creation_input_tokens":2000,"cache_read_input_tokens":10000,"output_tokens":50}},
         "exceeds_200k_tokens":false,
         "prompt_cache":{"warm":true,"caching_observed":true,"ttl":"1h","expires_at":1738429200,"requests":14,"misses":2,"expected_rebuilds":1,
           "hit_ratio":0.91,"cache_write_tokens":352000,"miss_recache_tokens":310200,"recache_tokens_if_cold":45000},
         "rate_limits":{"five_hour":{"used_percentage":11,"resets_at":1795964198},"seven_day":{"used_percentage":30.5,"resets_at":1796219798}}}
        """;

    [Fact]
    public void Status_line_gives_context_tokens_cost_and_limits()
    {
        var r = Call.Read(new ClaudeAdapter(), "statusline", StatusLine);

        Assert.Equal("s-1", r.Session);
        Assert.Equal("claude-opus-5-5", r.Model);
        // The last request, split: of the context, what was read from and written to the cache; then its response.
        Assert.Equal(new ContextUse(12010, 200000, 6) { CacheRead = 10000, CacheWrite = 2000, Out = 50, Over200k = false }, r.Ctx);
        Assert.Equal(1.25, r.Cost);
        Assert.Equal([new UsageLimit("5h", 300, 11, 1795964198000), new UsageLimit("7d", 10080, 30.5, 1796219798000)], r.Limits!);
    }

    [Fact]
    public void Status_line_gives_the_prompt_cache()
    {
        var r = Call.Read(new ClaudeAdapter(), "statusline", StatusLine);

        Assert.Equal(new PromptCache
        {
            Warm = true, Ttl = 60, ExpiresAt = 1738429200000, Requests = 14, Misses = 2, HitRatio = 0.91, Writes = 352000, Recache = 45000,
        }, r.Cache);
    }

    [Fact]
    public void Its_total_input_tokens_are_the_last_requests_so_never_the_sessions()
    {
        // The docs: "tokens currently in the context window, from the most recent API response". A record an
        // older reporter wrote carries them as the session's; they go.
        var older = new AgentRecord { Agent = "claude", Tokens = new TokenCounts(5000, 700, null, null) };

        Assert.Null(Call.Read(new ClaudeAdapter(), "statusline", StatusLine, older).Tokens);
    }

    [Fact]
    public void A_prompt_cache_not_said_yet_keeps_what_was_known()
    {
        var known = new AgentRecord { Agent = "claude", Cache = new PromptCache { Warm = true, Recache = 9 } };

        Assert.Same(known.Cache, Call.Read(new ClaudeAdapter(), "statusline", """{"session_id":"s-1"}""", known).Cache);
    }

    [Fact]
    public void Limits_absent_keep_what_was_known()
    {
        var known = new AgentRecord { Agent = "claude", Limits = [new UsageLimit("5h", 300, 40, 1)] };

        var r = Call.Read(new ClaudeAdapter(), "statusline", """{"session_id":"s-1","context_window":{"used_percentage":null}}""", known);

        Assert.Same(known.Limits, r.Limits);
        Assert.Null(r.Ctx);
    }

    [Fact]
    public void A_compaction_counts_once_at_PreCompact()
    {
        var a = new ClaudeAdapter();
        var r = Call.Read(a, "PreCompact", """{"session_id":"s-1","trigger":"auto"}""");
        r = Call.Read(a, "PostCompact", """{"session_id":"s-1"}""", r);
        r = Call.Read(a, "SessionStart", """{"session_id":"s-1","source":"compact"}""", r);

        Assert.Equal(1, r.Compactions);
        Assert.Equal(1_000_000, r.LastCompact);
    }

    [Fact]
    public void A_stop_on_the_rate_limit_is_marked_until_the_next_turn()
    {
        var a = new ClaudeAdapter();
        var r = Call.Read(a, "StopFailure", """{"session_id":"s-1","error_type":"rate_limit"}""");
        Assert.Equal(1_000_000, r.RateLimitedAt);

        Assert.Null(Call.Read(a, "UserPromptSubmit", """{"session_id":"s-1","prompt":"go on"}""", r).RateLimitedAt);
        Assert.Null(Call.Read(a, "StopFailure", """{"session_id":"s-1","error_type":"server_error"}""").RateLimitedAt);
    }

    [Fact]
    public void Reports_no_state_of_its_own()
    {
        Assert.Null(new ClaudeAdapter().Read(Call.Of("Stop", """{"session_id":"s-1"}"""), new AgentRecord(), new FakeFiles()).State);
    }
}

public class CodexAdapterTests
{
    const string Rollout = "/home/dev/.codex/sessions/2026/11/29/rollout-x.jsonl";

    static FakeFiles WithRollout(params string[] lines)
    {
        var f = new FakeFiles();
        f.Files[Rollout] = lines;
        return f;
    }

    const string TokenCount = """
        {"type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"input_tokens":13846,"cached_input_tokens":10624,"cache_write_input_tokens":0,"output_tokens":37,"total_tokens":13883},"last_token_usage":{"input_tokens":12900,"cached_input_tokens":10624,"output_tokens":20,"total_tokens":12920},"model_context_window":258400},"rate_limits":{"primary":{"used_percent":12.5,"window_minutes":300,"resets_at":1798502932},"secondary":{"used_percent":3,"window_minutes":10080,"resets_at":1798900000},"rate_limit_reached_type":null}}}
        """;

    [Fact]
    public void The_rollouts_last_token_count_gives_context_tokens_and_limits()
    {
        var hook = $$"""{"session_id":"c-1","model":"gpt-6-luna","hook_event_name":"Stop","transcript_path":"{{Rollout}}","last_assistant_message":"secret words"}""";
        var older = TokenCount.Replace("12920", "99");

        var r = Call.Read(new CodexAdapter(), "Stop", hook, files: WithRollout(older, """{"type":"response_item"}""", TokenCount, """{"type":"turn_context"}"""));

        Assert.Equal("c-1", r.Session);
        Assert.Equal("gpt-6-luna", r.Model);
        Assert.Equal(new ContextUse(12920, 258400, 5) { CacheRead = 10624 }, r.Ctx); // of which the cache read
        Assert.Equal(new TokenCounts(13846, 37, 10624, 0), r.Tokens);
        Assert.Equal([new UsageLimit("5h", 300, 12.5, 1798502932000), new UsageLimit("7d", 10080, 3, 1798900000000)], r.Limits!);
        Assert.Null(r.RateLimitedAt);
    }

    [Fact]
    public void A_reached_limit_is_dated_once()
    {
        var reached = TokenCount.Replace("\"rate_limit_reached_type\":null", "\"rate_limit_reached_type\":\"primary\"");
        var hook = $$"""{"session_id":"c-1","transcript_path":"{{Rollout}}"}""";
        var a = new CodexAdapter();

        var r = Call.Read(a, "Stop", hook, files: WithRollout(reached));
        var later = a.Read(Call.Of("Stop", hook, now: 2_000_000), r, WithRollout(reached)).Record;

        Assert.Equal(1_000_000, later.RateLimitedAt);
    }

    [Fact]
    public void Notify_names_the_session_thread_id()
    {
        var r = Call.Read(new CodexAdapter(), "agent-turn-complete", """{"type":"agent-turn-complete","thread-id":"c-9","turn-id":"x"}""");
        Assert.Equal("c-9", r.Session);
    }

    [Fact]
    public void A_compaction_counts_at_PreCompact()
    {
        var r = Call.Read(new CodexAdapter(), "PreCompact", """{"session_id":"c-1","trigger":"auto"}""");
        Assert.Equal(1, r.Compactions);
    }

    [Fact]
    public void An_unknown_rollout_shape_changes_nothing()
    {
        var known = new AgentRecord { Agent = "codex", Ctx = new ContextUse(1, 2, 50) };
        var hook = $$"""{"session_id":"c-1","transcript_path":"{{Rollout}}"}""";

        var r = Call.Read(new CodexAdapter(), "Stop", hook, known, WithRollout("not json \"token_count\"", """{"payload":{"type":"token_count_v2","info":{"model_context_window":5}},"x":"token_count"}"""));

        Assert.Equal(known.Ctx, r.Ctx);
    }
}

public class GeminiAdapterTests
{
    [Theory]
    [InlineData("SessionStart", """{"session_id":"g-1","source":"startup"}""", "idle", null)]
    [InlineData("BeforeAgent", """{"session_id":"g-1","prompt":"x"}""", "working", null)]
    [InlineData("AfterAgent", """{"session_id":"g-1"}""", "done", null)]
    [InlineData("Notification", """{"session_id":"g-1","notification_type":"ToolPermission"}""", "blocked", "permission")]
    [InlineData("Notification", """{"session_id":"g-1","notification_type":"Other"}""", null, null)]
    [InlineData("PreCompress", """{"session_id":"g-1","trigger":"auto"}""", null, null)]
    public void Hooks_report_the_state_it_does_not(string @event, string json, string? state, string? kind)
    {
        var result = new GeminiAdapter().Read(Call.Of(@event, json), new AgentRecord(), new FakeFiles());
        Assert.Equal(state, result.State);
        Assert.Equal(kind, result.Kind);
    }

    [Fact]
    public void AfterModel_gives_the_prompts_tokens_and_the_model()
    {
        var r = Call.Read(new GeminiAdapter(), "AfterModel",
            """{"session_id":"g-1","llm_request":{"model":"gemini-3.8-flash"},"llm_response":{"usageMetadata":{"promptTokenCount":4321,"candidatesTokenCount":9}}}""");
        Assert.Equal("gemini-3.8-flash", r.Model);
        Assert.Equal(new ContextUse(4321, null, null), r.Ctx);
    }

    [Fact]
    public void PreCompress_fires_every_turn_so_counts_nothing()
    {
        var r = Call.Read(new GeminiAdapter(), "PreCompress", """{"session_id":"g-1","trigger":"auto"}""");
        Assert.Equal(0, r.Compactions);
        Assert.Null(r.LastCompact);
    }
}

public class HookAgentAdapterTests
{
    // As Qwen Code 0.29 sent them (seen live, 2026-12-12), paths and wording left out.
    const string Sid = "32c626e5-284d-473b-b1f8-a6c0c41788ed";

    [Theory]
    [InlineData("SessionStart", $$"""{"session_id":"{{Sid}}","source":"startup","model":"nemotron"}""", "idle", null)]
    [InlineData("UserPromptSubmit", $$"""{"session_id":"{{Sid}}"}""", "working", null)]
    [InlineData("Stop", $$"""{"session_id":"{{Sid}}","stop_hook_active":false}""", "done", null)]
    [InlineData("Stop", $$"""{"session_id":"{{Sid}}","stop_hook_active":true}""", null, null)] // another hook kept it going
    [InlineData("Notification", $$"""{"session_id":"{{Sid}}","notification_type":"permission_prompt"}""", "blocked", "permission")]
    [InlineData("Notification", $$"""{"session_id":"{{Sid}}","notification_type":"idle_prompt"}""", null, null)]
    public void Hooks_report_the_state_the_agent_does_not(string @event, string json, string? state, string? kind)
    {
        var result = new HookAgentAdapter("qwen").Read(Call.Of(@event, json), new AgentRecord(), new FakeFiles());
        Assert.Equal((state, kind), (result.State, result.Kind));
        Assert.Equal(Sid, result.Record.Session);
    }

    [Fact]
    public void Stop_gives_the_context_in_use_and_the_model_its_start_said()
    {
        var adapter = new HookAgentAdapter("qwen");
        var r = Call.Read(adapter, "SessionStart", $$"""{"session_id":"{{Sid}}","model":"nvidia/nemotron-3-ultra-550b-a55b:free"}""");
        r = adapter.Read(Call.Of("Stop", $$"""{"session_id":"{{Sid}}","context_usage":0.07049,"context_limit":200000,"input_tokens":14098}"""), r, new FakeFiles()).Record;
        Assert.Equal("nvidia/nemotron-3-ultra-550b-a55b:free", r.Model);
        Assert.Equal((14098L, 200000L), (r.Ctx!.Used, r.Ctx.Size));
        Assert.Equal("qwen", Reporter.Adapters["qwen"].Agent);
    }

    [Theory]
    // As Vibe 3.2 and Cursor's CLI 2026.11 sent them (seen live, 2026-12-12), wording left out.
    [InlineData("vibe", "session_start", """{"session_id":"s","source":"startup","model":"m"}""", "idle", null)]
    [InlineData("vibe", "pre_agent", """{"session_id":"s","input_kind":"user"}""", "working", null)]
    [InlineData("vibe", "post_agent", """{"session_id":"s"}""", "done", null)]
    [InlineData("vibe", "notification", """{"session_id":"s","notification_type":"approval_requested"}""", "blocked", "permission")]
    [InlineData("vibe", "notification", """{"session_id":"s","notification_type":"question_asked"}""", "blocked", "question")]
    [InlineData("vibe", "notification", """{"session_id":"s","notification_type":"turn_completed"}""", null, null)]
    [InlineData("cursor", "sessionStart", """{"session_id":"s","model":"default"}""", "idle", null)]
    [InlineData("cursor", "beforeSubmitPrompt", """{"session_id":"s"}""", "working", null)]
    [InlineData("cursor", "stop", """{"session_id":"s","status":"completed","input_tokens":9733}""", "done", null)]
    [InlineData("kimi", "Stop", """{"session_id":"s","stop_hook_active":false}""", "done", null)]
    [InlineData("grok", "UserPromptSubmit", """{"session_id":"s","sessionId":"s"}""", "working", null)]
    // As Kiro CLI 3.10 sent them (seen live, 2026-12-12), wording left out.
    [InlineData("kiro", "SessionStart", """{"session_id":"s","hook_event_name":"SessionStart","cwd":"/w"}""", "idle", null)]
    [InlineData("kiro", "UserPromptSubmit", """{"session_id":"s","hook_event_name":"UserPromptSubmit"}""", "working", null)]
    [InlineData("kiro", "Stop", """{"session_id":"s","hook_event_name":"Stop","running_jobs":[]}""", "done", null)]
    [InlineData("kiro", "PermissionRequest", """{"session_id":"s","permission":{"capability":"shell"}}""", "blocked", "permission")]
    [InlineData("kiro", "PostToolUse", """{"session_id":"s","tool_name":"shell"}""", "working", null)]
    // As Junie 26.12.1 sent them (seen live, 2026-12-12), wording left out; StopFailure as its docs give it.
    [InlineData("junie", "SessionStart", """{"hook_event_name":"SessionStart","session_id":"s","source":"startup"}""", "idle", null)]
    [InlineData("junie", "UserPromptSubmit", """{"hook_event_name":"UserPromptSubmit","session_id":"s"}""", "working", null)]
    [InlineData("junie", "PostToolUse", """{"hook_event_name":"PostToolUse","session_id":"s","tool_name":"answer"}""", "working", null)]
    [InlineData("junie", "Stop", """{"hook_event_name":"Stop","session_id":"s","stop_hook_active":false}""", "done", null)]
    [InlineData("junie", "StopFailure", """{"hook_event_name":"StopFailure","session_id":"s","error":"server_error"}""", "done", null)]
    [InlineData("junie", "PermissionRequest", """{"hook_event_name":"PermissionRequest","session_id":"s"}""", "blocked", "permission")]
    // As OpenHands 1.16.0 sent them (seen live, 2026-12-12), wording left out.
    [InlineData("openhands", "SessionStart", """{"event_type":"SessionStart","session_id":"s","working_dir":"/w","metadata":{}}""", "idle", null)]
    [InlineData("openhands", "UserPromptSubmit", """{"event_type":"UserPromptSubmit","session_id":"s","message":null}""", "working", null)]
    [InlineData("openhands", "Stop", """{"event_type":"Stop","session_id":"s","tool_name":null,"metadata":{}}""", "done", null)]
    // As Hermes Agent 1.0.2 sent them (seen live, 2026-12-12), wording and history left out: it writes OSC 7501 itself.
    [InlineData("hermes", "on_session_start", """{"hook_event_name":"on_session_start","session_id":"s","extra":{"model":"m","platform":"cli"}}""", null, null)]
    [InlineData("hermes", "pre_llm_call", """{"hook_event_name":"pre_llm_call","session_id":"s","extra":{"is_first_turn":true}}""", null, null)]
    [InlineData("hermes", "post_api_request", """{"hook_event_name":"post_api_request","session_id":"s","extra":{"finish_reason":"stop"}}""", null, null)]
    [InlineData("hermes", "on_session_end", """{"hook_event_name":"on_session_end","session_id":"s","extra":{"completed":true,"interrupted":false}}""", null, null)]
    public void Each_dialect_reports_its_agents_state(string agent, string @event, string json, string? state, string? kind)
    {
        var result = Reporter.Adapters[agent].Read(Call.Of(@event, json), new AgentRecord(), new FakeFiles());
        Assert.Equal((state, kind, "s"), (result.State, result.Kind, result.Record.Session));
    }

    [Theory]
    // As Cline 3.0.76 sent them (seen live, 2026-12-12), its words and folders left out.
    [InlineData("TaskStart", """{"taskId":"conv_1797083047214_tip0byo","sessionContext":{"rootSessionId":"1797083029470_4eeqf"},"hookName":"agent_start","taskStart":{"taskMetadata":{}}}""", "working")]
    [InlineData("TaskComplete", """{"taskId":"conv_1797083047214_tip0byo","sessionContext":{"rootSessionId":"1797083029470_4eeqf"},"hookName":"agent_end","iteration":1,"turn":{"status":"completed"},"taskComplete":{"taskMetadata":{}}}""", "done")]
    public void Cline_reports_its_turns_under_the_session_its_id_resumes(string @event, string json, string state)
    {
        var cline = Reporter.Adapters["cline"];
        var result = cline.Read(Call.Of(@event, json), new AgentRecord(), new FakeFiles());
        Assert.Equal((state, "1797083029470_4eeqf"), (result.State, result.Record.Session));
        Assert.Equal(@event == "TaskComplete", cline.EndsTurn(Call.Of(@event, json)));
        Assert.Equal(@event == "TaskStart", cline.StartsTurn(Call.Of(@event, json)));
    }

    const string ReasonixSession = "20261212-150158.198893509-gemini-3.5-flash-lite";

    [Theory]
    // As Reasonix 2.61.0 sent them (seen live, 2026-12-12), its words left out; the rest as its source gives them.
    [InlineData("SessionStart", """{"event":"SessionStart","cwd":"/w","source":"startup"}""", "idle", null)]
    [InlineData("UserPromptSubmit", """{"event":"UserPromptSubmit","cwd":"/w","turn":2}""", "working", null)]
    [InlineData("Stop", """{"event":"Stop","cwd":"/w","turn":2}""", "done", null)]
    [InlineData("StopFailure", """{"event":"StopFailure","cwd":"/w"}""", "done", null)]
    [InlineData("Notification", """{"event":"Notification","cwd":"/w"}""", "blocked", "permission")]
    [InlineData("PermissionRequest", """{"event":"PermissionRequest","cwd":"/w"}""", "blocked", "permission")]
    [InlineData("PostToolUse", """{"event":"PostToolUse","cwd":"/w","toolName":"bash"}""", "working", null)]
    [InlineData("SessionEnd", """{"event":"SessionEnd","cwd":"/w","reason":"other"}""", null, null)]
    public void Reasonix_reports_its_state_under_the_session_its_resume_takes(string @event, string json, string? state, string? kind)
    {
        var call = Call.Of(@event, json.Replace("\"cwd\"", $"\"sessionId\":\"{ReasonixSession}\",\"cwd\"", StringComparison.Ordinal));
        var reasonix = Reporter.Adapters["reasonix"];
        var result = reasonix.Read(call, new AgentRecord(), new FakeFiles());
        Assert.Equal((state, kind, ReasonixSession), (result.State, result.Kind, result.Record.Session));
        Assert.Equal(@event is "Stop" or "StopFailure", reasonix.EndsTurn(call));
        Assert.Equal(@event == "UserPromptSubmit", reasonix.StartsTurn(call));
    }

    [Theory]
    [InlineData("UserPromptSubmit")]
    [InlineData("Stop")]
    public void A_reasonix_planners_or_subagents_call_changes_nothing(string @event)
    {
        var reasonix = Reporter.Adapters["reasonix"];
        var call = Call.Of(@event, $$"""{"event":"{{@event}}","sessionId":"{{ReasonixSession}}:planner","turn":1}""");
        var previous = new AgentRecord { Agent = "reasonix", Session = ReasonixSession, Turns = 3 };

        Assert.Equal(new AdapterResult(previous), reasonix.Read(call, previous, new FakeFiles()));
        Assert.Null(reasonix.Session(call));
        Assert.False(reasonix.EndsTurn(call));
        Assert.False(reasonix.StartsTurn(call));
    }

    const string AntigravityConversation = "e31d9f94-a012-4064-863f-c62999e0bc0b";

    [Theory]
    // As Antigravity CLI 1.5.29 sent them (seen live, 2026-12-12), its words and paths left out.
    [InlineData("SessionStart", """{"hookEventName":"SessionStart","modelName":"gemini-3.6-flash-low","cwd":"/w"}""", false, false)]
    [InlineData("PreInvocation", """{"hookEventName":"PreInvocation","invocationNum":0,"initialNumSteps":1,"modelName":"gemini-3.6-flash-low"}""", true, false)]
    [InlineData("PreInvocation", """{"hookEventName":"PreInvocation","initialNumSteps":1,"modelName":"gemini-3.6-flash-low"}""", true, false)]
    [InlineData("PreInvocation", """{"hookEventName":"PreInvocation","invocationNum":2,"modelName":"gemini-3.6-flash-low"}""", false, false)]
    [InlineData("Stop", """{"hookEventName":"Stop","terminationReason":"NO_TOOL_CALL","fullyIdle":true,"modelName":"gemini-3.6-flash-low"}""", false, true)]
    public void Antigravity_reports_its_session_and_turns_and_leaves_its_state_to_itself(string @event, string json, bool starts, bool ends)
    {
        var call = Call.Of(@event, json.Replace("{\"hookEventName\"", $"{{\"conversationId\":\"{AntigravityConversation}\",\"rootConversationId\":\"{AntigravityConversation}\",\"hookEventName\"", StringComparison.Ordinal));
        var agy = Reporter.Adapters["antigravity"];
        var result = agy.Read(call, new AgentRecord(), new FakeFiles());
        Assert.Equal(((string?)null, (string?)null, AntigravityConversation, "gemini-3.6-flash-low"), (result.State, result.Kind, result.Record.Session, result.Record.Model));
        Assert.Equal((starts, ends), (agy.StartsTurn(call), agy.EndsTurn(call)));
    }

    [Fact]
    public void An_antigravity_sub_conversations_call_changes_nothing()
    {
        var agy = Reporter.Adapters["antigravity"];
        var call = Call.Of("Stop", $$$"""{"conversationId":"0b1c2d3e-4f5a-4b7c-8d9e-0f1a2b3c4d5e","rootConversationId":"{{{AntigravityConversation}}}","hookEventName":"Stop"}""");
        var previous = new AgentRecord { Agent = "antigravity", Session = AntigravityConversation, Turns = 2 };

        Assert.Equal(new AdapterResult(previous), agy.Read(call, previous, new FakeFiles()));
        Assert.False(agy.EndsTurn(call));
    }

    [Fact]
    public void A_junie_turn_the_provider_failed_ends_and_a_rate_limit_is_dated()
    {
        var junie = Reporter.Adapters["junie"];
        var failed = Call.Of("StopFailure", """{"hook_event_name":"StopFailure","session_id":"s","error":"rate_limit"}""");
        Assert.True(junie.EndsTurn(failed));
        Assert.Contains("StopFailure", junie.TurnEnds);
        Assert.Equal(failed.Now, junie.Read(failed, new AgentRecord(), new FakeFiles()).Record.RateLimitedAt);
        // Another failure ends the turn without saying rate limited; a later prompt clears it.
        var other = Call.Of("StopFailure", """{"session_id":"s","error":"server_error"}""");
        Assert.Null(junie.Read(other, new AgentRecord(), new FakeFiles()).Record.RateLimitedAt);
        Assert.False(Reporter.Adapters["kiro"].EndsTurn(failed));
    }

    [Fact]
    public void The_context_is_read_where_each_agent_says_it()
    {
        Assert.Equal(13000, Call.Read(Reporter.Adapters["kimi"], "Stop",
            """{"session_id":"s","usage":{"inputOther":12000,"inputCacheRead":900,"inputCacheCreation":100,"output":106}}""").Ctx!.Used);
        Assert.Equal(11192, Call.Read(Reporter.Adapters["vibe"], "post_llm",
            """{"session_id":"s","usage":{"input_tokens":11192,"output_tokens":3}}""").Ctx!.Used);
        var hermes = Call.Read(Reporter.Adapters["hermes"], "post_api_request",
            """{"session_id":"s","extra":{"model":"gemini-3.5-flash-lite","usage":{"input_tokens":11288,"output_tokens":41},"context_length":1048576}}""");
        Assert.Equal((11288L, 1048576L, "gemini-3.5-flash-lite"), (hermes.Ctx!.Used, hermes.Ctx.Size, hermes.Model));
        var cursor = Call.Read(Reporter.Adapters["cursor"], "stop", """{"session_id":"s","model":"default","input_tokens":9733}""");
        Assert.Equal(9733, cursor.Ctx!.Used);
        Assert.Null(cursor.Model); // "default" names none
    }
}

public class OpenCodeAdapterTests
{
    [Theory]
    [InlineData("session.status", """{"type":"session.status","properties":{"sessionID":"o-1","status":{"type":"busy"}}}""", "working", null)]
    [InlineData("session.status", """{"type":"session.status","properties":{"sessionID":"o-1","status":{"type":"idle"}}}""", "done", null)]
    [InlineData("session.idle", """{"type":"session.idle","properties":{"sessionID":"o-1"}}""", "done", null)]
    [InlineData("permission.asked", """{"type":"permission.asked","properties":{"sessionID":"o-1"}}""", "blocked", "permission")]
    [InlineData("permission.replied", """{"type":"permission.replied","properties":{"sessionID":"o-1"}}""", "working", null)]
    [InlineData("message.part.delta", """{"type":"message.part.delta","properties":{"sessionID":"o-1"}}""", null, null)]
    [InlineData("peguwire.start", "{}", "idle", null)] // the plugin loaded: OpenCode is up, waiting for the person
    public void Events_report_the_state_it_does_not(string @event, string json, string? state, string? kind)
    {
        var result = new OpenCodeAdapter().Read(Call.Of(@event, json), new AgentRecord(), new FakeFiles());
        Assert.Equal(state, result.State);
        Assert.Equal(kind, result.Kind);
    }

    [Fact]
    public void Session_updated_gives_tokens_and_cost()
    {
        var r = Call.Read(new OpenCodeAdapter(), "session.updated",
            """{"type":"session.updated","properties":{"info":{"id":"o-1","title":"private title","cost":0.42,"tokens":{"input":100,"output":20,"reasoning":5,"cache":{"read":300,"write":40}}}}}""");
        Assert.Equal("o-1", r.Session);
        Assert.Equal(new TokenCounts(100, 20, 300, 40), r.Tokens);
        Assert.Equal(0.42, r.Cost);
    }

    [Fact]
    public void An_assistant_message_gives_the_model_and_the_context_in_use()
    {
        var r = Call.Read(new OpenCodeAdapter(), "message.updated",
            """{"type":"message.updated","properties":{"info":{"sessionID":"o-1","role":"assistant","modelID":"big-pickle","tokens":{"input":100,"output":20,"cache":{"read":300,"write":40}}}}}""");
        Assert.Equal("big-pickle", r.Model);
        Assert.Equal(440, r.Ctx!.Used);

        var user = Call.Read(new OpenCodeAdapter(), "message.updated",
            """{"type":"message.updated","properties":{"info":{"sessionID":"o-1","role":"user","modelID":"other","tokens":{"input":1}}}}""");
        Assert.Null(user.Model);
    }

    [Fact]
    public void Kilo_is_read_as_opencode_under_its_own_name()
    {
        Assert.Equal("kilo", Reporter.Adapters["kilo"].Agent);
        Assert.Equal("opencode", Reporter.Adapters["opencode"].Agent);
        // As Kilo 7.8.40 sent it (seen live, 2026-12-12), its own fields aside.
        var r = Call.Read(Reporter.Adapters["kilo"], "session.status",
            """{"type":"session.status","properties":{"sessionID":"ses_d963e2d5bffezWPRjjnZQdNYyz","status":{"type":"busy"}}}""");
        Assert.Equal("ses_d963e2d5bffezWPRjjnZQdNYyz", r.Session);
    }
}

public class CopilotAdapterTests
{
    const string Events = "/home/dev/.copilot/session-state/a1b2-c3/events.jsonl";

    [Fact]
    public void The_sessions_events_give_model_prompt_tokens_and_premium_requests()
    {
        var files = new FakeFiles();
        files.Files[Events] =
        [
            """{"type":"session.usage_record","data":{"usage":{"model":"old","inputTokens":1}}}""",
            """{"type":"session.usage_record","data":{"usage":{"model":"gpt-6-luna","inputTokens":16394,"outputTokens":90,"cost":1.0}}}""",
            """{"type":"session.usage_checkpoint","data":{"totalNanoAiu":85091000,"totalPremiumRequests":2}}""",
        ];

        var r = Call.Read(new CopilotAdapter(), "agentStop", """{"sessionId":"a1b2-c3","timestamp":1,"cwd":"/tmp"}""", files: files);

        Assert.Equal("a1b2-c3", r.Session);
        Assert.Equal("gpt-6-luna", r.Model);
        Assert.Equal(16394, r.Ctx!.Used);
        Assert.Equal(2, r.Premium);
    }

    [Fact]
    public void COPILOT_HOME_moves_the_folder()
    {
        var files = new FakeFiles();
        files.Vars["COPILOT_HOME"] = "/elsewhere";
        Call.Read(new CopilotAdapter(), "agentStop", """{"sessionId":"a1b2-c3"}""", files: files);
        Assert.All(files.Read, p => Assert.StartsWith("/elsewhere", p.Replace('\\', '/')));
    }

    [Theory]
    [InlineData("../../etc")]
    [InlineData("a/b")]
    [InlineData("")]
    public void A_session_id_that_is_not_an_id_reads_no_file(string id)
    {
        var files = new FakeFiles();
        Call.Read(new CopilotAdapter(), "agentStop", $$"""{"sessionId":"{{id}}"}""", files: files);
        Assert.Empty(files.Read);
    }

    [Fact]
    public void PreCompact_counts_a_compaction()
    {
        Assert.Equal(1, Call.Read(new CopilotAdapter(), "preCompact", """{"sessionId":"a1b2-c3","trigger":"auto"}""").Compactions);
    }
}
