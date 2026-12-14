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
    public string Template_Instructions => "Instructions";
    public string Template_InstructionsNote => "Sent before the task, as the agent's first message.";
    public string Template_Agent => "Agent";
    public string Template_Options => "Options";
    public string Template_OptionsNote => "Added after the agent's program, as you type them, such as --model opus.";
    public string Template_Everywhere => "Kept on every computer you connect to, so each of your devices sees it.";
    public string Template_NotSaved => "Not saved: no connected computer could keep it.";
    public string Template_Delete => "Delete template";
    public string Template_NoInstructions => "{0} can’t be given instructions as it starts: leave them empty, or choose another agent.";
    public string Template_NameTaken => "You already have a template called {0}: edit it instead.";
    public string Tip_States => "Agents show their state here.";
    public string Tip_Palette => "{0} finds every terminal and command.";
    public string Tip_KeepsRunning => "The program keeps running. Open it again from the sidebar.";
    public string Tip_GotIt => "Got it";
}
