namespace Fili.Peguwire.Translations.Interfaces;

/// <summary>Every user-facing string the app needs, as a contract.</summary>
/// <remarks>
/// <para>
/// The members live in <c>Messages/</c>, one file per initial letter; each language class is split
/// the same way under <c>Languages/</c>.
/// </para>
/// <para>
/// Keys are <c>Area_Thing</c>, the area being the screen or concept rather than the control: a key
/// named for its control has to be renamed when the control changes, and nobody ever does. A member
/// documented "Takes …" is a format string for <c>string.Format</c>, with the same placeholders in
/// every language (tested).
/// </para>
/// <para>
/// Not here, and never translated: the wordmark, Herdr Core's own words (status words a program
/// reports, terminal names, the core's error messages), commands and paths (<c>hc connect</c>).
/// </para>
/// </remarks>
public partial interface IMessages;
