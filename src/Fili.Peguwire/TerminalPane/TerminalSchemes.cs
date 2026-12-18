namespace Fili.Peguwire.TerminalPane;

/// <summary>
/// The terminal colour schemes a workspace can use: the ones the terminal control ships
/// (<c>ColorScheme.FromName</c>). An unknown name, from a newer Peguwire or another control, falls
/// back to the default there and is kept in the document as it was.
/// </summary>
public static class TerminalSchemes
{
    public const string Campbell = "Campbell";
    public const string OneHalfDark = "One Half Dark";
    public const string SolarizedDark = "Solarized Dark";

    /// <summary>The default, used when a workspace names none.</summary>
    public const string Default = Campbell;

    /// <summary>In menu order.</summary>
    public static IReadOnlyList<string> All { get; } = [Campbell, OneHalfDark, SolarizedDark];
}
