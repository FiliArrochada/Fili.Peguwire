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
    string Tab_Default { get; }
    string Tab_BadgeNeedsYou { get; }
    string Theme_System { get; }
    string Theme_Light { get; }
    string Theme_Dark { get; }
    string Theme_HighContrast { get; }
}
