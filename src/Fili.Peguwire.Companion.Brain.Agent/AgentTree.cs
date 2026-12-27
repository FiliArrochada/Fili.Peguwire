using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// An agent process and everything it starts, ended as one (05 § The BR1 child, FR-28, the stop):
/// <list type="bullet">
/// <item><b>Windows:</b> a job object with kill-on-close, held only by this process. <c>peguwire spawn</c>
/// is put in it before it starts the agent, so every descendant starts inside; ending the tree, the app
/// closing or the app being killed closes the job, which ends them all (F4, R5).</item>
/// <item><b>Linux:</b> the process group <c>peguwire spawn</c> made with <c>setsid</c>, ended with one
/// signal to the group. A crash of the app ends the agent through the parent-death signal and the
/// helper through its closed input; any other descendant is ended at the next start by
/// <see cref="RunRecords"/> (F3, R4).</item>
/// </list>
/// Ended by handle or group id, never by name (ADR-0009: no terminal is touched).
/// </summary>
public sealed class AgentTree : IDisposable
{
    readonly SafeFileHandle? _job;
    int _ended;

    /// <summary>The process started: <c>peguwire spawn</c>, which on Linux becomes the agent.</summary>
    public Process Process { get; }

    /// <summary>Linux: the group id (the spawned process's own id, after <c>setsid</c>).</summary>
    public int Group => Process.Id;

    AgentTree(Process process, SafeFileHandle? job)
    {
        Process = process;
        _job = job;
    }

    /// <summary>
    /// Starts <paramref name="start"/> (which runs <c>peguwire spawn</c>) as a tree of its own. On Windows the
    /// process is put in a new kill-on-close job and then given the go-ahead byte; a failure on the way ends it
    /// and throws, so nothing runs outside the job.
    /// </summary>
    public static AgentTree Start(ProcessStartInfo start)
    {
        if (!OperatingSystem.IsWindows())
            return new AgentTree(SpawnThread.Start(start), null);

        var job = NewJob();
        Process? process = null;
        try
        {
            process = Process.Start(start) ?? throw new InvalidOperationException("The agent could not be started.");
            if (!AssignProcessToJobObject(job, process.Handle))
                throw new IOException("The agent could not be put in its job.", Marshal.GetLastPInvokeError());
            process.StandardInput.BaseStream.WriteByte(1); // peguwire spawn's go-ahead: it is in the job now
            process.StandardInput.BaseStream.Flush();
            return new AgentTree(process, job);
        }
        catch
        {
            if (process is not null)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                process.Dispose();
            }
            job.Dispose();
            throw;
        }
    }

    /// <summary>Ends every process of the tree. Safe to call more than once, from any thread.</summary>
    public void End()
    {
        if (Interlocked.Exchange(ref _ended, 1) != 0)
            return;
        if (_job is not null)
        {
            TerminateJobObject(_job, 1);
            _job.Dispose();
            return;
        }
        const int SigKill = 9;
        // The group: its id cannot be reused while any member lives. Once none is left it could be, in the
        // instant before this call; that window is a residual risk (09).
        kill(-Group, SigKill);
        // The process alone, if setsid has not run yet; skipped once it has exited and been reaped, when its id
        // could already be someone else's.
        if (!Process.HasExited)
            kill(Group, SigKill);
    }

    public void Dispose()
    {
        End();
        Process.Dispose();
    }

    [SupportedOSPlatform("windows")]
    static SafeFileHandle NewJob()
    {
        var job = CreateJobObjectW(0, null);
        if (job.IsInvalid)
            throw new IOException("The agent's job could not be made.", Marshal.GetLastPInvokeError());
        var info = new JobExtendedLimits();
        info.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if (!SetInformationJobObject(job, 9, ref info, Marshal.SizeOf<JobExtendedLimits>()))
        {
            var error = Marshal.GetLastPInvokeError();
            job.Dispose();
            throw new IOException("The agent's job could not be set.", error);
        }
        return job;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateJobObjectW(nint attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, ref JobExtendedLimits info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job, nint process);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);

    [DllImport("libc", SetLastError = true)]
    static extern int kill(int pid, int signal);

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

/// <summary>
/// Linux: one thread that lives as long as the app and starts every agent. The parent-death signal fires
/// when the <i>thread</i> that started a child ends (F3), so a child started from a pool thread would be
/// killed whenever that thread retired. This thread ends only with the process.
/// </summary>
static class SpawnThread
{
    // Stryker disable all : a static table, built once per test process, which mutant switching cannot reach
    static readonly BlockingCollection<(ProcessStartInfo Start, TaskCompletionSource<Process> Done)> Queue = [];
    // Stryker disable all : the spawning thread, started once per test process, which mutant switching cannot reach
    static readonly Lazy<Thread> Thread_ = new(() =>
    {
        var t = new Thread(() =>
        {
            foreach (var (start, done) in Queue.GetConsumingEnumerable())
            {
                try
                {
                    done.SetResult(Process.Start(start) ?? throw new InvalidOperationException("The agent could not be started."));
                }
                catch (Exception e)
                {
                    done.SetException(e);
                }
            }
        }) { IsBackground = true, Name = "Peguwire companion spawner" };
        t.Start();
        return t;
    });

    public static Process Start(ProcessStartInfo start)
    {
        _ = Thread_.Value;
        var done = new TaskCompletionSource<Process>(TaskCreationOptions.RunContinuationsAsynchronously);
        Queue.Add((start, done));
        return done.Task.GetAwaiter().GetResult();
    }
}
