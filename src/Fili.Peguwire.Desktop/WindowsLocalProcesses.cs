using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The programs under a terminal's shell on this Windows computer, with the command line and folder
/// each was started with, read from its process parameters. Herdr Core reports only the shell on
/// Windows, and the shell's folder only as of its last prompt, so <c>cd path; claude</c> would otherwise
/// be remembered in the folder before the <c>cd</c>. Read-only: a process is opened for querying and
/// reading its memory, never changed; of its environment only <see cref="LocalProcess.Variables"/> is
/// kept. Nothing it reads is logged.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsLocalProcesses : ILocalProcesses
{
    /// <summary>How far below the shell to look (a shim such as <c>cmd /c claude.cmd</c> adds a level).</summary>
    const int Depth = 4;

    public IReadOnlyList<LocalProcess> Under(int pid, string name)
    {
        // Only a 64-bit reader has the 64-bit layout below; a 32-bit target is skipped in Read.
        if (pid <= 0 || !Environment.Is64BitProcess)
            return [];
        try
        {
            var all = Snapshot();
            if (!all.TryGetValue(pid, out var shell)
                || !string.Equals(Path.GetFileName(shell.Exe), Path.GetFileName(name), StringComparison.OrdinalIgnoreCase)
                || Started(pid) is not { } shellStart)
                return [];

            var children = all.Values.ToLookup(p => p.Parent);
            var found = new List<LocalProcess>();
            var level = new List<int> { pid };
            for (var depth = 0; depth < Depth && level.Count > 0; depth++)
            {
                var next = new List<int>();
                foreach (var parent in level)
                    foreach (var child in children[parent])
                    {
                        // A number Windows gave again: a "child" older than its parent is someone else's.
                        if (child.Pid == pid || Started(child.Pid) is not { } start || start < shellStart)
                            continue;
                        if (string.Equals(child.Exe, "conhost.exe", StringComparison.OrdinalIgnoreCase))
                            continue;
                        next.Add(child.Pid);
                        if (Read(child.Pid) is { } read)
                            found.Add(new LocalProcess(child.Exe, read.Argv, read.Cwd, DateTimeOffset.FromFileTime(start), read.Environment, child.Pid, child.Parent));
                    }

                level = next;
            }

            return found;
        }
        catch (Exception e) when (e is Win32Exception or ExternalException or InvalidOperationException or OverflowException)
        {
            return [];
        }
    }

    public string? ClaudeConversation(LocalProcess agent)
    {
        try
        {
            return ClaudeSessions.SessionFile(agent, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) is { } path && File.Exists(path)
                ? ClaudeSessions.FromSessionFile(File.ReadAllText(path), agent)
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Every process of this computer, with the folder it works in and its executable where this user may
    /// read them (another user's or an elevated process gives neither, and a 32-bit one no folder).
    /// Read-only, as the rest. For <see cref="Updates.InstallFolderUsers"/>.
    /// </summary>
    public static IReadOnlyList<Updates.RunningProcess> All()
    {
        var found = new List<Updates.RunningProcess>();
        try
        {
            foreach (var entry in Snapshot().Values)
                found.Add(new Updates.RunningProcess(entry.Pid, entry.Exe, Environment.Is64BitProcess ? Folder(entry.Pid) : null, Image(entry.Pid)));
        }
        catch (Exception e) when (e is Win32Exception or ExternalException or InvalidOperationException or OverflowException)
        {
        }

        return found;
    }

    /// <summary>The folder a 64-bit process works in, from its parameters; null when it cannot be read.</summary>
    static string? Folder(int pid)
    {
        var handle = OpenProcess(QueryLimited | VmRead, false, (uint)pid);
        if (handle == 0)
            return null;
        try
        {
            if (!IsWow64Process(handle, out var wow64) || wow64)
                return null;
            var basic = new ProcessBasicInformation();
            if (NtQueryInformationProcess(handle, 0, ref basic, Marshal.SizeOf<ProcessBasicInformation>(), out _) != 0 || basic.PebBaseAddress == 0)
                return null;
            return Pointer(handle, basic.PebBaseAddress + 0x20) is { } parameters ? Text(handle, parameters + 0x38) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>A process's executable, full path; null when it cannot be read.</summary>
    static string? Image(int pid)
    {
        var handle = OpenProcess(QueryLimited, false, (uint)pid);
        if (handle == 0)
            return null;
        try
        {
            var buffer = new System.Text.StringBuilder(1024);
            var size = buffer.Capacity;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    sealed record Entry(int Pid, int Parent, string Exe);

    static Dictionary<int, Entry> Snapshot()
    {
        var all = new Dictionary<int, Entry>();
        var snap = CreateToolhelp32Snapshot(SnapProcess, 0);
        if (snap == InvalidHandle)
            return all;
        try
        {
            var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>() };
            for (var ok = Process32FirstW(snap, ref entry); ok; ok = Process32NextW(snap, ref entry))
                all[(int)entry.ProcessId] = new Entry((int)entry.ProcessId, (int)entry.ParentProcessId, entry.ExeFile);
        }
        finally
        {
            CloseHandle(snap);
        }

        return all;
    }

    static long? Started(int pid)
    {
        var handle = OpenProcess(QueryLimited, false, (uint)pid);
        if (handle == 0)
            return null;
        try
        {
            return GetProcessTimes(handle, out var created, out _, out _, out _) ? created : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>
    /// The command line, folder and the few variables of <see cref="LocalProcess.Variables"/> from the
    /// process's parameters (64-bit layout), or null. The environment is null when it cannot be read.
    /// </summary>
    static (IReadOnlyList<string> Argv, string Cwd, IReadOnlyDictionary<string, string>? Environment)? Read(int pid)
    {
        var handle = OpenProcess(QueryLimited | VmRead, false, (uint)pid);
        if (handle == 0)
            return null;
        try
        {
            if (!IsWow64Process(handle, out var wow64) || wow64)
                return null;
            var basic = new ProcessBasicInformation();
            if (NtQueryInformationProcess(handle, 0, ref basic, Marshal.SizeOf<ProcessBasicInformation>(), out _) != 0 || basic.PebBaseAddress == 0)
                return null;
            // PEB.ProcessParameters at 0x20; in RTL_USER_PROCESS_PARAMETERS, CurrentDirectory.DosPath at 0x38, CommandLine at 0x70.
            if (Pointer(handle, basic.PebBaseAddress + 0x20) is not { } parameters
                || Text(handle, parameters + 0x38) is not { Length: > 0 } cwd
                || Text(handle, parameters + 0x70) is not { Length: > 0 } line)
                return null;
            if (cwd.Length > 3)
                cwd = cwd.TrimEnd('\\');
            return (Split(line), cwd, Variables(handle, parameters));
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>
    /// Of the environment block (its address at 0x80, its size in bytes at 0x3F0), only the variables
    /// named in <see cref="LocalProcess.Variables"/>; null when it cannot be read.
    /// </summary>
    static Dictionary<string, string>? Variables(nint process, nint parameters)
    {
        if (Pointer(process, parameters + 0x80) is not { } block || block == 0
            || Pointer(process, parameters + 0x3F0) is not { } size || size <= 0 || size > 1 << 20)
            return null;
        var bytes = new byte[(int)size];
        if (!ReadProcessMemory(process, block, bytes, size, out var read) || read != size)
            return null;
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in System.Text.Encoding.Unicode.GetString(bytes).Split('\0'))
            // From the second character: Windows keeps per-drive folders as "=C:=C:\x".
            if (entry.Length > 1 && entry.IndexOf('=', 1) is > 0 and var eq && LocalProcess.Variables.Contains(entry[..eq]))
                found[entry[..eq]] = entry[(eq + 1)..];
        return found;
    }

    static nint? Pointer(nint process, nint address)
    {
        var buffer = new byte[8];
        return ReadProcessMemory(process, address, buffer, 8, out var read) && read == 8 ? (nint)BitConverter.ToInt64(buffer) : null;
    }

    /// <summary>A UNICODE_STRING at <paramref name="address"/>: its length, then (at +8) its buffer.</summary>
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
        return ReadProcessMemory(process, buffer, bytes, length, out read) && read == length
            ? System.Text.Encoding.Unicode.GetString(bytes)
            : null;
    }

    /// <summary>A command line split as Windows programs read it.</summary>
    static IReadOnlyList<string> Split(string line)
    {
        var argv = CommandLineToArgvW(line, out var count);
        if (argv == 0)
            return [line];
        try
        {
            var result = new string[count];
            for (var i = 0; i < count; i++)
                result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size)) ?? "";
            return result;
        }
        finally
        {
            LocalFree(argv);
        }
    }

    // ---- Win32 ----------------------------------------------------------------------------------
    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.

    const uint SnapProcess = 0x2;
    const uint QueryLimited = 0x1000;
    const uint VmRead = 0x10;
    static readonly nint InvalidHandle = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessBasicInformation
    {
        public nint ExitStatus;
        public nint PebBaseAddress;
        public nint AffinityMask;
        public nint BasePriority;
        public nint UniqueProcessId;
        public nint InheritedFromUniqueProcessId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern nint CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool Process32FirstW(nint snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool Process32NextW(nint snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern nint OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetProcessTimes(nint process, out long created, out long exited, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool IsWow64Process(nint process, out bool wow64);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadProcessMemory(nint process, nint address, byte[] buffer, nint size, out nint read);

    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(nint process, int infoClass, ref ProcessBasicInformation info, int size, out int returned);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CommandLineToArgvW(string line, out int count);

    [DllImport("kernel32.dll")]
    static extern nint LocalFree(nint memory);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageNameW(nint process, uint flags, System.Text.StringBuilder name, ref int size);
}
