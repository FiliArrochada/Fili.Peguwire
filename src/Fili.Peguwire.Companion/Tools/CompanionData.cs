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
}

/// <summary>An open piece of Peguwire's advice (design 28): its kind, the terminal, since when (Unix ms).</summary>
public sealed record AdviceSnapshot(string Kind, string Terminal, long Since);

/// <summary>A note the person wrote (FR-31): its text, where it came from, when (Unix ms).</summary>
public sealed record NoteSnapshot(string Text, string Source, long Created);

/// <summary>
/// What the read tools read, supplied by the app (its mirror, <c>HistoryArchive</c>, <c>AdviceLog</c>, the
/// notes store). History and notes ask the person each time (D28, ADR-0030): null means they declined, and
/// the tool says "not shared". Every call is a read; nothing here writes.
/// </summary>
public interface ICompanionData
{
    ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<HistoryEntry>?> HistoryAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel);

    ValueTask<IReadOnlyList<NoteSnapshot>?> NotesAsync(CancellationToken cancel);

    /// <summary>The clock the tools measure waiting time against (Unix ms).</summary>
    long Now { get; }
}
