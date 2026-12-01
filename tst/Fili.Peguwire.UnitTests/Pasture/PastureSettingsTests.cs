using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's window settings, its shortcut, and how large a paddock draws its sheep.</summary>
public class PastureSettingsTests
{
    [Theory]
    [InlineData(3, 0, 72.0)]      // width not known yet: by the count alone
    [InlineData(3, 1000, 72.0)]
    [InlineData(8, 288, 72.0)]    // four to a row just fit
    [InlineData(8, 200, 48.0)]    // they do not at 72: smaller
    [InlineData(24, 1000, 48.0)]
    [InlineData(25, 1000, 24.0)]
    [InlineData(40, 1000, 24.0)]
    [InlineData(41, 1000, null)]  // too many: state pictures, as the sidebar shows them
    [InlineData(4, 90, null)]     // too narrow even at the smallest
    [InlineData(2, 100, 48.0)]    // two sheep need room for two, not four
    public void A_paddock_draws_its_sheep_as_large_as_count_and_width_allow(int count, double width, double? expected) =>
        Assert.Equal(expected, PastureLayout.SpotSizeFor(count, width));

    [Theory]
    [InlineData(8, 672, 3)]      // four sprite spots (48) and the fence round them (2 × 16) at 3: (192 + 32) × 3
    [InlineData(8, 671, 2)]      // a pixel short: smaller
    [InlineData(2, 256, 2)]      // two need room for two: (96 + 32) × 2
    [InlineData(24, 2000, 2)]    // a crowd is never drawn large, however wide
    [InlineData(4, 200, null)]   // too narrow even at 1: (192 + 32) × 1
    [InlineData(41, 4000, null)] // too many
    public void A_sprite_paddock_leaves_room_for_its_fence(int count, double width, int? expected) =>
        Assert.Equal(expected, PastureLayout.ScaleFor(count, width, SheepLife.SpotWidth, 2 * 16));

    [Fact]
    public void Open_at_start_and_keep_on_top_are_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.False(vm.PastureAtStart);
        Assert.False(vm.PastureOnTop);

        vm.PastureAtStart = true;
        vm.PastureOnTop = true;
        vm.SaveCommand.Execute(null);

        Assert.True(Assert.Single(saved).PastureAtStart);
        Assert.True(saved[0].PastureOnTop);
        var again = new SettingsViewModel(saved[0], _ => { }, mac: false);
        Assert.True(again.PastureAtStart);
        Assert.True(again.PastureOnTop);
    }

    [Fact]
    public void Turned_off_again_they_leave_nothing_in_the_file()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings { PastureAtStart = true, PastureOnTop = true }, saved.Add, mac: false);

        vm.PastureAtStart = false;
        vm.PastureOnTop = false;
        vm.SaveCommand.Execute(null);

        Assert.Null(Assert.Single(saved).PastureAtStart);
        Assert.Null(saved[0].PastureOnTop);
    }

    [Fact]
    public void The_windows_place_is_kept_in_the_settings_file()
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-pasture-").FullName;
        try
        {
            var file = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(file);
            var place = new WindowPlace { X = -1200, Y = 40, Width = 640, Height = 360 }; // a screen left of the main one

            store.Update(s => s with { PasturePlace = place });

            Assert.Equal(place, new SettingsStore(file).Current.PasturePlace);
            Assert.Contains("PasturePlace", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void The_pasture_has_a_shortcut_of_its_own_and_takes_no_other()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: false);

        Assert.Equal("Ctrl+Shift+H", map.Gesture(ChordMap.Pasture));
        Assert.Equal(ChordMap.Pasture, map.Find(Avalonia.Input.Key.H, Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Shift));
        Assert.Equal(ChordMap.Actions.Count, ChordMap.Actions.Select(a => a.Default).Distinct().Count()); // no default shared
        Assert.NotEqual(ChordMap.Pasture, ChordMap.Actions.Single(a => a.Id == ChordMap.Pasture).Title); // named, not its id
    }
}
