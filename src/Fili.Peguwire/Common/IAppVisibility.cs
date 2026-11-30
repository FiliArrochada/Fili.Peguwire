namespace Fili.Peguwire.Common;

/// <summary>
/// The platform's own word on whether the app is on screen, said at once on the platform's thread. A
/// phone's head has it (Android's activity lifecycle): out of sight, Avalonia runs no work posted to its UI
/// thread, its own activation events included (seen on Android 17, 2026-11-30), so they arrive only when
/// the app is back. Hidden alerts and reconnecting on return go by this instead.
/// </summary>
public interface IAppVisibility
{
    /// <summary>Raised when the app comes in front (true) or goes out of sight (false), on any thread.</summary>
    event Action<bool>? Changed;
}
