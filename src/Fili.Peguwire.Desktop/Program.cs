using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion;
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
using Fili.Peguwire.Voice.Whisper;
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
    // --demo (debug builds only) is the one demo: --session peguwire-demo, filled first with terminals in
    // every state, East Farm (a second core) beside it, the Pasture's cutaway and the companion, with the
    // repo's own demo settings (DemoRun; the Demo launch profile).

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
        var velopack = VelopackApp.Build().SetAutoApplyOnStartup(false);
        if (OperatingSystem.IsWindows())
            // Uninstalling: name what would keep the folder locked (its hooks run on Windows only).
            velopack = velopack.OnBeforeUninstallFastCallback(_ => WarnFolderUsers());
        velopack.Run();

        LeaveInstallFolder();

        // A click on a notification starts the app as --open <link> (Windows, NotificationClick): a plain
        // start, carrying the link to the running app. Anything more on such a line is dropped.
        var notified = NotificationLink.FromArguments(ref args);

        // The bridge's copy of this build, which hc runs instead of the install so updates are never
        // locked out (BridgeCopy); off the UI thread, which must not be touched before Avalonia starts.
        if (OperatingSystem.IsWindows())
            _ = Task.Run(BridgeCopy.Ensure);

        // Bare switches must not be handed to the key/value configuration parser.
        var local = args.Contains("--local");
        // --demo is the one demo: made-up terminals on this computer, and East Farm beside it.
        var demo = DemoRun.Asked(args);
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args.Where(a => a is not "--local" and not "--demo" and not "--companion").ToArray(), DisableDefaults = false,
            ContentRootPath = AppContext.BaseDirectory }); // not the working folder, which LeaveInstallFolder may have moved
        var settingsFile = builder.Configuration["settings"] is { Length: > 0 } file
            ? file
            : demo ? DemoRun.SettingsFile()
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Peguwire", "settings.json");
        var settings = new SettingsStore(settingsFile);
        var session = builder.Configuration["session"] ?? (demo ? DemoRun.Session : settings.Current.Session);
        var hcPath = builder.Configuration["hc"] ?? settings.Current.HcPath;
        if (demo)
        {
            try
            {
                var target = builder.Configuration["valley-target"] ?? "birch";
                if (target is not ("birch" or "willow"))
                    throw new InvalidOperationException("The Valley demo target must be birch or willow.");
                DemoRun.Fill(hcPath ?? "hc");
                DemoRun.FillEast(hcPath ?? "hc", settings, target);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
            {
                Console.Error.WriteLine($"The demo could not start: {e.Message}");
                return 2;
            }
        }

        // --profile, --local and --session are one-computer runs (tests and scripts never dial the
        // person's other computers); otherwise the window shows this computer and every saved one
        // (docs/design/16), this computer's core first.
        ConnectionProfile? profile = null;
        var allComputers = false;
        if (demo)
            allComputers = true;
        else if (builder.Configuration["profile"] is { Length: > 0 } asked)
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

        // A plain start is one app per settings file: started again, it brings the open window forward
        // and exits (SingleInstance). One-computer runs open beside it on purpose.
        SingleInstance? instance = null;
        if (allComputers)
        {
            using var me = System.Diagnostics.Process.GetCurrentProcess();
            instance = SingleInstance.Claim(SingleInstance.KeyFor(settingsFile, Environment.UserName, me.SessionId, OperatingSystem.IsWindows()),
                answerWait: TimeSpan.FromSeconds(5), notified);
            if (instance is null)
                return 0;
        }

        // The defaults would also write warnings to the Windows Event Log; the debugger's output and a file of
        // our own are enough. Nothing logged ever holds terminal bytes or call parameters.
        builder.Logging.ClearProviders();
        builder.Logging.AddDebug();
        if (builder.Configuration["log"] is { Length: > 0 } logFile)
        {
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddProvider(new FileLoggerProvider(logFile));
            builder.Services.AddSingleton<UiLagMonitor>();
        }
        else if (AppLog.Start(DateTime.Now, Environment.ProcessId) is { } runLog)
        {
            // Always on, kept small (AppLog, RunLog): warnings, and how pairing and connections went, without
            // exceptions' messages. Detailed (Settings, at once; or --log-level detailed for one run): everything.
            var run = new RunLog(runLog, settings.Current.DetailedLog == true, forced: builder.Configuration["log-level"] is "detailed");
            // Debug reaches the provider, which lets through what the run's switch allows (Settings changes it live).
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddProvider(new FileLoggerProvider(runLog, maxBytes: AppLog.MaxFileBytes, run: run));
            builder.Services.AddSingleton(run);
        }

        builder.Services.AddPeguwire(new PeguwireStart(settings, profile, session, hcPath, builder.Configuration["transport"] switch
        {
            "direct" => HerdrTransportPreference.Direct,
            "hc-connect" => HerdrTransportPreference.HcConnect,
            _ => HerdrTransportPreference.DirectThenHcConnect,
        }, allComputers, TestRun: builder.Configuration["session"] is not null));
        // What only a desktop has: Velopack updates, and other cores in windows of their own.
        builder.Services.AddSingleton<Updates.IUpdateClient, VelopackUpdateClient>();
        builder.Services.AddSingleton<IWindowLauncher, ProcessWindowLauncher>();
        if (demo)
            builder.Services.AddSingleton(new Pasture.ValleyAlpha(demo));
        // The companion (design 29), in every desktop run (D71). --companion, which once asked for it, is still let through.
        var companionRoot = DesktopCompanion.RootFor(builder.Configuration["settings"]);
        DesktopCompanion.Register(builder.Services, companionRoot, builder.Configuration["companion-script"], builder.Configuration["companion-engine"]);
        // What an agent runs under a terminal's shell, for Start again: Windows' cores report only the shell.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<ILocalProcesses, WindowsLocalProcesses>();
        // Agents that need you and ones done, as a badge on the taskbar button.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<IAppBadge, WindowsTaskbarBadge>();
        // The system's notifications (docs/design/22 step 4): off until the person turns them on (D15).
        if (OperatingSystem.IsWindows())
        {
            // A click starts this program plainly, which brings the one-per-person app forward (SingleInstance).
            builder.Services.AddSingleton(new NotificationClick(allComputers && !demo ? Environment.ProcessPath : null));
            builder.Services.AddSingleton<ISystemNotifications, WindowsNotifications>();
        }
        else if (OperatingSystem.IsLinux())
            // A click is signalled to this process: it brings its own window forward.
            builder.Services.AddSingleton<ISystemNotifications>(p => OperatingSystem.IsLinux()
                ? new LinuxNotifications(p.GetRequiredService<ILogger<LinuxNotifications>>(), terminal => BringForward(NotificationLink.For(terminal)))
                : throw new PlatformNotSupportedException());
        // The voices (design 29 phase 5): SAPI on Windows, speech-dispatcher on Linux; nothing is spoken until the person turns it on.
        if (OperatingSystem.IsWindows())
        {
            builder.Services.AddSingleton<ISpeechOut, WindowsSpeechOut>();
            // Windows' own recogniser where it knows the language; else Whisper, downloaded at the person's request (D75).
            builder.Services.AddSingleton<WindowsSpeechIn>();
            builder.Services.AddSingleton<ISpeechIn>(p => OperatingSystem.IsWindows()
                ? new WhisperSpeechIn(p.GetRequiredService<WindowsSpeechIn>(), DesktopCompanion.Microphone(builder.Configuration["companion-microphone"]),
                    new WhisperEngine(), Path.Combine(companionRoot, "voice"), WhisperEngine.Supported, p.GetRequiredService<ILogger<WhisperSpeechIn>>())
                : throw new PlatformNotSupportedException());
        }
        else if (OperatingSystem.IsLinux())
        {
            builder.Services.AddSingleton<ISpeechOut, LinuxSpeechOut>();
            // No recogniser comes with Linux: Whisper on this computer, once the person downloads its model (D3, D75).
            builder.Services.AddSingleton<ISpeechIn>(p => new WhisperSpeechIn(null, DesktopCompanion.Microphone(builder.Configuration["companion-microphone"]),
                new WhisperEngine(), Path.Combine(companionRoot, "voice"), WhisperEngine.Supported, p.GetRequiredService<ILogger<WhisperSpeechIn>>()));
        }
        // The Pasture's opt-in bleat (design 20 section 3), where the desktop can play a sound.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<Pasture.IPastureSound, WindowsPastureSound>();
        else if (OperatingSystem.IsLinux())
            builder.Services.AddSingleton<Pasture.IPastureSound, LinuxPastureSound>();
        // A saved connection's ssh asks its questions (a new host key, a password) through this app.
        builder.Services.AddSingleton<SshAskpass>();
        builder.Services.AddSingleton<ICommandEnvironment>(p => p.GetRequiredService<SshAskpass>());
        // The ways other devices reach this machine's core (Pair, Give access): its SSH server, with a key each.
        // An administrator's key on Windows runs the hc connect helper beside this app, by a path updates never break (ADR-0022).
        builder.Services.AddSingleton(new HcConnectHelper(BridgeCopy.HelperExecutable));
        builder.Services.AddSingleton<SshPairingMethod>();
        builder.Services.AddSingleton<Transport.IPairingMethod>(p => p.GetRequiredService<SshPairingMethod>());
        // Letting this computer's terminals reach a joined computer (design 21 §9.1): this core adds it, reached
        // by the bridge through the path updates never break; hc runs on this computer, so the local one, never
        // Primary, which a --profile run makes another computer (whose core would get a bridge path it lacks).
        builder.Services.AddSingleton(p => new Fili.Peguwire.Pairing.ComputerLinks(
            new Fili.Peguwire.Pairing.CoreLinker(() => p.GetRequiredService<MachineRegistry>().Local?.Supervisor.Current),
            BridgeCopy.StableExecutable,
            builder.Configuration["settings"] is { Length: > 0 } || demo ? Path.GetFullPath(settingsFile) : null,
            p.GetRequiredService<SettingsStore>()));
        // This computer's core started elevated turns the window away: the banner offers to restart it here.
        if (OperatingSystem.IsWindows())
            builder.Services.AddSingleton<Connection.ICoreLockout, ElevatedCoreLockout>();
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

        // What a crashed companion run left is removed at start (FR-28), whether or not the companion is used this run.
        builder.Services.AddHostedService<CompanionSweep>();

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
            var app = BuildAvaloniaApp(host.Services, Rendering.UseSoftware(settings.Current));
            // Answered only once Avalonia is set up: the UI thread is bound, so a later start's show can post to it.
            if (instance is not null)
                app = app.AfterSetup(_ => instance.Listen(BringForward));
            return app.StartWithClassicDesktopLifetime(args);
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
            instance?.Dispose();
        }
    }

    /// <summary>
    /// The window, shown and in front, for a later start of the app, and the terminal its notification
    /// named opened (<paramref name="link"/>; null, or one naming none, only brings it forward).
    /// Restored from the taskbar as it was (maximized stays maximized), which on Windows only the
    /// system's restore does.
    /// </summary>
    static void BringForward(string? link) => Dispatcher.UIThread.Post(() =>
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            return;
        if (window.WindowState == WindowState.Minimized)
        {
            if (OperatingSystem.IsWindows() && window.TryGetPlatformHandle()?.Handle is { } handle && handle != 0)
                ShowWindow(handle, RestoreCommand);
            else
                window.WindowState = WindowState.Normal;
        }

        window.Show();
        window.Activate();
        if (NotificationLink.TryRead(link, out var terminal) && terminal is not null && window.DataContext is Shell.MainViewModel main)
            _ = main.OpenNotifiedAsync(terminal);
    });

    const int RestoreCommand = 9; // SW_RESTORE

    /// <summary>
    /// Before the uninstaller removes the folder: names the processes working in it that its own check
    /// misses (a core, a terminal's holder or shell started from there), which would leave the folder
    /// behind, locked. Never ends one: it may be a terminal in use (ADR-0009). Velopack gives this 30 s.
    /// </summary>
    static void WarnFolderUsers()
    {
        if (!OperatingSystem.IsWindows() || VelopackUpdateClient.FolderUsersNow() is not { Count: > 0 } users)
            return;
        MessageBoxW(0, Localization.Texts.Fmt(Localization.Texts.Tr.Uninstall_FolderInUse, Updates.InstallFolderUsers.Describe(users)), "Peguwire",
            WarningIcon | TopMost);
    }

    const uint WarningIcon = 0x30; // MB_ICONWARNING
    const uint TopMost = 0x40000; // MB_TOPMOST

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(nint window, int command);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int MessageBoxW(nint owner, string text, string caption, uint type);

    static AppBuilder BuildAvaloniaApp(IServiceProvider services, bool software)
    {
        var builder = AppBuilder.Configure(() => new App(services)).UsePlatformDetect();
        // The X11 window class: what Linux taskbars group and name windows by (the assembly name otherwise).
        var x11 = new X11PlatformOptions { WmClass = "Peguwire" };
        if (software)
        {
            // Settings, Rendering (Processor, or Automatic with no GPU found): less memory, more processor time.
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
