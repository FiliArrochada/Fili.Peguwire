namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// Codex: hooks (and <c>notify</c>) give the session and model; the context window, tokens and the
/// account's limits come from the last <c>token_count</c> event in the session's rollout file, whose
/// path every hook gives as <c>transcript_path</c>. That file's shape is not documented: anything
/// unexpected leaves the fields as they were. Codex reports its own state through OSC 7501.
/// </summary>
internal sealed class CodexAdapter : IAgentAdapter
{
    public string Agent => "codex";

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["Stop", "agent-turn-complete"], StringComparer.Ordinal);

    public string? Session(ReportInput input) =>
        Json.Str(input.Json, "session_id") ?? Json.Str(input.Json, "thread-id");

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var j = input.Json;
        var r = previous with
        {
            Session = Session(input) ?? previous.Session,
            Model = Json.Str(j, "model") ?? previous.Model,
        };

        if (input.Event == "PreCompact")
            r = r with { Compactions = r.Compactions + 1, LastCompact = input.Now };

        var transcript = Json.Str(j, "transcript_path");
        if (transcript is not null && Json.Parse(files.LastLine(transcript, "\"token_count\"")) is { } line
            && Json.Str(line, "payload.type") == "token_count")
        {
            var size = Json.Long(line, "payload.info.model_context_window");
            var used = Json.Long(line, "payload.info.last_token_usage.total_tokens");
            if (size is not null || used is not null)
                r = r with
                {
                    Ctx = new ContextUse(used, size, Json.Percent(used, size))
                    {
                        CacheRead = Json.Long(line, "payload.info.last_token_usage.cached_input_tokens"),
                    },
                };

            if (Json.IsObject(line, "payload.info.total_token_usage"))
                r = r with
                {
                    Tokens = new TokenCounts(
                        Json.Long(line, "payload.info.total_token_usage.input_tokens"),
                        Json.Long(line, "payload.info.total_token_usage.output_tokens"),
                        Json.Long(line, "payload.info.total_token_usage.cached_input_tokens"),
                        Json.Long(line, "payload.info.total_token_usage.cache_write_input_tokens")),
                };

            if (Json.IsObject(line, "payload.rate_limits"))
            {
                var limits = new List<UsageLimit>();
                foreach (var key in new[] { "primary", "secondary" })
                {
                    var pct = Json.Num(line, $"payload.rate_limits.{key}.used_percent");
                    var minutes = Json.Long(line, $"payload.rate_limits.{key}.window_minutes");
                    if (pct is null || minutes is not > 0) continue;
                    limits.Add(new UsageLimit(Json.WindowName((int)minutes), (int)minutes, pct,
                        Json.EpochMs(Json.Num(line, $"payload.rate_limits.{key}.resets_at"))));
                }
                r = r with
                {
                    Limits = limits.Count > 0 ? limits : null,
                    RateLimitedAt = Json.Str(line, "payload.rate_limits.rate_limit_reached_type") is null
                        ? null
                        : previous.RateLimitedAt ?? input.Now,
                };
            }
        }

        return new AdapterResult(r);
    }
}
