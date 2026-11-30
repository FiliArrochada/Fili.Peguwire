namespace Fili.Peguwire.Common;

/// <summary>
/// The system's notifications (docs/design/22 step 4, D15): an agent came to need the person, or a usage
/// limit reset, said while Peguwire is not in front. Registered only by a head that can show them
/// (Windows, Linux, Android); without one the app says these things inside its window only.
/// </summary>
public interface ISystemNotifications
{
    /// <summary>
    /// On when the person never chose (D15): off on a computer, where they are asked for, on on a phone,
    /// where they are expected.
    /// </summary>
    bool OnByDefault { get; }

    /// <summary>The head can keep the app running while it is out of sight (Android's foreground service).</summary>
    bool CanKeepRunning { get; }

    /// <summary>
    /// Shows a notification; one with the same <paramref name="key"/> replaces the last where the system
    /// can. A click brings the app forward and opens terminal <paramref name="open"/> (an alert's key:
    /// computer key and address; <see cref="NotificationLink"/>), or only brings it forward (null).
    /// Never throws: a system that refuses (notifications off, no notification service) is logged once.
    /// </summary>
    void Show(string key, string title, string body, string? open);

    /// <summary>Keeps the app running in the background, or stops doing so (only where <see cref="CanKeepRunning"/>).</summary>
    void KeepRunning(bool on);
}
