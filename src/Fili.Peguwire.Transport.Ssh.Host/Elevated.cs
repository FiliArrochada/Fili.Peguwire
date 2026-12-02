using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>The one way this app asks for administrator rights on Windows: a PowerShell script behind UAC.</summary>
internal static class Elevated
{
    /// <summary>
    /// Runs <paramref name="script"/> in an elevated PowerShell: Windows shows its UAC prompt and the
    /// person says yes or no. Throws <see cref="InvalidOperationException"/> with <paramref name="declined"/>
    /// when they say no, or <paramref name="failed"/> when the script fails or takes over
    /// <paramref name="wait"/>, so the caller records nothing.
    /// </summary>
    public static void Run(string script, ILogger logger, string declined, string failed, TimeSpan? wait = null)
    {
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Common.ChildFolder.Path,
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + AdminKeysScript.Encode(script),
        };
        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED: the person said no at the prompt.
            throw new InvalidOperationException(declined, e);
        }

        using (process)
        {
            if (process is null || !process.WaitForExit(wait ?? TimeSpan.FromMinutes(1)))
                throw new InvalidOperationException(failed);
            if (process.ExitCode != 0)
            {
                logger.LogWarning("An elevated step failed with exit code {Code}", process.ExitCode);
                throw new InvalidOperationException(failed);
            }
        }
    }
}
