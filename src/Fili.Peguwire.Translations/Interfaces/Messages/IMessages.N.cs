namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string NewTerminal_Program { get; }
    string NewTerminal_Shell { get; }
    string NewTerminal_Template { get; }
    /// <summary>What a template is: the Template choice's tooltip and the note under it.</summary>
    string NewTerminal_TemplateNote { get; }
    /// <summary>The computer has no templates: how to make one (the + button beside the list).</summary>
    string NewTerminal_NoTemplatesNote { get; }
    /// <summary>The task a template starts with, sent with its instructions.</summary>
    string NewTerminal_Task { get; }
    string NewTerminal_TaskHint { get; }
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
    string Notice_ClipboardBusy { get; }
    string Notice_Recent { get; }
    string Notice_Dismiss { get; }
    string Notice_NotStarted { get; }

    /// <summary>{0} how many terminals, {1} the computer, {2} their addresses: removed from its core, not by Peguwire.</summary>
    string Notice_RemovedNotByUs { get; }
    string Notice_UnsafeCommand { get; }
    string Notice_NotResumable { get; }
    string Notice_EndedNotRemoved { get; }
    string Notice_NothingNeedsYou { get; }
    string Notice_SharedTree { get; }
    string Notice_MayBeStuck { get; }
    string Notice_NoNewWindow { get; }
    string Notice_MaxPanes { get; }
    string NewTerminal_NameError { get; }
}
