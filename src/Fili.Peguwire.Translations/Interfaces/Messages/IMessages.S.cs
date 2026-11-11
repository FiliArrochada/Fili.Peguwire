namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Settings_Language { get; }
    string Settings_LanguageSystem { get; }
    string Settings_Theme { get; }
    string Settings_TerminalFont { get; }
    string Settings_FontSize { get; }
    string Settings_ResetShortcut { get; }
    string Settings_FontNote { get; }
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
    string Settings_Shortcuts { get; }
    string Settings_ShortcutsNote { get; }
    string Summary_TerminalsOne { get; }
    string Summary_TerminalsMany { get; }
    string Summary_Working { get; }
    string Summary_NeedYouOne { get; }
    string Summary_NeedYouMany { get; }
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
    /// <summary>The badge box's label (a computer's short name).</summary>
    string Settings_Badge { get; }
    /// <summary>The badge colour picker's name.</summary>
    string Settings_BadgeColour { get; }
    /// <summary>A badge that is not up to three letters or digits.</summary>
    string Settings_BadgeShape { get; }
    /// <summary>Badge colour: the computer's own by default.</summary>
    string Settings_ColourAuto { get; }
    /// <summary>Badge colour {0}: its number, 1-6.</summary>
    string Settings_ColourN { get; }
    string Settings_PairedReach { get; }
}
