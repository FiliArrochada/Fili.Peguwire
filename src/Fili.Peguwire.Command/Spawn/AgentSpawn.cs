using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fili.Peguwire.Command.Spawn;

/// <summary>
/// <c>peguwire spawn &lt;app pid&gt; -- &lt;program&gt; [args…]</c>: how the companion starts an agent so that
/// it ends with the app (05 § The BR1 child, FR-28). Started by Peguwire, never by hand.
/// <list type="bullet">
/// <item><b>Linux:</b> a new session and process group (<c>setsid</c>), the parent-death signal (SIGKILL),
/// a check that the app is still its parent (it may have died before the signal was armed), then it
/// becomes the agent (<c>exec</c>), keeping its standard handles and environment.</item>
/// <item><b>Windows:</b> it waits for one byte on its standard input, which the app sends only once this
/// process is in the app's kill-on-close job, then starts the agent, which inherits the job and the
/// standard handles, and exits with the agent's code. Every descendant starts inside the job.</item>
/// </list>
/// Its standard error carries fixed words only.
/// </summary>
internal static class AgentSpawn
{
    internal const int Usage = 2;

    /// <summary>The app is gone, or never sent the go-ahead: nothing was started.</summary>
    internal const int Orphaned = 12;

    internal const int StartFailed = 13;

    /// <summary>The byte the app sends once this process is in its job (Windows).</summary>
    internal const byte Go = 1;

    internal static int Run(string[] args)
    {
        if (args is not ["spawn", var pidText, "--", _, ..] || !int.TryParse(pidText, out var app) || app <= 0)
        {
            Console.Error.WriteLine("peguwire spawn: started by Peguwire for its companion, not by hand.");
            return Usage;
        }
        var command = args[3..];
        return OperatingSystem.IsWindows() ? Windows(command) : Unix(app, command);
    }

    static int Unix(int app, string[] command)
    {
        const int PrSetPdeathsig = 1, SigKill = 9;
        if (setsid() < 0 || prctl(PrSetPdeathsig, SigKill, 0, 0, 0) != 0)
        {
            Console.Error.WriteLine("peguwire spawn: the agent's group could not be made.");
            return StartFailed;
        }
        if (getppid() != app)
        {
            Console.Error.WriteLine("peguwire spawn: Peguwire is gone.");
            return Orphaned;
        }
        var argv = new nint[command.Length + 1];
        for (var i = 0; i < command.Length; i++)
            argv[i] = Marshal.StringToCoTaskMemUTF8(command[i]);
        execvp(command[0], argv);
        Console.Error.WriteLine("peguwire spawn: the agent could not be started.");
        return StartFailed;
    }

    static int Windows(string[] command)
    {
        // One byte, read straight from the handle: whatever follows is the agent's input, left in the pipe for it.
        using (var input = Console.OpenStandardInput())
        {
            Span<byte> go = stackalloc byte[1];
            if (input.Read(go) != 1 || go[0] != Go)
            {
                Console.Error.WriteLine("peguwire spawn: Peguwire is gone.");
                return Orphaned;
            }
        }
        // The agent runs in spawn's own folder: the companion folder the app checked and started spawn in.
        var start = new ProcessStartInfo(command[0]) { UseShellExecute = false, WorkingDirectory = Environment.CurrentDirectory };
        foreach (var a in command.AsSpan(1))
            start.ArgumentList.Add(a);
        Process agent;
        try
        {
            agent = Process.Start(start)!;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.Error.WriteLine("peguwire spawn: the agent could not be started.");
            return StartFailed;
        }
        using (agent)
        {
            agent.WaitForExit();
            return agent.ExitCode;
        }
    }

    [DllImport("libc", SetLastError = true)]
    static extern int setsid();

    [DllImport("libc", SetLastError = true)]
    static extern int prctl(int option, ulong a2, ulong a3, ulong a4, ulong a5);

    [DllImport("libc")]
    static extern int getppid();

    [DllImport("libc", SetLastError = true)]
    static extern int execvp([MarshalAs(UnmanagedType.LPUTF8Str)] string file, nint[] argv);
}
