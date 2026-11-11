namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Settings_Language => "Language";
    public string Settings_LanguageSystem => "Same as the system";
    public string Settings_Theme => "Theme";
    public string Settings_TerminalFont => "Terminal font";
    public string Settings_FontSize => "Font size";
    public string Settings_ResetShortcut => "Reset {0} to its default";
    public string Settings_FontNote => "Shown panes reattach with the new font, at their new size in cells. Programs keep running.";
    public string Settings_Hc => "hc executable";
    public string Settings_HcHint => "found on PATH";
    public string Settings_Connections => "Connections";
    public string Settings_ConnectionsNote => "A core on another machine, reached through a command that speaks hc’s protocol: ssh box hc connect --session work. It must log in without asking (an SSH key or agent). Each shows in the sidebar beside this computer, connected at start; its badge (up to three letters) and colour mark its terminals. Connecting may start Herdr Core there; after the line drops, Peguwire waits for you to reconnect.";
    public string Settings_ConnectionName => "name";
    public string Settings_ConnectionCommand => "command";
    public string Settings_AddConnection => "Add connection";
    public string Settings_Updates => "Updates";
    public string Settings_CheckUpdates => "Check for a new Peguwire after it starts";
    public string Settings_UpdatesNote => "Updates Peguwire only. Herdr Core updates itself (hc update).";
    public string Settings_Shortcuts => "Shortcuts";
    public string Settings_ShortcutsNote => "Click a box and press the keys. Each needs Ctrl or Alt (or Cmd on a Mac); these keys never reach the terminal. Backspace turns one off.";
    public string Summary_TerminalsOne => "{0} terminal";
    public string Summary_TerminalsMany => "{0} terminals";
    public string Summary_Working => "{0} working";
    public string Summary_NeedYouOne => "{0} needs you";
    public string Summary_NeedYouMany => "{0} need you";
    public string Settings_ThisMachine => "This machine";
    public string Settings_UsedBy => "Already used by {0}.";
    public string Settings_GiveName => "Give it a name.";
    public string Settings_NameTooLong => "32 characters at most.";
    public string Settings_NameTaken => "That name is taken.";
    public string Settings_GiveCommand => "Give the command, such as ssh box hc connect.";
    public string Settings_QuoteOpen => "A quote is not closed.";
    public string Settings_FontRange => "Font size goes from {0} to {1}.";
    public string Settings_NeedsLook => "Some fields need a look.";
    public string Settings_Sidebar => "Sidebar";
    public string Settings_SidebarByComputer => "By computer";
    public string Settings_SidebarOneList => "One list";
    public string Settings_SidebarNote => "With several computers: each computer with its workspaces under it, or every workspace in one list with its computer’s badge.";
    public string Settings_Badge => "badge";
    public string Settings_BadgeColour => "Badge colour";
    public string Settings_BadgeShape => "A badge is up to three letters or digits.";
    public string Settings_ColourAuto => "Automatic";
    public string Settings_ColourN => "Colour {0}";
    public string Settings_PairedReach => "paired: {0}@{1}";
}
