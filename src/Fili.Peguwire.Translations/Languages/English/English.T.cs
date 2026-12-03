namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Terminal_NeedsYou => "needs action";
    public string Terminal_NeedsYouKind => "needs action · {0}";
    public string Terminal_Working => "working";
    public string Terminal_WorkingProgress => "working · {0}%";
    public string Terminal_Done => "done";
    public string Terminal_Idle => "idle";
    public string Terminal_Unread => "unread";
    public string Terminal_Kept => "kept";
    public string Terminal_StartedBy => "started by {0}";
    public string Terminal_SharesTree => "Shares its working tree with {0}: their edits can overwrite each other.";
    public string Terminal_MayBeStuck => "May be stuck: the same tool call failed {0} times this turn.";
    public string Terminal_SharesTreeWorking => "Working at the same time as {0}, in the same working tree: their edits can overwrite each other.";
    public string Terminal_Started => "started {0}";
    public string Theme_System => "System";
    public string Theme_Light => "Light";
    public string Theme_Dark => "Dark";
    public string Theme_HighContrast => "High contrast";
    public string Template_New => "New template";
    public string Template_Edit => "Edit template";
    public string Template_Description => "Description";
    public string Template_DescriptionNote => "One line, shown under the name in New terminal.";
    public string Template_Command => "Command";
    public string Template_CommandNote => "The program the agent runs, with its options and model, such as claude --model opus.";
    public string Template_Instructions => "Instructions";
    public string Template_InstructionsNote => "Sent to the agent as its first message, with the task.";
    public string Template_NameError => "1-32 of a-z 0-9 - _ ., starting with a letter or digit";
    public string Template_NameTaken => "That computer already has a template called {0}: edit it instead.";
    public string Template_SavedAs => "Saved as {0} on that computer.";
    public string Template_NoFolder => "Could not find where that computer keeps its templates.";
    public string Template_NoFrontmatter => "This template file has no frontmatter (it must start with ---), so it cannot be edited here.";
}
