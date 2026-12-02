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
/// left as it is), then relays <c>hc connect</c>, run without them too: nothing a device sets going
/// keeps the administrator's rights but this relay, which only copies bytes. Writes nothing to its
/// output but hc's: that is the protocol.
/// </summary>
internal static class Program
{
    /// <summary>How long <c>hc server start</c> may take before hc connect goes ahead anyway.</summary>
    static readonly TimeSpan StartWait = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The folder every process this starts works in, never this one's: the core hc starts runs on for
    /// days, and Windows will not rename or delete a folder a running process works in, which an update
    /// or an uninstall must do. The person's home, or the temporary folder when there is none.
    /// </summary>
    internal static string Folder
    {
        get
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return home.Length > 0 && Directory.Exists(home) ? home : Path.GetTempPath();
        }
    }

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
        List<string> arguments = ["connect"];
        if (session is not null)
            arguments.AddRange(["--session", session]);

        IChild? connect = null;
        if (OperatingSystem.IsWindows() && Unelevated.IsElevated())
        {
            StartUnelevated(hc);
            connect = ConnectUnelevated(hc, arguments);
        }

        // Not elevated (nothing to drop), or the unelevated start failed: hc connect as we are, which beats no connection.
        connect ??= ConnectAsWeAre(hc, arguments);
        if (connect is null)
            return 1;
        using (connect)
            return Relay(connect, Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.OpenStandardError());
    }

    /// <summary>
    /// <c>hc connect</c> on the unelevated token, on pipes this process owns; null, said on stderr, when
    /// it cannot be started that way.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static IChild? ConnectUnelevated(string hc, IReadOnlyList<string> arguments)
    {
        try
        {
            return Unelevated.Start(hc, arguments);
        }
        catch (Win32Exception e)
        {
            Console.Error.WriteLine($"Peguwire: could not run hc connect without administrator rights, running it as administrator: {e.Message}");
            return null;
        }
    }

    /// <summary><c>hc connect</c> with this process's own token, on pipes this process owns.</summary>
    static IChild? ConnectAsWeAre(string hc, IEnumerable<string> arguments)
    {
        // Pipes this process owns, relayed to its own: what the shell handed us stays ours to carry.
        var start = new ProcessStartInfo(hc, arguments)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Folder,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        return Process.Start(start) is { } process ? new ProcessChild(process) : null;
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
    internal static int Relay(IChild connect, Stream input, Stream output, Stream error)
    {
        // A background thread: when hc connect ends first, a read still waiting on our input ends with the process.
        _ = Task.Run(async () =>
        {
            try
            {
                await Copy(input, connect.Input);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // hc connect went first.
            }
            finally
            {
                try { connect.Input.Close(); } catch (IOException) { }
            }
        });
        var said = Pump(connect.Output, output);
        var complained = Pump(connect.Error, error);
        var code = connect.WaitForExit();
        Task.WaitAll([said, complained], TimeSpan.FromSeconds(5));
        return code;
    }

    static Task Pump(Stream from, Stream to) => Task.Run(async () =>
    {
        try
        {
            await Copy(from, to);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // The other end went away: nothing left to carry.
        }
    });

    /// <summary>Copies until the end of <paramref name="from"/>, flushing each piece as it comes: the protocol is interactive.</summary>
    static async Task Copy(Stream from, Stream to)
    {
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = await from.ReadAsync(buffer)) > 0)
        {
            await to.WriteAsync(buffer.AsMemory(0, read));
            await to.FlushAsync();
        }
    }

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
