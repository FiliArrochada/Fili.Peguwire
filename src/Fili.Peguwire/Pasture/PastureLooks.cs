using Avalonia.Media;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.Pasture;

/// <summary>A time of year, for the field's colours.</summary>
public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>A time of day, for the field's light (design 23 G8: the clock only, a look, never a fact).</summary>
public enum DayLight { Day, Dawn, Dusk, Night }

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

    /// <summary>
    /// The Pasture is quiet (design 23 G8: "motion off or Quiet stops" the life layer): no sheep ambles and nothing
    /// bleats. Facts still show, and still change at once.
    /// </summary>
    public static bool Quiet { get; private set; }

    /// <summary>A bleat when an agent comes to need the person while no Peguwire window is active (design 20 §3: opt-in).</summary>
    public static bool Bleat { get; private set; }

    /// <summary>What the shepherd wears (a dye over the farmer's undyed shirt); null: undyed.</summary>
    public static SpriteDye? Shirt { get; private set; }

    /// <summary>The field's light follows this device's clock (<see cref="LightAt"/>).</summary>
    public static bool DayNight { get; private set; }

    /// <summary>The looks changed: drawn controls redraw.</summary>
    public static event Action? Changed;

    /// <summary>Takes the looks from the settings.</summary>
    public static void Apply(AppSettings settings)
    {
        var hemisphere = settings.PastureSeasons is North or South ? settings.PastureSeasons : null;
        var dayNight = settings.PastureDayNight == true;
        var shirt = PastureDyes.ShirtOf(settings.PastureShirt);
        var (quiet, bleat) = (settings.PastureQuiet == true, settings.PastureBleat == true);
        if (Bells == (settings.PastureBells == true) && Hemisphere == hemisphere && DayNight == dayNight && Shirt == shirt && Quiet == quiet && Bleat == bleat)
            return;
        (Bells, Hemisphere, DayNight, Shirt, Quiet, Bleat) = (settings.PastureBells == true, hemisphere, dayNight, shirt, quiet, bleat);
        _lightShown = Light;
        Changed?.Invoke();
    }

    /// <summary>
    /// The light at <paramref name="time"/>, by whole hours of the local clock: dawn 5 to 7, day 7 to 18, dusk 18 to 20,
    /// night 20 to 5. No sky is read: the same everywhere at the same hour, like the seasons by month.
    /// </summary>
    public static DayLight LightAt(DateTime time) => time.Hour switch
    {
        5 or 6 => DayLight.Dawn,
        >= 7 and < 18 => DayLight.Day,
        18 or 19 => DayLight.Dusk,
        _ => DayLight.Night,
    };

    /// <summary>The light now, when the field follows the clock; else always day.</summary>
    public static DayLight Light => DayNight ? LightAt(Clock()) : DayLight.Day;

    /// <summary>
    /// What a paddock's grass is washed with for <paramref name="light"/>; null by day. Only the ground and its fence
    /// take it: the sheep, their state pictures and the buildings are drawn over it unchanged, so a fact reads as
    /// clearly at night as at noon.
    /// </summary>
    public static Color? Wash(DayLight light) => light switch
    {
        DayLight.Dawn => Color.FromArgb(0x30, 0xFF, 0xB0, 0x90),
        DayLight.Dusk => Color.FromArgb(0x40, 0xE8, 0x80, 0x48),
        DayLight.Night => Color.FromArgb(0x90, 0x10, 0x18, 0x40),
        _ => null,
    };

    static DayLight _lightShown;
    static Avalonia.Threading.DispatcherTimer? _clock;

    /// <summary>
    /// Watches the clock for the light's next change, once a minute, and redraws when it comes. Started by the first
    /// field shown (on the UI thread, never before Avalonia starts); a check costs nothing while the light holds.
    /// </summary>
    internal static void FollowClock()
    {
        if (_clock is not null)
            return;
        _clock = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _clock.Tick += (_, _) => CheckLight();
        _clock.Start();
    }

    /// <summary>Redraws when the light differs from the one drawn; the clock's minute tick calls it.</summary>
    internal static void CheckLight()
    {
        if (Light == _lightShown)
            return;
        _lightShown = Light;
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
    public static Season? Now => SeasonOn(Clock(), Hemisphere);

    /// <summary>This device's local time; tests set another.</summary>
    internal static Func<DateTime> Clock { get; set; } = () => DateTime.Now;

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
