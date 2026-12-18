using Avalonia.Layout;
using Fili.Peguwire.Icons;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// How the Pasture's sprites are scaled: each art pixel a whole number of screen pixels, like
/// <see cref="PixelIcon"/>, so the sheets' corners land on screen pixels.
/// </summary>
internal static class PastureDrawing
{
    /// <summary>One art pixel in device-independent pixels, for a spot of <paramref name="spotSize"/> on a <paramref name="grid"/>.</summary>
    public static double Unit(Layoutable visual, double spotSize, int grid)
    {
        var scaling = LayoutHelper.GetLayoutScale(visual);
        return PixelIcon.PixelsPerUnit(spotSize, grid, scaling) / scaling;
    }
}
