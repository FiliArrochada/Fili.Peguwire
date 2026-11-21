namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string NewTerminal_Program { get; }
    string NewTerminal_Shell { get; }
    string NewTerminal_Template { get; }
    string NewTerminal_NoTemplates { get; }
    string NewTerminal_Command { get; }
    /// <summary>The new-terminal dialog's choice of computer to run it on.</summary>
    string NewTerminal_Computer { get; }
    string NewTerminal_CommandHint { get; }
    string NewTerminal_Folder { get; }
    string NewTerminal_FolderNote { get; }
    string NewTerminal_AsAdministrator { get; }
    string NewTerminal_AsAdministratorNote { get; }
    string NewTerminal_AsAdministratorUnknown { get; }
    string NewTerminal_Name { get; }
    string NewTerminal_NameHint { get; }
    string NewTerminal_Workspace { get; }
    string NewTerminal_Start { get; }
    string Notice_NothingToCopy { get; }
    string Notice_Recent { get; }
    string Notice_Dismiss { get; }
    string Notice_NotStarted { get; }
    string Notice_EndedNotRemoved { get; }
    string Notice_NothingNeedsYou { get; }
    string Notice_NoNewWindow { get; }
    string Notice_MaxPanes { get; }
    string NewTerminal_NameError { get; }
}
