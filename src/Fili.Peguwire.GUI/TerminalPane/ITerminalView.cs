using System.Buffers;
using Avalonia.Controls;

namespace Fili.Peguwire.TerminalPane;

/// <summary>
/// A terminal emulator control fed from an attach stream instead of its own PTY. Input is raised by
/// where it comes from, never sorted by inspecting bytes (ADR-0005).
/// </summary>
public interface ITerminalView
{
    /// <summary>The control to put on screen.</summary>
    Control Control { get; }

    /// <summary>The size in cells the control will have, once it has been laid out (ADR-0008: attach at this size).</summary>
    Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The colours the terminal starts with: a <see cref="TerminalSchemes"/> name, null for the default.
    /// Set before <see cref="StartAsync"/>; a change shows when the pane attaches again.
    /// </summary>
    string? ColorScheme { get; set; }

    /// <summary>
    /// This terminal's font size in points, over the one in Settings; null: that one. Set before
    /// <see cref="StartAsync"/>; a change shows when the pane attaches again.
    /// </summary>
    double? FontSize { get; set; }

    /// <summary>Starts the emulator at that size; after this it takes <see cref="FeedAsync"/>.</summary>
    Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken);

    /// <summary>
    /// Parses <paramref name="output"/> (any thread). Completes when the emulator has taken the bytes
    /// and the UI has had its turn, so the caller returns credit only for what the screen kept up with.
    /// </summary>
    ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken);

    /// <summary>Moves keyboard focus into the control (any thread).</summary>
    void Focus();

    /// <summary>
    /// Copies the selection to the clipboard (UI thread); false when nothing is selected. <paramref name="oneLine"/>
    /// joins its lines with spaces: a program that wraps its own text (Claude Code) sends real line breaks,
    /// which a narrow pane puts in every paragraph.
    /// </summary>
    Task<bool> CopyAsync(bool oneLine = false);

    /// <summary>
    /// Pastes the clipboard as typed input (UI thread), bracketed when the program asked for it. A paste
    /// the program could run line by line, or a large one, waits for <see cref="ConfirmPaste"/>.
    /// </summary>
    Task PasteAsync();

    /// <summary>Asks the person about a risky paste (lines, characters); true to paste. Unset: such pastes are dropped.</summary>
    Func<int, int, Task<bool>>? ConfirmPaste { get; set; }

    /// <summary>Keys, paste and mouse: what the person did. Goes as DATA.</summary>
    event Action<ReadOnlyMemory<byte>>? Typed;

    /// <summary>The emulator's own replies to the program's queries. Goes as AUTOMATIC_INPUT.</summary>
    event Action<ReadOnlyMemory<byte>>? Replied;

    /// <summary>Keyboard focus came or went. Goes as a FOCUS frame.</summary>
    event Action<bool>? FocusChanged;

    /// <summary>The control's size in cells changed. Goes as RESIZE.</summary>
    event Action<ushort, ushort>? Resized;
}
