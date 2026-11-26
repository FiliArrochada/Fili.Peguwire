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
            var hue = PastureLooks.Hue(season);
            var tinted = PastureLooks.Ground(ground, season);
            Assert.True(Math.Abs(tinted.G - ground.G) <= Math.Abs(hue.G - ground.G) / 2.0, $"{season}: {tinted}");
            Assert.True(PastureLooks.Wash(season).A < 0x20, $"{season}'s wash is faint");
        }
    }

    [Fact]
    public void Every_sheep_but_a_gone_one_has_a_bell_with_a_dark_hook_and_its_workspaces_colour()
    {
        foreach (var pose in new[] { PastureArt.Standing, PastureArt.Grazing, PastureArt.Calling, PastureArt.LyingDown })
        {
            var bell = PastureArt.Bell(pose);
            Assert.NotNull(bell);
            Assert.False(bell.IsMoving); // a bell never moves, or rings
            Assert.Equal([SpriteInk.Outline, SpriteInk.Mark], bell.Layers.Select(l => l.Ink));
        }
        Assert.Null(PastureArt.Bell(PastureArt.Gone));
    }

    [Fact]
    public void A_bell_hangs_against_its_sheep_never_in_the_air()
    {
        // At least one of a bell's pixels touches (or covers) one of its sheep's: it hangs at the neck.
        foreach (var pose in new[] { PastureArt.Standing, PastureArt.Grazing, PastureArt.Calling, PastureArt.LyingDown })
        {
            var sheep = pose.Silhouette(0);
            var bell = PastureArt.Bell(pose)!.Silhouette(0);
            Assert.Contains(bell, p => sheep.Contains(p) || sheep.Contains((p.X - 1, p.Y)) || sheep.Contains((p.X + 1, p.Y)) || sheep.Contains((p.X, p.Y - 1)));
        }
    }

    [Fact]
    public void Bells_and_seasons_are_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.False(vm.PastureBells);
        Assert.Null(vm.PastureSeasons.Value);
        Assert.Equal([null, PastureLooks.North, PastureLooks.South], vm.SeasonChoices.Select(c => c.Value));

        vm.PastureBells = true;
        vm.PastureSeasons = vm.SeasonChoices.Single(c => c.Value == PastureLooks.South);
        vm.SaveCommand.Execute(null);

        Assert.True(Assert.Single(saved).PastureBells);
        Assert.Equal(PastureLooks.South, saved[0].PastureSeasons);
        Assert.Equal(PastureLooks.South, new SettingsViewModel(saved[0], _ => { }, mac: false).PastureSeasons.Value);
    }

    [Fact]
    public void An_unknown_seasons_word_in_the_file_reads_as_no_seasons()
    {
        var vm = new SettingsViewModel(new AppSettings { PastureSeasons = "east" }, _ => { }, mac: false);

        Assert.Null(vm.PastureSeasons.Value);
    }
}
