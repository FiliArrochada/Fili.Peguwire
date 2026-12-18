using Avalonia;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Where the opening window goes when its usual size does not fit the screen: shrunk to the working
/// area (never below its minimum) and centred on it, so the status bar and the update strip stay on
/// screen. A window that fits is left where the system put it.
/// </summary>
public static class WindowFit
{
    /// <summary>The size (in the window's units) and place (in screen pixels), or null when it fits.</summary>
    public static (double Width, double Height, PixelPoint Position)? On(
        PixelRect work, double scaling, double width, double height, double minWidth, double minHeight)
    {
        if (scaling <= 0 || work.Width <= 0 || work.Height <= 0)
            return null;
        var areaWidth = work.Width / scaling;
        var areaHeight = work.Height / scaling;
        if (width <= areaWidth && height <= areaHeight)
            return null;
        var fitWidth = Math.Max(minWidth, Math.Min(width, areaWidth));
        var fitHeight = Math.Max(minHeight, Math.Min(height, areaHeight));
        var x = work.X + (int)Math.Max(0, (work.Width - fitWidth * scaling) / 2);
        var y = work.Y + (int)Math.Max(0, (work.Height - fitHeight * scaling) / 2);
        return (fitWidth, fitHeight, new PixelPoint(x, y));
    }
}
