namespace Fili.Peguwire.Common;

/// <summary>What differs between Windows, macOS and Linux, in one place.</summary>
public static class PlatformDefaults
{
    /// <summary>True on macOS: app shortcuts use Cmd there, as every Mac app does.</summary>
    public static bool IsMac { get; } = OperatingSystem.IsMacOS();

    /// <summary>
    /// The terminal font when none is chosen: one every install of the OS has. Linux asks fontconfig
    /// for its monospace alias, which always resolves to an installed font.
    /// </summary>
    public static string TerminalFont { get; } =
        OperatingSystem.IsWindows() ? "Cascadia Mono" : OperatingSystem.IsMacOS() ? "Menlo" : "monospace";

    /// <summary>
    /// The window draws into its title bar (the tab bar is the title bar; the OS keeps its caption
    /// buttons). Windows only: macOS puts its traffic lights where the sidebar starts (unchecked, no
    /// Mac), and on X11 Avalonia 12 does not extend at all (tried 2026-11-09 under Xfce: the window
    /// manager's frame stays and <c>IsExtendedIntoWindowDecorations</c> is false), so Linux keeps the
    /// system title bar.
    /// </summary>
    public static bool ExtendIntoTitleBar { get; } = OperatingSystem.IsWindows();
}
