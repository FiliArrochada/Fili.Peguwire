using System.Reflection;

namespace Fili.Peguwire.Translations;

/// <summary>Every language compiled into this assembly, discovered once.</summary>
/// <remarks>Reflection rather than a kept list: adding a language is adding a class and nothing else.</remarks>
public static class LanguageCache
{
    static readonly IReadOnlyList<ITranslations> Languages =
    [
        .. Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(ITranslations).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .Select(t => (ITranslations)Activator.CreateInstance(t)!)
            // English first (the source), then by name: the order the picker shows.
            .OrderBy(t => t.Iso6392 == "eng" ? 0 : 1)
            .ThenBy(t => t.DisplayName, StringComparer.Ordinal),
    ];

    /// <summary>All languages: English first, then by name.</summary>
    public static IReadOnlyList<ITranslations> Instances => Languages;

    /// <summary>English: the source language, and the fallback for a system language this build does not carry.</summary>
    public static ITranslations Default => Find("eng") ?? Languages[0];

    /// <summary>The language for an ISO 639-2 code, or null when it is not compiled in.</summary>
    public static ITranslations? Find(string? iso6392) =>
        string.IsNullOrWhiteSpace(iso6392)
            ? null
            : Languages.FirstOrDefault(t => t.Iso6392.Equals(iso6392.Trim(), StringComparison.OrdinalIgnoreCase));
}
