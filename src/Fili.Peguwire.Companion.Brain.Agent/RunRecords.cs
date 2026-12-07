using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// Linux: what the crash sweep needs to end an agent's leftovers at the app's next start (05 § The BR1 child,
/// FR-28; R4). Each agent process gets a record in the user-only run folder: its process group, its run
/// marker and its start time. A clean end deletes the record. At the next start, for each record whose app
/// is gone, the group is ended only if a process <b>still in that group, started no earlier than the agent,
/// carries the marker in its environment</b>; a reused group id with no marker is left alone (ADR-0009).
/// A descendant that left the group is a residual risk (09). Numbers and ids only.
/// </summary>
[UnsupportedOSPlatform("windows")]
public static class RunRecords
{
    const string Prefix = "run-";

    /// <summary>Records one agent process; returns the record's path, to delete when the agent ends.</summary>
    public static string Write(string runFolder, int group, string marker)
    {
        var path = Path.Combine(runFolder, $"{Prefix}{Environment.ProcessId}-{group}.rec");
        var start = StartTime(group) ?? 0;
        File.WriteAllText(path, string.Create(CultureInfo.InvariantCulture, $"{group} {marker} {start}"),
            new System.Text.UTF8Encoding(false));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    /// <summary>Ends what crashed runs left, record by record; returns how many processes it ended.</summary>
    public static int Sweep(string runFolder)
    {
        if (!Directory.Exists(runFolder))
            return 0;
        var ended = 0;
        foreach (var file in Directory.EnumerateFiles(runFolder, Prefix + "*.rec"))
        {
            var name = Path.GetFileNameWithoutExtension(file).Split('-');
            if (name.Length != 3 || !int.TryParse(name[1], out var app) || McpConfigFile.Alive(app))
                continue; // that app still runs: its agents are its own
            var parts = File.ReadAllText(file).Split(' ');
            if (parts.Length == 3 && int.TryParse(parts[0], out var group) && long.TryParse(parts[2], out var start) && parts[1].Length > 0)
                ended += EndGroup(group, parts[1], start);
            File.Delete(file);
        }
        return ended;
    }

    /// <summary>
    /// Ends the group when one of its members proves it ours: in <paramref name="group"/>, started no earlier
    /// than <paramref name="start"/>, carrying <paramref name="marker"/>. A group id cannot be reused while a
    /// member lives, and only the agent's own descendants can be in the group its spawn made, so one signal to
    /// the group then ends them all, a descendant that replaced its environment included. No member proven
    /// ours (a reused group id) ends nothing. Returns how many processes the group held.
    /// </summary>
    internal static int EndGroup(int group, string marker, long start)
    {
        var wanted = AgentEnvironment.RunMarker + "=" + marker;
        var members = 0;
        var proven = false;
        foreach (var dir in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out var pid) || pid == Environment.ProcessId)
                continue;
            try
            {
                if (Stat(pid) is not { } stat || stat[0] == "Z")
                    continue; // gone, or ended and only waiting to be reaped
                if (GroupOf(pid) != group || StartTime(pid) is not { } began || began < start)
                    continue;
                members++;
                if (!proven && File.ReadAllText($"/proc/{pid}/environ").Split('\0').Contains(wanted))
                    proven = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // gone meanwhile, or not ours to read
            }
        }
        if (!proven)
            return 0; // a reused group id: not ours
        kill(-group, 9);
        return members;
    }

    /// <summary>Fields of <c>/proc/&lt;pid&gt;/stat</c> after the command's name ([0] is field 3, the state); null when unreadable or short.</summary>
    static string[]? Stat(int pid)
    {
        try
        {
            var s = File.ReadAllText($"/proc/{pid}/stat");
            var close = s.LastIndexOf(')');
            if (close < 0 || close + 2 > s.Length)
                return null;
            var fields = s[(close + 2)..].Split(' ');
            return fields.Length > 19 ? fields : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static int? GroupOf(int pid) =>
        Stat(pid) is { } f && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ? g : null;

    internal static long? StartTime(int pid) =>
        Stat(pid) is { } f && long.TryParse(f[19], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) ? t : null;

    [DllImport("libc", SetLastError = true)]
    static extern int kill(int pid, int signal);
}
