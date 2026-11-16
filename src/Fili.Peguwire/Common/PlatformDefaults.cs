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

    /// <summary>
    /// The system's own answer to "may things on screen move": on Windows, Settings › Accessibility ›
    /// Visual effects › Animation effects (<c>SPI_GETCLIENTAREAANIMATION</c>). Elsewhere yes: macOS's
    /// reduce-motion and GNOME's enable-animations need a native call or a process this library does not
    /// make, so there Settings › Motion is the switch. Read when asked; the setting rarely changes.
    /// </summary>
    public static bool SystemAllowsMotion() =>
        !OperatingSystem.IsWindows() || !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out var on, 0) || on;

    private const uint SpiGetClientAreaAnimation = 0x1042;

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint param,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] out bool value, uint winIni);
}
