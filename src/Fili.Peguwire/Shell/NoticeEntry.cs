namespace Fili.Peguwire.Shell;

/// <summary>A notice as it was shown (UX-008): its words, when, and whether it was an error.</summary>
public sealed record NoticeEntry(string Text, DateTimeOffset At, bool IsError)
{
    /// <summary>The time it was shown, in this machine's clock and the app's language.</summary>
    public string Time => Terminals.AgentTexts.ShortTime(At.ToLocalTime(),System.Globalization.CultureInfo.GetCultureInfo(Localization.Texts.Tr.CultureName));
}
