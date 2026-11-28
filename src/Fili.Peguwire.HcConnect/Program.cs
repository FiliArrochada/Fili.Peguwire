using System.ComponentModel;
using System.Diagnostics;
using HerdrNet.Transport;

namespace Fili.Peguwire.HcConnect;

/// <summary>
/// <c>Fili.Peguwire.HcConnect [--hc PATH] [--session S]</c>: what a paired device's key runs for an
/// administrator on Windows (ADR-0022), in place of a bare <c>hc connect</c>. Windows' SSH server gives
/// that login the full, elevated token, and the core <c>hc connect</c> starts when none runs (a phone
/// connecting before anyone logged in, after a restart) would be elevated too: its pipe then turns the
/// person's own desktop away until it stops. So when this runs elevated, it first has
/// <c>hc server start</c> start the core as the user without those rights (a core already running is
/// left as it is), then relays <c>hc connect</c>, which finds it. Writes nothing to its output but
/// hc's: that is the protocol.
/// </summary>
internal static class Program
{
    /// <summary>How long <c>hc server start</c> may take before hc connect goes ahead anyway.</summary>
    static readonly TimeSpan StartWait = TimeSpan.FromSeconds(30);

    public static int Main(string[] args)
    {
        var (hcPath, session) = Parse(args);
        var hc = hcPath is not null && File.Exists(hcPath) ? hcPath : HcLocator.Find();
        if (hc is null)
        {
            Console.Error.WriteLine("Peguwire: hc was not found on this computer.");
            return 127;
        }

        // hc server start takes the session from the environment; hc connect, below, gets it too.
        if (session is not null)
            Environment.SetEnvironmentVariable("HC_SESSION", session);
        if (OperatingSystem.IsWindows() && Unelevated.IsElevated())
            StartUnelevated(hc);

        // Pipes this process owns, relayed to its own: what the shell handed us stays ours to carry.
        var start = new ProcessStartInfo(hc)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        start.ArgumentList.Add("connect");
        if (session is not null)
        {
            start.ArgumentList.Add("--session");
            start.ArgumentList.Add(session);
        }

        using var connect = Process.Start(start);
        if (connect is null)
            return 1;
        return Relay(connect, Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.OpenStandardError());
    }

    /// <summary>
    /// Has <c>hc server start</c> start the core without the administrator's rights. Never throws: if
    /// it cannot, hc connect goes ahead and does as it always did, which beats no connection.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static void StartUnelevated(string hc)
    {
        try
        {
            if (Unelevated.Run(hc, ["server", "start"], StartWait) is { } code and not 0)
                Console.Error.WriteLine($"Peguwire: hc server start, run as you without administrator rights, ended with code {code}.");
        }
        catch (Win32Exception e)
        {
            Console.Error.WriteLine($"Peguwire: could not start Herdr Core without administrator rights: {e.Message}");
        }
    }

    /// <summary>
    /// Carries bytes both ways until hc connect ends: what comes in goes to it (its input closed when ours
    /// ends), what it says goes out, each piece flushed as it comes. Its exit code.
    /// </summary>
    internal static int Relay(Process connect, Stream input, Stream output, Stream error)
    {
        // A background thread: when hc connect ends first, a read still waiting on our input ends with the process.
        _ = Task.Run(async () =>
        {
            try
            {
                await input.CopyToAsync(connect.StandardInput.BaseStream);
            }
            catch (IOException)
            {
                // hc connect went first.
            }
            finally
            {
                try { connect.StandardInput.Close(); } catch (IOException) { }
            }
        });
        var said = Pump(connect.StandardOutput.BaseStream, output);
        var complained = Pump(connect.StandardError.BaseStream, error);
        connect.WaitForExit();
        Task.WaitAll([said, complained], TimeSpan.FromSeconds(5));
        return connect.ExitCode;
    }

    static Task Pump(Stream from, Stream to) => Task.Run(async () =>
    {
        var buffer = new byte[64 * 1024];
        try
        {
            int read;
            while ((read = await from.ReadAsync(buffer)) > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, read));
                await to.FlushAsync();
            }
        }
        catch (IOException)
        {
            // The other end went away: nothing left to carry.
        }
    });

    internal static (string? Hc, string? Session) Parse(string[] args)
    {
        string? hc = null, session = null;
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--hc":
                    hc = args[i + 1];
                    break;
                case "--session":
                    session = args[i + 1];
                    break;
            }
        }

        return (hc, session);
    }
}
