namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// OpenCode has no hooks; a plugin passes its bus events (<c>{type, properties}</c>), only those of
/// the session the person works in (not a subagent's). It reports no state of its own, so the
/// events report it: <c>session.status</c> busy working / idle done, <c>permission.asked</c> blocked.
/// Tokens and cost come from <c>session.updated</c>, the model and the context in use from the
/// assistant's <c>message.updated</c>.
/// </summary>
internal sealed class OpenCodeAdapter : IAgentAdapter
{
    public string Agent => "opencode";

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["session.idle"], StringComparer.Ordinal);

    /// <summary>
    /// The only events the plugin passes on: OpenCode raises hundreds of others (every streamed part,
    /// every plugin loaded), and starting the command for each would hold OpenCode up (seen live).
    /// </summary>
    public static readonly IReadOnlyList<string> Events =
        ["session.status", "session.idle", "permission.asked", "permission.replied", "session.compacted", "session.updated", "message.updated"];

    public string? Session(ReportInput input) =>
        Json.Str(input.Json, "properties.sessionID")
        ?? (input.Event == "session.updated" ? Json.Str(input.Json, "properties.info.id") : null)
        ?? Json.Str(input.Json, "properties.info.sessionID");

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var j = input.Json;
        var r = previous with { Session = Session(input) ?? previous.Session };

        switch (input.Event)
        {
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
                        r = r with { Ctx = new ContextUse(used, r.Ctx?.Size, Json.Percent(used, r.Ctx?.Size)) };
                }
                return new AdapterResult(r);
            default:
                return new AdapterResult(r);
        }
    }
}
