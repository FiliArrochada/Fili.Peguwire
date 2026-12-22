namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Main_Reconnect { get; }
    string Main_RestartToUpdate { get; }
    string Main_InstallUpdate { get; }
    string Main_ReloadToUpdate { get; }
    string Main_OpenStore { get; }
    string Main_Agents { get; }
    string Main_AgentsByState { get; }
    string Main_NewWorkspace { get; }
    string Main_Workspaces { get; }
    string Main_WorkspacesAndTerminals { get; }
    string Main_Pinned { get; }
    string Main_Unread { get; }
    string Main_Settings { get; }
    string Main_Theme { get; }
    string Main_ShowSidebar { get; }
    string Main_ShowTerminals { get; }
    /// <summary>A sidebar row's icon, as a button: shows what is under it.</summary>
    string Main_Expand { get; }
    /// <summary>A sidebar row's icon, as a button: hides what is under it.</summary>
    string Main_Collapse { get; }
    /// <summary>The sidebar's own button on a wide view: hides it (the bar's menu button shows it again).</summary>
    string Main_HideSidebar { get; }
    /// <summary>A sidebar section heading's tooltip: a click folds or unfolds what is under it.</summary>
    string Main_FoldSection { get; }
    string Main_DialogFailed { get; }
    string Main_ActionFailed { get; }
    string Main_Computers { get; }
    string Main_InUse { get; }
    string Main_UseComputer { get; }
    string Main_NotConnected { get; }
    string Main_ThisComputer { get; }
    string Main_SameCoreAs { get; }
    string Main_AddComputer { get; }
    string Main_Layout { get; }
    string Main_LayoutTip { get; }
    string Main_SplitRight { get; }
    string Main_SplitDown { get; }
    string Main_OnePane { get; }
    string Main_TwoSideBySide { get; }
    string Main_TwoStacked { get; }
    string Main_TwoByTwo { get; }
    string Main_NewTerminal { get; }
    string Main_CommandPalette { get; }
    string Main_PaletteTip { get; }
    string Main_PaletteSearch { get; }
    string Main_WaitingTitle { get; }
    string Main_WaitingNote { get; }
    string Main_NoTerminalTitle { get; }
    string Main_NoTerminalNote { get; }
    string Main_PaneDragTip { get; }
    string Main_ClosePane { get; }
    string Main_ClosePaneTip { get; }
    string Main_EmptyPane { get; }
    string Main_PaneDivider { get; }
    string Main_Panes { get; }
    string Main_PaneDividers { get; }
    string Main_ChooseHc { get; }
    string Main_InstallInstructions { get; }
    string Main_PaletteHint { get; }
    string Machines_Connected { get; }
    string Machines_Connecting { get; }
    string Machines_NeedsLogin { get; }
    string Machines_Unreachable { get; }
    string Machines_StopsAtLogout { get; }
    string Machines_StopsAtLogoutAnyone { get; }
    string Machines_Header { get; }
    string Machines_HeaderDown { get; }
    string Menu_Rename { get; }
    string Menu_Pin { get; }
    string Menu_Unpin { get; }
    string Menu_RenameTerminal { get; }
    string Menu_RenameTerminalHint { get; }
    string Menu_StopKeeping { get; }
    string Menu_StartAgain { get; }
    string Menu_StartAllAgain { get; }
    string Menu_Keep { get; }
    string Menu_MoveTo { get; }
    string Menu_OpenAsTab { get; }
    string Menu_RemoveFromWorkspace { get; }
    string Menu_CopyAddress { get; }
    string Menu_End { get; }
    string Menu_RemoveFromList { get; }
    string Menu_RenameWorkspace { get; }
    string Menu_TerminalColours { get; }
    string Menu_AsItsWorkspace { get; }
    string Menu_AsInSettings { get; }
    string Menu_RemoveWorkspace { get; }
    string Main_PreviousPane { get; }
    string Main_NextPane { get; }
    string Main_PaneOf { get; }
    string Main_MoreActions { get; }
    string Mail_WaitingOne { get; }
    string Mail_WaitingMany { get; }
}
