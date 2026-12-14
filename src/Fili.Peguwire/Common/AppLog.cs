namespace Fili.Peguwire.Common;

/// <summary>
/// Where the desktop's always-on log lives, and keeping it small (owner, 2026-12-02: "always on but low
/// footprint, with ability to increase if necessary"): one file per run, in the person's local app data
/// (<c>Peguwire/logs</c>, readable by them only on Unix), each at most <see cref="MaxFileBytes"/> (then
/// rolled once), files older than <see cref="Keep"/> removed at start, then the oldest until all of them
/// fit in <see cref="MaxTotalBytes"/>. What goes in it is <c>Program</c>'s choice: warnings, and how
/// pairing and connections went; everything when the person asks for a detailed log.
/// </summary>
public static class AppLog
{
    public const long MaxFileBytes = 1024 * 1024;

    public const long MaxTotalBytes = 5 * 1024 * 1024;

    public static readonly TimeSpan Keep = TimeSpan.FromDays(7);

    /// <summary>The folder: <c>%LocalAppData%\Peguwire\logs</c>, <c>~/.local/share/Peguwire/logs</c>.</summary>
    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Peguwire", "logs");

    /// <summary>
    /// Makes the folder (only its owner may enter on Unix), prunes it and returns this run's file:
    /// <c>peguwire-&lt;start&gt;-&lt;process&gt;.log</c>. Null when the folder cannot be made: the app runs without a log.
    /// </summary>
    public static string? Start(DateTime now, int processId, string? folder = null)
    {
        folder ??= Folder;
        try
        {
            if (OperatingSystem.IsWindows())
                Directory.CreateDirectory(folder);
            else
                Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Prune(folder, now);
            return Path.Combine(folder, $"peguwire-{now:yyyyMMdd-HHmmss}-{processId}.log");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Removes logs older than <see cref="Keep"/>, then the oldest until the rest fit in <see cref="MaxTotalBytes"/>.</summary>
    public static void Prune(string folder, DateTime now)
    {
        var files = new DirectoryInfo(folder).GetFiles("peguwire-*.log*").OrderBy(f => f.LastWriteTimeUtc).ToList();
        long total = files.Sum(f => f.Length);
        foreach (var file in files)
        {
            if (now.ToUniversalTime() - file.LastWriteTimeUtc <= Keep && total <= MaxTotalBytes)
                continue;
            try
            {
                total -= file.Length;
                file.Delete();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Another run still writing it: left for the next start.
            }
        }
    }
}
