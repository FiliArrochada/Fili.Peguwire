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
}
