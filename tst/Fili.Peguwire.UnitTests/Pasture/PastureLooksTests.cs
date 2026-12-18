using Avalonia.Media;
using Fili.Peguwire.Icons;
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
    public void A_season_only_tints_the_ground_a_third_of_the_way_so_it_stays_background()
    {
        var ground = Color.FromRgb(0x30, 0x30, 0x30);
        foreach (var season in Enum.GetValues<Season>())
        {
            var hue = PastureColours.Hue(season);
            var tinted = PastureColours.Ground(ground, season);
            Assert.True(Math.Abs(tinted.G - ground.G) <= Math.Abs(hue.G - ground.G) / 2.0, $"{season}: {tinted}");
            Assert.True(PastureColours.Wash(season).A < 0x20, $"{season}'s wash is faint");
        }
    }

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
    public void The_shepherds_shirt_is_undyed_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.Null(vm.PastureShirt.Value);
        Assert.Equal([null, "blue", "red", "green", "brown"], vm.ShirtChoices.Select(c => c.Value));
        Assert.All(vm.ShirtChoices.Skip(1), c => Assert.NotNull(PastureDyes.ShirtOf(c.Value))); // each choice has its dye

        vm.PastureShirt = vm.ShirtChoices.Single(c => c.Value == "green");
        vm.SaveCommand.Execute(null);

        Assert.Equal("green", Assert.Single(saved).PastureShirt);
        Assert.Equal("green", new SettingsViewModel(saved[0], _ => { }, mac: false).PastureShirt.Value);
        Assert.Null(new SettingsViewModel(new AppSettings { PastureShirt = "tartan" }, _ => { }, mac: false).PastureShirt.Value);
    }

    [Fact]
    public void A_dye_swaps_only_wool_or_cloth_never_the_outline_face_or_eyes()
    {
        Color[] untouched = [Color.FromRgb(15, 15, 15), Color.FromRgb(23, 23, 23), Color.FromRgb(235, 204, 162), Color.FromRgb(14, 19, 0), Color.FromRgb(255, 165, 169), Color.FromRgb(211, 160, 97)];
        foreach (var dye in PastureDyes.Fleeces.Concat(PastureDyes.Shirts))
        {
            Assert.Equal(5, dye.Swaps.Count);
            Assert.DoesNotContain(dye.Swaps.Keys, untouched.Contains);
            Assert.DoesNotContain(dye.Swaps.Values, untouched.Contains);
        }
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
    [Fact]
    public void The_shepherd_wears_the_shirt_chosen_and_a_word_this_build_lacks_is_undyed()
    {
        var changes = 0;
        void Changed() => changes++;
        PastureLooks.Changed += Changed;
        try
        {
            PastureLooks.Apply(new AppSettings { PastureShirt = "green" });
            Assert.Same(PastureDyes.ShirtOf("green"), PastureColours.Shirt);
            Assert.Equal("green", PastureColours.Shirt!.Key);
            Assert.Equal(1, changes); // drawn controls redraw

            PastureLooks.Apply(new AppSettings { PastureShirt = "green" });
            Assert.Equal(1, changes); // the same looks again: nothing to redraw

            PastureLooks.Apply(new AppSettings { PastureShirt = "tartan" }); // a newer build's word
            Assert.Null(PastureColours.Shirt);

            PastureLooks.Apply(new AppSettings());
            Assert.Null(PastureColours.Shirt);
        }
        finally
        {
            PastureLooks.Changed -= Changed;
            PastureLooks.Apply(new AppSettings());
        }
    }
}
