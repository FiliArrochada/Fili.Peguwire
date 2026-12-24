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

            Assert.Equal(("4 terminais · 2 a trabalhar", "1 requer ação"), Shell.StatusBarViewModel.StatusSummary(rows));
            Assert.Equal("saiu com 2", TerminalDisplayRules.EndedText("exited", 2));
            Assert.Equal("a trabalhar", rows[1].StateText);
            Assert.Equal("Requer ação 1", agents.Groups[0].Header);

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

    [Fact]
    public async Task Settings_saved_from_the_window_are_kept_and_a_new_language_is_used_at_once()
    {
        await using var main = new MainViewModelTests();
        Settings.SettingsViewModel? dialog = null;
        main.View.SettingsRequested += d => dialog = d;
        try
        {
            main.Vm.OpenSettingsCommand.Execute(null);
            dialog!.Language = dialog.LanguageChoices.Single(c => c.Code == "fra");
            dialog.Theme = dialog.ThemeChoices.First(t => t != dialog.Theme);
            var theme = dialog.Theme;
            dialog.SaveCommand.Execute(null);

            Assert.Equal(("fra", theme), (main.Stored.Language, main.Stored.Theme));
            Assert.Equal("fra", Localizer.Instance.Current.Iso6392);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }

    [Fact]
    public async Task Saving_other_settings_leaves_the_language_in_use_alone()
    {
        await using var main = new MainViewModelTests();
        Settings.SettingsViewModel? dialog = null;
        main.View.SettingsRequested += d => dialog = d;
        try
        {
            Localizer.Instance.SetLanguage("fra"); // in use, though the settings follow the system
            main.Vm.OpenSettingsCommand.Execute(null);
            dialog!.Theme = dialog.ThemeChoices.First(t => t != dialog.Theme);
            dialog.SaveCommand.Execute(null);

            Assert.Equal("fra", Localizer.Instance.Current.Iso6392);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }

    [Fact]
    public async Task The_language_menu_saves_a_choice_marks_it_and_switches_with_no_view_listening()
    {
        await using var main = new MainViewModelTests();
        var vm = main.Vm;
        Settings.AppSettings? applied = null;
        main.View.SettingsApplied += s => applied = s;
        try
        {
            vm.SetLanguageCommand.Execute("por");

            Assert.Equal(("por", "por"), (vm.Language, applied?.Language));
            Assert.Equal("por", Localizer.Instance.Current.Iso6392);
            Assert.Equal("Idioma: Português", vm.LanguageTip);
            Assert.Equal(["por"], vm.LanguageMenu.Where(e => e.IsCurrent).Select(e => e.Code));
            // Every language offered has its flag; following the system has none (a glyph instead).
            Assert.All(vm.LanguageMenu.Skip(1), e => Assert.False(string.IsNullOrEmpty(e.FlagCountry)));
            Assert.Null(vm.LanguageMenu[0].FlagCountry);

            vm.SetLanguageCommand.Execute("");

            Assert.Null(vm.Language);
            Assert.True(vm.LanguageMenu[0].IsCurrent);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
