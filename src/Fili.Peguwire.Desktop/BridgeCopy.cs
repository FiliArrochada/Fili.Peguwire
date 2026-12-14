using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The bridge's own copy of the app (Windows): <c>hc machine add --via</c> keeps a bridge running for as
/// long as the machine is connected, and a program running from the install folder locks it, so an
/// update (or a reinstall) could not replace it. Each build is copied once, beside the install, into
/// <c>PeguwireBridge\&lt;build&gt;</c> under local app data, and <c>PeguwireBridge\current</c>, a directory
/// junction, points at the newest: the one path hc is given never changes. A bridge already running
/// keeps its copy; copies nothing runs from are removed. The browser page is left out: only the web
/// gateway serves it.
/// </summary>
static class BridgeCopy
{
    /// <summary>The folder under local app data that holds the copies and the junction.</summary>
    public const string FolderName = "PeguwireBridge";

    /// <summary>The junction's name: the stable path's folder.</summary>
    public const string Current = "current";

    /// <summary>The hc connect helper's executable (ADR-0022), beside a development build's.</summary>
    public const string HcConnectHelper = "Fili.Peguwire.HcConnect.exe";

    /// <summary>
    /// Where a packed app keeps the helper built as one native file (<c>build/pack.cs</c>), which
    /// <see cref="Ensure"/> puts at <see cref="HelperExecutable"/>.
    /// </summary>
    const string HelperFolder = "hcconnect";

    /// <summary>Folders of the app the bridge never needs.</summary>
    static readonly string[] Left = ["browser", HelperFolder];

    /// <summary>
    /// The path for an administrator's paired keys to run the helper by: directly in
    /// <see cref="FolderName"/>, never through the junction. sshd's elevated login cannot follow a
    /// junction this app made unelevated where Windows' redirection protection is on (seen on a managed
    /// Windows 11: the junction was there, the helper through it was not). A development build's
    /// helper is the one beside it.
    /// </summary>
    public static string HelperExecutable =>
        OperatingSystem.IsWindows() && Installed(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), FolderName, HcConnectHelper)
            : Path.Combine(AppContext.BaseDirectory, HcConnectHelper);

    /// <summary>The path to give hc: the app's executable through the junction.</summary>
    public static string Executable =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), FolderName, Current, Path.GetFileName(Environment.ProcessPath ?? "Fili.Peguwire.Desktop.exe"));

    /// <summary>
    /// The path for something outside to run this app by, that an update never breaks or locks: the
    /// copy through the junction when installed on Windows, the running build otherwise.
    /// </summary>
    public static string StableExecutable =>
        OperatingSystem.IsWindows() && Installed(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))
            ? Executable
            : Environment.ProcessPath ?? Executable;

    static bool Installed(string app) => string.Equals(Path.GetFileName(app), "current", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Makes sure this build has its copy and the junction points at it. Only for an installed app on
    /// Windows (Velopack's <c>current</c>): a developer's build is run where it was built. Never throws.
    /// </summary>
    public static void Ensure()
    {
        try
        {
            var app = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            if (!OperatingSystem.IsWindows() || !Installed(app))
                return;
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), FolderName);
            Directory.CreateDirectory(root);

            // First, as paired keys need it whether or not a copy can be made this time.
            var helper = Path.Combine(app, HelperFolder, HcConnectHelper);
            if (File.Exists(helper))
            {
                Common.FileSwap.Put(helper, HelperExecutable);
                Common.FileSwap.RemoveAside(HelperExecutable);
            }

            var copy = Path.Combine(root, BuildId(app));
            if (!Directory.Exists(copy))
            {
                var part = copy + ".part";
                if (Directory.Exists(part))
                    Directory.Delete(part, recursive: true);
                Common.FolderCopy.FillMissing(app, part, Left);
                Directory.Move(part, copy);
            }
            else
            {
                // There already, but perhaps half removed (RemoveOld deletes the executables first, and the
                // folder may then be in use): what is missing comes back, or the bridge runs nothing.
                Common.FolderCopy.FillMissing(app, copy, Left);
            }

            PointAt(Path.Combine(root, Current), copy);
            RemoveOld(root, copy);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // No copy this time: the next start tries again, and a bridge can still run from the install.
        }
    }

    /// <summary>This build's id: its executable's version, size and time, hashed (a new build, a new copy).</summary>
    static string BuildId(string app)
    {
        var exe = new FileInfo(Path.Combine(app, Path.GetFileName(Environment.ProcessPath ?? "Fili.Peguwire.Desktop.exe")));
        var version = FileVersionInfo.GetVersionInfo(exe.FullName).ProductVersion ?? "";
        var key = $"{version}|{exe.Length}|{exe.LastWriteTimeUtc.Ticks}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
    }

    /// <summary>
    /// Points the junction at <paramref name="target"/>, unless it already does. Removing a junction
    /// removes only the link (never recursive: that would empty the copy it points at).
    /// </summary>
    static void PointAt(string junction, string target)
    {
        var info = new DirectoryInfo(junction);
        if (info.Exists)
        {
            if (info.LinkTarget is { } now && string.Equals(Path.GetFullPath(now), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                return;
            if (info.LinkTarget is null)
                throw new IOException($"{junction} is a folder, not a junction: left as it is.");
            Directory.Delete(junction, recursive: false);
        }

        // A junction needs no administrator and no developer mode, unlike a symbolic link.
        using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", junction, target])
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Common.ChildFolder.Path,
        }) ?? throw new InvalidOperationException("mklink did not start.");
        mklink.WaitForExit(10_000);
        if (!Directory.Exists(junction))
            throw new IOException("The junction was not made.");
    }

    /// <summary>
    /// Earlier copies (and leftover parts), unless a bridge still runs from one: it goes next time. The
    /// copy's executable is deleted first, which Windows refuses while it runs (renaming the folder it
    /// allows, so that is no test), and only then the rest: a running bridge never loses a file it has
    /// yet to load.
    /// </summary>
    static void RemoveOld(string root, string keep)
    {
        var exe = Path.GetFileName(Environment.ProcessPath ?? "Fili.Peguwire.Desktop.exe");
        foreach (var folder in Directory.EnumerateDirectories(root).ToList())
        {
            var info = new DirectoryInfo(folder);
            if (info.LinkTarget is not null || string.Equals(Path.GetFullPath(folder), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                File.Delete(Path.Combine(folder, exe));
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // In use: a bridge runs from it.
            }
        }
    }
}
