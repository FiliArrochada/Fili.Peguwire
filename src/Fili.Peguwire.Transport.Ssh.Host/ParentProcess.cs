using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>The process that started this one: for a helper that must not outlive it (ssh's askpass).</summary>
internal static class ParentProcess
{
    /// <summary>
    /// Completes when the parent ends; never, until <paramref name="cancellationToken"/>, when that
    /// cannot be told. At once when it has already gone.
    /// </summary>
    public static Task WhenGoneAsync(CancellationToken cancellationToken) =>
        OperatingSystem.IsWindows() ? WindowsAsync(cancellationToken) : UnixAsync(cancellationToken);

    // An orphan is handed to another parent (init or a subreaper): the id it reports changes.
    static async Task UnixAsync(CancellationToken cancellationToken)
    {
        var parent = getppid();
        while (getppid() == parent)
            await Task.Delay(500, cancellationToken).ConfigureAwait(false);
    }

    static async Task WindowsAsync(CancellationToken cancellationToken)
    {
        var info = default(ProcessBasicInformation);
        if (NtQueryInformationProcess(Process.GetCurrentProcess().Handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _) != 0)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return;
        }

        Process parent;
        try
        {
            parent = Process.GetProcessById((int)info.InheritedFromUniqueProcessId);
        }
        catch (ArgumentException)
        {
            return; // already gone
        }

        using (parent)
        using (var self = Process.GetCurrentProcess())
        {
            try
            {
                // A parent that ended can leave its id to a newer process: that one is not ours.
                if (parent.StartTime > self.StartTime)
                    return;
            }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
                return;
            }

            await parent.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessBasicInformation
    {
        public IntPtr ExitStatus;
        public IntPtr PebBaseAddress;
        public IntPtr AffinityMask;
        public IntPtr BasePriority;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project for two calls.
    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(IntPtr process, int informationClass, ref ProcessBasicInformation information, int length, out int returned);

    [DllImport("libc")]
    static extern int getppid();
}
