namespace Fili.Peguwire.Shell;

/// <summary>
/// One entry of the bar's language menu: a language's ISO 639-2 code (null: follow the system), its name in
/// itself (or "Same as the system"), its flag's country (null for the system's, shown with a glyph), and
/// whether it is the one chosen.
/// </summary>
public sealed record LanguageMenuEntry(string? Code, string Name, string? FlagCountry, bool IsCurrent);
