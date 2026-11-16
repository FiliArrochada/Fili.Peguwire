using Avalonia.Threading;

namespace Fili.Peguwire.Icons;

/// <summary>
/// One clock for every moving <see cref="PixelIcon"/>: a step every <see cref="Interval"/>, running
/// only while one is on screen and motion is allowed. Off, every icon rests on its first frame.
/// </summary>
/// <remarks>
/// Stepped, not animated per frame: seven redraws a second of a few small icons, whatever the screen's
/// refresh rate, so a terminal flood keeps the UI thread. No picture alternates light and dark more
/// than three times a second (WCAG 2.3.1), and motion can be turned off in Settings (WCAG 2.2.2); by
/// default it follows the system's own setting (<see cref="Common.PlatformDefaults.SystemAllowsMotion"/>).
/// UI thread only.
/// </remarks>
public static class PixelMotion
{
    /// <summary>The time between steps.</summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromMilliseconds(140);

    private static readonly HashSet<PixelIcon> Icons = [];
    private static DispatcherTimer? _timer;
    private static long _tick;
    private static bool _enabled = true;

    /// <summary>The current step; zero (the resting frame) while motion is off.</summary>
    public static long Tick => _enabled ? _tick : 0;

    /// <summary>Whether icons move. Set from the settings at start and when they are saved.</summary>
    public static bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;
            _enabled = value;
            Update();
            foreach (var icon in Icons)
                icon.InvalidateVisual();
        }
    }

    internal static void Register(PixelIcon icon)
    {
        Icons.Add(icon);
        Update();
    }

    internal static void Unregister(PixelIcon icon)
    {
        Icons.Remove(icon);
        Update();
    }

    private static void Update()
    {
        var run = _enabled && Icons.Count > 0;
        if (run && _timer is null)
        {
            _timer = new DispatcherTimer(Interval, DispatcherPriority.Background, (_, _) =>
            {
                _tick++;
                foreach (var icon in Icons)
                    icon.Step();
            });
            _timer.Start();
        }
        else if (!run && _timer is not null)
        {
            _timer.Stop();
            _timer = null;
        }
    }
}
