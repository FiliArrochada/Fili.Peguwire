using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's start setting, its shortcut, and how large a paddock draws its sheep.</summary>
public class PastureSettingsTests
{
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
    public void The_pasture_has_a_shortcut_of_its_own_and_takes_no_other()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: false);

        Assert.Equal("Ctrl+Shift+H", map.Gesture(ChordMap.Pasture));
        Assert.Equal(ChordMap.Pasture, map.Find(Fili.Peguwire.Shell.ChordKey.H, Fili.Peguwire.Shell.ChordModifiers.Control | Fili.Peguwire.Shell.ChordModifiers.Shift));
        Assert.Equal(ChordMap.Actions.Count, ChordMap.Actions.Select(a => a.Default).Distinct().Count()); // no default shared
        Assert.NotEqual(ChordMap.Pasture, ChordMap.Actions.Single(a => a.Id == ChordMap.Pasture).Title); // named, not its id
    }
}
