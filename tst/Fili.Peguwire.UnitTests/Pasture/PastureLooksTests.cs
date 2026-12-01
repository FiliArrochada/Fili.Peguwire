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

    [Theory]
    [InlineData(4, 59, DayLight.Night)]
    [InlineData(5, 0, DayLight.Dawn)]
    [InlineData(6, 59, DayLight.Dawn)]
    [InlineData(7, 0, DayLight.Day)]
    [InlineData(17, 59, DayLight.Day)]
    [InlineData(18, 0, DayLight.Dusk)]
    [InlineData(19, 59, DayLight.Dusk)]
    [InlineData(20, 0, DayLight.Night)]
    [InlineData(0, 0, DayLight.Night)]
    public void The_light_follows_the_hour_of_the_clock(int hour, int minute, DayLight expected) =>
        Assert.Equal(expected, PastureLooks.LightAt(new DateTime(2026, 12, 1, hour, minute, 0)));

    [Fact]
    public void Only_dawn_dusk_and_night_wash_the_field_and_night_darkens_it_most()
    {
        Assert.Null(PastureLooks.Wash(DayLight.Day));
        var (dawn, dusk, night) = (PastureLooks.Wash(DayLight.Dawn)!.Value, PastureLooks.Wash(DayLight.Dusk)!.Value, PastureLooks.Wash(DayLight.Night)!.Value);
        Assert.True(night.A > dusk.A && dusk.A >= dawn.A);
        Assert.True(night.R + night.G + night.B < dusk.R + dusk.G + dusk.B); // a dark wash, not a coloured one
    }

    [Fact]
    public void Day_and_night_is_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.False(vm.PastureDayNight);

        vm.PastureDayNight = true;
        vm.SaveCommand.Execute(null);

        Assert.True(Assert.Single(saved).PastureDayNight);
        Assert.True(new SettingsViewModel(saved[0], _ => { }, mac: false).PastureDayNight);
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
