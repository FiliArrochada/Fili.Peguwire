using Avalonia.Controls;

namespace Fili.Peguwire.Common;

/// <summary>
/// The counts on the app's icon while it runs (the taskbar button on Windows): agents that need the
/// person and ones done. Registered only by a head that has such an icon; without one there is no badge.
/// </summary>
public interface IAppBadge
{
    /// <summary>
    /// Shows <paramref name="picture"/> (a PNG, <see cref="Shell.AppBadgeArt"/>) on <paramref name="window"/>'s
    /// icon, with <paramref name="description"/> as its words; a null picture takes the badge away.
    /// </summary>
    void Show(Window window, byte[]? picture, string description);
}
