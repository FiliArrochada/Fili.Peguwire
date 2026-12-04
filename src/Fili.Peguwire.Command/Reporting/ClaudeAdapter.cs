namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// Claude Code: its status line gives context (the last request's split), cost, the prompt cache and the
/// 5-hour and 7-day limits;
/// hooks give compactions (<c>PreCompact</c>) and a stop on a rate limit (<c>StopFailure</c>).
/// It reports its own state through OSC 7501, so none is reported for it.
/// </summary>
internal sealed class ClaudeAdapter : IAgentAdapter
{
    public string Agent => "claude";

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["Stop", "StopFailure"], StringComparer.Ordinal);

    public string? Session(ReportInput input) => Json.Str(input.Json, "session_id");

    /// <summary>
    /// A <c>Stop</c> with <c>stop_hook_active</c> is the same turn going on: another Stop hook blocked the
    /// stop and Claude carried on, so its next <c>Stop</c> is the turn's real end.
    /// </summary>
    public bool EndsTurn(ReportInput input) =>
        TurnEnds.Contains(input.Event) && !(input.Event == "Stop" && Json.Bool(input.Json, "stop_hook_active") == true);

    public bool StartsTurn(ReportInput input) => input.Event == "UserPromptSubmit";

    /// <summary>
    /// <c>PostToolUseFailure</c> fires only for a call that failed (seen with 2.1.335: a command's non-zero
    /// exit, a missing file), with <c>error</c>; one that reached Claude as an abort says <c>is_interrupt</c>.
    /// A command's <c>description</c> is Claude's own wording, new each call.
    /// </summary>
    public string? FailedCall(ReportInput input) =>
        input.Event == "PostToolUseFailure" && Json.Bool(input.Json, "is_interrupt") != true
            ? Json.Call(input.Json, "tool_name", "tool_input", "description")
            : null;

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var j = input.Json;
        var r = previous with
        {
            Session = Session(input) ?? previous.Session,
            Model = Json.Str(j, "model.id") ?? previous.Model,
        };

        switch (input.Event)
        {
            case "statusline":
                long? used = Json.IsObject(j, "context_window.current_usage")
                    ? (Json.Long(j, "context_window.current_usage.input_tokens") ?? 0)
                      + (Json.Long(j, "context_window.current_usage.cache_creation_input_tokens") ?? 0)
                      + (Json.Long(j, "context_window.current_usage.cache_read_input_tokens") ?? 0)
                    : null;
                var size = Json.Long(j, "context_window.context_window_size");
                var pct = Json.Num(j, "context_window.used_percentage");
                if (used is not null || size is not null || pct is not null)
                    r = r with
                    {
                        Ctx = new ContextUse(used, size, pct ?? Json.Percent(used, size))
                        {
                            CacheRead = Json.Long(j, "context_window.current_usage.cache_read_input_tokens"),
                            CacheWrite = Json.Long(j, "context_window.current_usage.cache_creation_input_tokens"),
                            Out = Json.Long(j, "context_window.current_usage.output_tokens"),
                            Over200k = Json.Bool(j, "exceeds_200k_tokens"),
                        },
                    };

                // Claude says no session totals: its total_input_tokens is the last request's, in Ctx above.
                // A record from an older reporter carried it as one; it goes.
                r = r with { Tokens = null };

                // Absent before the main conversation's first response: keep what was known.
                if (Json.IsObject(j, "prompt_cache"))
                    r = r with
                    {
                        Cache = new PromptCache
                        {
                            Warm = Json.Bool(j, "prompt_cache.warm"),
                            Ttl = Json.Str(j, "prompt_cache.ttl") switch { "5m" => 5, "1h" => 60, _ => null },
                            ExpiresAt = Json.EpochMs(Json.Num(j, "prompt_cache.expires_at")),
                            Requests = (int?)Json.Long(j, "prompt_cache.requests"),
                            Misses = (int?)Json.Long(j, "prompt_cache.misses"),
                            HitRatio = Json.Num(j, "prompt_cache.hit_ratio"),
                            Writes = Json.Long(j, "prompt_cache.cache_write_tokens"),
                            Recache = Json.Long(j, "prompt_cache.recache_tokens_if_cold"),
                        },
                    };

                r = r with { Cost = Json.Num(j, "cost.total_cost_usd") ?? r.Cost };
                // The turn so far (D21): its prompt's cost was kept (a new session gets a new record, so
                // this is always the same conversation's); a cost that went back says nothing of the turn.
                if (r is { Cost: { } now, TurnStartCost: { } start })
                    r = r with { TurnCost = now >= start ? now - start : null };

                // Absent before the first answer and for API-key accounts: keep what was known.
                if (Json.IsObject(j, "rate_limits"))
                {
                    var limits = new List<UsageLimit>();
                    Add(limits, j, "five_hour", 300);
                    Add(limits, j, "seven_day", 10080);
                    r = r with { Limits = limits.Count > 0 ? limits : null };
                }
                break;

            case "PreCompact":
                r = r with { Compactions = r.Compactions + 1, LastCompact = input.Now };
                break;

            case "StopFailure":
                // The matcher names the error type; the field carrying it is not documented [I].
                var error = Json.Str(j, "error_type") ?? Json.Str(j, "error.type") ?? Json.Str(j, "error");
                if (error == "rate_limit")
                    r = r with { RateLimitedAt = input.Now };
                break;

            case "UserPromptSubmit":
                // A turn begins: what it costs is counted from here (a session with no cost said yet starts at nothing).
                r = r with { RateLimitedAt = null, TurnStartCost = r.Cost ?? 0, TurnCost = 0 };
                break;

            // How the session began (and so whether its first turn is "fresh", D21) is the reporter's, the same for every agent.
            case "Stop" or "SessionStart":
                r = r with { RateLimitedAt = null };
                break;
        }

        return new AdapterResult(r);
    }

    static void Add(List<UsageLimit> limits, System.Text.Json.JsonElement j, string key, int minutes)
    {
        var pct = Json.Num(j, $"rate_limits.{key}.used_percentage");
        if (pct is null) return;
        limits.Add(new UsageLimit(Json.WindowName(minutes), minutes, pct,
            Json.EpochMs(Json.Num(j, $"rate_limits.{key}.resets_at"))));
    }
}
