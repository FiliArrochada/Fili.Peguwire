using Avalonia.Media;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's looks: seasons by hemisphere, bells on every sheep, both kept as chosen.</summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the GUI (its dyes and colours), which the core tests do not reference.
public class PastureLooksTests
{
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
    public void A_dye_swaps_only_cloth_never_the_outline_face_or_eyes()
    {
        Color[] untouched = [Color.FromRgb(15, 15, 15), Color.FromRgb(23, 23, 23), Color.FromRgb(235, 204, 162), Color.FromRgb(14, 19, 0), Color.FromRgb(255, 165, 169), Color.FromRgb(211, 160, 97)];
        foreach (var dye in PastureDyes.Shirts)
        {
            Assert.Equal(5, dye.Swaps.Count);
            Assert.DoesNotContain(dye.Swaps.Keys, untouched.Contains);
            Assert.DoesNotContain(dye.Swaps.Values, untouched.Contains);
        }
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
