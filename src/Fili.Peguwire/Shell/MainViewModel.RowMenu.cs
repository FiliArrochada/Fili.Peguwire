using System.Globalization;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

public partial class MainViewModel
{
    /// <summary>
    /// A sidebar row's menu: for a terminal, what it can do here (open as a tab, read, pin, rename, its own
    /// look, keep, move), then after a separator the two that end a program or drop its record, each behind
    /// the view's confirmation (P13); for a workspace, its name, colours and terminals; for a computer, its Board
    /// page (design 38 §5). Null for a row with nothing to offer (a workspace while the layout is read-only).
    /// </summary>
    public IReadOnlyList<MenuEntry>? RowMenu(object node) => View is { } view ? RowMenu(node, view) : null;

    /// <inheritdoc cref="RowMenu(object)"/>
    internal IReadOnlyList<MenuEntry>? RowMenu(object node, IShellView view) => node switch
    {
        TerminalItemViewModel terminal => TerminalMenu(terminal, view),
        Connection.ComputerNodeViewModel computer => ComputerMenu(computer.Machine),
        WorkspaceGroupViewModel { WorkspaceId: { } id } group when !IsLayoutReadOnly => WorkspaceMenu(group, id, view),
        _ => null,
    };

    List<MenuEntry> TerminalMenu(TerminalItemViewModel terminal, IShellView view)
    {
        var items = new List<MenuEntry>
        {
            // ADR-0020: beside the shown terminal of the focused pane, as a tab.
            new(Tr.Menu_OpenAsTab, () => OpenAsTabCommand.ExecuteAsync(terminal), !IsLayoutReadOnly, MenuGlyph.TabPlus),
            new(Tr.Palette_MarkRead, () => MarkReadAsync(terminal), terminal.IsUnread, MenuGlyph.CheckAll),
            new(terminal.IsPinned ? Tr.Menu_Unpin : Tr.Menu_Pin, () => TogglePinAsync(terminal),
                Glyph: terminal.IsPinned ? MenuGlyph.PinOffOutline : MenuGlyph.PinOutline),
            new(Tr.Menu_Rename, async () =>
            {
                if (await view.Prompt(Tr.Menu_RenameTerminal, terminal.Title, Tr.Menu_RenameTerminalHint) is { } name)
                    await RenameTerminalAsync(terminal, name);
            }, !IsLayoutReadOnly, MenuGlyph.PencilOutline),
            // A name for messages, which outlives its address (design 35, D86). A label, so not the layout's.
            new(Tr.Role_Menu, async () =>
            {
                if (await view.Prompt(Tr.Role_Title, terminal.Role ?? "", Tr.Role_Hint) is { } role)
                    await SetRoleAsync(terminal, role);
            }, !terminal.IsEnded, MenuGlyph.TagOutline),
        };
        // Its own colours and font size, over its workspace's and Settings'; the one in use is checked.
        var look = LookOf(terminal);
        var editable = !terminal.Owner?.Store.IsReadOnly ?? !IsLayoutReadOnly;
        static MenuGlyph Checked(bool on) => on ? MenuGlyph.Check : MenuGlyph.None;
        items.Add(new MenuEntry(Tr.Menu_TerminalColours, Enabled: editable, Glyph: MenuGlyph.PaletteOutline)
        {
            Children = new[] { new MenuEntry(Tr.Menu_AsItsWorkspace, () => SetTerminalSchemeAsync(terminal, null), Glyph: Checked(look?.Scheme is null)) }
                .Concat(TerminalPane.TerminalSchemes.All.Select(s => new MenuEntry(s, () => SetTerminalSchemeAsync(terminal, s), Glyph: Checked(s == look?.Scheme))))
                .ToList(),
        });
        items.Add(new MenuEntry(Tr.Settings_FontSize, Enabled: editable, Glyph: MenuGlyph.FormatSize)
        {
            Children = new[] { new MenuEntry(Tr.Menu_AsInSettings, () => SetTerminalFontSizeAsync(terminal, null), Glyph: Checked(look?.FontSize is null)) }
                .Concat(FontSizes.Select(s => new MenuEntry(s.ToString(CultureInfo.CurrentCulture), () => SetTerminalFontSizeAsync(terminal, s),
                    Glyph: Checked(s == look?.FontSize))))
                .ToList(),
        });
        items.Add(new MenuEntry(terminal.IsKept ? Tr.Menu_StopKeeping : Tr.Menu_Keep, () => ToggleKeepAsync(terminal), !terminal.IsEnded,
            terminal.IsKept ? MenuGlyph.ShieldOffOutline : MenuGlyph.ShieldOutline));
        var current = terminal.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel);
        items.Add(new MenuEntry(Tr.Menu_MoveTo, Glyph: MenuGlyph.FolderMoveOutline)
        {
            Children = WorkspaceChoices(terminal).Select(w => new MenuEntry(w.Name, () => MoveToWorkspaceAsync(terminal, w.Id), w.Id != current)).ToList(),
        });
        // Out of its workspace: it goes back to the sidebar's top level, beside the workspaces.
        if (!string.IsNullOrEmpty(current))
            items.Add(new MenuEntry(Tr.Menu_RemoveFromWorkspace, () => MoveToWorkspaceAsync(terminal, null), Glyph: MenuGlyph.FolderRemoveOutline));
        // Only for an agent whose hooks report (docs/design/22 §J): nothing to show otherwise.
        if (terminal.HasAgent)
            items.Add(new MenuEntry(Tr.Agent_Details, () => view.AgentDetails(terminal), Glyph: MenuGlyph.ChartBoxOutline));
        items.Add(new MenuEntry(Tr.Menu_CopyAddress, () => UseClipboardAsync(() => view.CopyText(terminal.Address)), Glyph: MenuGlyph.ContentCopy));
        items.Add(MenuEntry.Separator);
        // Ended (a reboot, say): a new terminal with its command and folder takes its place. An agent whose
        // session was never recorded: off, and its tooltip says why (design 32 §6).
        var why = terminal.IsEnded ? NotResumable(terminal) : null;
        items.Add(new MenuEntry(Tr.Menu_StartAgain, () => StartAgainAsync(terminal), terminal.IsEnded && why is null, MenuGlyph.Restart) { DisabledWhy = why });
        // A reporting agent between turns: it writes a handoff and starts fresh beside itself (docs/design/22 D19).
        if (StartFresh.Offered(terminal))
            items.Add(new MenuEntry(Tr.Handoff_Menu, () => view.ConfirmStartFresh(terminal), Glyph: MenuGlyph.Autorenew));
        items.Add(new MenuEntry(Tr.Menu_End, () => view.ConfirmEnd(terminal), !terminal.IsEnded, MenuGlyph.StopCircleOutline));
        items.Add(new MenuEntry(Tr.Menu_RemoveFromList, () => view.ConfirmRemove(terminal), terminal.IsEnded, MenuGlyph.DeleteOutline));
        return items;
    }

    /// <summary>
    /// A computer's: its Board page (design 38 §5) and, for a saved connection's, Disconnect (D124), which leaves it
    /// (its programs run on there) until the person connects it again from the Machines pane. No confirmation:
    /// nothing ends, and Connect undoes it.
    /// </summary>
    List<MenuEntry> ComputerMenu(Connection.Machine machine)
    {
        var items = new List<MenuEntry> { new(Tr.Board_Open, () => { OpenBoard(machine); return Task.CompletedTask; }, Glyph: MenuGlyph.ViewDashboardOutline) };
        if (Computers.CanTurnOff(machine))
            items.Add(new(Tr.Conn_Disconnect, () => { Computers.Turn(machine, off: true); return Task.CompletedTask; }, Glyph: MenuGlyph.LanDisconnect));
        return items;
    }

    List<MenuEntry> WorkspaceMenu(WorkspaceGroupViewModel group, string id, IShellView view)
    {
        // The current scheme carries a check, in the icon column.
        var scheme = SchemeOf(id);
        return
        [
            new(Tr.Menu_Rename, async () =>
            {
                if (await view.Prompt(Tr.Menu_RenameWorkspace, group.Name, null) is { } name)
                    await RenameWorkspaceAsync(id, name);
            }, Glyph: MenuGlyph.PencilOutline),
            new(Tr.Menu_TerminalColours, Glyph: MenuGlyph.PaletteOutline)
            {
                Children = TerminalPane.TerminalSchemes.All
                    .Select(s => new MenuEntry(s, () => SetSchemeAsync(id, s), Glyph: s == scheme ? MenuGlyph.Check : MenuGlyph.None))
                    .ToList(),
            },
            new(Tr.Menu_StartAllAgain, () => StartAllAgainAsync(group), group.Terminals.Any(t => t.IsEnded), MenuGlyph.Restart),
            new(Tr.Menu_RemoveWorkspace, () => RemoveWorkspaceAsync(id), Glyph: MenuGlyph.DeleteOutline),
        ];
    }
}
