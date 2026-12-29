using System.Collections.Immutable;

namespace Fili.Peguwire.Companion.Tools;

/// <summary>Peguwire's companion tools, by position in <see cref="ToolCatalog.Names"/>.</summary>
public enum ToolId
{
    Agents,
    History,
    Advice,
    UsageLimits,
    Notes,
    ProposeStart,
    ProposeAnswer,
}

/// <summary>One tool as a brain sees it: its frozen name, what it says it does, its argument schema.</summary>
public sealed record ToolSpec(ToolId Id, string Name, string Description, string InputSchema);

/// <summary>
/// The one list of Peguwire's companion tools (design 29, 08 § Tools; ADR-0029). What the bridge offers,
/// the allow-list an agent is started with and the offered-tools check all come from here, so they cannot
/// drift apart (tested). Every name, field and schema is frozen once published (05 § Names frozen): agents
/// and models learn them. No tool ends, removes, stops, writes, edits or deletes anything (FR-22, FR-31);
/// a test reads every schema for such a verb.
/// </summary>
public static class ToolCatalog
{
    /// <summary>The name the agent's MCP configuration gives Peguwire's server, so tools arrive as <c>mcp__peguwire__…</c>.</summary>
    public const string ServerName = "peguwire";

    /// <summary>The seven names, in <see cref="ToolId"/> order.</summary>
    public static readonly ImmutableArray<string> Names =
    [
        "peguwire_agents",
        "peguwire_history",
        "peguwire_advice",
        "peguwire_usage_limits",
        "peguwire_notes",
        "peguwire_propose_start",
        "peguwire_propose_answer",
    ];

    // Schemas are objects with no other fields allowed (Gemini refused an array in Stage 2; FR-34 refuses
    // unknown fields). Bounds here are the ones ToolArgs enforces.
    const string NoArgs = """{"type":"object","properties":{},"additionalProperties":false}""";

    const string AgentArg = """{"type":"object","properties":{"agent":{"type":"string","maxLength":32,"description":"Only this agent (claude, codex, gemini, opencode, copilot)."}},"additionalProperties":false}""";

    public static readonly ImmutableArray<ToolSpec> All =
    [
        new(ToolId.Agents, Names[0],
            "Read the terminals that run a coding agent, and any other that waits on the person: name, agent, reported state, progress, waiting time, usage windows, repeated failed calls, how many messages other agents left it (mailWaiting), what its agent asks of the person (asksPerson: look, link a computer, a command for the person to run, or a question to answer), and, on the lead's terminal, how many lanes, queued items and checks due the agents' board holds (board). Counts and kinds only, never anyone's words. Read only.",
            NoArgs),
        new(ToolId.History, Names[1],
            "Read past agent sessions: agent, session id, project id, when each began and finished, and its turns. Read only; the person may decline to share it.",
            """{"type":"object","properties":{"agent":{"type":"string","maxLength":32},"limit":{"type":"integer","minimum":1,"maximum":20}},"additionalProperties":false}"""),
        new(ToolId.Advice, Names[2],
            "Read Peguwire's open advice: its kind, the terminal it is about and since when. Read only.",
            NoArgs),
        new(ToolId.UsageLimits, Names[3],
            "Read each agent's usage windows: how full each is and when it resets. Read only.",
            AgentArg),
        new(ToolId.Notes, Names[4],
            "Read the person's notes that match keywords: text, source and when it was made. When none match, the newest come back marked \"matched\": false (a note may be in another language than the keywords). Read only; the person may decline to share them.",
            """{"type":"object","properties":{"keywords":{"type":"string","maxLength":200}},"additionalProperties":false}"""),
        new(ToolId.ProposeStart, Names[5],
            "Propose starting an agent on a task in a new terminal, beside an open terminal or project you read. Peguwire picks the agent from the usage limits; yours is a suggestion. Returns a plan id; nothing starts until the person confirms it.",
            """{"type":"object","properties":{"computer":{"type":"string","maxLength":128},"terminal":{"type":"string","maxLength":128},"project":{"type":"string","maxLength":128},"agent":{"type":"string","maxLength":32},"task":{"type":"string","maxLength":500}},"required":["computer","task"],"additionalProperties":false}"""),
        new(ToolId.ProposeAnswer, Names[6],
            "Suggest a reply to one terminal that needs the person. The terminal is shown to them with your suggestion beside it, and they answer it there themselves; nothing is ever typed for them. The terminal is its id from peguwire_agents, or the name shown for it. Returns a plan id.",
            """{"type":"object","properties":{"computer":{"type":"string","maxLength":128},"terminal":{"type":"string","maxLength":128},"text":{"type":"string","maxLength":500}},"required":["terminal","text"],"additionalProperties":false}"""),
    ];

    public static ToolSpec Of(ToolId id) => All[(int)id];

    public static bool TryFind(string? name, out ToolId id)
    {
        var i = name is null ? -1 : Names.IndexOf(name);
        id = (ToolId)Math.Max(i, 0);
        return i >= 0;
    }

    public static bool Proposes(ToolId id) => id is ToolId.ProposeStart or ToolId.ProposeAnswer;

    /// <summary>How an agent names a tool of this server (Claude Code: <c>mcp__peguwire__peguwire_agents</c>).</summary>
    public static string Qualified(string name) => $"mcp__{ServerName}__{name}";

    /// <summary>The allow-list an agent is started with, and the set the offered-tools check expects: these seven, nothing else.</summary>
    public static ImmutableArray<string> AllowList { get; } = [.. Names.Select(Qualified)];
}
