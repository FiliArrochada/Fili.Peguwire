using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire;

public partial class App : Application
{
    readonly IServiceProvider? _services;

    /// <summary>
    /// For a head where Avalonia builds the app itself (Android, iOS) and for the XAML previewer: the
    /// services come from <see cref="PeguwireServices.ConfigurePeguwire"/>, none in the previewer.
    /// </summary>
    public App() => _services = HeadServices;

    /// <summary>Set by <see cref="PeguwireServices.ConfigurePeguwire"/> before Avalonia creates the app.</summary>
    internal static IServiceProvider? HeadServices { get; set; }

    public App(IServiceProvider services) => _services = services;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    Sessions.HistoryArchive? _history;
    AgentSetup.ReporterRefresh? _reporters;
    Terminals.HiddenAlerts? _hiddenAlerts;

    /// <summary>A companion's proposals reach today's dialogs (design 29), on every head.</summary>
    void UseProposals(MainViewModel main)
    {
        if (_services?.GetService<Companion.Proposals.ProposalBook>() is { } book && _services.GetService<Companion.Proposals.ConsentGate>() is { } gate)
        {
            main.UseProposals(book, gate);
            if (_services.GetService<Companion.CompanionOptions>() is { } companion)
                main.Companion = Companion.CompanionSetup.Create(companion, _services.GetRequiredService<Connection.MachineRegistry>(),
                    _services.GetRequiredService<Common.IUiDispatcher>(), _services.GetRequiredService<SettingsStore>(), book,
                    _services.GetService<ILoggerFactory>()?.CreateLogger("Fili.Peguwire.Companion") ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
                    _services.GetService<Transport.ISecretStore>());
            if (main.Companion is { } panel)
            {
                panel.Speaker = main.Speaker;
                var input = _services.GetService<Common.ISpeechIn>();
                panel.Listener = new Voice.Listener(() => input, main.Speaker,
                    _services.GetService<ILoggerFactory>()?.CreateLogger("Fili.Peguwire.Voice"));
            }
        }
    }

    /// <summary>
    /// Copies every computer's agent sessions to this device as they appear (design 22 step 5), and keeps
    /// the reporter on each computer as new as this app's where agents report (D23; only a head that ships them).
    /// </summary>
    void StartHistoryArchive()
    {
        var computers = _services!.GetRequiredService<Connection.MachineRegistry>();
        _history = new Sessions.HistoryArchive(computers,
            _services!.GetRequiredService<SettingsStore>().Folder,
            _services!.GetService<ILoggerFactory>()?.CreateLogger<Sessions.HistoryArchive>());
        _history.Start();
        var shipped = new AgentSetup.ShippedReporters();
        if (shipped.Any)
        {
            _reporters = new AgentSetup.ReporterRefresh(computers, shipped, _services!.GetService<ILoggerFactory>()?.CreateLogger<AgentSetup.ReporterRefresh>(),
                testRun: _services!.GetService<PeguwireStart>()?.TestRun == true);
            _reporters.Start();
        }
    }

    static bool _watchingFailures;

    /// <summary>
    /// Failures nothing else caught are logged: a task nobody awaited (.NET only drops it), and an exception on
    /// the UI thread, which still ends the app as before but now says why in the log.
    /// </summary>
    static void LogUncaught(ILogger? log)
    {
        if (log is null || _watchingFailures)
            return;
        _watchingFailures = true;
        TaskScheduler.UnobservedTaskException += (_, e) => log.LogError(e.Exception, "A task failed and nothing awaited it");
        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) => log.LogCritical(e.Exception, "Unhandled on the UI thread");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        LogUncaught(_services?.GetService<ILoggerFactory>()?.CreateLogger("Fili.Peguwire.Uncaught"));
        // Workspace and computer colours follow the theme: their brushes are recoloured, not swapped.
        IdentityPalette.Apply(ActualThemeVariant);
        ActualThemeVariantChanged += (_, _) => IdentityPalette.Apply(ActualThemeVariant);
        // Before any view: labels read the language as they are built.
        if (_services?.GetService<SettingsStore>() is { } settings)
            Localization.Localizer.Instance.SetLanguage(settings.Current.Language);
        if (_services is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ApplyTheme(_services.GetRequiredService<SettingsStore>().Current.Theme);
            ApplyMotion(_services.GetRequiredService<SettingsStore>().Current);
            var store = _services.GetRequiredService<SettingsStore>();
            var desktopMain = _services.GetRequiredService<MainViewModel>();
            desktopMain.Notifications = _services.GetService<Common.ISystemNotifications>();
            desktopMain.Speech = _services.GetService<Common.ISpeechOut>();
            desktopMain.Log = _services.GetService<Common.RunLog>();
            desktopMain.Links = _services.GetService<Pairing.ComputerLinks>();
            // A forgotten computer's link goes with it (in the Pair dialog, Settings, or when it unpaired this desktop).
            if (desktopMain.Links is { } links && _services.GetService<Pairing.JoinedComputers>() is { } joined)
                joined.Forgotten += name => _ = links.ForgetLinkAsync(name);
            desktopMain.Pasture.Sound = _services.GetService<Pasture.IPastureSound>();
            if (_services.GetService<Pasture.ValleyAlpha>() is { } valley)
                desktopMain.EnableValley(new Pasture.ValleyState(Pasture.ValleyFarm.HasLiveSnapshot, valley.Demo));
            UseProposals(desktopMain);
            StartHistoryArchive();
            var window = new MainWindow
            {
                DataContext = desktopMain,
                Badge = _services.GetService<Common.IAppBadge>(),
            };
            desktop.MainWindow = window;
            // Automatic rendering: no GPU means the next start draws on the processor. Not on macOS, which
            // always has a GPU and draws through Metal.
            if (Rendering.ShouldProbe(store.Current) && !Common.PlatformDefaults.IsMac)
            {
                var log = _services.GetService<ILoggerFactory>()?.CreateLogger("Fili.Peguwire.Rendering");
                window.Opened += async (_, _) =>
                {
                    var compositor = Avalonia.Rendering.Composition.ElementComposition.GetElementVisual(window)?.Compositor;
                    if (compositor is not null && await compositor.TryGetCompositionGpuInterop() is null)
                    {
                        // Avalonia already draws on the processor: it turned the graphics stack down after
                        // loading it (on Linux it refuses Mesa's software GL). The next start skips loading it.
                        log?.LogInformation("Graphics renderer: none (drawing on the processor)");
                        store.Update(s => s with { NoGpuFound = true });
                        return;
                    }
                    window.ProbeRenderer(renderer =>
                    {
                        log?.LogInformation("Graphics renderer: {Renderer}", renderer ?? "(OpenGL did not start)");
                        if (Rendering.IsSoftwareRenderer(renderer))
                            store.Update(s => s with { NoGpuFound = true });
                    });
                };
            }
            // Only now: touching Dispatcher.UIThread from another thread before Avalonia starts binds it there.
            _services.GetService<Common.UiLagMonitor>()?.Start();
            _services.GetRequiredService<Updates.UpdatesViewModel>().Start();
            // SIGTERM (a Linux logout, a service stop) or Ctrl+C reaches the host, not Avalonia: without
            // this the window stayed up after "Application is shutting down". Close it the normal way,
            // which detaches every pane first; nothing ends (ADR-0009).
            _services.GetService<Microsoft.Extensions.Hosting.IHostApplicationLifetime>()?.ApplicationStopping
                .Register(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => desktop.MainWindow?.Close()));
        }
        else if (_services is not null && ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            // A phone or a browser: the view is the app, its dialogs open inside it.
            ApplyTheme(_services.GetRequiredService<SettingsStore>().Current.Theme);
            ApplyMotion(_services.GetRequiredService<SettingsStore>().Current);
            var main = _services.GetRequiredService<MainViewModel>();
            main.Notifications = _services.GetService<Common.ISystemNotifications>();
            main.Speech = _services.GetService<Common.ISpeechOut>();
            main.Log = _services.GetService<Common.RunLog>();
            UseProposals(main);
            main.ApplyKeepRunning();
            StartHistoryArchive();
            var view = new MainView { DataContext = main, Keyboard = _services.GetService<Common.ISoftKeyboard>() };
            single.MainView = view;
            // Out of sight the UI thread does no work (Android): alerts are looked for on the computers' own
            // lists instead, and a line lost meanwhile is dialled again on return.
            var computers = _services.GetRequiredService<Connection.MachineRegistry>();
            _hiddenAlerts = new Terminals.HiddenAlerts(computers, main.Alerts, _services.GetService<ILoggerFactory>()?.CreateLogger<Terminals.HiddenAlerts>());
            _hiddenAlerts.Start();
            var reconnect = new Connection.ResumeReconnect(computers);
            reconnect.Start();
            // The background notice says when a line is lost, rather than that it watches (22d #23).
            if (main.Notifications is { CanKeepRunning: true } notifier)
                new Connection.KeepRunningNotice(computers, notifier).Start();
            // Updates are checked here too, as on the desktop: each head's client knows how it applies one.
            _services.GetRequiredService<Updates.UpdatesViewModel>().Start();
            // Back in front: alerts are the window's again, and what is looked at can be marked read. Gone
            // (the phone's home screen, another app): alerts go to the system. Set at once, not posted:
            // posted work waits for the app to come back.
            void Seen(bool inFront)
            {
                main.Alerts.Hidden = !inFront;
                if (inFront)
                    reconnect.Resumed();
                Avalonia.Threading.Dispatcher.UIThread.Post(() => main.WindowActive(inFront));
            }
            // The platform's own word where it has one (Android): Avalonia's events below come through
            // its held UI thread, so only once the app is back.
            var visibility = _services.GetService<Common.IAppVisibility>();
            if (visibility is not null)
                visibility.Changed += Seen;
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                // A pairing link opened from the camera app (or any app): the pairing dialog, filled in.
                activatable.Activated += (_, e) =>
                {
                    if (e is ProtocolActivatedEventArgs { Kind: ActivationKind.OpenUri } open
                        && open.Uri.OriginalString.StartsWith(Transport.PairingLink.Scheme + ":", StringComparison.Ordinal))
                        Avalonia.Threading.Dispatcher.UIThread.Post(() => main.RequestPair(open.Uri.OriginalString));
                    // A tapped notification (Android): the terminal it named.
                    if (e is ProtocolActivatedEventArgs { Kind: ActivationKind.OpenUri } notified
                        && Common.NotificationLink.TryRead(notified.Uri.OriginalString, out var terminal) && terminal is not null)
                        Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = main.OpenNotifiedAsync(terminal));
                    if (e.Kind == ActivationKind.Background && visibility is null)
                        Seen(true);
                };
                activatable.Deactivated += (_, e) =>
                {
                    if (e.Kind == ActivationKind.Background && visibility is null)
                        Seen(false);
                };
            }
            _services.GetService<Common.UiLagMonitor>()?.Start();
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Lets the state icons move, or not, as the settings and the system say, and takes the Pasture's
    /// looks (seasons, the shepherd's shirt, the bleat); at start and whenever the settings are saved.
    /// </summary>
    public static void ApplyMotion(AppSettings settings)
    {
        Icons.PixelMotion.Enabled = settings.MotionAllowed(Common.PlatformDefaults.SystemAllowsMotion);
        Pasture.PastureLooks.Apply(settings);
    }

    /// <summary>Sets the app theme from a <see cref="Themes"/> word (null: dark). The terminals keep their own colours.</summary>
    public static void ApplyTheme(string? theme)
    {
        if (Current is { } app)
            app.RequestedThemeVariant = theme switch
            {
                Themes.System => ThemeVariant.Default,
                Themes.Light => ThemeVariant.Light,
                Themes.HighContrast => Fili.Theme.MudAvalonia.FiliThemeVariants.HighContrast,
                _ => ThemeVariant.Dark,
            };
    }
}
