namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string NewTerminal_Program => "Program";
    public string NewTerminal_Shell => "Shell";
    public string NewTerminal_Template => "Template";
    public string NewTerminal_TemplateNote => "A Herdr Core template: an agent role saved on that computer. It starts the template's command and sends its instructions, with the task, as the first message.";
    public string NewTerminal_NoTemplatesNote => "No templates on that computer yet: make one with New template (+).";
    public string NewTerminal_Task => "Task";
    public string NewTerminal_TaskHint => "optional: sent with the template's instructions";
    public string NewTerminal_Command => "Command";
    public string NewTerminal_Computer => "Computer";
    public string NewTerminal_CommandHint => "run by the machine’s shell";
    public string NewTerminal_Folder => "Folder";
    public string NewTerminal_FolderNote => "A folder on that machine. Left empty, Herdr Core chooses one there.";
    public string NewTerminal_AsAdministrator => "Run as administrator";
    public string NewTerminal_AsAdministratorNote => "Types sudo into the new shell. On Windows, turn sudo on in Settings › System › For developers, set to Inline; Windows then asks on that computer's own screen.";
    public string NewTerminal_AsAdministratorUnknown => "The terminal started, but not as administrator: its shell could not be told in time.";
    public string NewTerminal_Name => "Name";
    public string NewTerminal_NameHint => "optional: a-z 0-9 - _ .";
    public string NewTerminal_Workspace => "Workspace";
    public string NewTerminal_Start => "Start";
    public string Notice_NothingToCopy => "Nothing selected to copy.";
    public string Notice_ClipboardBusy => "Could not use the clipboard: another program has it open. Try again.";
    public string Notice_Recent => "Recent messages";
    public string Notice_Dismiss => "Dismiss";
    public string Notice_NotStarted => "Herdr Core did not start the terminal.";
    public string Notice_RemovedNotByUs => "{0} terminals on {1} were removed, and not by Peguwire: {2}. Herdr Core or another program removed them.";
    public string Notice_NotResumable => "{0} can't be started again: its agent never said which session it was in, so it would begin a new one. Start the agent yourself if that is what you want.";
    public string Notice_UnsafeCommand => "Peguwire can't type the command that starts {0} into its shell safely: an argument holds a character that shell would read as more than text. Nothing was typed or started.";
    public string Notice_EndedNotRemoved => "{0} was ended but has not finished yet, so it is still listed. Remove it once it has.";
    public string Notice_NothingNeedsYou => "Nothing needs action.";
    public string Notice_SharedTree => "Working at once in the same working tree: {0}. Their edits can overwrite each other.";
    public string Notice_MayBeStuck => "{0} may be stuck: the same tool call keeps failing.";
    public string Notice_NoNewWindow => "Could not open a new window: {0}";
    public string Notice_MaxPanes => "A workspace shows at most {0} panes.";
    public string NewTerminal_NameError => "1-32 of a-z 0-9 - _ .";
}
