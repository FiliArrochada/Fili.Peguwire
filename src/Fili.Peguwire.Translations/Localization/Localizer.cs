using System.ComponentModel;
using System.Globalization;
using Fili.Peguwire.Translations;

namespace Fili.Peguwire.Localization;

/// <summary>The language the app speaks.</summary>
/// <remarks>
/// Views bind through <see cref="Instance"/> with <c>{loc:Localize Some_Key}</c>, so changing
/// <see cref="Current"/> raises one property change and every label re-reads: the strings hang off an
/// object, not statics. View models take a <see cref="Localizer"/> by injection rather than reading
/// <see cref="Instance"/>, so a test can switch its own without changing another test's.
/// </remarks>
public sealed class Localizer : INotifyPropertyChanged
{
    ITranslations _current = LanguageCache.Default;

    /// <summary>The one the views bind to (and the app registers).</summary>
    public static Localizer Instance { get; } = new();

    /// <summary>The language in use. Observable: bindings follow it.</summary>
    public ITranslations Current
    {
        get => _current;
        private set
        {
            if (ReferenceEquals(_current, value))
                return;
            _current = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Current)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Every language compiled in, English first.</summary>
    public IReadOnlyList<ITranslations> Available => LanguageCache.Instances;

    /// <summary>
    /// Uses <paramref name="preference"/> (an ISO 639-2 code such as <c>por</c>, or a tag such as
    /// <c>pt-PT</c>); null or empty, or a language not compiled in, follows the system's language,
    /// then English. Never fails: the value comes from a settings file.
    /// </summary>
    public void SetLanguage(string? preference) =>
        Current = LanguageCache.Find(Normalize(preference))
            ?? LanguageCache.Find(CultureInfo.CurrentUICulture.ThreeLetterISOLanguageName)
            ?? LanguageCache.Default;

    static string? Normalize(string? preference)
    {
        if (string.IsNullOrWhiteSpace(preference))
            return null;
        var trimmed = preference.Trim();
        if (trimmed.Length == 3)
            return trimmed;
        try
        {
            return CultureInfo.GetCultureInfo(trimmed, predefinedOnly: true).ThreeLetterISOLanguageName;
        }
        catch (CultureNotFoundException)
        {
            return trimmed;
        }
    }
}
