using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using HerdrNet;
using HerdrNet.Model;

namespace M1.Window;

// M1 windowed bake-off. One control per run, attached to a terminal in a scratch herdr-core session.
//   M1.Window --control iciclecreek|devolutions|royal [--session S] [--terminal ADDRESS]
// Without --terminal it starts a shell named m1-window-<control> (or reuses it), so all three controls can
// be pointed at the same running program one after another. Closing the window only detaches.
static class Program
{
    public static string Control = "iciclecreek", Session = "herdrnet-probe";
    public static string? Terminal, Type;
    public static int Reattach, ExitAfter;

    [STAThread]
    public static void Main(string[] args)
    {
        string? Opt(string n) => args.SkipWhile(a => a != n).Skip(1).FirstOrDefault();
        Control = Opt("--control") ?? Control;
        Session = Opt("--session") ?? Session;
        Terminal = Opt("--terminal");
        Type = Opt("--type")?.Replace("\\r", "\r").Replace("\\e", "\x1b");   // typed once attached (smoke tests)
        Reattach = int.TryParse(Opt("--reattach"), out var n) ? n : 0;      // detach + attach N times, timed
        ExitAfter = int.TryParse(Opt("--exit-after"), out var x) ? x : 0;   // close the window after S seconds
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}

sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

sealed class MainWindow : Avalonia.Controls.Window
{
    readonly IControlHost _host = Hosts.Create(Program.Control);
    readonly TextBlock _status = new() { Margin = new Thickness(8, 4), FontFamily = "Consolas", FontSize = 12 };
    HerdrConnection? _core;
    HerdrSession? _session;

    public MainWindow()
    {
        Title = $"M1 — {_host.Name}";
        Width = 1200; Height = 800;
        var dock = new DockPanel();
        DockPanel.SetDock(_status, Dock.Bottom);
        dock.Children.Add(_status);
        dock.Children.Add(_host.View);
        Content = dock;
        // Diagnostics: count key and text events at the window (tunnel, handled too) and where focus is.
        // Counts and element types only, never which key or what text.
        AddHandler(KeyDownEvent, (_, e) => HerdrSession.Note($"window saw KeyDown (handled={e.Handled}) focus={FocusManager?.GetFocusedElement()?.GetType().Name}"),
            Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(TextInputEvent, (_, e) => HerdrSession.Note($"window saw TextInput (handled={e.Handled})"),
            Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        Opened += async (_, _) => await StartAsync();
        Closing += async (_, _) => { if (_session is not null) await _session.DisposeAsync(); if (_core is not null) await _core.DisposeAsync(); };
    }

    async Task StartAsync()
    {
        try
        {
            _core = await HerdrConnection.ConnectAsync(Program.Session);
            var address = Program.Terminal ?? await EnsureShellAsync(_core);
            var stream = await _core.Terminals.AttachAsync(address, new TerminalAttachOptions { Cols = 120, Rows = 40 });
            _session = new HerdrSession(stream);
            await Task.Delay(100);   // let the first layout pass size the control
            _status.Text = $"starting {_host.Name}…";
            var starting = _host.StartAsync(_session);
            if (await Task.WhenAny(starting, Task.Delay(5000)) != starting)
                _status.Text = $"{_host.Name}: StartAsync still pending after 5 s";
            await starting;
            _host.View.Focus();
            StartStatusTimer(address);
            if (Program.ExitAfter > 0)
                DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(Program.ExitAfter));
            if (Program.Reattach > 0)
                await MeasureReattachAsync(address);
            if (Program.Type is { } text)
            {
                await Task.Delay(1000);
                foreach (var part in text.Split('\r'))
                {
                    _session.Send(System.Text.Encoding.UTF8.GetBytes(part + "\r"));
                    await Task.Delay(1200);
                }
            }
        }
        catch (Exception ex)
        {
            _status.Text = $"{ex.GetType().Name}: {ex.Message}";
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "m1-window-error.txt"), ex.ToString());
        }
    }

    /// <summary>
    /// Tab switch, measured: detach, attach at the same size with history, first paint fed to the control,
    /// then the UI thread's next render-priority turn (the control posts its redraw at that priority).
    /// </summary>
    async Task MeasureReattachAsync(string address)
    {
        await Task.Delay(1500);
        var (cols, rows) = _session!.Size;
        var shown = new List<double>();
        var fed = new List<double>();
        for (var i = 0; i < Program.Reattach; i++)
        {
            var watch = Stopwatch.StartNew();
            var (_, fedMs) = await _session.ReattachAsync(() => _core!.Terminals.AttachAsync(address,
                new TerminalAttachOptions { Cols = (ushort)cols, Rows = (ushort)rows, History = 500 }));
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            fed.Add(fedMs);
            shown.Add(watch.Elapsed.TotalMilliseconds);
            await Task.Delay(200);
        }

        fed.Sort();
        shown.Sort();
        var line = $"reattach x{shown.Count} at {cols}x{rows}: fed p50 {fed[fed.Count / 2]:F1} ms max {fed[^1]:F1}; drawn p50 {shown[shown.Count / 2]:F1} ms p90 {shown[shown.Count * 9 / 10]:F1} max {shown[^1]:F1}";
        HerdrSession.Note(line);
        Title = line;
    }

    static async Task<string> EnsureShellAsync(HerdrConnection core)
    {
        var name = $"m1-window-{Program.Control}";
        var existing = (await core.Terminals.ListAsync()).Terminals.FirstOrDefault(t => t.Name == name);
        if (existing is not null) return existing.Address;
        var run = await core.Terminals.RunAsync(new TerminalRunOptions
        {
            Name = name,
            Labels = new Dictionary<string, string> { ["m1.bakeoff"] = "1" },
            Env = new Dictionary<string, string> { ["COLORTERM"] = "truecolor" },
        });
        return run.Address;
    }

    /// <summary>Received bytes per second, and the UI thread's worst lag in the last second (a frozen UI shows here first).</summary>
    void StartStatusTimer(string address)
    {
        long lastBytes = 0;
        double worstLagMs = 0;
        var probe = new System.Timers.Timer(50);
        probe.Elapsed += (_, _) =>
        {
            var sw = Stopwatch.StartNew();
            Dispatcher.UIThread.Post(() => worstLagMs = Math.Max(worstLagMs, sw.Elapsed.TotalMilliseconds));
        };
        probe.Start();
        DispatcherTimer.Run(() =>
        {
            var bytes = _session?.BytesReceived ?? 0;
            _status.Text = $"{_host.Name} · {Program.Session}/{address} · {(bytes - lastBytes) / 1024.0:F0} KiB/s · total {bytes / 1024.0:F0} KiB · UI lag (max, 1 s) {worstLagMs:F0} ms · {_session?.InputCounts}";
            // Environment.WorkingSet, not Process.WorkingSet64: the latter snapshots every process on Windows
            // and cost the UI thread ~300 ms per tick.
            HerdrSession.Note($"stats {(bytes - lastBytes) / 1024.0:F0} KiB/s total {bytes / 1048576.0:F1} MiB ws {Environment.WorkingSet / 1048576.0:F0} MiB gc {GC.GetTotalMemory(false) / 1048576.0:F0} MiB lag {worstLagMs:F0} ms");
            lastBytes = bytes; worstLagMs = 0;
            return true;
        }, TimeSpan.FromSeconds(1));
    }
}
