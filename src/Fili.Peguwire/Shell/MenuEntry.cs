namespace Fili.Peguwire.Shell;

/// <summary>A menu item's glyph, named as the view's icon set names it; its header still says what it does.</summary>
public enum MenuGlyph
{
    None, Check, TabPlus, CheckAll, PinOutline, PinOffOutline, PencilOutline, PaletteOutline, FormatSize, ShieldOutline,
    ShieldOffOutline, FolderMoveOutline, FolderRemoveOutline, ChartBoxOutline, ContentCopy, Restart, Autorenew,
    StopCircleOutline, DeleteOutline,
}

/// <summary>
/// One item of a menu the view draws as it is (a sidebar row's): what it says, what it does, whether it can be
/// chosen now and, when not, why; or a submenu (<see cref="Children"/>), or a line between groups (<see cref="Separator"/>).
/// </summary>
public sealed record MenuEntry(string Header, Func<Task>? Run = null, bool Enabled = true, MenuGlyph Glyph = MenuGlyph.None)
{
    /// <summary>A submenu's items; null for an item that acts.</summary>
    public IReadOnlyList<MenuEntry>? Children { get; init; }

    /// <summary>Why it cannot be chosen, shown as its tooltip and said as its help text; null for none.</summary>
    public string? DisabledWhy { get; init; }

    /// <summary>A line between groups of items.</summary>
    public bool IsSeparator { get; private init; }

    /// <summary>A line between groups of items.</summary>
    public static MenuEntry Separator { get; } = new("") { IsSeparator = true };
}

/// <summary>What only the view can do from a row's menu: ask, confirm, show, copy.</summary>
/// <param name="Prompt">Asks for a name: the question, the name now, a hint (or null); null when cancelled.</param>
/// <param name="AgentDetails">Shows an agent's details.</param>
/// <param name="ConfirmStartFresh">Asks before *Start fresh with handoff*, and starts it on a yes.</param>
/// <param name="ConfirmEnd">Asks before *End*, and ends on a yes.</param>
/// <param name="ConfirmRemove">Asks before *Remove from list*, and removes on a yes.</param>
/// <param name="CopyText">Puts text on the clipboard.</param>
public sealed record RowMenuView(
    Func<string, string, string?, Task<string?>> Prompt,
    Func<Terminals.TerminalItemViewModel, Task> AgentDetails,
    Func<Terminals.TerminalItemViewModel, Task> ConfirmStartFresh,
    Func<Terminals.TerminalItemViewModel, Task> ConfirmEnd,
    Func<Terminals.TerminalItemViewModel, Task> ConfirmRemove,
    Func<string, Task> CopyText);
