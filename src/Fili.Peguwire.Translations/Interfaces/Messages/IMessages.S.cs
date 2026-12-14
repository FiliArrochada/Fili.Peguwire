namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Settings_Language { get; }
    string Settings_LanguageSystem { get; }
    string Settings_Theme { get; }
    string Settings_TerminalFont { get; }
    string Settings_FontSize { get; }
    string Settings_FontSizeUp { get; }
    string Settings_FontSizeDown { get; }
    string Settings_ResetShortcut { get; }
    string Settings_FontNote { get; }
    string Settings_NotSaved { get; }
    string Settings_Hc { get; }
    string Settings_HcHint { get; }
    string Settings_Connections { get; }
    string Settings_ConnectionsNote { get; }
    string Settings_ConnectionName { get; }
    string Settings_ConnectionCommand { get; }
    string Settings_AddConnection { get; }
    string Settings_Updates { get; }
    string Settings_CheckUpdates { get; }
    string Settings_UpdatesNote { get; }
    string Settings_Log { get; }
    string Settings_DetailedLog { get; }
    string Settings_LogNote { get; }
    string Settings_LogForced { get; }
    string Settings_OpenLogFolder { get; }
    string Settings_CopyDiagnostics { get; }
    string Settings_DiagnosticsNote { get; }
    string Settings_OpenLogFailed { get; }
    string Settings_Rendering { get; }
    /// <summary>Settings section: whether state icons move.</summary>
    string Settings_Motion { get; }
    /// <summary>Motion choice: as the operating system's own animation setting says.</summary>
    string Settings_MotionSystem { get; }
    string Settings_MotionOn { get; }
    string Settings_MotionOff { get; }
    /// <summary>Under the motion choice: what moves, and where the system's setting is.</summary>
    string Settings_MotionNote { get; }
    string Settings_MotionFollowsWindows { get; }
    string Settings_MotionFollowsLinux { get; }
    string Settings_MotionFollowsAndroid { get; }
    string Settings_MotionNotRead { get; }
    /// <summary>Rendering choice: the graphics card unless the computer has none.</summary>
    string Settings_RenderingAuto { get; }
    /// <summary>Rendering choice: always the graphics card.</summary>
    string Settings_RenderingGpu { get; }
    /// <summary>Rendering choice: always the processor.</summary>
    string Settings_RenderingCpu { get; }
    /// <summary>What drawing on the processor trades, what Automatic does, and that it applies at the next start.</summary>
    string Settings_RenderingNote { get; }
    /// <summary>Added to the note once a start found no graphics card.</summary>
    string Settings_RenderingNoGpu { get; }
    string Settings_Shortcuts { get; }
    string Settings_General { get; }
    string Settings_ShortcutsNote { get; }
    string Summary_TerminalsOne { get; }
    string Summary_TerminalsMany { get; }
    string Summary_Working { get; }
    string Summary_NeedYouOne { get; }
    string Summary_NeedYouMany { get; }
    string Summary_DoneOne { get; }
    string Summary_DoneMany { get; }
    string Settings_ThisMachine { get; }
    string Settings_UsedBy { get; }
    string Settings_GiveName { get; }
    string Settings_NameTooLong { get; }
    string Settings_NameTaken { get; }
    string Settings_GiveCommand { get; }
    string Settings_QuoteOpen { get; }
    string Settings_FontRange { get; }
    string Settings_NeedsLook { get; }
    /// <summary>The sidebar section: how workspaces are listed with several computers.</summary>
    string Settings_Sidebar { get; }
    /// <summary>Sidebar look: a node per computer, its workspaces under it.</summary>
    string Settings_SidebarByComputer { get; }
    /// <summary>Sidebar look: every computer's workspaces in one list.</summary>
    string Settings_SidebarOneList { get; }
    /// <summary>Under the sidebar choice.</summary>
    string Settings_SidebarNote { get; }
    string Settings_PastureAtStart { get; }
    string Settings_Notifications { get; }
    string Settings_NotifyShow { get; }
    string Settings_NotifyNote { get; }
    string Settings_NotifyBlocked { get; }
    string Settings_NotifyOpenSystem { get; }
    string Settings_KeepRunning { get; }
    string Settings_KeepRunningNote { get; }
    string Settings_PastureNote { get; }
    string Settings_PastureSeasons { get; }
    string Settings_SeasonsOff { get; }
    string Settings_SeasonsNorth { get; }
    string Settings_SeasonsSouth { get; }
    string Settings_PastureBleat { get; }
    string Settings_PastureQuiet { get; }
    string Settings_PastureShirt { get; }
    string Settings_ShirtUndyed { get; }
    string Settings_ShirtBlue { get; }
    string Settings_ShirtRed { get; }
    string Settings_ShirtGreen { get; }
    string Settings_ShirtBrown { get; }
    /// <summary>The badge box's label (a computer's short name).</summary>
    string Settings_Badge { get; }
    /// <summary>The badge colour picker's name.</summary>
    string Settings_BadgeColour { get; }
    string Settings_ComputerName { get; }
    string Settings_ComputerNameNote { get; }
    /// <summary>A badge that is not up to three letters or digits.</summary>
    string Settings_BadgeShape { get; }
    /// <summary>Badge colour: the computer's own by default.</summary>
    string Settings_ColourAuto { get; }
    /// <summary>Badge colour {0}: its number, 1-6.</summary>
    string Settings_ColourN { get; }
    string Settings_PairedReach { get; }
    /// <summary>Title of the dialog when ssh meets a computer for the first time; {0}: the connection's name.</summary>
    string Ssh_HostKeyTitle { get; }
    /// <summary>Above ssh's own words (which hold the fingerprint).</summary>
    string Ssh_HostKeyNote { get; }
    /// <summary>The host-key dialog's button that answers yes.</summary>
    string Ssh_Trust { get; }
    /// <summary>Title of the dialog when ssh asks for a password, passphrase or code; {0}: the connection's name.</summary>
    string Ssh_AskTitle { get; }
    /// <summary>Above ssh's own question.</summary>
    string Ssh_AskNote { get; }
    /// <summary>The answer box's accessible name.</summary>
    string Ssh_Answer { get; }
    /// <summary>The answer dialog's button that sends the answer.</summary>
    string Ssh_Connect { get; }
    string Setup_Tab { get; }
    string Setup_Note { get; }
    string Setup_Looking { get; }
    string Setup_Unknown { get; }
    string Setup_NoReporter { get; }
    string Setup_NotConnected { get; }
    string Setup_NotFound { get; }
    string Setup_NotSetUp { get; }
    string Setup_SetUp { get; }
    string Setup_UpdateAction { get; }
    string Setup_Outdated { get; }
    string Setup_Changed { get; }
    string Setup_SetUpAction { get; }
    string Setup_Action { get; }
    string Setup_ConfirmTitle { get; }
    string Setup_UpdateTitle { get; }
    string Setup_AdviceLog { get; }
    string Setup_ClearAdvice { get; }
    string Setup_AdviceCleared { get; }
    string Setup_ConfirmBody { get; }
    string Setup_ConfirmBackup { get; }
    string Setup_ConfirmNewFile { get; }
    string Setup_StatusLineKept { get; }
    string Setup_CodexTrust { get; }
    string Setup_ConfirmCompanion { get; }
    string Setup_HermesConsent { get; }
    string Setup_StartAgain { get; }
    string Setup_Failed { get; }
    string Setup_ChangedWhileShown { get; }
    string Setup_AlreadySetUp { get; }
    string Setup_OtherHooks { get; }
    string Setup_NotOurs { get; }
    string Setup_NotOnThisSystem { get; }
    string Setup_ChangedSince { get; }
    string Setup_ChangedSinceNoBackup { get; }
    string Setup_Unreadable { get; }
    string Speech_ATerminal { get; }
    string Speech_Terminal { get; }
    string Speech_NeedsYou { get; }
    string Speech_LimitReset { get; }
    string Speech_NoVoice { get; }
    string Speech_AddVoiceWindows { get; }
    string Speech_AddVoiceLinux { get; }
    string Speech_AddVoiceAndroid { get; }
    string Speech_StopWord { get; }
    string Speech_Yes { get; }
    string Speech_No { get; }
    string Speech_ReadBackAnswer { get; }
    string Speech_ReadBackStart { get; }
    string Speech_ReadBackOther { get; }
}
