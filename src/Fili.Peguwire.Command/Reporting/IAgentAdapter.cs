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

    AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files);
}

/// <summary>The agent's own files and environment, behind a seam for tests.</summary>
internal interface IAgentFiles
{
    /// <summary>The last line of a JSONL file that contains <paramref name="marker"/>, or null.</summary>
    string? LastLine(string path, string marker);

    string? Env(string name);

    string Home { get; }
}
