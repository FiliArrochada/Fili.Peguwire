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
    /// Never throws: a system that refuses (notifications off, no notification service) is logged, and
    /// tried again only after <see cref="RetryGate.Wait"/> (design 22d step 5), so one failure does not
    /// leave notifications off for the rest of the run while Settings says they are on.
    /// </summary>
    void Show(string key, string title, string body, string? open);

    /// <summary>
    /// Takes back this run's notification with <paramref name="key"/>, if it is still shown: what it said
    /// is no longer so (the terminal was answered, here or on another device; design 22d step 5).
    /// Nothing when there is none. Never throws.
    /// </summary>
    void Withdraw(string key);

    /// <summary>Keeps the app running in the background, or stops doing so (only where <see cref="CanKeepRunning"/>).</summary>
    void KeepRunning(bool on);

    /// <summary>
    /// Whether a computer's line is lost and waits for the person (<c>KeepRunningNotice</c>, 22d #23): the
    /// ongoing notice of <see cref="KeepRunning"/> says so instead of "watching your agents". Nothing where
    /// the head has no such notice. Never throws.
    /// </summary>
    void KeepRunningLost(bool lost)
    {
    }

    /// <summary>
    /// The system shows none of this app's notifications, whatever Settings say (Android: the person refused
    /// the permission, or turned the app's notifications off in Android's settings). False where it cannot
    /// tell. Settings says so, and offers <see cref="OpenSystemSettings"/>.
    /// </summary>
    bool Blocked => false;

    /// <summary>Opens the system's own settings for this app's notifications, where it has them; nothing elsewhere.</summary>
    void OpenSystemSettings()
    {
    }
}
