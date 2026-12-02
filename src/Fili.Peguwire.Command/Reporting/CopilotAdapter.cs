using System.Text.RegularExpressions;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// GitHub Copilot CLI: its hooks carry no event name and no usage, so the hook passes the event as an
/// argument, and the model, the prompt's tokens and premium requests come from the session's
/// <c>events.jsonl</c> under <c>~/.copilot/session-state/&lt;sessionId&gt;/</c>. It reports its own
/// state through OSC 7501.
/// </summary>
internal sealed partial class CopilotAdapter : IAgentAdapter
{
    public string Agent => "copilot";

    /// <summary>
    /// Only <c>agentStop</c>: a session that ends after a turn says <c>agentStop</c> then <c>sessionEnd</c>,
    /// and counting both counted its last turn twice (design 22d). <c>sessionEnd</c> still reads the usage.
    /// </summary>
    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["agentStop"], StringComparer.Ordinal);

    public string? Session(ReportInput input) => Json.Str(input.Json, "sessionId");

    public bool StartsTurn(ReportInput input) => input.Event == "userPromptSubmitted";

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var session = Session(input);
        var r = previous with { Session = session ?? previous.Session };

        if (input.Event == "preCompact")
            r = r with { Compactions = r.Compactions + 1, LastCompact = input.Now };

        // The id becomes part of a path: only an id's own characters.
        if (session is null || !SafeId().IsMatch(session))
            return new AdapterResult(r);

        var home = files.Env("COPILOT_HOME") ?? Path.Combine(files.Home, ".copilot");
        var events = Path.Combine(home, "session-state", session, "events.jsonl");

        if (Json.Parse(files.LastLine(events, "\"session.usage_record\"")) is { } usage)
        {
            r = r with { Model = Json.Str(usage, "data.usage.model") ?? r.Model };
            var used = Json.Long(usage, "data.usage.inputTokens");
            if (used is not null)
                r = r with { Ctx = new ContextUse(used, r.Ctx?.Size, Json.Percent(used, r.Ctx?.Size)) };
        }
        if (Json.Parse(files.LastLine(events, "\"session.usage_checkpoint\"")) is { } checkpoint)
            r = r with { Premium = Json.Num(checkpoint, "data.totalPremiumRequests") ?? r.Premium };

        return new AdapterResult(r);
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex SafeId();
}
