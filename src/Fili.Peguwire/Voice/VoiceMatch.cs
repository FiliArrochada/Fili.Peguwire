namespace Fili.Peguwire.Voice;

/// <summary>Which installed voice speaks the app's language: its own or none (docs/design/29-companion/07).</summary>
public static class VoiceMatch
{
    /// <summary>
    /// The culture among <paramref name="installed"/> that speaks <paramref name="language"/>: the same
    /// culture first ("pt-PT"); then, for a language named without a region ("en"), any of its regions;
    /// then, for one with a region, the language named alone ("pt", espeak-ng's European Portuguese).
    /// Never another region ("pt-BR" for "pt-PT") and never another language: null instead, which is silence.
    /// </summary>
    public static string? Pick(IEnumerable<string> installed, string language)
    {
        var list = installed.Where(c => c is { Length: > 0 }).ToList();
        if (list.FirstOrDefault(c => Same(c, language)) is { } exact)
            return exact;
        var dash = language.IndexOf('-');
        if (dash < 0)
            return list.FirstOrDefault(c => c.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase));
        return list.FirstOrDefault(c => Same(c, language[..dash]));
    }

    static bool Same(string a, string b) => string.Equals(a.Replace('_', '-'), b, StringComparison.OrdinalIgnoreCase);
}
