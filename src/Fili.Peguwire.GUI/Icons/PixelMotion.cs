using Avalonia.Threading;

namespace Fili.Peguwire.Icons;

/// <summary>
/// One clock for every moving picture (each an <see cref="IPixelStepper"/>: a <see cref="PixelIcon"/>,
/// or a scene drawn by hand): a step every <see cref="Interval"/>, running only while one is on screen
/// and motion is allowed. Off, every picture rests on its first frame.
/// </summary>
/// <remarks>
/// Stepped, not animated per frame: seven redraws a second of a few small icons, whatever the screen's
/// refresh rate, so a terminal flood keeps the UI thread. No picture alternates light and dark more
/// than three times a second (WCAG 2.3.1), and motion can be turned off in Settings (WCAG 2.2.2); by
/// default it follows the system's own setting (<see cref="Common.PlatformDefaults.SystemAllowsMotion"/>).
/// UI thread only. Static on purpose: one clock and one setting for every moving icon in the app, read
/// by drawing code that has no view model to carry them, as with <see cref="Pasture.PastureLooks"/>.
/// </remarks>
public static class PixelMotion
{
    /// <summary>The time between steps.</summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromMilliseconds(140);

    private static readonly HashSet<IPixelStepper> Steppers = [];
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
            foreach (var stepper in Steppers)
                stepper.Step();
        }
    }

    /// <summary>One step at once, as the timer takes it: for tests, which cannot wait for the clock.</summary>
    internal static void Advance()
    {
        _tick++;
        foreach (var stepper in Steppers.ToList())
            stepper.Step();
    }

    internal static void Register(IPixelStepper stepper)
    {
        Steppers.Add(stepper);
        Update();
    }

    internal static void Unregister(IPixelStepper stepper)
    {
        Steppers.Remove(stepper);
        Update();
    }

    private static void Update()
    {
        var run = _enabled && Steppers.Count > 0;
        if (run && _timer is null)
        {
            _timer = new DispatcherTimer(Interval, DispatcherPriority.Background, (_, _) =>
            {
                _tick++;
                foreach (var stepper in Steppers)
                    stepper.Step();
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
