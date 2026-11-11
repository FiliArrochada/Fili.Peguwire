using System.Globalization;
using Fili.Peguwire.Translations;

namespace Fili.Peguwire.Localization;

/// <summary>
/// Text built in code, in the current language: <c>using static Fili.Peguwire.Localization.Texts;</c>,
/// then <c>Tr.Main_Settings</c>, or <c>Fmt(Tr.Pane_Attaching, address)</c> for a format string.
/// </summary>
/// <remarks>
/// It reads <see cref="Localizer.Instance"/>, which starts in English: tests that build view models
/// directly see English unless they switch it. A view model's text is built when it updates, so a
/// language change shows in it at the next update (the window refreshes everything on a change).
/// </remarks>
public static class Texts
{
    /// <summary>The current language's strings.</summary>
    public static ITranslations Tr => Localizer.Instance.Current;

    /// <summary><paramref name="format"/> filled in with the current language's number rules.</summary>
    public static string Fmt(string format, params object?[] args) =>
        string.Format(CultureInfo.GetCultureInfo(Tr.CultureName), format, args);

    /// <summary>One of two forms by <paramref name="count"/>: <paramref name="one"/> for 1, else <paramref name="many"/> (both take the count as {0}).</summary>
    public static string Count(int count, string one, string many) => Fmt(count == 1 ? one : many, count);
}
