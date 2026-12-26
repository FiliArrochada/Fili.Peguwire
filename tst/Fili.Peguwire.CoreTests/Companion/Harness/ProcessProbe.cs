using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Fili.Peguwire.UnitTests.Companion.Harness;

/// <summary>
/// Reads the command line and the whole environment of every descendant of a process, so a test can
/// show that a secret, a key or the person's words are in none of them (the companion's children: the
/// agent, the helper, whatever the agent starts). Windows reads each process's parameters (64-bit
/// layout); Linux reads <c>/proc</c>. Read-only; a process it cannot open is listed with nothing read
/// (see <see cref="Unreadable"/>). It follows parent ids, so a process whose parent has died is no
/// longer anyone's descendant: a crash test records its pids before the kill and checks them by pid.
/// </summary>
public static class ProcessProbe
{
    public sealed record Seen(int Pid, int Parent, string Exe, string? CommandLine, IReadOnlyDictionary<string, string>? Environment);

    /// <summary>Every live descendant of <paramref name="root"/>, at any depth.</summary>
    public static IReadOnlyList<Seen> Descendants(int root)
    {
        var all = OperatingSystem.IsWindows() ? WindowsTable() : LinuxTable();
        var children = all.ToLookup(p => p.Parent);
        var found = new List<Seen>();
        var queue = new Queue<int>([root]);
        var visited = new HashSet<int> { root };
        while (queue.Count > 0)
            foreach (var (pid, parent, exe) in children[queue.Dequeue()])
            {
                if (!visited.Add(pid))
                    continue; // a reused id pointing back up the tree
                var (line, env) = OperatingSystem.IsWindows() ? WindowsRead(pid) : LinuxRead(pid);
                found.Add(new Seen(pid, parent, exe, line, env));
                queue.Enqueue(pid);
            }

        return found;
    }

    /// <summary>
    /// The processes whose command line or environment could not be read: a test asserting that
    /// something is in no descendant must also assert this is empty, or it passes on what it never saw.
    /// </summary>
    public static IReadOnlyList<Seen> Unreadable(IEnumerable<Seen> seen) =>
        [.. seen.Where(p => p.CommandLine is null || p.Environment is null)];

    /// <summary>True when <paramref name="text"/> is in any descendant's command line or any variable's name or value.</summary>
    public static IReadOnlyList<string> WhereFound(IEnumerable<Seen> seen, string text)
    {
        var where = new List<string>();
        foreach (var p in seen)
        {
            if (p.CommandLine?.Contains(text, StringComparison.Ordinal) == true)
                where.Add($"{p.Exe}({p.Pid}) command line");
            foreach (var (name, value) in p.Environment ?? new Dictionary<string, string>())
                if (name.Contains(text, StringComparison.Ordinal) || value.Contains(text, StringComparison.Ordinal))
                    where.Add($"{p.Exe}({p.Pid}) environment {name}");
        }

        return where;
    }

    // ---- Linux ----------------------------------------------------------------------------------

    static List<(int Pid, int Parent, string Exe)> LinuxTable()
    {
        var list = new List<(int, int, string)>();
        foreach (var dir in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out var pid))
                continue;
            try
            {
                // stat: "pid (comm) state ppid …"; comm may hold spaces and parentheses, so split after the last ')'.
                var stat = File.ReadAllText(Path.Combine(dir, "stat"));
                var close = stat.LastIndexOf(')');
                var comm = stat[(stat.IndexOf('(') + 1)..close];
                var rest = stat[(close + 2)..].Split(' ');
                list.Add((pid, int.Parse(rest[1]), comm));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) { }
        }

        return list;
    }

    static (string?, IReadOnlyDictionary<string, string>?) LinuxRead(int pid)
    {
        try
        {
            var line = File.ReadAllText($"/proc/{pid}/cmdline").Replace('\0', ' ').TrimEnd();
            var env = new Dictionary<string, string>();
            foreach (var entry in File.ReadAllText($"/proc/{pid}/environ").Split('\0', StringSplitOptions.RemoveEmptyEntries))
                if (entry.IndexOf('=') is > 0 and var eq)
                    env[entry[..eq]] = entry[(eq + 1)..];
            return (line, env);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, null);
        }
    }

    // ---- Windows --------------------------------------------------------------------------------

    [SupportedOSPlatform("windows")]
    static List<(int Pid, int Parent, string Exe)> WindowsTable()
    {
        var list = new List<(int, int, string)>();
        var snap = CreateToolhelp32Snapshot(0x2, 0);
        if (snap == -1)
            return list;
        try
        {
            var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>() };
            for (var ok = Process32FirstW(snap, ref entry); ok; ok = Process32NextW(snap, ref entry))
                list.Add(((int)entry.ProcessId, (int)entry.ParentProcessId, entry.ExeFile));
        }
        finally
        {
            CloseHandle(snap);
        }

        return list;
    }

    [SupportedOSPlatform("windows")]
    static (string?, IReadOnlyDictionary<string, string>?) WindowsRead(int pid)
    {
        var handle = OpenProcess(0x1000 | 0x10, false, (uint)pid); // query limited, read memory
        if (handle == 0)
            return (null, null);
        try
        {
            if (!IsWow64Process(handle, out var wow64) || wow64)
                return (null, null);
            var basic = new ProcessBasicInformation();
            if (NtQueryInformationProcess(handle, 0, ref basic, Marshal.SizeOf<ProcessBasicInformation>(), out _) != 0)
                return (null, null);
            // PEB.ProcessParameters at 0x20; in RTL_USER_PROCESS_PARAMETERS: CommandLine at 0x70,
            // Environment at 0x80, EnvironmentSize at 0x3F0.
            if (Pointer(handle, basic.PebBaseAddress + 0x20) is not { } parameters)
                return (null, null);
            return (Text(handle, parameters + 0x70), Environment(handle, parameters));
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [SupportedOSPlatform("windows")]
    static Dictionary<string, string>? Environment(nint process, nint parameters)
    {
        if (Pointer(process, parameters + 0x80) is not { } block || block == 0
            || Pointer(process, parameters + 0x3F0) is not { } size || size <= 0 || size > 1 << 20)
            return null;
        var bytes = new byte[(int)size];
        if (!ReadProcessMemory(process, block, bytes, size, out var read) || read != size)
            return null;
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Encoding.Unicode.GetString(bytes).Split('\0'))
            if (entry.Length > 1 && entry.IndexOf('=', 1) is > 0 and var eq) // "=C:=C:\x" per-drive folders start with '='
                env[entry[..eq]] = entry[(eq + 1)..];
        // A process caught as it starts has its block but not yet its variables (seen once under a full run):
        // not read, rather than read and empty, or a test that something is in no process passes unseen.
        // Every Windows process started normally has some (SystemRoot at least).
        return env.Count > 0 ? env : null;
    }

    static nint? Pointer(nint process, nint address)
    {
        var buffer = new byte[8];
        return ReadProcessMemory(process, address, buffer, 8, out var read) && read == 8 ? (nint)BitConverter.ToInt64(buffer) : null;
    }

    static string? Text(nint process, nint address)
    {
        var header = new byte[16];
        if (!ReadProcessMemory(process, address, header, 16, out var read) || read != 16)
            return null;
        var length = BitConverter.ToUInt16(header, 0);
        var buffer = (nint)BitConverter.ToInt64(header, 8);
        if (length == 0 || buffer == 0)
            return null;
        var bytes = new byte[length];
        return ReadProcessMemory(process, buffer, bytes, length, out read) && read == length ? Encoding.Unicode.GetString(bytes) : null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry32
    {
        public uint Size, Usage, ProcessId;
        public nint DefaultHeapId;
        public uint ModuleId, Threads, ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessBasicInformation
    {
        public nint ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId, InheritedFromUniqueProcessId;
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern nint CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32FirstW(nint snap, ref ProcessEntry32 entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32NextW(nint snap, ref ProcessEntry32 entry);
    [DllImport("kernel32.dll", SetLastError = true)] static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool IsWow64Process(nint process, out bool wow64);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(nint process, nint address, byte[] buffer, nint size, out nint read);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(nint process, int cls, ref ProcessBasicInformation info, int size, out int returned);
}
