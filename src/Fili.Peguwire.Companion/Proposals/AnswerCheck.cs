namespace Fili.Peguwire.Companion.Proposals;

/// <summary>The target as a live re-read found it at confirmation (<c>terminal.get</c>, never the mirror).</summary>
/// <param name="Live">The terminal still runs.</param>
/// <param name="Started">Its start (Unix ms): another terminal at a reused address starts later.</param>
/// <param name="State">The state its program reports (OSC 7501).</param>
/// <param name="Record">The agent record on its label, as read now.</param>
public sealed record LiveTarget(bool Live, long Started, string? State, AgentRecord? Record);

/// <summary>What the check at confirmation found.</summary>
public enum AnswerVerdict
{
    /// <summary>Show it: the terminal still waits, as proposed.</summary>
    Go,

    /// <summary>Show it: another computer's terminal, where no process can be confirmed; the dialog said so.</summary>
    GoUnconfirmed,

    /// <summary>The terminal is gone or ended.</summary>
    Gone,

    /// <summary>Another terminal now has the address (its start differs).</summary>
    Moved,

    /// <summary>It no longer reports needing the person.</summary>
    NotWaiting,

    /// <summary>Its agent record is gone or has moved on (another report sequence, another agent).</summary>
    RecordChanged,

    /// <summary>On this computer, no agent process runs under its shell: the record may be forged (any program can write one).</summary>
    NoAgentProcess,
}

/// <summary>
/// An answer's check at confirmation (FR-6, 06 § Answering). The plan was bound to the address, the start and
/// the record's sequence; a live re-read must still show all three, with the record reporting it needs the
/// person. The record is a hint, never proof: on this computer an agent process must also be found under the
/// shell; on another computer none can be, and the dialog says so. Nothing is typed either way: the terminal
/// is brought on screen with keyboard focus, and the person answers it there.
/// </summary>
public static class AnswerCheck
{
    public static AnswerVerdict Verify(AnswerPlan plan, LiveTarget? live, bool onThisComputer, bool agentProcessFound)
    {
        if (live is not { Live: true })
            return AnswerVerdict.Gone;
        if (live.Started != plan.Started)
            return AnswerVerdict.Moved;
        if (live.State != "blocked")
            return AnswerVerdict.NotWaiting;
        // The agent is named as the plan named it: an id, else "agent".
        if (live.Record is not { } record || record.Seq != plan.Seq
            || (Tools.ToolArgs.IsId(record.Agent) ? record.Agent : "agent") != plan.Agent)
            return AnswerVerdict.RecordChanged;
        if (!onThisComputer)
            return AnswerVerdict.GoUnconfirmed;
        return agentProcessFound ? AnswerVerdict.Go : AnswerVerdict.NoAgentProcess;
    }
}
