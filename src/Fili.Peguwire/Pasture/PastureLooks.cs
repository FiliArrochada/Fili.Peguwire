using Avalonia.Media;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.Pasture;

/// <summary>A time of year, for the field's colours.</summary>
public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>
/// The Pasture's looks (docs/design/20 §3), chosen in Settings › Pasture and kept on this device: bells
/// on the sheep, and a field that follows the seasons. Both are free and off by default; neither adds
/// information nor rewards anything, and neither moves. Set on the UI thread at start and when the
/// settings are saved; drawn controls redraw on <see cref="Changed"/>.
/// </summary>
public static class PastureLooks
{
    /// <summary>The words settings use for a hemisphere, frozen once published.</summary>
    public const string North = "north", South = "south";

    /// <summary>Each sheep wears a bell in its workspace's colour.</summary>
    public static bool Bells { get; private set; }

    /// <summary>Whose seasons the field follows: <see cref="North"/>, <see cref="South"/>, or null (no seasons).</summary>
    public static string? Hemisphere { get; private set; }

    /// <summary>The looks changed: drawn controls redraw.</summary>
    public static event Action? Changed;

    /// <summary>Takes the looks from the settings.</summary>
    public static void Apply(AppSettings settings)
    {
        var hemisphere = settings.PastureSeasons is North or South ? settings.PastureSeasons : null;
        if (Bells == (settings.PastureBells == true) && Hemisphere == hemisphere)
            return;
        (Bells, Hemisphere) = (settings.PastureBells == true, hemisphere);
        Changed?.Invoke();
    }

    /// <summary>
    /// The season on <paramref name="date"/> by meteorological seasons (whole months: spring is March to
    /// May in the north); the south's is six months on. Null for no hemisphere.
    /// </summary>
    public static Season? SeasonOn(DateTime date, string? hemisphere)
    {
        if (hemisphere is not (North or South))
            return null;
        var month = hemisphere == South ? (date.Month + 5) % 12 + 1 : date.Month;
        return month switch
        {
            3 or 4 or 5 => Season.Spring,
            6 or 7 or 8 => Season.Summer,
            9 or 10 or 11 => Season.Autumn,
            _ => Season.Winter,
        };
    }

    /// <summary>The season now, as chosen; null when the field keeps its plain colours.</summary>
    public static Season? Now => SeasonOn(DateTime.Now, Hemisphere);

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
