using System.Text.Json;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>One call from an agent: the event (hook name, or <c>statusline</c>) and the JSON it gave.</summary>
internal sealed record ReportInput(string Event, JsonElement Json, long Now);

/// <summary>
/// What an adapter made of a call: the record, and for an agent that reports no state of its own
/// (Gemini, OpenCode) the state to report for it through OSC 7501.
/// </summary>
internal sealed record AdapterResult(AgentRecord Record, string? State = null, string? Kind = null);

/// <summary>Turns one agent's hook or status-line JSON into <see cref="AgentRecord"/>.</summary>
internal interface IAgentAdapter
{
    string Agent { get; }

    /// <summary>The session the call belongs to; a different one from the last starts a fresh record.</summary>
    string? Session(ReportInput input);

    /// <summary>The events that end a turn: each updates the session's entry in the history (design 22 step 5).</summary>
    IReadOnlySet<string> TurnEnds { get; }

    /// <summary>Whether this call ends a turn: one of <see cref="TurnEnds"/>, unless the agent says it is the same turn going on.</summary>
    bool EndsTurn(ReportInput input) => TurnEnds.Contains(input.Event);

    /// <summary>Whether this call is a turn's prompt going in (none: the agent's active time is not known).</summary>
    bool StartsTurn(ReportInput input) => false;

    /// <summary>
    /// How the session began, when this call is its start event: the <c>source</c> of a <c>SessionStart</c>
    /// (<c>sessionStart</c>), kept only when it is one of <see cref="Origins.Sources"/>. Claude documents
    /// it; for the others it is taken when they send one, and nothing is guessed when they don't.
    /// </summary>
    string? StartedBy(ReportInput input) =>
        input.Event is "SessionStart" or "sessionStart" && Json.Str(input.Json, "source") is { } source && Origins.Sources.Contains(source)
            ? source
            : null;

    AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files);

    /// <summary>
    /// When this call says a tool call failed (design 27), that call as text to be keyed (<see cref="IAgentFiles.KeyOf"/>):
    /// the tool and its input, without what the agent words anew each time. Never kept or labelled as it is.
    /// Null for anything else, an interrupt included, and for an agent whose payload states no failure (Codex).
    /// </summary>
    string? FailedCall(ReportInput input) => null;

    /// <summary>
    /// Whether the agent runs its hooks in a process of its own that outlives the terminal it started in and
    /// serves every client (Hermes' gateway, Cline's hub): the call's environment then names whichever
    /// terminal started that process, so the terminal is found from what runs in it (<see cref="ITerminalFinder"/>).
    /// </summary>
    bool Shared => false;

    /// <summary>For a <see cref="Shared"/> agent, the folder the call's client runs in, when the call says it.</summary>
    string? ClientFolder(ReportInput input) => null;
}

/// <summary>The agent's own files and environment, behind a seam for tests.</summary>
internal interface IAgentFiles
{
    /// <summary>The last line of a JSONL file that contains <paramref name="marker"/>, or null.</summary>
    string? LastLine(string path, string marker);

    string? Env(string name);

    string Home { get; }

    /// <summary>The id of the project this call runs in (<see cref="AgentRecord.Project"/>); null when it cannot be made.</summary>
    string? Project();

    /// <summary>The id of the working tree this call runs in (<see cref="AgentRecord.Tree"/>); null outside a repository.</summary>
    string? Tree();

    /// <summary>A key for a failed call's text (<see cref="IAgentAdapter.FailedCall"/>): an id it cannot be read back from; null when none can be made.</summary>
    string? KeyOf(string call);
}
