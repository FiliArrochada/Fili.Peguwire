using Avalonia.Media;

namespace Fili.Peguwire.Pasture;

/// <summary>What the Pasture's looks (<see cref="PastureLooks"/>) look like: the seasons' colours and the shirt's dye.</summary>
public static class PastureColours
{
    /// <summary>What the shepherd wears (a dye over the farmer's undyed shirt); null: undyed, or a word this build lacks.</summary>
    public static SpriteDye? Shirt => PastureDyes.ShirtOf(PastureLooks.Shirt);

    /// <summary>A season's hue: spring grass, summer straw, autumn bracken, winter frost.</summary>
    public static Color Hue(Season season) => season switch
    {
        Season.Spring => Color.FromRgb(0x6F, 0xBF, 0x5A),
        Season.Summer => Color.FromRgb(0xC9, 0xB4, 0x4A),
        Season.Autumn => Color.FromRgb(0xB8, 0x74, 0x3A),
        _ => Color.FromRgb(0xA9, 0xC4, 0xD6),
    };

    /// <summary>
    /// <paramref name="ground"/> (the theme's quiet ground colour) moved a third of the way to the season's
    /// hue: the fence and trodden ground stay low-contrast background in every theme.
    /// </summary>
    public static Color Ground(Color ground, Season season)
    {
        var hue = Hue(season);
        static byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) / 3.0);
        return Color.FromArgb(ground.A, Mix(ground.R, hue.R), Mix(ground.G, hue.G), Mix(ground.B, hue.B));
    }

    /// <summary>The faint wash of the season over a paddock's grass.</summary>
    public static Color Wash(Season season)
    {
        var hue = Hue(season);
        return Color.FromArgb(0x14, hue.R, hue.G, hue.B);
    }
}
