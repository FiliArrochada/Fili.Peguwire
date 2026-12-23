using System.Globalization;
using System.Text.RegularExpressions;
using Fili.Peguwire.Localization;
using Fili.Peguwire.Translations;
using Fili.Peguwire.Translations.Interfaces;

namespace Fili.Peguwire.UnitTests;

public partial class LocalizationTests
{
    static readonly IReadOnlyList<System.Reflection.PropertyInfo> Keys = typeof(IMessages).GetProperties();

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [GeneratedRegex(@"\{loc:Localize (\w+)\}")]
    private static partial Regex LocalizeKey();

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    [Fact]
    public void Every_key_a_view_uses_exists()
    {
        var known = Keys.Select(k => k.Name).ToHashSet();
        var views = Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        var used = views.SelectMany(f => LocalizeKey().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Key: m.Groups[1].Value))).ToList();

        Assert.NotEmpty(used);
        Assert.DoesNotContain(used, u => !known.Contains(u.Key));
    }

    [Fact]
    public void Four_languages_English_first()
    {
        Assert.Equal(["eng", "spa", "fra", "por"], LanguageCache.Instances.Select(l => l.Iso6392));
        Assert.Equal("eng", LanguageCache.Default.Iso6392);
    }

    public static TheoryData<string> Languages() => [.. LanguageCache.Instances.Select(l => l.Iso6392)];

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_string_is_there_with_the_same_placeholders_as_English(string iso)
    {
        var language = LanguageCache.Find(iso)!;
        foreach (var key in Keys)
        {
            var text = (string)key.GetValue(language)!;
            var english = (string)key.GetValue(LanguageCache.Default)!;
            Assert.False(string.IsNullOrWhiteSpace(text), $"{iso} {key.Name} is empty");
            Assert.Equal(Placeholder().Matches(english).Select(m => m.Value).Order(), Placeholder().Matches(text).Select(m => m.Value).Order());
        }
    }

    /// <summary>
    /// UTF-8 read back as Windows-1252 and saved again ("telemÃ³vel", "Associerâ€¦"): an edit through a
    /// tool with the wrong code page. It compiles and reads as garbage on screen.
    /// </summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void No_string_is_double_encoded(string iso)
    {
        var language = LanguageCache.Find(iso)!;
        var broken = Keys.Select(k => (k.Name, Text: (string)k.GetValue(language)!))
            .Where(k => k.Text.Contains('Ã') || k.Text.Contains("â€") || k.Text.Contains('Â'))
            .Select(k => $"{k.Name}: {k.Text}");
        Assert.Empty(broken);
    }

    /// <summary>
    /// Spanish addresses the person as <i>usted</i>, as most of its strings and the guide always did (2026-12-14):
    /// the words that only <i>tú</i> uses never appear. Third-person forms ("cada persona elige") are not caught.
    /// </summary>
    [Fact]
    public void Spanish_addresses_the_person_as_usted()
    {
        var spanish = LanguageCache.Find("spa")!;
        var tu = new System.Text.RegularExpressions.Regex(
            @"\b(tú|tus?|te|ti|contigo|tuya|tuyo|puedes|quieres|tienes|debes|necesitas|elígelo|termínalo|actívalo|ábrelo|preguntarte|miraste|elegiste|detuviste|déjalo|quítasela)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // What Peguwire types into an agent speaks to the agent, not the person.
        string[] toAgents = ["NewTerminal_ReadTask", "Handoff_Request", "Handoff_Read"];
        var familiar = Keys.Select(k => (k.Name, Text: (string)k.GetValue(spanish)!))
            .Where(k => !toAgents.Contains(k.Name) && tu.IsMatch(k.Text))
            .Select(k => $"{k.Name}: {k.Text}");
        Assert.Empty(familiar);
    }

    [Theory]
    [InlineData("por", "por")]
    [InlineData("pt-PT", "por")]
    [InlineData("fr", "fra")]
    [InlineData("es-ES", "spa")]
    [InlineData("eng", "eng")]
    public void A_preference_picks_its_language(string preference, string iso)
    {
        var localizer = new Localizer();
        localizer.SetLanguage(preference);
        Assert.Equal(iso, localizer.Current.Iso6392);
    }

    [Fact]
    public void No_preference_follows_the_system_then_English()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            var localizer = new Localizer();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            localizer.SetLanguage(null);
            Assert.Equal("fra", localizer.Current.Iso6392);

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP"); // not compiled in
            localizer.SetLanguage("xx");
            Assert.Equal("eng", localizer.Current.Iso6392);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    /// <summary>A plain space there lets the line break between the word and its colon.</summary>
    [Fact]
    public void French_puts_a_no_break_space_before_high_punctuation()
    {
        var french = LanguageCache.Find("fra")!;
        Assert.Contains(" :", french.Main_EmptyPane);
        var plain = Keys.Select(k => (k.Name, Text: (string)k.GetValue(french)!))
            .Where(k => k.Text.Contains(" :") || k.Text.Contains(" ;") || k.Text.Contains(" ?") || k.Text.Contains(" !"))
            .Select(k => $"{k.Name}: {k.Text}");
        Assert.Empty(plain);
    }
}
