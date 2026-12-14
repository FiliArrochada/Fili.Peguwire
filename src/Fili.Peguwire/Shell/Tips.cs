namespace Fili.Peguwire.Shell;

/// <summary>
/// The one-time teaching tips (design 19 §4 D): three at most, each shown once, when the person first reaches
/// what it is about, never on a timer and never for an error or a status. The words are kept in
/// <c>AppSettings.TipsSeen</c> once shown: frozen.
/// </summary>
public static class Tips
{
    /// <summary>By a sidebar row's state icon, the first time one shows a state.</summary>
    public const string States = "states";

    /// <summary>By the palette's chord, once there is a terminal to find (where a keyboard is the usual way in).</summary>
    public const string Palette = "palette";

    /// <summary>After a pane whose program was running is first closed: it goes on.</summary>
    public const string KeepsRunning = "keeps-running";
}
