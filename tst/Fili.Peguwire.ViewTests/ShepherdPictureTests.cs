using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

    /// <summary>
    /// The shepherd stands beside each of the companion's lines and never beside the person's (owner, 2026-12-11), at
    /// rest; in High Contrast none shows, as the line's name already says who spoke.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public void The_shepherd_stands_beside_each_companion_line_and_not_the_persons(string theme)
    {
        App.ApplyTheme(theme);
        var view = new CompanionView();
        var window = new Window { Width = 400, Height = 600, Content = view };
        window.Show();
        var list = view.GetVisualDescendants().OfType<ItemsControl>().Single(i => i.Name == "LineList");
        list.ItemsSource = new[]
        {
            new CompanionLine("You", "Who needs me?", IsPerson: true, IsState: false, Usage: null),
            new CompanionLine("Companion", "Nobody is waiting for you.", IsPerson: false, IsState: false, Usage: null),
            new CompanionLine("Companion", "Stopped.", IsPerson: false, IsState: true, Usage: null),
        };
        Dispatcher.UIThread.RunJobs();
        try
        {
            var shown = list.ContainerFromIndex(0)!.GetVisualDescendants().OfType<ShepherdPicture>()
                .Concat(list.ContainerFromIndex(1)!.GetVisualDescendants().OfType<ShepherdPicture>())
                .Concat(list.ContainerFromIndex(2)!.GetVisualDescendants().OfType<ShepherdPicture>())
                .Select(s => s.IsEffectivelyVisible).ToList();
            var sprites = theme != Themes.HighContrast;
            Assert.Equal([false, sprites, sprites], shown);
            Assert.All(list.GetVisualDescendants().OfType<ShepherdPicture>(), s => Assert.False(s.Active));
        }
        finally
        {
            window.Close();
        }
    }
}
