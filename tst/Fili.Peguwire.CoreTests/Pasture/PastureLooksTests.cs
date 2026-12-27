using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's looks: seasons by hemisphere, bells on every sheep, both kept as chosen.</summary>
public class PastureLooksTests
{
    [Theory]
    [InlineData(3, "north", Season.Spring)]
    [InlineData(7, "north", Season.Summer)]
    [InlineData(10, "north", Season.Autumn)]
    [InlineData(1, "north", Season.Winter)]
    [InlineData(12, "north", Season.Winter)]
    [InlineData(7, "south", Season.Winter)]   // July is winter in the south
    [InlineData(1, "south", Season.Summer)]
    [InlineData(4, "south", Season.Autumn)]
    [InlineData(10, "south", Season.Spring)]
    public void The_season_follows_the_month_and_the_hemisphere(int month, string hemisphere, Season expected) =>
        Assert.Equal(expected, PastureLooks.SeasonOn(new DateTime(2026, month, 15), hemisphere));

    [Theory]
    [InlineData(null)]
    [InlineData("east")] // a word a newer build might write: no seasons, never a guess
    public void No_hemisphere_means_no_seasons(string? hemisphere) =>
        Assert.Null(PastureLooks.SeasonOn(new DateTime(2026, 7, 15), hemisphere));

    [Fact]
    public void Seasons_are_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.Null(vm.PastureSeasons.Value);
        Assert.Equal([null, PastureLooks.North, PastureLooks.South], vm.SeasonChoices.Select(c => c.Value));

        vm.PastureSeasons = vm.SeasonChoices.Single(c => c.Value == PastureLooks.South);
        vm.SaveCommand.Execute(null);

        Assert.Equal(PastureLooks.South, Assert.Single(saved).PastureSeasons);
        Assert.Equal(PastureLooks.South, new SettingsViewModel(saved[0], _ => { }, mac: false).PastureSeasons.Value);
    }

    [Fact]
    public void An_unknown_seasons_word_in_the_file_reads_as_no_seasons()
    {
        var vm = new SettingsViewModel(new AppSettings { PastureSeasons = "east" }, _ => { }, mac: false);

        Assert.Null(vm.PastureSeasons.Value);
    }
}

/// <summary>The shirt chosen is the one the shepherd is drawn in; the looks are shared, so these run alone.</summary>
[Collection(nameof(PastureLooksCollection))]
public class PastureShirtTests
{
}
