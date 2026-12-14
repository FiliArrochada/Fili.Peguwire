using Avalonia;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The opening window shrinks to a screen it would overflow, and stays put on one it fits.</summary>
public class WindowFitTests
{
    [Fact]
    public void A_window_that_fits_is_left_where_the_system_put_it()
    {
        Assert.Null(WindowFit.On(new PixelRect(0, 0, 1920, 1040), 1, 1280, 800, 640, 400));
        // 2560x1400 pixels at 200% is a 1280x700 area: 800 high does not fit.
        Assert.NotNull(WindowFit.On(new PixelRect(0, 0, 2560, 1400), 2, 1280, 800, 640, 400));
    }

    [Fact]
    public void A_window_taller_than_the_working_area_shrinks_to_it_and_is_centred()
    {
        // A 1280x720 screen with a 48-pixel taskbar: the bottom of a 1280x800 window would be hidden.
        var fit = WindowFit.On(new PixelRect(0, 0, 1280, 672), 1, 1280, 800, 640, 400);

        Assert.NotNull(fit);
        Assert.Equal(1280, fit.Value.Width);
        Assert.Equal(672, fit.Value.Height);
        Assert.Equal(new PixelPoint(0, 0), fit.Value.Position);
    }

    [Fact]
    public void Scaling_and_a_second_screen_are_counted_and_the_minimum_holds()
    {
        // 1920x1032 pixels at 150% is 1280x688 in the window's units, on a screen right of the first.
        var fit = WindowFit.On(new PixelRect(1920, 0, 1920, 1032), 1.5, 1400, 800, 640, 400);

        Assert.NotNull(fit);
        Assert.Equal(1280, fit.Value.Width);
        Assert.Equal(688, fit.Value.Height);
        Assert.Equal(new PixelPoint(1920, 0), fit.Value.Position);

        // Smaller than the minimum: the minimum, from the area's corner.
        var tiny = WindowFit.On(new PixelRect(100, 50, 600, 300), 1, 1280, 800, 640, 400);
        Assert.Equal(640, tiny!.Value.Width);
        Assert.Equal(400, tiny.Value.Height);
        Assert.Equal(new PixelPoint(100, 50), tiny.Value.Position);
    }
}
