namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Terminal_NeedsYou { get; }
    string Terminal_NeedsYouKind { get; }
    string Terminal_Working { get; }
    /// <summary>Working, with the percentage the program reported ({0}, 0–100) in the language's own form.</summary>
    string Terminal_WorkingProgress { get; }
    string Terminal_Done { get; }
    string Terminal_Idle { get; }
    string Terminal_Unread { get; }
    string Terminal_Kept { get; }
    string Terminal_StartedBy { get; }
    string Terminal_SharesTree { get; }
    string Terminal_MayBeStuck { get; }
    string Terminal_SharesTreeWorking { get; }
    string Terminal_Started { get; }
    string Theme_System { get; }
    string Theme_Light { get; }
    string Theme_Dark { get; }
    string Theme_HighContrast { get; }
    /// <summary>The template editor's title, and the button that opens it for a new one.</summary>
    string Template_New { get; }
    string Template_Edit { get; }
    string Template_Description { get; }
    string Template_DescriptionNote { get; }
    string Template_Instructions { get; }
    string Template_InstructionsNote { get; }
    /// <summary>The agent a saved template starts.</summary>
    string Template_Agent { get; }
    /// <summary>Options after the agent's program.</summary>
    string Template_Options { get; }
    string Template_OptionsNote { get; }
    /// <summary>Where a saved template is kept.</summary>
    string Template_Everywhere { get; }
    /// <summary>No connected computer could keep it.</summary>
    string Template_NotSaved { get; }
    /// <summary>Deletes a saved template, on every computer.</summary>
    string Template_Delete { get; }
    /// <summary>The chosen agent takes no task as it starts ({0}, its name).</summary>
    string Template_NoInstructions { get; }
    /// <summary>A new template's name is in use ({0}, the name).</summary>
    string Template_NameTaken { get; }
    /// <summary>One-time tip by a sidebar row's state icon (design 19 §4 D).</summary>
    string Tip_States { get; }
    /// <summary>One-time tip by the palette's chord ({0}, the chord).</summary>
    string Tip_Palette { get; }
    /// <summary>One-time tip after a pane is first closed: its program goes on.</summary>
    string Tip_KeepsRunning { get; }
    /// <summary>Closes a tip.</summary>
    string Tip_GotIt { get; }
    /// <summary>Settings › Agents: the skill line of an agent's row (design 21 §10).</summary>
    string Teach_Skill { get; }
    string Teach_NotTaught { get; }
    /// <summary>Taught, by the version shown ({0}).</summary>
    string Teach_Taught { get; }
    string Teach_Outdated { get; }
    /// <summary>The skill file was changed since Peguwire wrote it, or is not Peguwire's.</summary>
    string Teach_Changed { get; }
    string Teach_Action { get; }
    /// <summary>The confirmation's button that teaches.</summary>
    string Teach_Go { get; }
    /// <summary>The skill line's Remove, as a screen reader says it (the row has another Remove).</summary>
    string Teach_RemoveName { get; }
    string Teach_All { get; }
    /// <summary>The confirmation's title ({0}, the agent).</summary>
    string Teach_Title { get; }
    string Teach_AllTitle { get; }
    /// <summary>What teaching does ({0}, the agent; {1}, where the command is copied).</summary>
    string Teach_Body { get; }
    /// <summary>What teaching every agent does ({0}, where the command is copied).</summary>
    string Teach_AllBody { get; }
    /// <summary>One file a confirmation writes ({0}, its path).</summary>
    string Teach_Writes { get; }
    /// <summary>After teaching ({0}, the agent).</summary>
    string Teach_Done { get; }
    string Teach_NotOurs { get; }
    /// <summary>Remove found the skill changed ({0}, its path).</summary>
    string Teach_ChangedSince { get; }
}
