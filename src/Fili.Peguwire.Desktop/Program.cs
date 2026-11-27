using Avalonia;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Ssh.Host;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Relay.Host;
using Fili.Peguwire.Transport.Rdp;
using Fili.Peguwire.Transport.Rdp.Host;
using Fili.Peguwire.Transport.Web;
using Fili.Peguwire.Transport.Web.Host;
using HerdrNet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Velopack;

namespace Fili.Peguwire.Desktop;

internal static class Program
{
    // Synchronous and STA: Avalonia on Windows needs it.
    //   Fili.Peguwire [--profile NAME | --local] [--session NAME] [--hc PATH] [--transport auto|direct|hc-connect] [--log FILE] [--settings FILE]
    // --profile connects through a saved connection (ssh box hc connect); --local to this machine's core,
    // whatever the settings start with. --session overrides the saved session for this run only (a
    // scratch core while developing) and means this machine. --settings reads and writes another
    // settings file for this run (trying a theme or shortcuts without touching the person's own).
    // --demo (debug builds only) is --session peguwire-demo, filled first with terminals in every state,
    // with the repo's own demo settings (DemoRun; the Demo launch profile).

    /// <summary>
    /// Installed, the app starts with its own folder as the working folder (Velopack starts it in
    /// <c>current</c>), and everything it starts inherits that: the core <c>hc connect</c> starts, which
    /// runs on for days, and its terminals. Windows will not rename a folder a running process works in,
    /// and installing or updating renames it, so a core started from there blocked every update. The
    /// person's home instead. Started from anywhere else (a terminal, <c>dotnet run</c>), the folder stays,
    /// so relative paths on the command line still mean what they meant.
    /// </summary>
    static void LeaveInstallFolder()
    {
        static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var app = Full(AppContext.BaseDirectory);
        // Velopack's root holds current/ (and the stub that starts it); either is the install.
        var install = string.Equals(Path.GetFileName(app), "current", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(app)! : app;
        var here = Full(Environment.CurrentDirectory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!here.Equals(install, comparison) && !here.StartsWith(install + Path.DirectorySeparatorChar, comparison))
            return;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 0 && Directory.Exists(home))
            Environment.CurrentDirectory = home;
    }

    // STA: Windows' clipboard and drag and drop are OLE, which an MTA thread cannot use (every copy
    // failed with CO_E_NOTINITIALIZED while this attribute sat on another method).
    [STAThread]
    public static int Main(string[] args)
    {
        // Started by ssh as its askpass (ADR-0016): hand ssh's question to the running app, print the
        // answer, exit. No window, no host, no updater.
        if (SshAskpass.IsHelperRun)
            return SshAskpass.RunHelper(args);

        // Run by hc as a machine's way in (hc machine add --via "… bridge <computer>"): carry the
        // connection to a paired computer over stdin and stdout, exit. No window, no host, no updater.
        if (BridgeCommand.IsRun(args))
            return BridgeCommand.Run(args);

        // Then, before anything else: the installer and updater run the app with their own arguments
        // (install, update, uninstall hooks) and expect it to exit. A downloaded update is not applied at
        // start (that would restart the app on its own, without this run's arguments): it applies on
        // Restart to update, or quietly when the window closes (UpdatesViewModel).
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        LeaveInstallFolder();

        // The bridge's copy of this build, which hc runs instead of the install so updates are never
        // locked out (BridgeCopy); off the UI thread, which must not be touched before Avalonia starts.
        if (OperatingSystem.IsWindows())
            _ = Task.Run(BridgeCopy.Ensure);

        // --local and --demo are bare switches: the configuration reads switches as key/value pairs.
        var local = args.Contains("--local");
        var demo = DemoRun.Asked(args);
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [.. args.Where(a => a is not "--local" and not "--demo")], DisableDefaults = false,
            ContentRootPath = AppContext.BaseDirectory }); // not the working folder, which LeaveInstallFolder may have moved
        var settingsFile = builder.Configuration["settings"] is { Length: > 0 } file
            ? file
            : demo ? DemoRun.SettingsFile()
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Peguwire", "settings.json");
        var settings = new SettingsStore(settingsFile);
        var session = builder.Configuration["session"] ?? (demo ? DemoRun.Session : settings.Current.Session);
        var hcPath = builder.Configuration["hc"] ?? settings.Current.HcPath;
        if (demo)
            DemoRun.Fill(hcPath ?? "hc");

        // --profile, --local and --session are one-computer runs (tests and scripts never dial the
        // person's other computers); otherwise the window shows this computer and every saved one
        // (docs/design/16), this computer's core first.
        ConnectionProfile? profile = null;
        var allComputers = false;
        if (builder.Configuration["profile"] is { Length: > 0 } asked)
        {
            profile = settings.Current.FindConnection(asked);
            if (profile?.Arguments is null)
            {
                Console.Error.WriteLine(profile is null ? $"No connection called {asked} in the settings." : $"The connection {asked} has no usable command.");
                return 2;
            }
        }
        else if (!local && !demo && builder.Configuration["session"] is null)
        {
            allComputers = true;
        }

        // The defaults would also write warnings to the Windows Event Log; the debugger's output is enough.
        // Nothing logged ever holds terminal bytes or call parameters.
        builder.Logging.ClearProviders();
        builder.Logging.AddDebug();
        if (builder.Configuration["log"] is { Length: > 0 } logFile)
        {
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddProvider(new FileLoggerProvider(logFile));
            builder.Services.AddSingleton<UiLagMonitor>();
        }

        builder.Services.AddPeguwire(new PeguwireStart(settings, profile, session, hcPath, builder.Configuration["transport"] switch
        {
            "direct" => HerdrTransportPreference.Direct,
            "hc-connect" => HerdrTransportPreference.HcConnect,
            _ => HerdrTransportPreference.DirectThenHcConnect,
        }, allComputers));
        // What only a desktop has: Velopack updates, and other cores in windows of their own.
        builder.Services.AddSingleton<Updates.IUpdateClient, VelopackUpdateClient>();
        builder.Services.AddSingleton<IWindowLauncher, ProcessWindowLauncher>();
        // What an agent runs under a terminal's shell, for Start again: Windows' cores report only the shell.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<ILocalProcesses, WindowsLocalProcesses>();
        // Agents that need you and ones done, as a badge on the taskbar button.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<IAppBadge, WindowsTaskbarBadge>();
        // A saved connection's ssh asks its questions (a new host key, a password) through this app.
        builder.Services.AddSingleton<SshAskpass>();
        builder.Services.AddSingleton<ICommandEnvironment>(p => p.GetRequiredService<SshAskpass>());
        // The ways other devices reach this machine's core (Pair, Give access): its SSH server, with a key each.
        builder.Services.AddSingleton<Transport.IPairingMethod, SshPairingMethod>();
        // Or through Peguwire's own web gateway, which listens only while this app runs and a device is let in that way.
        builder.Services.AddSingleton<WebPairingMethod>();
        builder.Services.AddSingleton<Transport.IPairingMethod>(p => p.GetRequiredService<WebPairingMethod>());
        builder.Services.AddHostedService(p => p.GetRequiredService<WebPairingMethod>());
        // Or through a relay the person runs, waited on only while this app runs and a device is let in that way.
        builder.Services.AddSingleton<RelayPairingMethod>();
        builder.Services.AddSingleton<Transport.IPairingMethod>(p => p.GetRequiredService<RelayPairingMethod>());
        builder.Services.AddHostedService(p => p.GetRequiredService<RelayPairingMethod>());
        // Or, on Windows, through a Remote Desktop session to this computer, offered only while this app runs in it.
        if (OperatingSystem.IsWindows())
        {
            builder.Services.AddSingleton<RdpPairingMethod>();
            builder.Services.AddSingleton<Transport.IPairingMethod>(p => p.GetRequiredService<RdpPairingMethod>());
            builder.Services.AddHostedService(p => p.GetRequiredService<RdpPairingMethod>());
        }

        // The ways this desktop reaches a computer it joined, by the kind its code names.
        builder.Services.AddSingleton<Transport.IPairingTransport, SshTransport>();
        builder.Services.AddSingleton<Transport.IPairingTransport, WebTransport>();
        builder.Services.AddSingleton<Transport.IPairingTransport, RelayTransport>();
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<Transport.IPairingTransport, RdpTransport>();
        // This desktop joins other computers by their codes (docs/design/17) where the OS can keep the
        // keys, beside this run's settings (a scratch settings file keeps scratch keys).
        if (DesktopSecretStores.For(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsFile))!, "keys")) is { } secrets)
        {
            builder.Services.AddSingleton(secrets);
            builder.Services.AddSingleton<Pairing.JoinedComputers>();
            builder.Services.AddSingleton<Pairing.IJoinedCarriers>(p => p.GetRequiredService<Pairing.JoinedComputers>());
            builder.Services.AddSingleton<Pairing.IComputerJoining>(p => p.GetRequiredService<Pairing.JoinedComputers>());
        }

        using var host = builder.Build();
        host.Start(); // starts the connection supervisor
        try
        {
            return BuildAvaloniaApp(host.Services, Rendering.UseSoftware(settings.Current)).StartWithClassicDesktopLifetime(args);
        }
        catch (Exception e)
        {
            host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Fili.Peguwire.Desktop.Program").LogCritical(e, "The app failed");
            throw;
        }
        finally
        {
            // Disposes the connection: CLOSE on any stream still open. Every program keeps running.
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
    }

    static AppBuilder BuildAvaloniaApp(IServiceProvider services, bool software)
    {
        var builder = AppBuilder.Configure(() => new App(services)).UsePlatformDetect();
        // The X11 window class: what Linux taskbars group and name windows by (the assembly name otherwise).
        var x11 = new X11PlatformOptions { WmClass = "Peguwire" };
        if (software)
        {
            // Settings, Rendering (Processor, or Automatic with no GPU found): less memory, more processor time (docs/design/13).
            x11.RenderingMode = [X11RenderingMode.Software];
            builder = builder
                .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                .With(new AvaloniaNativePlatformOptions { RenderingMode = [AvaloniaNativeRenderingMode.Software] });
        }

        return builder.With(x11).LogToTrace();
    }

    /// <summary>Used by the XAML previewer, which needs a parameterless builder.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
