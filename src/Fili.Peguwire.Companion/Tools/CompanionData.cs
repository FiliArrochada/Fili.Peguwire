namespace Fili.Peguwire.Companion.Tools;

/// <summary>
/// One terminal as the app's mirror holds it. <see cref="CoreName"/> is here because the mirror has it, and
/// is never read by a tool: the core's name is set by whoever started the terminal, an agent included
/// (FR-30, S25). A brain sees <see cref="LayoutName"/>, else <see cref="SheepName"/>, else "terminal n".
/// </summary>
public sealed record TerminalSnapshot
{
    public required string Computer { get; init; }

    public required string Address { get; init; }

    /// <summary>The terminal's number, for "terminal n" when the person named it nothing.</summary>
    public required int Number { get; init; }

    /// <summary>When the terminal started (Unix ms), as the core says: an answer is bound to it (FR-6).</summary>
    public long? Started { get; init; }

    public string? CoreName { get; init; }

    /// <summary>The person's own name for it (the layout document's override).</summary>
    public string? LayoutName { get; init; }

    /// <summary>The name the person gave its sheep.</summary>
    public string? SheepName { get; init; }

    /// <summary>The state the program reported (OSC 7501), or null: no status.</summary>
    public string? State { get; init; }

    /// <summary>What kind of attention a blocked state asks for, as reported.</summary>
    public string? Kind { get; init; }

    public int? Progress { get; init; }

    /// <summary>Since when it has needed the person (Unix ms), when it does.</summary>
    public long? WaitingSince { get; init; }

    /// <summary>What its agent reported through the peguwire command, or null when none did.</summary>
    public AgentRecord? Agent { get; init; }

    /// <summary>The terminal ended (it stays listed until removed); <see cref="EndReason"/> and <see cref="ExitCode"/> say how, as the core does.</summary>
    public bool Ended { get; init; }

    public string? EndReason { get; init; }

    public int? ExitCode { get; init; }

    /// <summary>How many messages other agents left it, unread (design 35 §4 item 5, D84): a count, never their words.</summary>
    public int MailWaiting { get; init; }

    /// <summary>What its agent asks of the person: <c>look</c>, <c>link</c> or <c>command</c>; null when nothing. Never the note or the command.</summary>
    public string? Asking { get; init; }

    /// <summary>On the lead's terminal only: what its board holds, as counts (design 38 §3, D84); never a word of it.</summary>
    public BoardCounts? Board { get; init; }
}

/// <summary>A board's lanes, its items still queued (not given) and its checks due: counts only (D84).</summary>
public sealed record BoardCounts(int Lanes, int Queued, int ChecksDue)
{
    public bool IsEmpty => Lanes == 0 && Queued == 0 && ChecksDue == 0;
}

/// <summary>An open piece of Peguwire's advice (design 28): its kind, the terminal, since when (Unix ms).</summary>
public sealed record AdviceSnapshot(string Kind, string Terminal, long Since);

/// <summary>A note the person wrote (FR-31): its text, where it came from, when (Unix ms).</summary>
public sealed record NoteSnapshot(string Text, string Source, long Created);

/// <summary>
/// What the tools read, supplied by the app (its mirror, <c>HistoryArchive</c>, <c>AdviceLog</c>, the notes
/// store, its settings). Consent is not asked here: the tools ask the turn's release gate with the exact
/// items they would return (FR-15). Every call is a read; nothing here writes.
/// </summary>
public interface ICompanionData
{
    ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<HistoryEntry>> HistoryAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<NoteSnapshot>> NotesAsync(CancellationToken cancel);

    /// <summary>The clock the tools measure waiting time against (Unix ms).</summary>
    long Now { get; }

    /// <summary>
    /// The folder a delegation starts in (FR-32): that of <paramref name="terminal"/>, or of an open terminal
    /// whose agent reported <paramref name="project"/>, among <paramref name="computer"/>'s open terminals; null
    /// when neither resolves. Never sent to a brain.
    /// </summary>
    ValueTask<string?> FolderOfAsync(string computer, string? terminal, string? project, CancellationToken cancel);

    /// <summary>The agents set up for reporting on <paramref name="computer"/>, by name.</summary>
    ValueTask<IReadOnlyList<string>> AgentsSetUpAsync(string computer, CancellationToken cancel);

    /// <summary>The agent the person starts by default, if they chose one.</summary>
    string? PreferredAgent { get; }

    /// <summary>
    /// The command that starts <paramref name="agent"/> on <paramref name="task"/>, under the app's shell rule
    /// (<c>ShellCommand.CommandLine</c>); null when the shell would read the task as more than text.
    /// </summary>
    string? StartCommand(string computer, string agent, string task);
}
