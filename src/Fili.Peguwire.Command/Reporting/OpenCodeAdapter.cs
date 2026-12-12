namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// OpenCode has no hooks; a plugin passes its bus events (<c>{type, properties}</c>), only those of
/// the session the person works in (not a subagent's). It reports no state of its own, so the
/// events report it: <c>session.status</c> busy working / idle done, <c>permission.asked</c> blocked.
/// Tokens and cost come from <c>session.updated</c>, the model and the context in use from the
/// assistant's <c>message.updated</c>. Kilo CLI, made from OpenCode, raises the same events with the
/// same fields and ids (seen live, 7.8.40, 2026-12-12): it is this adapter under its own name.
/// </summary>
internal sealed class OpenCodeAdapter(string agent = "opencode") : IAgentAdapter
{
    public string Agent => agent;

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["session.idle"], StringComparer.Ordinal);

    /// <summary>
    /// The only events the plugin passes on: OpenCode raises hundreds of others (every streamed part,
    /// every plugin loaded), and starting the command for each would hold OpenCode up (seen live).
    /// </summary>
    public static readonly IReadOnlyList<string> Events =
        ["session.status", "session.idle", "permission.asked", "permission.replied", "session.compacted", "session.updated", "message.updated"];

    /// <summary>
    /// What the plugin reports once as OpenCode loads it: no event of OpenCode's own says it is up (seen
    /// 2026-11-30, 1.19: only plugin and catalog events at start), and Start fresh waits for "idle" before
    /// asking a fresh one to read its handoff. Not an OpenCode event name; frozen once published.
    /// </summary>
    public const string Started = "peguwire.start";

    public string? Session(ReportInput input) =>
        Json.Str(input.Json, "properties.sessionID")
        ?? (input.Event == "session.updated" ? Json.Str(input.Json, "properties.info.id") : null)
        ?? Json.Str(input.Json, "properties.info.sessionID");

    /// <summary>Busy is said again through a turn (and on a retry); the reporter keeps only the first since the last turn's end.</summary>
    public bool StartsTurn(ReportInput input) =>
        input.Event == "session.status" && Json.Str(input.Json, "properties.status.type") == "busy";

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var j = input.Json;
        var r = previous with { Session = Session(input) ?? previous.Session };

        switch (input.Event)
        {
            case Started:
                return new AdapterResult(r, "idle");
            case "session.status":
                return Json.Str(j, "properties.status.type") switch
                {
                    "busy" or "retry" => new AdapterResult(r, "working"),
                    "idle" => new AdapterResult(r, "done"),
                    _ => new AdapterResult(r),
                };
            case "session.idle":
                return new AdapterResult(r, "done");
            case "permission.asked":
                return new AdapterResult(r, "blocked", "permission");
            case "permission.replied":
                return new AdapterResult(r, "working");
            case "session.compacted":
                return new AdapterResult(r with { Compactions = r.Compactions + 1, LastCompact = input.Now });
            case "session.updated":
                if (Json.IsObject(j, "properties.info.tokens"))
                    r = r with
                    {
                        Tokens = new TokenCounts(
                            Json.Long(j, "properties.info.tokens.input"),
                            Json.Long(j, "properties.info.tokens.output"),
                            Json.Long(j, "properties.info.tokens.cache.read"),
                            Json.Long(j, "properties.info.tokens.cache.write")),
                    };
                return new AdapterResult(r with { Cost = Json.Num(j, "properties.info.cost") ?? r.Cost });
            case "message.updated" when Json.Str(j, "properties.info.role") == "assistant":
                r = r with { Model = Json.Str(j, "properties.info.modelID") ?? r.Model };
                if (Json.IsObject(j, "properties.info.tokens"))
                {
                    var used = (Json.Long(j, "properties.info.tokens.input") ?? 0)
                        + (Json.Long(j, "properties.info.tokens.cache.read") ?? 0)
                        + (Json.Long(j, "properties.info.tokens.cache.write") ?? 0);
                    if (used > 0)
                        r = r with
                        {
                            Ctx = new ContextUse(used, r.Ctx?.Size, Json.Percent(used, r.Ctx?.Size))
                            {
                                CacheRead = Json.Long(j, "properties.info.tokens.cache.read"),
                            },
                        };
                }
                return new AdapterResult(r);
            default:
                return new AdapterResult(r);
        }
    }
}
