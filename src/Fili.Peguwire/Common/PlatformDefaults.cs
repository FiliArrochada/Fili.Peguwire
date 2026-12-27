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
    /// The terminal font size in points when none is chosen (owner, 2026-11-21). 10 on a computer: 16-pixel
    /// lines at 100%, as the Windows console's own default, where the control's 12 (Windows Terminal's)
    /// read a fifth bigger than cmd beside it. 9 on a phone, whose narrow screen needs the columns.
    /// </summary>
    public static double TerminalFontSize { get; } = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 9 : 10;

    /// <summary>
    /// A keyboard is the usual way in: every computer, and a browser, which runs on one more often than not.
    /// False on a phone, whose chords would need a keyboard few attach, so Settings does not offer shortcuts.
    /// </summary>
    public static bool HasKeyboard { get; } = !(OperatingSystem.IsAndroid() || OperatingSystem.IsIOS());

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
    /// Visual effects › Animation effects (<c>SPI_GETCLIENTAREAANIMATION</c>); on Linux, the desktop's
    /// switch (<see cref="LinuxAllowsMotion"/>). Elsewhere yes (macOS's reduce-motion needs a native
    /// call this library does not make), so there Settings › Motion is the switch. Read when asked; the
    /// setting rarely changes.
    /// </summary>
    public static bool SystemAllowsMotion() =>
        HeadAllowsMotion?.Invoke()
        ?? (OperatingSystem.IsWindows() ? !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out var on, 0) || on
            : OperatingSystem.IsLinux() ? LinuxAllowsMotion()
            : true);

    /// <summary>
    /// The head's own reading, where only it can make the call (Android: <see cref="AnimatorMotion"/>), set before
    /// the app is built; null from it means no answer.
    /// </summary>
    public static Func<bool?>? HeadAllowsMotion { get; set; }

    /// <summary>
    /// Android's animator duration scale: 0 when the person turned animations off (Accessibility › Remove
    /// animations, or the developer options' scale), so nothing should move.
    /// </summary>
    public static bool AnimatorMotion(float scale) => scale > 0;

    /// <summary>
    /// Linux has no one switch, so the first that answers wins: GTK's own file
    /// (<c>gtk-enable-animations</c>, which GTK desktops write and any user may), KDE's animation speed
    /// (<c>AnimationDurationFactor=0</c> is off), GNOME's <c>enable-animations</c>, then the XSETTINGS
    /// Xfce passes to apps (<c>/Gtk/EnableAnimations</c>, absent unless someone set it). No answer: yes.
    /// The desktop is read from <c>XDG_CURRENT_DESKTOP</c>; a tool is asked only if it is installed,
    /// and never for longer than a second.
    /// </summary>
    static bool LinuxAllowsMotion() =>
        LinuxAllowsMotion(
            Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x
                ? x : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
            Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "",
            Run);

    /// <summary><see cref="LinuxAllowsMotion()"/> over a given config folder, desktop and way to run a tool, for tests.</summary>
    internal static bool LinuxAllowsMotion(string config, string desktop, Func<string, string[], string?> run)
    {
        return (GtkIniMotion(Read(Path.Combine(config, "gtk-4.0", "settings.ini")))
                ?? GtkIniMotion(Read(Path.Combine(config, "gtk-3.0", "settings.ini")))
                ?? KdeMotion(Read(Path.Combine(config, "kdeglobals")))
                ?? (desktop.Contains("GNOME", StringComparison.OrdinalIgnoreCase) || desktop.Contains("Unity", StringComparison.OrdinalIgnoreCase)
                    ? BoolWord(run("gsettings", ["get", "org.gnome.desktop.interface", "enable-animations"])) : null)
                ?? BoolWord(run("xfconf-query", ["-c", "xsettings", "-p", "/Gtk/EnableAnimations"])))
               ?? true;

        static string? Read(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }

    /// <summary>A GTK <c>settings.ini</c>'s <c>gtk-enable-animations</c>; null when it does not say.</summary>
    internal static bool? GtkIniMotion(string? ini) => Value(ini, "gtk-enable-animations") is { } v ? BoolWord(v) : null;

    /// <summary>KDE's <c>kdeglobals</c>: <c>AnimationDurationFactor</c> 0 means no animation; null when unset.</summary>
    internal static bool? KdeMotion(string? globals) =>
        Value(globals, "AnimationDurationFactor") is { } v
        && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var factor)
            ? factor > 0
            : null;

    /// <summary><c>true</c>/<c>false</c> (also <c>1</c>/<c>0</c>), as GTK, gsettings and xfconf write them; anything else is no answer.</summary>
    internal static bool? BoolWord(string? word) => word?.Trim().ToLowerInvariant() switch
    {
        "true" or "1" => true,
        "false" or "0" => false,
        _ => null,
    };

    /// <summary>A <c>key=value</c> line's value from an ini-style file, the last one winning; sections are not told apart.</summary>
    static string? Value(string? text, string key)
    {
        string? found = null;
        foreach (var line in (text ?? "").Split('\n'))
        {
            var eq = line.IndexOf('=');
            if (eq > 0 && line[..eq].Trim() == key)
                found = line[(eq + 1)..].Trim();
        }

        return found;
    }

    /// <summary>A tool's output when it is installed and answers within a second; else null.</summary>
    static string? Run(string tool, params string[] args)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tool, args)
            {
                WorkingDirectory = ChildFolder.Path,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (process is null)
                return null;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(1000))
            {
                process.Kill();
                return null;
            }

            return process.ExitCode == 0 ? output.Result : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // not installed
        }
    }

    private const uint SpiGetClientAreaAnimation = 0x1042;

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint param,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] out bool value, uint winIni);
}
