using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HerdrNet.Transport;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>The real files and environment.</summary>
internal sealed class AgentFiles : IAgentFiles
{
    public string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public string? Env(string name) => Environment.GetEnvironmentVariable(name);

    public string? LastLine(string path, string marker) => FileTail.LastLine(path, marker);

    /// <summary>The working folder's id, under the salt beside this program (<see cref="ProjectId"/>).</summary>
    public string? Project() => IdOf(Environment.CurrentDirectory);

    /// <summary>The working tree's id (<see cref="AgentRecord.Tree"/>): the root <see cref="WorkingTree.Root"/> finds, under the same salt.</summary>
    public string? Tree() => WorkingTree.Root(Environment.CurrentDirectory) is { } root ? IdOf(root) : null;

    /// <summary>
    /// A failed call's key (design 27): an HMAC under the same salt, of the call apart from any folder's
    /// spelling, so a command or path in it cannot be read back or guessed from the record store.
    /// </summary>
    public string? KeyOf(string call) => Salted(salt =>
        Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData(salt, Encoding.UTF8.GetBytes("call\n" + call)))[..16]);

    static string? IdOf(string folder) => Salted(salt => ProjectId.Of(folder, salt, OperatingSystem.IsWindows()));

    static string? Salted(Func<byte[], string> id)
    {
        try
        {
            return ProjectSalt.Get(Path.Combine(AppContext.BaseDirectory, ProjectId.SaltFile)) is { } salt ? id(salt) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>Where a folder's working tree begins (design 26), found from files alone: a hook never runs <c>git</c>.</summary>
internal static class WorkingTree
{
    /// <summary>
    /// The nearest folder from <paramref name="folder"/> up that holds <c>.git</c> (a folder in a clone, a
    /// file in a worktree or submodule), or null when none does up to the root or it cannot be read.
    /// </summary>
    public static string? Root(string folder)
    {
        try
        {
            for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
            {
                var git = Path.Combine(at.FullName, ".git");
                if (Directory.Exists(git) || File.Exists(git))
                    return at.FullName;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
        }
        return null;
    }
}

/// <summary>The salt of <see cref="ProjectId"/>: the reporter makes it; the app only reads it.</summary>
internal static class ProjectSalt
{
    /// <summary>
    /// The salt in <paramref name="file"/>, made once (random, the person's alone on Unix); a call that loses
    /// the race to make it reads the winner's. Null when it is not a salt this build wrote.
    /// </summary>
    public static byte[]? Get(string file)
    {
        if (!File.Exists(file))
        {
            try
            {
                var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows())
                    options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using var made = new FileStream(file, options);
                made.Write(System.Security.Cryptography.RandomNumberGenerator.GetBytes(ProjectId.SaltBytes));
            }
            catch (IOException) when (File.Exists(file))
            {
                // Another call made it first.
            }
        }
        var salt = File.ReadAllBytes(file);
        return salt.Length == ProjectId.SaltBytes ? salt : null;
    }
}

/// <summary>Reads a JSONL file from its end, never more than its last 4 MiB.</summary>
internal static class FileTail
{
    const int MaxBytes = 4 << 20;

    public static string? LastLine(string path, string marker)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            for (var window = 64 << 10; ; window *= 4)
            {
                var take = (int)Math.Min(Math.Min(f.Length, MaxBytes), window);
                var buffer = new byte[take];
                f.Seek(f.Length - take, SeekOrigin.Begin);
                f.ReadExactly(buffer);
                var lines = Encoding.UTF8.GetString(buffer).Split('\n');
                // The first piece may be the tail of a longer line, unless the window holds the whole file.
                var from = take == f.Length ? 0 : 1;
                for (var i = lines.Length - 1; i >= from; i--)
                    if (lines[i].Contains(marker, StringComparison.Ordinal))
                        return lines[i].TrimEnd('\r');
                if (take == f.Length || take == MaxBytes) return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}

/// <summary>
/// Each terminal's last record in a file of its own, with the <see cref="AgentRecord.Seq"/> already on its
/// label: written whole to a temporary file and moved over the last, so a reader never sees half of one.
/// Two lock files per terminal (kept, never deleted on close: on Unix a lock on a file being deleted can be
/// held twice): the record's, for file work only, and the label's, held across <c>hc label</c>.
/// </summary>
internal sealed class RecordStore(string folder) : IRecordStore
{
    /// <summary>
    /// The user's own folder: the temp folder on Windows and macOS (each user's own), and on Linux, where
    /// <c>/tmp</c> is every user's, <c>$XDG_RUNTIME_DIR</c>, else <c>~/.cache</c>, created for the user alone.
    /// </summary>
    public static RecordStore Default => new(Folder(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()));

    internal static string Folder(string? runtime, string home, bool tempIsTheUsers) =>
        tempIsTheUsers
            ? Path.Combine(Path.GetTempPath(), "peguwire-report")
            : Path.Combine(runtime is { Length: > 0 } && Path.IsPathRooted(runtime) ? runtime : Path.Combine(home, ".cache"), "peguwire-report");

    /// <summary>How long a call waits for the record's lock: only file work is done under it.</summary>
    static readonly TimeSpan StateWait = TimeSpan.FromSeconds(2);

    /// <summary>How long a call waits to label: another call is labelling, and labels the newest record if it can.</summary>
    static readonly TimeSpan LabelWait = TimeSpan.FromSeconds(1);

    public void Update(string key, Func<Kept?, Kept?> update)
    {
        var file = FileOf(key);
        using var gate = Lock(file + ".lock", StateWait);
        if (gate is null)
            return; // held for seconds by a stuck call: change nothing rather than write without it
        var (stored, labelled, fails) = ReadKept(file);
        if (update(stored is null ? null : new Kept(stored, fails)) is { } next)
            Write(file, next.Record, labelled, next.Fails);
    }

    public void Publish(string key, Func<AgentRecord, bool> label)
    {
        var file = FileOf(key);
        using var gate = Lock(file + ".label.lock", LabelWait);
        if (gate is null)
            return; // another call is labelling: it, or the next, puts the newest on
        var (record, labelled) = Read(file);
        if (record is null || record.Seq <= labelled || !label(record))
            return;
        using var state = Lock(file + ".lock", StateWait);
        if (state is null)
            return;
        var (now, nowLabelled, fails) = ReadKept(file);
        if (now is not null && record.Seq > nowLabelled)
            Write(file, now, record.Seq, fails);
    }

    string FileOf(string key)
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var safe = string.Concat(key.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        return Path.Combine(folder, safe + ".json");
    }

    /// <summary>The stored record and the sequence on its label; a file from an older build (the bare record, stored once labelled) reads as labelled.</summary>
    internal static (AgentRecord? Record, long Labelled) Read(string file)
    {
        var (record, labelled, _) = ReadKept(file);
        return (record, labelled);
    }

    /// <summary>As <see cref="Read"/>, with the turn's failed calls (none from an older build's file, or one not of its shape).</summary>
    internal static (AgentRecord? Record, long Labelled, IReadOnlyDictionary<string, int>? Fails) ReadKept(string file)
    {
        try
        {
            if (!File.Exists(file))
                return (null, 0, null);
            using var json = JsonDocument.Parse(File.ReadAllBytes(file));
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(RecordField, out var stored)
                && stored.Deserialize(AgentJson.Default.AgentRecord) is { Agent: not null } record)
                return (record, root.TryGetProperty(LabelledField, out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt64(out var n) ? n : 0,
                    FailsOf(root));
            return root.Deserialize(AgentJson.Default.AgentRecord) is { Agent: not null } old ? (old, old.Seq, null) : (null, 0, null);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return (null, 0, null);
        }
    }

    static IReadOnlyDictionary<string, int>? FailsOf(JsonElement root)
    {
        if (!root.TryGetProperty(FailsField, out var f) || f.ValueKind != JsonValueKind.Object)
            return null;
        var fails = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in f.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var n) && n > 0)
                fails[p.Name] = n;
        return fails.Count > 0 ? fails : null;
    }

    /// <summary>
    /// The stored file: <c>{"record": &lt;the record as on the label&gt;, "labelled": &lt;seq&gt;, "fails": {&lt;key&gt;: &lt;count&gt;}}</c>,
    /// <c>fails</c> only while a call failed this turn (design 27). This computer's alone.
    /// </summary>
    const string RecordField = "record", LabelledField = "labelled", FailsField = "fails";

    static void Write(string file, AgentRecord record, long labelled, IReadOnlyDictionary<string, int>? fails = null)
    {
        var temp = $"{file}.{Environment.ProcessId}.tmp";
        using (var stream = File.Create(temp))
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WritePropertyName(RecordField);
            JsonSerializer.Serialize(json, record, AgentJson.Default.AgentRecord);
            json.WriteNumber(LabelledField, labelled);
            if (fails is { Count: > 0 })
            {
                json.WriteStartObject(FailsField);
                foreach (var (k, n) in fails)
                    json.WriteNumber(k, n);
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        File.Move(temp, file, overwrite: true);
    }

    static FileStream? Lock(string path, TimeSpan wait)
    {
        var until = DateTime.UtcNow + wait;
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1);
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                Thread.Sleep(10);
            }
            catch (IOException)
            {
                return null;
            }
        }
    }
}

/// <summary>Sets labels through <c>hc label</c>, which reaches the core named by the inherited <c>HC_SESSION</c>.</summary>
internal sealed class HcLabels : ILabelSink
{
    public bool Set(string terminal, string key, string value)
    {
        var hc = HcLocator.Find();
        if (hc is null) return false;
        var start = new ProcessStartInfo(hc)
        {
            UseShellExecute = false,
            // hc label may start a core that is not running: never in the folder this was run from.
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } home && Directory.Exists(home) ? home : Path.GetTempPath(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("label");
        start.ArgumentList.Add(terminal);
        start.ArgumentList.Add($"{key}={value}");
        try
        {
            using var p = Process.Start(start)!;
            p.StandardInput.Close();
            var drain = Task.WhenAll(p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
            if (!p.WaitForExit(5000))
            {
                p.Kill();
                return false;
            }
            drain.Wait(1000);
            return p.ExitCode == 0;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}

/// <summary>
/// Writes OSC 7501 to the terminal the agent runs in. Works where the hook still has it (Gemini's
/// hooks, an OpenCode plugin's child on Linux). On Linux a hook with no terminal of its own (Cursor's
/// run in a session of their own; seen live, 2026-12-12) writes to the one its nearest ancestor shows
/// its output on: the agent's. Elsewhere (a hook on a console of its own), nothing happens.
/// </summary>
internal sealed class TerminalStatus : IStatusOut
{
    public void Write(string state, string? kind, string app)
    {
        var report = Report(state, kind, app);
        if (TryWrite(OperatingSystem.IsWindows() ? "CONOUT$" : "/dev/tty", report) || !OperatingSystem.IsLinux())
            return;
        if (AncestorTerminal(Environment.ProcessId, Stat) is { } pts)
            TryWrite(pts, report);
    }

    public void WriteTo(int pid, string state, string? kind, string app)
    {
        if (OperatingSystem.IsLinux() && Stat(pid) is { Tty: not 0 } own && Pts(own.Tty) is { } pts)
            TryWrite(pts, Report(state, kind, app));
    }

    static byte[] Report(string state, string? kind, string app) =>
        Encoding.ASCII.GetBytes($"\u001b]7501;state={state}{(kind is null ? "" : $":kind={kind}")}:app={app}\u0007");

    static bool TryWrite(string path, byte[] report)
    {
        try
        {
            using var tty = new FileStream(path, FileMode.Open, FileAccess.Write);
            tty.Write(report);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>The ancestors searched for a terminal: the agent is a parent or two up.</summary>
    internal const int Depth = 4;

    /// <summary>
    /// The <c>/dev/pts/*</c> that is the controlling terminal of the nearest of <paramref name="pid"/>'s
    /// ancestors to have one, at most <see cref="Depth"/> up; null when none has. From <c>/proc/&lt;pid&gt;/stat</c>,
    /// which stays readable where an agent hides its file descriptors (Cursor's is not dumpable).
    /// </summary>
    internal static string? AncestorTerminal(int pid, Func<int, (int Parent, int Tty)?> stat)
    {
        for (var i = 0; i < Depth && stat(pid) is { Parent: > 1 } own; i++)
        {
            pid = own.Parent;
            if (stat(pid) is { Tty: not 0 } parent && Pts(parent.Tty) is { } pts)
                return pts;
        }
        return null;
    }

    /// <summary>
    /// <c>/dev/pts/N</c> for a <c>tty_nr</c> whose major is a Unix98 pty's (136–143), else null: the
    /// minor is bits 0–7 and 20–31, the major bits 8–19.
    /// </summary>
    internal static string? Pts(int ttyNr)
    {
        var major = (ttyNr >> 8) & 0xfff;
        var minor = (ttyNr & 0xff) | ((ttyNr >> 12) & ~0xff);
        return major is >= 136 and <= 143 ? $"/dev/pts/{(major - 136) * 256 + minor}" : null;
    }

    static (int Parent, int Tty)? Stat(int pid)
    {
        try
        {
            // /proc/<pid>/stat: pid (comm) state ppid pgrp session tty_nr …; comm may hold spaces and parentheses.
            var stat = File.ReadAllText($"/proc/{pid}/stat");
            var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
            return fields.Length > 4 && int.TryParse(fields[1], out var ppid) && int.TryParse(fields[4], out var tty)
                ? (ppid, tty) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
