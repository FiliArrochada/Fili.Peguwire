using System.Buffers;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Logging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Updates;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Fili.Peguwire.UnitTests;

[assembly: AvaloniaTestApplication(typeof(Fili.Peguwire.ViewTests.ViewTestApp))]
// One app on one thread, as when Peguwire runs: the app keeps static brushes (IdentityPalette), and an
// app per test would start each on a new thread, which may not touch the first one's.
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]

namespace Fili.Peguwire.ViewTests;

/// <summary>The real app (its XAML, theme and styles) on Avalonia's headless platform: no window on screen.</summary>
public static class ViewTestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true });
}

/// <summary>
/// Every view is built, styled, templated and laid out with the app's theme, in each theme variant: what
/// the compiler cannot see (a style setting a property the theme keeps internal, a template part that
/// isn't there, a converter that throws) fails here instead of when a window opens.
/// </summary>
public sealed class ViewTests : IAsyncDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-views-").FullName;
    readonly ConnectionSupervisor _supervisor = new(new HerdrOptions());
    readonly TerminalListViewModel _terminals;
    readonly NoActions _actions = new();
    readonly WorkspaceStore _store;
    readonly MainViewModel _vm;
    readonly ProblemSink _problems = new();

    public ViewTests()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _terminals = new TerminalListViewModel(ui);
        var store = _store = new WorkspaceStore(new MemoryDocuments(), ui);
        var connection = new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor, connection, _terminals, store,
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
        _vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new BlankView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher());
    }

    public static TheoryData<string> Variants => [Themes.Dark, Themes.Light, Themes.HighContrast];

    static Terminal T(string address, string? status = null, long turn = 0, string state = TerminalStates.Live) => new()
    {
        Address = address,
        State = state,
        Status = status is null ? null : new TerminalStatus { State = status },
        Reported = status is not null,
        Turn = turn,
        Labels = new Dictionary<string, string>(),
    };

    /// <summary>A workspace split in two, a loose terminal beside it, a terminal in every state.</summary>
    async Task FillAsync()
    {
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "working"),
            ["t2"] = T("t2", status: "blocked", turn: 1),
            ["t3"] = T("t3", status: "done", turn: 1),
            ["t4"] = T("t4", state: TerminalStates.Finished),
            ["t5"] = T("t5"),
        });
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        _vm.SelectedNode = _terminals.Find("t1");
        await _vm.SplitFocusedAsync(SplitSide.Right);
        _vm.SelectedNode = _terminals.Find("t2");
    }

    Window Show(Control content, double width = 1280, double height = 800)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Settle();
        return window;
    }

    static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    void AssertNoProblems()
    {
        Assert.True(_problems.Seen.Count == 0, string.Join(Environment.NewLine, _problems.Seen.Distinct()));
        Assert.False(_vm.NoticeIsError, _vm.RecentNotices.FirstOrDefault()?.Text); // a dialog that failed to open says so here
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_main_view_and_its_dialogs_build_in_every_theme(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        try
        {
            _vm.OpenSettingsCommand.Execute(null);
            Settle();
            Assert.NotNull(FindIn<SettingsView>(window));
            _vm.OpenPalette();
            Settle();

            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_main_view_builds_narrow_one_pane_at_a_time()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm }, width: 400, height: 760);
        try
        {
            Assert.True(_vm.OnePane);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_main_window_builds()
    {
        App.ApplyTheme(Themes.Dark);
        var window = new MainWindow { DataContext = _vm, Width = 1280, Height = 800 };
        try
        {
            window.Show();
            Settle();
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_terminal_dragged_onto_the_sidebar_goes_into_a_workspace_and_out_again()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var a = _store.Document.Workspaces[0].Id;
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = a } },
            ["t2"] = T("t2"),
        });
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single(t => t.Name == "Tree");
            TreeViewItem RowOf(object item) => tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.DataContext == item);
            Point Middle(TreeViewItem row) => row.TranslatePoint(new Point(row.Bounds.Width / 2, 12), window)!.Value;
            var group = tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.DataContext is WorkspaceGroupViewModel);
            var (t1, t2) = (_terminals.Find("t1")!, _terminals.Find("t2")!);
            var empty = tree.TranslatePoint(new Point(tree.Bounds.Width / 2, tree.Bounds.Height - 8), window)!.Value;

            // One outline round the whole place it would join: never that one row as a spot in it.
            var outline = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "DropHighlight");
            var area = (Visual)outline.Parent!;
            (double Top, double Bottom) Span(Visual v) => (v.TranslatePoint(default, area)!.Value.Y, v.TranslatePoint(default, area)!.Value.Y + v.Bounds.Height);
            (double Top, double Bottom) Outlined() => (outline.Margin.Top, outline.Margin.Top + outline.Bounds.Height);

            Drag(window, Middle(RowOf(t2)), "t1", RawDragEventType.DragEnter);
            Drag(window, Middle(RowOf(t2)), "t1", RawDragEventType.DragOver);
            Assert.True(outline.IsVisible);                           // out: the terminals in no workspace, to the list's end
            Assert.Equal((Span(RowOf(t2)).Top, area.Bounds.Height), Outlined(), (x, y) => Math.Abs(x.Item1 - y.Item1) < 1 && Math.Abs(x.Item2 - y.Item2) < 1);
            Drag(window, Middle(RowOf(t1)), "t2", RawDragEventType.DragOver);
            Assert.True(outline.IsVisible);                           // in: the workspace with all its terminals, from any of its rows
            Assert.Equal(Span(group), Outlined(), (x, y) => Math.Abs(x.Item1 - y.Item1) < 1 && Math.Abs(x.Item2 - y.Item2) < 1);
            Assert.True(Span(RowOf(t1)).Bottom <= Span(group).Bottom + 1);
            Drag(window, Middle(group), "t2", RawDragEventType.Drop);
            Assert.False(outline.IsVisible);

            // The core takes the label; the moved row is shown where it went, marked, and not opened.
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = t1.Terminal,
                ["t2"] = T("t2") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = a } },
            });
            Assert.True(PumpUntil(() => tree.GetVisualDescendants().OfType<TreeViewItem>().Any(r => r.DataContext == t2 && r.Classes.Contains("justMoved"))));
            Assert.Contains(t2, ((WorkspaceGroupViewModel)group.DataContext!).Terminals);
            Assert.NotSame(t2, _vm.SelectedNode);

            Drop(window, Middle(group), "t1");                       // already there: nothing sent
            Drop(window, empty, "t1");                               // out, beside the workspaces

            Assert.Equal([("t2", a), ("t1", "")], _actions.Labelled.Select(l => (l.Address, l.Labels[WorkspaceDocument.WorkspaceLabel])));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>Runs the UI thread (timers included) until <paramref name="done"/>, for at most 3 s.</summary>
    static bool PumpUntil(Func<bool> done)
    {
        for (var start = Environment.TickCount64; Environment.TickCount64 - start < 3000; Thread.Sleep(20))
        {
            Settle();
            if (done())
                return true;
        }

        return false;
    }

    static DataTransfer Carrying(string address)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DataFormat.CreateStringApplicationFormat("peguwire-terminal"), $"{address}\n"));
        return data;
    }

    static void Drag(Window window, Point at, string address, RawDragEventType type)
    {
        window.DragDrop(at, type, Carrying(address), DragDropEffects.Move, RawInputModifiers.LeftMouseButton);
        Settle();
    }

    /// <summary>A terminal dragged over <paramref name="at"/> and let go, as the sidebar or a pane title carries it.</summary>
    static void Drop(Window window, Point at, string address)
    {
        var data = Carrying(address);
        window.DragDrop(at, RawDragEventType.DragEnter, data, DragDropEffects.Move, RawInputModifiers.LeftMouseButton);
        window.DragDrop(at, RawDragEventType.DragOver, data, DragDropEffects.Move, RawInputModifiers.LeftMouseButton);
        window.DragDrop(at, RawDragEventType.Drop, data, DragDropEffects.Move, RawInputModifiers.LeftMouseButton);
        Settle();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_dialogs_build_in_every_theme(string theme)
    {
        App.ApplyTheme(theme);
        var settings = new SettingsViewModel(new AppSettings { Connections = [new("vm", "ssh vm hc connect")] }, _ => { }, mac: false);
        var newTerminal = new NewTerminalViewModel([], null, _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false), new("vm", "vm", false)], computer: "local");

        var windows = new List<Window>();
        try
        {
            windows.Add(Show(new SettingsView { DataContext = settings }, 720, 640));
            windows.Add(Show(new NewTerminalView { DataContext = newTerminal }, 560, 640));
            windows.Add(Show(new AboutView("1.0.0", () => { }), 720, 640));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync([.. windows]);
        }
    }

    /// <summary>
    /// Closes the windows and the view model here, on Avalonia's thread: xUnit disposes the test class
    /// on another, where the view model's panes may no longer be touched.
    /// </summary>
    async Task DoneAsync(params Window[] windows)
    {
        foreach (var window in windows)
            window.Close();
        await _vm.CloseAsync();
        _problems.Dispose();
    }

    static T? FindIn<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().FirstOrDefault();

    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync();
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>
    /// Avalonia reports a failed binding or a broken template to its log, never as an exception. Errors
    /// only: a warning is mostly a path through something null for now (no remote computer, no owner yet),
    /// which the bindings' fallbacks are there for.
    /// </summary>
    sealed class ProblemSink : ILogSink, IDisposable
    {
        readonly ILogSink? _before = Logger.Sink;
        public List<string> Seen { get; } = [];

        public ProblemSink() => Logger.Sink = this;

        public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Error;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
            Seen.Add($"{level} {area} {source?.GetType().Name}: {messageTemplate}");

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
            Seen.Add($"{level} {area} {source?.GetType().Name}: {messageTemplate} [{string.Join(", ", propertyValues)}]");

        public void Dispose() => Logger.Sink = _before;
    }

    sealed class MemoryDocuments : IWorkspaceDocuments
    {
        JsonElement _value = JsonDocument.Parse("null").RootElement;
        ulong _version;

        public Task<(JsonElement, ulong)> GetAsync(CancellationToken cancellationToken) => Task.FromResult((_value, _version));

        public Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken)
        {
            if (version != _version)
                return Task.FromResult<ulong?>(null);
            (_value, _version) = (value, _version + 1);
            return Task.FromResult<ulong?>(_version);
        }
    }

    /// <summary>Records labels; starts, ends and removes nothing.</summary>
    sealed class NoActions : ITerminalActions
    {
        public List<(string Address, IReadOnlyDictionary<string, string> Labels)> Labelled { get; } = [];

        public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels)
        {
            Labelled.Add((address, labels));
            return Task.FromResult<string?>(null);
        }

        public Task<string?> KeepAsync(string address, bool keep) => Task.FromResult<string?>(null);
        public Task<string?> EndAsync(string address) => Task.FromResult<string?>(null);
        public Task<string?> RemoveAsync(string address) => Task.FromResult<string?>(null);
        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options) => Task.FromResult<(string?, string?)>((null, "not here"));
        public Task<IReadOnlyList<TemplateInfo>> TemplatesAsync() => Task.FromResult<IReadOnlyList<TemplateInfo>>([]);
    }

    sealed class NoMachines : IMachineSource
    {
        public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MachineView>?>(null);
        public Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>A pane's terminal that is shown but never attaches: measuring waits until the pane closes.</summary>
    sealed class BlankView : ITerminalView
    {
        public Control Control { get; } = new Border();
        public Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken) =>
            Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith<(ushort, ushort)>(_ => (80, 24), TaskScheduler.Default);
        public string? ColorScheme { get; set; }
        public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public void Focus() { }
        public Task<bool> CopyAsync() => Task.FromResult(false);
        public Task PasteAsync() => Task.CompletedTask;
        public Func<int, int, Task<bool>>? ConfirmPaste { get; set; }
#pragma warning disable CS0067 // never raised: nothing types into a view in a test
        public event Action<ReadOnlyMemory<byte>>? Typed;
        public event Action<ReadOnlyMemory<byte>>? Replied;
        public event Action<bool>? FocusChanged;
        public event Action<ushort, ushort>? Resized;
#pragma warning restore CS0067
    }
}
