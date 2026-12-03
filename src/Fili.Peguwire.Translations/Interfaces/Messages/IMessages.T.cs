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
    string Template_Command { get; }
    string Template_CommandNote { get; }
    string Template_Instructions { get; }
    string Template_InstructionsNote { get; }
    string Template_NameError { get; }
    /// <summary>A new template's name is in use ({0}, the name).</summary>
    string Template_NameTaken { get; }
    /// <summary>Where it is written ({0}, the file's path on that computer).</summary>
    string Template_SavedAs { get; }
    string Template_NoFolder { get; }
    string Template_NoFrontmatter { get; }
}
