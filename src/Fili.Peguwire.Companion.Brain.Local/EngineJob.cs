using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>
/// Windows: a job object with kill-on-close, held only by this process, that the engine is put in once started.
/// The app closing or being killed closes the job, which ends the engine (NFR-8). The engine starts no programs of
/// its own, so putting it in after it starts leaves nothing outside.
/// </summary>
[SupportedOSPlatform("windows")]
sealed class EngineJob : IDisposable
{
    readonly SafeFileHandle _job;

    EngineJob(SafeFileHandle job) => _job = job;

    /// <summary>The job holding <paramref name="process"/>, or null when Windows refused one (the engine then ends only with Dispose).</summary>
    public static EngineJob? Hold(System.Diagnostics.Process process)
    {
        var job = CreateJobObjectW(0, null);
        if (job.IsInvalid)
            return null;
        var info = new JobExtendedLimits();
        info.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if (!SetInformationJobObject(job, 9, ref info, Marshal.SizeOf<JobExtendedLimits>()) || !AssignProcessToJobObject(job, process.Handle))
        {
            job.Dispose();
            return null;
        }
        return new EngineJob(job);
    }

    /// <summary>Closes the job, which ends the engine.</summary>
    public void Dispose() => _job.Dispose();

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateJobObjectW(nint attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, ref JobExtendedLimits info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job, nint process);

    [StructLayout(LayoutKind.Sequential)]
    struct JobBasicLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters
    {
        public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct JobExtendedLimits
    {
        public JobBasicLimits Basic;
        public IoCounters Io;
        public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }
}
