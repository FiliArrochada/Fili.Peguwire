using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.ViewTests;

/// <summary>The companion's mascot, the Pasture's shepherd (owner, 2026-12-09).</summary>
public sealed class ShepherdPictureTests
{
    public static TheoryData<string> Variants => [Themes.Dark, Themes.Light, Themes.HighContrast];

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public void The_shepherd_shows_but_in_high_contrast_and_breathes_only_while_the_companion_is_active(string theme)
    {
        App.ApplyTheme(theme);
        var motion = PixelMotion.Enabled;
        PixelMotion.Enabled = true;
        var shepherd = new ShepherdPicture { Width = 28, Height = 28 };
        var window = new Window { Width = 200, Height = 200, Content = shepherd };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            Assert.Equal(theme != Themes.HighContrast, shepherd.IsVisible);

            var resting = new HashSet<int>();
            for (var i = 0; i < 15; i++)
            {
                PixelMotion.Advance();
                resting.Add(shepherd.Frame);
            }
            Assert.Equal([0], resting); // a resting shepherd stands still

            shepherd.Active = true;
            var breathing = new HashSet<int>();
            for (var i = 0; i < 15; i++)
            {
                PixelMotion.Advance();
                breathing.Add(shepherd.Frame);
            }
            Assert.Equal(5, breathing.Count); // every frame of its breath

            PixelMotion.Enabled = false;
            Assert.Equal(0, shepherd.Frame); // motion off: at rest even while active
        }
        finally
        {
            PixelMotion.Enabled = motion;
            window.Close();
        }
    }
}
