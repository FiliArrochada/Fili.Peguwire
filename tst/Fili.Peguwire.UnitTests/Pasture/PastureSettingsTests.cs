using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's start setting, its shortcut, and how large a paddock draws its sheep.</summary>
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
    public void Open_on_the_pasture_is_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.False(vm.PastureAtStart);

        vm.PastureAtStart = true;
        vm.SaveCommand.Execute(null);

        Assert.True(Assert.Single(saved).PastureAtStart);
        Assert.True(new SettingsViewModel(saved[0], _ => { }, mac: false).PastureAtStart);
    }

    [Fact]
    public void Turned_off_again_it_leaves_nothing_in_the_file()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings { PastureAtStart = true }, saved.Add, mac: false);

        vm.PastureAtStart = false;
        vm.SaveCommand.Execute(null);

        Assert.Null(Assert.Single(saved).PastureAtStart);
    }

    [Fact]
    public void A_file_from_when_the_pasture_had_its_own_window_still_loads_and_sheds_those_fields()
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-pasture-").FullName;
        try
        {
            var file = Path.Combine(dir, "settings.json");
            File.WriteAllText(file, """
                { "theme": "light", "pastureAtStart": true, "pastureOnTop": true,
                  "pasturePlace": { "x": -1200, "y": 40, "width": 640, "height": 360 } }
                """);
            var store = new SettingsStore(file);

            Assert.Equal("light", store.Current.Theme);
            Assert.True(store.Current.PastureAtStart);
            store.Update(s => s with { PastureBells = true });
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("pastureOnTop", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("pasturePlace", text, StringComparison.OrdinalIgnoreCase);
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
