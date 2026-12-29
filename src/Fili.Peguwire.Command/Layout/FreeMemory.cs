using System.Globalization;
using System.Runtime.InteropServices;

namespace Fili.Peguwire.Command.Layout;

/// <summary>
/// This computer's free memory, for <c>lease take --min-free</c> (design 39 §2): the only thing Peguwire reads of the
/// computer for a lease. Windows: available physical memory (<c>GlobalMemoryStatusEx</c>); Linux: <c>MemAvailable</c>
/// from <c>/proc/meminfo</c>. Null elsewhere (macOS, until there is a Mac to test on) or when it cannot be read.
/// </summary>
internal static class FreeMemory
{
    /// <summary>Free memory in GB (1024³ bytes), or null when it cannot be read here.</summary>
    public static double? Gigabytes()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                return GlobalMemoryStatusEx(ref status) ? status.AvailablePhysical / (double)(1L << 30) : null;
            }
            if (OperatingSystem.IsLinux())
                return FromMeminfo(File.ReadAllText("/proc/meminfo"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or EntryPointNotFoundException or DllNotFoundException)
        {
        }
        return null;
    }

    /// <summary>
    /// <c>MemAvailable</c> from the text of <c>/proc/meminfo</c> (a line such as <c>MemAvailable:  8123456 kB</c>), in GB;
    /// null when the line is missing or does not read: never a guess from <c>MemFree</c>, which leaves out the cache the
    /// kernel gives back.
    /// </summary>
    internal static double? FromMeminfo(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (!line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                continue;
            var parts = line["MemAvailable:".Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts is [var number, "kB"] && long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var kb)
                ? kb / (double)(1L << 20)
                : null;
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
