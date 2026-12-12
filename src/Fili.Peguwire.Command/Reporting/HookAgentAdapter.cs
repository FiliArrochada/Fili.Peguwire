namespace Fili.Peguwire.Command.Reporting;

/// <summary>How an agent's hooks name their events and fields (each seen live, 2026-12-12).</summary>
internal enum HookDialect
{
    /// <summary>Claude Code's names and <c>session_id</c>: Qwen Code, Droid, Grok Build, Kimi Code.</summary>
    Claude,
    /// <summary>Mistral Vibe's <c>hooks.toml</c> types: <c>session_start</c>, <c>pre_agent</c>, <c>post_agent</c>, <c>notification</c>.</summary>
    Vibe,
    /// <summary>Cursor CLI's <c>hooks.json</c> steps: <c>sessionStart</c>, <c>beforeSubmitPrompt</c>, <c>stop</c>.</summary>
    Cursor,
    /// <summary>Kiro CLI's v1 hook files: Claude's names, <c>PermissionRequest</c> for a permission asked.</summary>
    Kiro,
    /// <summary>Junie's <c>config.json</c> hooks: Kiro's states, and <c>StopFailure</c> ends a turn the provider failed.</summary>
    Junie,
    /// <summary>
    /// Hermes Agent's shell hooks (<c>config.yaml</c>): <c>on_session_start</c>, <c>pre_llm_call</c> as a turn
    /// begins, <c>post_api_request</c> with each request's usage, <c>on_session_end</c> as a turn ends; what
    /// they say beyond the session is under <c>extra</c>.
    /// </summary>
    Hermes,
    /// <summary>
    /// Cline's hook programs, one per event: <c>TaskStart</c> as each turn begins, <c>TaskComplete</c> as it
    /// ends (<c>turn.status</c>); the session is <c>sessionContext.rootSessionId</c>, the one <c>--id</c> resumes.
    /// </summary>
    Cline,
    /// <summary>
    /// Reasonix's <c>settings.json</c> hooks: Claude's event names, the session as <c>sessionId</c>, a
    /// planner's or subagent's as <c>&lt;id&gt;:&lt;role&gt;</c> (not read), <c>Notification</c> for an approval waiting.
    /// </summary>
    Reasonix,
    /// <summary>
    /// Antigravity CLI's <c>hooks.json</c>: <c>SessionStart</c>, <c>PreInvocation</c> before each model call
    /// (<c>invocationNum</c> 0 begins a turn), <c>Stop</c>; the session is <c>conversationId</c>, a
    /// sub-conversation's differs from <c>rootConversationId</c> (not read). It writes OSC 7501 itself.
    /// </summary>
    Antigravity,
}

/// <summary>
/// An agent that reports no state of its own, so its hooks report it: a session's start idle, a prompt
/// going in working, the turn's end done, a permission asked blocked; all carry the session as
/// <c>session_id</c>. Compactions and failed calls come from the events that say them. The model and
/// the context in use are read where each agent puts them.
/// </summary>
internal sealed class HookAgentAdapter(string agent, HookDialect dialect = HookDialect.Claude) : IAgentAdapter
{
    /// <summary>The events each dialect's setup subscribes to; each one that fires is read here.</summary>
    public static IReadOnlyList<string> EventsOf(HookDialect dialect) => dialect switch
    {
        HookDialect.Vibe => ["session_start", "pre_agent", "post_llm", "post_agent", "notification", "post_tool"],
        HookDialect.Cursor => ["sessionStart", "beforeSubmitPrompt", "afterAgentResponse", "stop", "preCompact", "postToolUseFailure"],
        HookDialect.Kiro => ["SessionStart", "UserPromptSubmit", "Stop", "PreCompact", "PermissionRequest", "PostToolUse"],
        HookDialect.Junie => ["SessionStart", "UserPromptSubmit", "Stop", "StopFailure", "PermissionRequest", "PostToolUse"],
        HookDialect.Cline => ["TaskStart", "TaskComplete"],
        HookDialect.Antigravity => ["SessionStart", "PreInvocation", "Stop"],
        HookDialect.Reasonix => ["SessionStart", "UserPromptSubmit", "Stop", "StopFailure", "Notification", "PermissionRequest", "PostToolUse", "PreCompact"],
        HookDialect.Hermes => ["on_session_start", "pre_llm_call", "post_api_request", "on_session_end"],
        _ => ["SessionStart", "UserPromptSubmit", "Stop", "Notification", "PreCompact", "PostToolUseFailure"],
    };

    /// <summary>The Claude dialect's events (Qwen Code, Droid, Grok, Kimi).</summary>
    public static readonly IReadOnlyList<string> Events = EventsOf(HookDialect.Claude);

    public string Agent => agent;

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(
        dialect is HookDialect.Junie or HookDialect.Reasonix ? [Stop(dialect), "StopFailure"] : [Stop(dialect)], StringComparer.Ordinal);

    static string Stop(HookDialect dialect) => dialect switch
    {
        HookDialect.Vibe => "post_agent",
        HookDialect.Cursor => "stop",
        // Once per turn, completed, failed or interrupted (each says which); the session goes on.
        HookDialect.Hermes => "on_session_end",
        HookDialect.Cline => "TaskComplete",
        _ => "Stop",
    };

    public string? Session(ReportInput input) =>
        Role(input) ? null : Json.Str(input.Json, dialect switch
        {
            HookDialect.Cline => "sessionContext.rootSessionId",
            HookDialect.Reasonix => "sessionId",
            HookDialect.Antigravity => "conversationId",
            _ => "session_id",
        });

    /// <summary>A call from a Reasonix planner's or subagent's session (<c>&lt;id&gt;:&lt;role&gt;</c>): not the person's session, so not read.</summary>
    bool Role(ReportInput input) => dialect switch
    {
        HookDialect.Reasonix => Json.Str(input.Json, "sessionId") is { } id && id.Contains(':', StringComparison.Ordinal),
        // A sub-conversation's call (an agent it started): its root is the person's session.
        HookDialect.Antigravity => Json.Str(input.Json, "rootConversationId") is { } root && root != Json.Str(input.Json, "conversationId"),
        _ => false,
    };

    /// <summary>Hermes runs its hooks in its gateway, Cline in its hub: each serves every client it has (seen live, 2026-12-12).</summary>
    public bool Shared => dialect is HookDialect.Hermes or HookDialect.Cline;

    public string? ClientFolder(ReportInput input) =>
        dialect == HookDialect.Cline ? Json.Str(input.Json, "workspaceInfo.rootPath") : null;

    /// <summary>A stop another hook blocked is the same turn going on, as with Claude.</summary>
    public bool EndsTurn(ReportInput input) => !Role(input) && (
        input.Event == Stop(dialect) && Json.Bool(input.Json, "stop_hook_active") != true
        || dialect is HookDialect.Junie or HookDialect.Reasonix && input.Event == "StopFailure");

    public bool StartsTurn(ReportInput input) => !Role(input) && input.Event == dialect switch
    {
        // Before every model call; the turn's first is number 0 (protojson leaves a zero out).
        HookDialect.Antigravity when (Json.Long(input.Json, "invocationNum") ?? 0) != 0 => null,
        HookDialect.Antigravity => "PreInvocation",
        HookDialect.Vibe => "pre_agent",
        HookDialect.Cursor => "beforeSubmitPrompt",
        HookDialect.Hermes => "pre_llm_call",
        HookDialect.Cline => "TaskStart",
        _ => "UserPromptSubmit",
    };

    public string? FailedCall(ReportInput input) => dialect switch
    {
        HookDialect.Vibe => input.Event == "post_tool" && Json.Str(input.Json, "tool_status") == "failure"
            ? Json.Call(input.Json, "tool_name", "tool_input", "description") : null,
        HookDialect.Cursor => input.Event == "postToolUseFailure" && Json.Bool(input.Json, "is_interrupt") != true
            ? Json.Call(input.Json, "tool_name", "tool_input", "description") : null,
        _ => input.Event == "PostToolUseFailure" && Json.Bool(input.Json, "is_interrupt") != true
            ? Json.Call(input.Json, "tool_name", "tool_input", "description") : null,
    };

    /// <summary>Hermes and Antigravity write OSC 7501 themselves: their record is reported, their state never written twice.</summary>
    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files) =>
        Role(input) ? new AdapterResult(previous)
        : dialect is HookDialect.Hermes or HookDialect.Antigravity ? Records(input, previous) with { State = null, Kind = null }
        : Records(input, previous);

    AdapterResult Records(ReportInput input, AgentRecord previous)
    {
        var j = input.Json;
        var r = previous with
        {
            Session = Session(input) ?? previous.Session,
            // Cursor's own "default" names no model.
            Model = (Json.Str(j, "model") ?? Json.Str(j, "extra.model") ?? Json.Str(j, "modelName")) is { } model && model != "default" ? model : previous.Model,
        };
        if (Used(j) is { } used)
        {
            var size = Json.Long(j, "context_limit") ?? Json.Long(j, "extra.context_length") ?? r.Ctx?.Size;
            r = r with { Ctx = new ContextUse(used, size, Json.Percent(used, size)) };
        }

        if (StartsTurn(input))
            return new AdapterResult(r with { RateLimitedAt = null }, "working");
        if (input.Event == Stop(dialect))
            return new AdapterResult(r, EndsTurn(input) ? "done" : null);
        return (dialect, input.Event) switch
        {
            (HookDialect.Claude or HookDialect.Kiro or HookDialect.Junie or HookDialect.Reasonix, "SessionStart") or (HookDialect.Hermes, "on_session_start") or (HookDialect.Vibe, "session_start") or (HookDialect.Cursor, "sessionStart")
                => new AdapterResult(r with { RateLimitedAt = null }, "idle"),
            (HookDialect.Claude, "Notification") when Json.Str(j, "notification_type") == "permission_prompt"
                => new AdapterResult(r, "blocked", "permission"),
            (HookDialect.Vibe, "notification") when Json.Str(j, "notification_type") == "approval_requested"
                => new AdapterResult(r, "blocked", "permission"),
            (HookDialect.Vibe, "notification") when Json.Str(j, "notification_type") == "question_asked"
                => new AdapterResult(r, "blocked", "question"),
            (HookDialect.Kiro or HookDialect.Junie or HookDialect.Reasonix, "PermissionRequest") => new AdapterResult(r, "blocked", "permission"),
            // Reasonix notifies only of an approval waiting (its source, internal/hook).
            (HookDialect.Reasonix, "Notification") => new AdapterResult(r, "blocked", "permission"),
            // A tool ran: whatever permission it waited for was given.
            (HookDialect.Kiro or HookDialect.Junie or HookDialect.Reasonix, "PostToolUse") => new AdapterResult(r, "working"),
            // The provider failed the turn (Junie's error names, as Claude's): it is over, waiting for the person.
            (HookDialect.Junie or HookDialect.Reasonix, "StopFailure") => new AdapterResult(
                Json.Str(j, "error") == "rate_limit" ? r with { RateLimitedAt = input.Now } : r, "done"),
            (HookDialect.Claude or HookDialect.Kiro or HookDialect.Reasonix, "PreCompact") or (HookDialect.Cursor, "preCompact")
                => new AdapterResult(r with { Compactions = r.Compactions + 1, LastCompact = input.Now }),
            _ => new AdapterResult(r),
        };
    }

    /// <summary>
    /// The context in use, where the agent says it: Qwen's <c>input_tokens</c> (with <c>context_limit</c>),
    /// Cursor's <c>input_tokens</c>, Vibe's <c>usage.input_tokens</c>, Kimi's <c>usage</c> split in three,
    /// Hermes' <c>extra.usage.input_tokens</c> (with <c>extra.context_length</c>).
    /// </summary>
    static long? Used(System.Text.Json.JsonElement j)
    {
        if (Json.Long(j, "input_tokens") is { } input)
            return input;
        if (Json.Long(j, "usage.input_tokens") is { } vibe)
            return vibe;
        if (Json.Long(j, "extra.usage.input_tokens") is { } hermes)
            return hermes;
        if (Json.Long(j, "usage.inputOther") is { } other)
            return other + (Json.Long(j, "usage.inputCacheRead") ?? 0) + (Json.Long(j, "usage.inputCacheCreation") ?? 0);
        return null;
    }
}
