using Fili.Peguwire.Localization;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Switches the app-wide language: runs alone, so no other test sees Portuguese.</summary>
[CollectionDefinition(nameof(LanguageSwitch), DisableParallelization = true)]
public sealed class LanguageSwitch;

[Collection(nameof(LanguageSwitch))]
public class LanguageSwitchTests
{
    [Fact]
    public void Text_built_in_code_follows_the_language()
    {
        try
        {
            Localizer.Instance.SetLanguage("por");
            var rows = new[] { T("t1"), T("t2", status: "working"), T("t3", status: "blocked"), T("t4", status: "working") }
                .Select(t => new TerminalItemViewModel(t)).ToList();
            var agents = new AgentsViewModel();
            agents.Sync(rows);

            Assert.Equal(("4 terminais · 2 a trabalhar", "1 precisa de si"), Shell.MainViewModel.StatusSummary(rows));
            Assert.Equal("saiu com 2", TerminalDisplayRules.EndedText("exited", 2));
            Assert.Equal("a trabalhar", rows[1].StateText);
            Assert.Equal("Precisa de si 1", agents.Groups[0].Header);

            // Back in English, the same rows say it again when they next update.
            Localizer.Instance.SetLanguage("eng");
            rows[1].Update(rows[1].Terminal);
            Assert.Equal("working", rows[1].StateText);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
