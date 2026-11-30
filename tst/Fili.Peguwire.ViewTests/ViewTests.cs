using System.Buffers;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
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

/// <summary>
/// The real app (its XAML, theme and styles) on Avalonia's headless platform: no window on screen, but
/// drawn for real (Skia), so a run with <c>PEGUWIRE_CAPTURE</c> set to a folder saves what views look like.
/// </summary>
public static class ViewTestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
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
    readonly SettingsStore _settings;
    readonly ProblemSink _problems = new();

    public ViewTests()
    {
        var ui = new InlineDispatcher();
        var settings = _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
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

    /// <summary>A Claude report as the <c>peguwire report</c> command writes it (record version 1).</summary>
    const string AgentJson = """
        {"v":1,"seq":3,"agent":"claude","session":"s-1","model":"opus","ctx":{"used":84000,"size":200000,"pct":42},
         "tokens":{"in":120500,"out":8200},"cost":1.5,"turns":3,"turnCost":0.0912,"compactions":2,
         "limits":[{"name":"5h","minutes":300,"pct":15},{"name":"7d","minutes":10080,"pct":46}]}
        """;

    /// <summary>A workspace split in two, a loose terminal beside it, a terminal in every state.</summary>
    async Task FillAsync()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        // t1 and t2 in the workspace, opened into its split; the rest in none (opened, one would show on its own).
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        // t1's hooks report (docs/design/22): its context bar, header summary and the limits line show in every view test.
        var reporting = new Dictionary<string, string>(member) { [AgentReport.Label] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(AgentJson)) };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "working") with { Labels = reporting },
            ["t2"] = T("t2", status: "blocked", turn: 1) with { Labels = member },
            ["t3"] = T("t3", status: "done", turn: 1),
            ["t4"] = T("t4", state: TerminalStates.Finished),
            ["t5"] = T("t5"),
        });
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

    /// <summary>Saves the window as drawn to <c>PEGUWIRE_CAPTURE</c>/<paramref name="name"/>.png, when that is set.</summary>
    static void Capture(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE") is not { Length: > 0 } dir)
            return;
        Directory.CreateDirectory(dir);
        Settle();
        window.CaptureRenderedFrame()?.Save(Path.Combine(dir, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    /// <summary>Writes <paramref name="lines"/> to <c>PEGUWIRE_CAPTURE</c>/<paramref name="name"/>.txt, when that is set.</summary>
    static void Report(string name, IEnumerable<string> lines)
    {
        if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, name + ".txt"), lines);
        }
    }

    /// <summary>
    /// What a screen reader is told: the automation tree under <paramref name="root"/>, as Narrator or
    /// Orca gets it (control type, name, help text), one line per element, indented by depth.
    /// </summary>
    static IEnumerable<(int Depth, AutomationPeer Peer, string Line)> Spoken(Control root)
    {
        static IEnumerable<(int, AutomationPeer, string)> Walk(AutomationPeer peer, int depth)
        {
            var help = peer.GetHelpText();
            var owner = (peer as ControlAutomationPeer)?.Owner;
            var what = owner is null ? "" : $" [{owner.GetType().Name}{(string.IsNullOrEmpty(owner.Name) ? "" : "#" + owner.Name)}{(owner.Classes.Count > 0 ? "." + string.Join(".", owner.Classes) : "")}]";
            yield return (depth, peer, $"{new string(' ', depth * 2)}{peer.GetAutomationControlType()} \"{peer.GetName()}\"{what}{(string.IsNullOrEmpty(help) ? "" : $" help=\"{help}\"")}{(peer.IsOffscreen() ? " (offscreen)" : "")}");
            foreach (var child in peer.GetChildren())
            foreach (var line in Walk(child, depth + 1))
                yield return line;
        }

        return Walk(ControlAutomationPeer.CreatePeerForElement(root), 0);
    }

    void AssertNoProblems()
    {
        Assert.True(_problems.Seen.Count == 0, string.Join(Environment.NewLine, _problems.Seen.Distinct()));
        Assert.False(_vm.NoticeIsError, _vm.RecentNotices.FirstOrDefault()?.Text); // a dialog that failed to open says so here
    }

    /// <summary>The app icon's badge draws at the screen's scaling in every theme; saved as app-badge-* when capturing.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public void The_app_badge_draws_in_every_theme(string theme)
    {
        App.ApplyTheme(theme);
        Settle();
        Assert.Null(AppBadgeArt.Png(0, 0, 1));
        // t2 is blocked and t3's turn ended unseen: the badge counts one of each.
        FillAsync().GetAwaiter().GetResult();
        Settle();
        Assert.Equal((1, 1), (_vm.NeedsYouCount, _vm.DoneCount));
        foreach (var (needsYou, done, scaling) in new[] { (2, 3, 1.0), (1, 0, 1.25), (0, 12, 1.5), (14, 7, 2.0) })
        {
            var png = AppBadgeArt.Png(needsYou, done, scaling);
            Assert.NotNull(png);
            using var bitmap = new Avalonia.Media.Imaging.Bitmap(new MemoryStream(png));
            var side = (int)Math.Round(AppBadgeArt.Size * scaling);
            Assert.Equal(new PixelSize(side, side), bitmap.PixelSize);
            if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, $"app-badge-{theme}-{needsYou}-{done}-{scaling * 100:0}.png"), png);
            }
        }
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
    public async Task Copy_as_one_line_joins_the_lines_a_program_broke_itself()
    {
        // Claude Code wraps its own paragraphs, so a narrow pane holds real line breaks.
        var view = new DevolutionsTerminalView();
        var window = new Window { Width = 400, Height = 200, Content = view.Control };
        window.Show();
        await view.StartAsync(40, 5, CancellationToken.None);
        await view.FeedAsync(new ReadOnlySequence<byte>("one paragraph\r\n  wrapped"u8.ToArray()), CancellationToken.None);
        Dispatcher.UIThread.RunJobs();
        var terminal = (Devolutions.Terminal.TermControl)view.Control;
        var clipboard = window.Clipboard!;

        terminal.SelectAll();
        Assert.True(await view.CopyAsync());
        Assert.Contains("one paragraph\n  wrapped", await clipboard.TryGetTextAsync());

        terminal.SelectAll();
        Assert.True(await view.CopyAsync(oneLine: true));
        Assert.Contains("one paragraph   wrapped", await clipboard.TryGetTextAsync());
        window.Close();
    }

    [AvaloniaFact]
    public void Every_language_has_its_flag_bundled()
    {
        // The language menus show each language's flag; a missing picture would show nothing beside its name.
        Assert.All(Localization.Localizer.Instance.Available, l =>
            Assert.True(Icons.FlagConverter.Flag(l.FlagCountry) is not null, $"{l.DisplayName}: no {Icons.FlagConverter.Uri(l.FlagCountry)}"));
    }

    [AvaloniaFact]
    public async Task A_rows_icon_opens_and_closes_it_and_the_tree_shows_no_expand_arrow()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var tree = view.FindControl<TreeView>("Tree")!;
            Assert.DoesNotContain(tree.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>(), t => t.Name == "PART_ExpandCollapseChevron" && t.IsEffectivelyVisible);

            var row = tree.GetVisualDescendants().OfType<TreeViewItem>().First(r => r.DataContext is WorkspaceGroupViewModel);
            var group = (WorkspaceGroupViewModel)row.DataContext!;
            var icon = row.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rowToggle"));
            var at = icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), window)!.Value;
            Assert.True(group.IsExpanded);
            Assert.Equal(Localization.Texts.Tr.Main_Collapse, ToolTip.GetTip(icon));

            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.False(group.IsExpanded);
            Assert.Equal(Localization.Texts.Tr.Main_Expand, ToolTip.GetTip(icon));

            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.True(group.IsExpanded);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_wide_view_hides_its_sidebar_and_the_menu_button_shows_it_again()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var pane = view.FindControl<Border>("SidebarPane")!;
            var hide = view.FindControl<Button>("HideSidebarButton")!;
            var menu = view.FindControl<Button>("MenuButton")!;
            Assert.True(pane.IsVisible && hide.IsEffectivelyVisible && !menu.IsVisible);

            void Click(Control c)
            {
                var at = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                Settle();
            }

            Click(hide);
            Assert.True(!pane.IsVisible && menu.IsVisible && _vm.SidebarHidden);

            Click(menu);
            Assert.True(pane.IsVisible && !menu.IsVisible && !_vm.SidebarHidden);
            AssertNoProblems();
        }
        finally
        {
            _vm.SaveSidebarHidden(false);
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task On_a_short_screen_the_tree_or_the_agents_fold_and_the_other_takes_the_room()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 480);
        try
        {
            var treeFold = view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("TreeFold")!;
            var agentsFold = view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("AgentsFold")!;
            var tree = view.FindControl<Panel>("TreeHost")!;
            var agents = view.FindControl<ScrollViewer>("AgentsScroll")!;
            var sections = view.FindControl<Grid>("SidebarSections")!;

            void Click(Control c)
            {
                var at = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                Settle();
            }

            Assert.True(tree.IsVisible && agents.IsVisible);
            var treeOpenHeight = tree.Bounds.Height;

            // The agents folded: their heading stays, the tree takes their room.
            Click(agentsFold);
            Assert.False(agents.IsVisible);
            Assert.True(agentsFold.IsEffectivelyVisible);
            Assert.True(tree.Bounds.Height > treeOpenHeight);

            // The tree folded instead: the agents come up under its heading and may fill what is left.
            Click(agentsFold);
            Click(treeFold);
            Assert.False(tree.IsVisible);
            Assert.True(agents.IsVisible && treeFold.IsEffectivelyVisible);
            Assert.True(agentsFold.TranslatePoint(default, sections)!.Value.Y < treeFold.Bounds.Height + 24);
            Assert.Equal(double.PositiveInfinity, agents.MaxHeight);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_language_button_opens_its_menu_and_a_choice_takes_effect()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var button = view.FindControl<Button>("LanguageButton")!;
            var menu = (MenuFlyout)button.Flyout!;

            // A click on the button opens its menu: the system's choice, then every language.
            var at = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.True(menu.IsOpen);
            var items = menu.Items.Cast<MenuItem>().ToList();
            Assert.Equal(Localization.Localizer.Instance.Available.Count + 1, items.Count);
            Assert.Equal(Localization.Texts.Tr.Settings_LanguageSystem, items[0].Header);
            Assert.True(items[0].IsChecked);

            // Choosing one switches the app at once, and the menu marks it.
            var portuguese = items.Single(i => (string?)i.CommandParameter == "por");
            portuguese.Command!.Execute(portuguese.CommandParameter);
            Settle();
            Assert.Equal(("por", "por"), (_vm.Language, Localization.Localizer.Instance.Current.Iso6392));
            Assert.True(menu.Items.Cast<MenuItem>().Single(i => (string?)i.CommandParameter == "por").IsChecked);
            AssertNoProblems();
        }
        finally
        {
            _vm.SetLanguageCommand.Execute("");
            Localization.Localizer.Instance.SetLanguage("eng");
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

    [AvaloniaFact]
    public async Task A_drag_held_at_the_lists_edge_scrolls_it_to_a_workspace_out_of_sight()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var a = _store.Document.Workspaces[0].Id;
        _terminals.Sync(Enumerable.Range(1, 40).ToDictionary(i => $"t{i}", i => T($"t{i}")));
        var view = new MainView { DataContext = _vm };
        var window = Show(view, 1280, 420);   // a small screen: the list is far taller than its room
        try
        {
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single(t => t.Name == "Tree");
            var viewer = tree.GetVisualDescendants().OfType<ScrollViewer>().First();
            Assert.True(viewer.Extent.Height > viewer.Viewport.Height * 2);
            viewer.Offset = viewer.Offset.WithY(viewer.Extent.Height);   // down at the end: the workspace is out of sight
            Settle();
            var group = tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.DataContext is WorkspaceGroupViewModel);
            Assert.True(group.TranslatePoint(default, viewer)!.Value.Y < 0);

            // Held still just inside the top edge: the list scrolls up by itself until the workspace is under it.
            var edge = viewer.TranslatePoint(new Point(viewer.Bounds.Width / 2, 4), window)!.Value;
            Drag(window, edge, "t40", RawDragEventType.DragEnter);
            Drag(window, edge, "t40", RawDragEventType.DragOver);
            var (started, from) = (Environment.TickCount64, viewer.Offset.Y);
            // ~1,000 px at the edge: about a second here. A shared CI runner once took over 3 s (its timer's
            // steps late), so the wait is generous; "not a long wait" is only that it ends well before it.
            // Within a pixel of the top: scroll steps are fractional, and a CI runner once stopped a sliver
            // short ("still at 0 of 977 px"), which the person cannot see.
            Assert.True(PumpUntil(() => viewer.Offset.Y < 1, 10_000),
                $"still at {viewer.Offset.Y:0.###} of {from:0} px after {Environment.TickCount64 - started} ms");
            Assert.InRange(Environment.TickCount64 - started, 0, 8000);
            var outline = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "DropHighlight");
            Assert.True(PumpUntil(() => outline.IsVisible));          // the workspace now under the pointer lights

            Drag(window, edge, "t40", RawDragEventType.Drop);                 // let go without moving: lands where the list now is
            var (address, labels) = Assert.Single(_actions.Labelled);
            Assert.Equal(("t40", a), (address, labels[WorkspaceDocument.WorkspaceLabel]));

            // In the middle nothing scrolls.
            var offset = viewer.Offset.Y;
            var middle = viewer.TranslatePoint(new Point(viewer.Bounds.Width / 2, viewer.Bounds.Height / 2), window)!.Value;
            Drag(window, middle, "t1", RawDragEventType.DragEnter);
            Drag(window, middle, "t1", RawDragEventType.DragOver);
            PumpUntil(() => false, 300);
            Assert.Equal(offset, viewer.Offset.Y);
            Drag(window, middle, "t1", RawDragEventType.DragLeave);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Panes_follow_a_divider_while_it_is_dragged_and_the_place_is_stored_when_let_go()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            WorkspaceTab Tab() => _store.Document.Workspaces[0].Tabs[0];
            var stored = Tab().Tree.Ratio;
            var left = _vm.Slots.Single(s => s.Index == 0);
            Control Shown(PaneSlotViewModel slot) => view.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(c => c.DataContext == slot);
            var (rect, width) = (left.Rect, Shown(left).Bounds.Width);
            var thumb = view.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single(t => t.DataContext is DividerViewModel);

            // Held 200 px to the left: the left pane is narrower on screen now, and nothing is stored yet.
            thumb.RaiseEvent(new VectorEventArgs { RoutedEvent = Avalonia.Controls.Primitives.Thumb.DragDeltaEvent, Vector = new Vector(-200, 0) });
            Settle();
            Assert.True(left.Rect.W < rect.W - 0.1);
            Assert.InRange(Shown(left).Bounds.Width, width - 210, width - 190);
            Assert.Equal(stored, Tab().Tree.Ratio);

            // A refresh in the middle of the drag (a terminal reporting, as each resize makes them do) keeps
            // the panes where the divider is held: put back at the stored place, they jittered.
            var held = left.Rect;
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1", status: "done", turn: 2),
                ["t2"] = T("t2", status: "blocked", turn: 1),
                ["t3"] = T("t3", status: "done", turn: 1),
                ["t4"] = T("t4", state: TerminalStates.Finished),
                ["t5"] = T("t5"),
            });
            Settle();
            Assert.Equal(held, left.Rect);

            // Let go there: stored where it was shown.
            var during = left.Rect;
            thumb.RaiseEvent(new VectorEventArgs { RoutedEvent = Avalonia.Controls.Primitives.Thumb.DragCompletedEvent, Vector = new Vector(-200, 0) });
            Assert.True(PumpUntil(() => Tab().Tree.Ratio != stored));
            Assert.Equal(during.W, left.Rect.W, 6);

            // A double-click puts it back in the middle, and starts no drag that would store anything else.
            Settle();
            var grip = view.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single(t => t.DataContext is DividerViewModel);
            var at = grip.TranslatePoint(new Point(grip.Bounds.Width / 2, grip.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Assert.True(PumpUntil(() => Tab().Tree.Ratio == SplitNode.DefaultRatio));
            PumpUntil(() => false, 200);
            Assert.Equal(SplitNode.DefaultRatio, Tab().Tree.Ratio);
            Assert.Equal(0.5, left.Rect.W, 6);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_sidebar_is_as_wide_as_its_edge_is_dragged_within_bounds_and_stays_so()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var sidebar = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "SidebarPane");
            var grip = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "SidebarGrip");
            Assert.Equal(SidebarWidths.Default, sidebar.Bounds.Width);
            var at = grip.TranslatePoint(new Point(3, grip.Bounds.Height / 2), window)!.Value;

            void DragBy(double dx)
            {
                window.MouseDown(at, MouseButton.Left);
                window.MouseMove(at + new Vector(dx / 2, 0));
                window.MouseMove(at + new Vector(dx, 0));
                Settle();
                window.MouseUp(at + new Vector(dx, 0), MouseButton.Left);
                Settle();
                at = grip.TranslatePoint(new Point(3, grip.Bounds.Height / 2), window)!.Value;
            }

            DragBy(120);
            Assert.Equal(SidebarWidths.Default + 120, sidebar.Bounds.Width);
            Assert.Equal(SidebarWidths.Default + 120, _settings.Current.SidebarWidth);
            DragBy(-1000);
            Assert.Equal(SidebarWidths.Min, sidebar.Bounds.Width);
            DragBy(2000);
            Assert.Equal(SidebarWidths.Max, sidebar.Bounds.Width);      // 1,280 px leaves the panes more than they keep

            // The width kept is the one applied again: here when the window is resized, as at start.
            Assert.Equal(SidebarWidths.Max, _vm.SidebarWidth);
            sidebar.Width = SidebarWidths.Default;
            window.Width = 1200;
            Settle();
            Assert.Equal(SidebarWidths.Max, sidebar.Bounds.Width);
            // A window too narrow for it: the panes keep their share, the width kept stays.
            window.Width = 800;
            Settle();
            Assert.Equal(800 - SidebarWidths.PanesKeep, sidebar.Bounds.Width);
            Assert.Equal(SidebarWidths.Max, _settings.Current.SidebarWidth);

            // A double-click on the edge puts it back at the default, and that is kept.
            window.Width = 1280;
            Settle();
            at = grip.TranslatePoint(new Point(3, grip.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.Equal(SidebarWidths.Default, sidebar.Bounds.Width);
            Assert.Equal(SidebarWidths.Default, _settings.Current.SidebarWidth);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>Runs the UI thread (timers included) until <paramref name="done"/>, for at most <paramref name="ms"/>.</summary>
    static bool PumpUntil(Func<bool> done, int ms = 3000)
    {
        for (var start = Environment.TickCount64; Environment.TickCount64 - start < ms; Thread.Sleep(20))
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
        var newTerminal = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false), new("vm", "vm", false)], computer: "local");
        // A template chosen: its task box, its note and the template buttons show.
        newTerminal.SetTemplates([new TemplateInfo { Name = "reviewer", Description = "Reviews a diff", Command = "claude" }], select: "reviewer");
        var editor = new Fili.Peguwire.Templates.TemplateEditorViewModel(new NoActions())
        {
            Name = "reviewer", Description = "Reviews a diff, read-only", Command = "claude --model opus",
            Instructions = "Read only; don't edit files.\nReport findings, most serious first.",
        };

        var windows = new List<Window>();
        try
        {
            windows.Add(Show(new SettingsView { DataContext = settings }, 720, 640));
            windows.Add(Show(new NewTerminalView { DataContext = newTerminal }, 560, 640));
            windows.Add(Show(new AboutView("1.0.0", () => { }), 720, 640));
            windows.Add(Show(new Fili.Peguwire.Templates.TemplateEditorView { DataContext = editor }, 600, 760));
            AssertNoProblems();
            Capture(windows[1], $"new-terminal-{theme}");
            Capture(windows[3], $"template-editor-{theme}");
            Capture(windows[0], $"settings-{theme}");
            FindIn<TabControl>(windows[0])!.SelectedIndex = 1;
            AssertNoProblems();
            Capture(windows[0], $"settings-connections-{theme}");
        }
        finally
        {
            await DoneAsync([.. windows]);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_pairing_dialog_builds_both_sides_in_every_theme(string theme)
    {
        App.ApplyTheme(theme);
        var dialog = Pairing.PairingDialogs.PairDevice([new FakeLetIn()], new FakeJoin(), () => { }, addConnection: () => { });
        var window = Show(dialog, 560, 760);
        try
        {
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            Capture(window, $"pair-give-{theme}");
            tabs.SelectedIndex = 1;
            Settle();
            Capture(window, $"pair-get-{theme}");

            Assert.Equal(2, tabs.ItemCount);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_pane_with_tabs_shows_a_strip_that_switches_and_closes_them()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            WorkspaceTab Tab() => _store.Document.Workspaces[0].Tabs[0];
            var slot = _vm.Slots.Single(s => s.Index == 0);
            Assert.False(slot.HasTabs);

            // t3 dropped on pane 0's header: a tab of it, shown; t1 stays as the other tab.
            await _vm.DropAsync("t3", 0, null, null, asTab: true);
            Settle();
            Assert.Equal(["t1", "t3"], Tab().StackAt(0));
            Assert.Equal("t3", Tab().Panes[0]);
            Assert.True(slot.HasTabs);
            Capture(window, "main-tabs-dark");

            void Click(Button button)
            {
                var at = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
            }

            Button TabButton(string reference, bool close) => view.GetVisualDescendants().OfType<Button>()
                .Where(b => b.DataContext is PaneTabViewModel t && t.Ref == reference && b.IsEffectivelyVisible)
                .Single(b => b.Classes.Contains("icon") == close);

            // The pane's close button says its shortcut, as set now.
            var close = view.GetVisualDescendants().OfType<Button>().First(b => b.DataContext == slot && b.Classes.Contains("icon") && b.IsEffectivelyVisible);
            Assert.EndsWith($"({_vm.Chords.Gesture(ChordMap.ClosePane)})", ToolTip.GetTip(close) as string);
            Assert.EndsWith($"({_vm.Chords.Gesture(ChordMap.NewTerminal)})", _vm.NewTerminalTip);

            // Every tab is named for a screen reader, its place in the strip with it.
            var t1 = TabButton("t1", close: false);
            Assert.Contains("1", ControlAutomationPeer.CreatePeerForElement(t1).GetName());

            Click(t1);
            Assert.True(PumpUntil(() => Tab().Panes[0] == "t1"));
            Assert.Equal(["t1", "t3"], Tab().StackAt(0));

            // Its ×: out of the pane, which is left with t1 alone and a plain header again.
            Click(TabButton("t3", close: true));
            Assert.True(PumpUntil(() => Tab().StackAt(0).Count == 1));
            Settle();
            Assert.Equal("t1", Tab().Panes[0]);
            Assert.False(slot.HasTabs);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task With_several_computers_a_workspace_icon_still_says_open_or_closed()
    {
        // Two computers: each is a row of its own and its workspaces are its children, prepared by that row,
        // not by the tree (the demo has one computer, where workspaces are the top level).
        App.ApplyTheme(Themes.Dark);
        var ui = new InlineDispatcher();
        await using var hereSupervisor = new ConnectionSupervisor(new HerdrOptions());
        await using var boxSupervisor = new ConnectionSupervisor(new HerdrOptions());
        Machine Make(string key, ConnectionProfile? profile, ConnectionSupervisor supervisor)
        {
            var active = new ActiveConnection(profile);
            return new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, ui, active),
                new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
                new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
        }

        var here = Make(Machine.LocalKey, null, hereSupervisor);
        var box = Make(Machine.ProfileKey("scratch-b"), new ConnectionProfile("scratch-b", "ssh box hc connect"), boxSupervisor);
        var vm = new MainViewModel(new MachineRegistry(here, box), _settings, ui, () => new BlankView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        await vm.NewWorkspaceCommand.ExecuteAsync(null);
        var view = new MainView { DataContext = vm };
        var window = Show(view);
        try
        {
            var workspace = here.Tree.Groups.Single();
            var row = view.GetVisualDescendants().OfType<TreeViewItem>().Single(i => i.DataContext == workspace);
            Assert.IsType<TreeViewItem>(row.GetVisualParent()?.FindAncestorOfType<TreeViewItem>()); // under its computer
            bool Shows(string tile) => view.GetVisualDescendants().OfType<Border>()
                .Single(b => b.Classes.Contains(tile) && b.DataContext == workspace).IsEffectivelyVisible;
            var toggle = row.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rowToggle"));
            void Click()
            {
                var at = toggle.TranslatePoint(new Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                Settle();
            }

            Assert.True(Shows("tileOpen"));
            Click();
            Assert.False(row.IsExpanded);
            Assert.False(workspace.IsExpanded); // kept: the view model heard it
            Assert.True(Shows("tileClosed"));
            Assert.False(Shows("tileOpen"));
            Capture(window, "computers-closed-dark");
            Click();
            Assert.True(workspace.IsExpanded);
            Assert.True(Shows("tileOpen"));
            AssertNoProblems();
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
            await DoneAsync();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task Bells_and_seasons_dress_the_pasture_and_take_nothing_away(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            var plain = Spoken(window).Select(s => s.Line).ToList();
            Pasture.PastureLooks.Apply(new AppSettings { PastureBells = true, PastureSeasons = Pasture.PastureLooks.North });
            Settle();
            Capture(window, $"pasture-looks-{theme}");

            // The grass takes the season's wash; what a screen reader hears is unchanged: looks add no information.
            Assert.All(window.GetVisualDescendants().OfType<Pasture.PaddockView>(),
                p => Assert.NotEqual(Avalonia.Media.Colors.Transparent, ((Avalonia.Media.ISolidColorBrush)p.Background!).Color));
            Assert.Equal(plain, Spoken(window).Select(s => s.Line));
            AssertNoProblems();
        }
        finally
        {
            Pasture.PastureLooks.Apply(new AppSettings());
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task On_a_phone_the_pasture_fills_the_view_and_a_tapped_sheep_opens_its_terminal_and_closes_it()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        view.HostPastureInside(_vm);
        var window = Show(view, 400, 800);
        try
        {
            Assert.True(_vm.CanOpenPasture); // the palette offers it, here too
            _vm.RequestPasture();
            Settle();
            var pasture = window.GetVisualDescendants().OfType<Pasture.PastureView>().Single();
            Assert.True(pasture.Bounds.Width >= 360, $"{pasture.Bounds.Width} wide"); // the phone's width, near enough
            Capture(window, "pasture-phone-dark");

            window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t3")
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();

            Assert.Empty(window.GetVisualDescendants().OfType<Pasture.PastureView>());
            Assert.Contains(_vm.Slots, s => s.Address == "t3");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_sheep_dragged_to_another_paddock_moves_to_that_workspace_by_the_sidebars_rules()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var (a, b) = (_store.Document.Workspaces[0].Id, _store.Document.Workspaces[1].Id);
        Dictionary<string, string> In(string id) => new() { [WorkspaceDocument.WorkspaceLabel] = id };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "working") with { Labels = In(a) },
            ["t2"] = T("t2", status: "blocked") with { Labels = In(b) },
            ["t3"] = T("t3", status: "done", turn: 1),
        });
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 640);
        try
        {
            Pasture.PaddockView PaddockOf(string? id) => window.GetVisualDescendants().OfType<Pasture.PaddockView>()
                .Single(p => ((Pasture.PaddockViewModel)p.DataContext!).WorkspaceId == id);
            Point Middle(Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;
            static bool Outlined(Pasture.PaddockView p) => p.BorderBrush is Avalonia.Media.ISolidColorBrush { Color.A: > 0 };

            // Over another workspace's paddock: the whole paddock is outlined. Over its own: nothing.
            Drag(window, Middle(PaddockOf(b)), "t1", RawDragEventType.DragEnter);
            Drag(window, Middle(PaddockOf(b)), "t1", RawDragEventType.DragOver);
            Assert.True(Outlined(PaddockOf(b)));
            Drag(window, Middle(PaddockOf(a)), "t1", RawDragEventType.DragEnter);
            Drag(window, Middle(PaddockOf(a)), "t1", RawDragEventType.DragOver);
            Assert.False(Outlined(PaddockOf(a)));
            Capture(window, "pasture-drag-dark");

            Drop(window, Middle(PaddockOf(b)), "t1");   // into another workspace
            Drop(window, Middle(PaddockOf(a)), "t3");   // off the hillside, into one
            Drop(window, Middle(PaddockOf(null)), "t2"); // onto the hillside: out of its workspace
            Drop(window, Middle(PaddockOf(a)), "t1");   // where the core still has it: nothing sent
            Assert.All(window.GetVisualDescendants().OfType<Pasture.PaddockView>(), p => Assert.False(Outlined(p)));

            Assert.Equal([("t1", b), ("t3", a), ("t2", "")], _actions.Labelled.Select(l => (l.Address, l.Labels[WorkspaceDocument.WorkspaceLabel])));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_full_paddock_collapses_to_state_pictures_and_every_agent_stays_a_named_button()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        // More agents than a paddock draws as sheep, in several states.
        var terminals = Enumerable.Range(1, Pasture.PastureLayout.MostDrawn + 4)
            .ToDictionary(i => $"t{i}", i => T($"t{i}", status: (i % 3) switch { 0 => "blocked", 1 => "working", _ => "idle" }) with { Labels = member });
        _terminals.Sync(terminals);
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Capture(window, "pasture-full-dark");
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>().ToList();
            Assert.Equal(terminals.Count, sheep.Count);
            Assert.All(sheep, b => Assert.True(Pasture.SheepView.GetCompact((Control)b.Content!)));
            // No agent is drawn as nothing, and each keeps its words.
            Assert.All(sheep, b => Assert.True(((Control)b.Content!).DesiredSize.Width > 0));
            Assert.All(sheep, b => Assert.False(string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(b).GetName())));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_pasture_shows_each_agent_as_a_named_sheep_that_opens_its_terminal(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var view = new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm));
        var window = Show(view, 720, 480);
        try
        {
            Capture(window, $"pasture-{theme}");
            var spoken = Spoken(window).ToList();
            Report($"spoken-pasture-{theme}", spoken.Select(s => s.Line));

            // The agents (t1, t2 in the workspace; t3 on the hillside) are sheep; a plain shell is not.
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>().ToList();
            Assert.Equal(["t1", "t2", "t3"], sheep.Select(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address).Order());
            foreach (var button in sheep)
            {
                var s = (Pasture.SheepViewModel)button.DataContext!;
                Assert.Equal(s.AccessibleName, ControlAutomationPeer.CreatePeerForElement(button).GetName());
                Assert.Contains(s.Item.StateText, s.AccessibleName);
            }
            var nameless = spoken.Where(s => s.Peer.GetAutomationControlType() is AutomationControlType.Button or AutomationControlType.Image or AutomationControlType.List
                                             && s.Peer.IsControlElement() && !s.Peer.IsOffscreen() && string.IsNullOrWhiteSpace(s.Peer.GetName()))
                .Select(s => s.Line.Trim()).ToList();
            Assert.True(nameless.Count == 0, string.Join(Environment.NewLine, nameless));

            // A click opens its terminal in the main view, as its sidebar row would.
            sheep.Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t3").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Contains(_vm.Slots, s => s.Address == "t3");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task An_agents_report_shows_as_a_bar_a_header_summary_and_a_limits_line_and_opens_its_details()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        Window? dialog = null;
        try
        {
            Capture(window, "agent-report-dark");
            // The row's bar: only under the agent that reported its context (t1), at its share.
            var bars = view.GetVisualDescendants().OfType<ProgressBar>().Where(b => b.Classes.Contains("context")).ToList();
            var shown = bars.Where(b => b.IsEffectivelyVisible).ToList();
            Assert.Equal("t1", ((TerminalItemViewModel)Assert.Single(shown).DataContext!).Address);
            Assert.Equal(42, shown[0].Value);
            Assert.True(shown[0].Bounds.Height is > 0 and <= 4, $"bar {shown[0].Bounds.Height} high");

            // The pane header: context, what each request sends and the last turn cost, and compactions beside the state
            // word, on t1's pane only.
            var summaries = view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("agentSummary") && b.IsEffectivelyVisible).ToList();
            var summary = Assert.Single(summaries);
            var summaryText = summary.GetVisualDescendants().OfType<TextBlock>().Single();
            Assert.Equal("context 42% · 84k tokens per request · last turn US$0.09 · compacted 2 times", summaryText.Text);
            // In a half-width pane the line does not fit: which terminal this is stays whole, the line is cut short.
            var header = summary.GetVisualAncestors().OfType<DockPanel>().First();
            var title = header.Children.OfType<TextBlock>().Single();
            var titleWidth = new TextBlock { Text = title.Text, FontSize = title.FontSize, FontFamily = title.FontFamily, FontWeight = title.FontWeight };
            titleWidth.Measure(Size.Infinity);
            Assert.True(title.Bounds.Width >= titleWidth.DesiredSize.Width - 0.5, $"the title has {title.Bounds.Width} of {titleWidth.DesiredSize.Width}");
            Assert.True(title.Bounds.Right <= summary.Bounds.Left, $"the title ends at {title.Bounds.Right}, the line starts at {summary.Bounds.Left}");
            Assert.DoesNotContain(title.TextLayout.TextLines, l => l.HasCollapsed);
            Assert.Contains(summaryText.TextLayout.TextLines, l => l.HasCollapsed);
            Assert.Equal("Agent details", ControlAutomationPeer.CreatePeerForElement(summary).GetName());

            // Usage at 15% and 46%: nothing of it in the window but Agent details (owner: a line always on was clutter).
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("usageWarning") && b.IsEffectivelyVisible);
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("quotaCell") && b.IsEffectivelyVisible);

            // A click opens every reported fact, each heard as its label and value.
            summary.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent, summary));
            Settle();
            // The view's own dialog layer (a desktop window hands it a window host instead).
            var layer = view.FindControl<Panel>("DialogLayer")!;
            Assert.True(layer.IsVisible);
            Capture(window, "agent-details-dark");
            // Heard in reading order: each label, then its value.
            var grid = layer.GetVisualDescendants().OfType<Grid>().First(g => g.Children.OfType<SelectableTextBlock>().Any());
            var facts = grid.Children.Where(c => Avalonia.Automation.AutomationProperties.GetAccessibilityView(c) != Avalonia.Automation.AccessibilityView.Raw)
                .Select(c => ControlAutomationPeer.CreatePeerForElement(c).GetName()).ToList();
            // Each usage window's bar before its words, as a status line draws it (the nearest eighth: 15% one
            // cell, 46% four); not heard.
            var limitBars = grid.Children.OfType<StackPanel>().Where(b => Avalonia.Automation.AutomationProperties.GetAccessibilityView(b) == Avalonia.Automation.AccessibilityView.Raw).ToList();
            Assert.Equal([1, 4], limitBars.Select(b => b.Children.Count(c => c.Classes.Contains("filled"))));
            Assert.All(limitBars.SelectMany(b => b.Children), c => Assert.True(c.Bounds.Width > 0, "a cell is drawn (its style reaches the dialog)"));
            // The bands' colours (green, yellow from 50%, red from 80%): a filled cell of each, drawn by the app's own styles.
            foreach (var (band, brush) in new[] { ("", "FiliSuccessBrush"), ("mid", "FiliWarningBrush"), ("high", "FiliErrorBrush") })
            {
                var probe = new Border { Classes = { "quotaCell", "filled" } };
                if (band.Length > 0)
                    probe.Classes.Add(band);
                limitBars[0].Children.Add(probe);
                Settle();
                Assert.Same(window.FindResource(brush), probe.Background);
                limitBars[0].Children.Remove(probe);
            }
            Assert.Equal(
            [
                "Agent", "claude", "Model", "opus", "Context", "84k of 200k tokens (42%)", "Tokens", "120.5k in · 8.2k out",
                "Cost", "US$1.50", "Each request", "sends the whole conversation again: 84k tokens", "Turns", "3 · last turn US$0.09", "Compactions", "2", "Limit 5h", "15% used", "Limit 7d", "46% used", "Session", "s-1",
            ], facts);
            AssertNoProblems();
        }
        finally
        {
            if (dialog is { IsVisible: true })
                dialog.Close();
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Between_turns_a_compacted_agent_s_header_offers_a_fresh_start_with_what_it_saves()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            static IEnumerable<Button> Cues(MainView v) => v.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("freshCue") && b.IsEffectivelyVisible);
            // t1 works: a request typed now would land mid-turn, so nothing is offered.
            Assert.Empty(Cues(view));

            // Its turn ended (it was compacted twice) and a fresh session of it here measured 30k (design 22 D21).
            var labels = _terminals.Find("t1")!.Terminal.Labels;
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1", status: "done", turn: 1) with { Labels = labels },
                ["t2"] = _terminals.Find("t2")!.Terminal, ["t3"] = _terminals.Find("t3")!.Terminal,
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            _terminals.Find("t1")!.SetFreshSize(30_000);
            Settle();
            Capture(window, "fresh-cue-dark");

            var cue = Assert.Single(Cues(view));
            Assert.Equal("≈ 30k", cue.GetVisualDescendants().OfType<TextBlock>().Single().Text);
            Assert.Equal("Start fresh with handoff: every request sends 84k tokens now; fresh, about 30k tokens.",
                ControlAutomationPeer.CreatePeerForElement(cue).GetName());
            // The terminal's name still comes first.
            var title = cue.GetVisualAncestors().OfType<DockPanel>().First().Children.OfType<TextBlock>().Single();
            Assert.DoesNotContain(title.TextLayout.TextLines, l => l.HasCollapsed);

            // A click asks first, as the row menu's Start fresh does: nothing is typed before that.
            cue.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            // The view's own dialog layer (a desktop window hands it a window host instead).
            var layer = view.FindControl<Panel>("DialogLayer")!;
            Assert.True(layer.IsVisible, "the confirmation is open");
            Assert.Contains(layer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } s && s.StartsWith("Start ") && s.EndsWith(" fresh with a handoff?"));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Near_or_at_a_usage_limit_the_status_bar_warns_and_opens_the_agents_details()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            // Claude's 5h window at 86%, resetting in an hour; codex stopped on its limit until its 5h resets in 2 h.
            var now = DateTimeOffset.UtcNow;
            string Label(string json) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json));
            var claude = $$"""{"v":1,"agent":"claude","limits":[{"name":"5h","minutes":300,"pct":86,"resetsAt":{{now.AddHours(1).AddMinutes(1).ToUnixTimeMilliseconds()}}},{"name":"7d","minutes":10080,"pct":46}]}""";
            var codex = $$"""{"v":1,"agent":"codex","rateLimitedAt":{{now.AddMinutes(-5).ToUnixTimeMilliseconds()}},"limits":[{"name":"5h","minutes":300,"pct":100,"resetsAt":{{now.AddHours(2).ToUnixTimeMilliseconds()}}}]}""";
            var t1 = _terminals.Find("t1")!.Terminal;
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = t1 with { Labels = new Dictionary<string, string>(t1.Labels) { [AgentReport.Label] = Label(claude) } },
                ["t2"] = _terminals.Find("t2")!.Terminal,
                ["t3"] = _terminals.Find("t3")!.Terminal with { Labels = new Dictionary<string, string> { [AgentReport.Label] = Label(codex) } },
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            Settle();
            Capture(window, "usage-warning-dark");

            var chips = view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("usageWarning") && b.IsEffectivelyVisible).ToList();
            Assert.Equal(2, chips.Count);
            string Text(Button b) => b.GetVisualDescendants().OfType<TextBlock>().Single().Text!;
            Assert.Equal("claude 5h 86% · 1h0m left", Text(chips[0]));
            Assert.StartsWith("codex limited · until ", Text(chips[1]));
            // Warning colour near a limit, error at it, each with a glyph of its own so colour is never the only cue.
            Assert.Same(window.FindResource("FiliWarningTextBrush"), chips[0].GetVisualDescendants().OfType<TextBlock>().Single().Foreground);
            Assert.Same(window.FindResource("FiliErrorTextBrush"), chips[1].GetVisualDescendants().OfType<TextBlock>().Single().Foreground);
            var glyphs = chips.Select(c => c.GetVisualDescendants().OfType<PathIcon>().Single().Data).ToList();
            Assert.NotSame(glyphs[0], glyphs[1]);
            Assert.StartsWith("claude account: 5h 86% used, resets ", ControlAutomationPeer.CreatePeerForElement(chips[0]).GetName());

            // A click opens that agent's details, every window with its bar.
            chips[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            var layer = view.FindControl<Panel>("DialogLayer")!;
            Assert.True(layer.IsVisible, "the details are open");
            Assert.Equal(2, layer.GetVisualDescendants().OfType<StackPanel>().Count(p => p.Children.OfType<Border>().Any(b => b.Classes.Contains("quotaCell"))));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_agents_tab_lists_each_computers_agents_and_shows_a_change_before_making_it()
    {
        App.ApplyTheme(Themes.Dark);
        var pc = new FakeComputer();
        pc.Dirs.Add("/home/dev/.claude");
        pc.Files["/home/dev/.claude/settings.json"] = "{\n  \"model\": \"opus\"\n}\n"u8.ToArray();
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        // The main view's own confirmation, as Settings › Agents uses it.
        var settings = new SettingsViewModel(new AppSettings(), _ => { }, mac: false)
        {
            AgentSetup = new Fili.Peguwire.AgentSetup.AgentSetupViewModel([("dev-box", pc)],
                new LinuxReporter(), _vm.ConfirmSetup!),
        };
        var view = new SettingsView { DataContext = settings };
        var settingsWindow = Show(view, 720, 640);
        try
        {
            var pages = view.FindControl<TabControl>("Pages")!;
            pages.SelectedItem = view.FindControl<TabItem>("AgentsPage");
            Settle();
            Capture(settingsWindow, "settings-agents-dark");

            // Five agents; only Claude, whose folder is there, offers Set up.
            var setUp = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content as string == "Set up…").ToList();
            Assert.Equal("Claude Code", ((Fili.Peguwire.AgentSetup.AgentSetupRowViewModel)Assert.Single(setUp).DataContext!).Title);
            var rows = view.GetVisualDescendants().OfType<Grid>().Where(g => g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel && g.Parent is StackPanel).ToList();
            Assert.Equal(5, rows.Count);
            Assert.Equal("Claude Code, not reporting", ControlAutomationPeer.CreatePeerForElement(rows[0]).GetName());

            // Set up… shows the change in the main view's dialog; nothing is written until Set up.
            setUp[0].Command!.Execute(null);
            Settle();
            var layer = main.FindControl<Panel>("DialogLayer")!;
            Assert.True(layer.IsVisible);
            Capture(window, "setup-confirm-dark");
            var diff = layer.GetVisualDescendants().OfType<SelectableTextBlock>().Single(t => t.Inlines?.Count > 0);
            var lines = string.Concat(diff.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)).Split('\n');
            Assert.Contains(lines, l => l.StartsWith("+ ", StringComparison.Ordinal) && l.Contains("report claude Stop", StringComparison.Ordinal));
            Assert.Contains("  {", lines);
            Assert.Equal("{\n  \"model\": \"opus\"\n}\n", pc.Text("/home/dev/.claude/settings.json"));

            layer.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Set up").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Contains("report claude Stop", pc.Text("/home/dev/.claude/settings.json"));
            Assert.Equal("Claude Code, reporting", ControlAutomationPeer.CreatePeerForElement(rows[0]).GetName());
            Assert.True(view.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content as string == "Remove").IsEnabled);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(settingsWindow);
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_screen_reader_hears_each_terminal_with_its_state_in_words()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var spoken = Spoken(window).ToList();
            Report("spoken-main", spoken.Select(s => s.Line));
            Capture(window, "main-dark");

            // A workspace's tile says open or closed with no expand arrow: filled open, an outline closed.
            var workspace = _vm.Tree.Groups[0];
            bool Shows(string tile) => view.GetVisualDescendants().OfType<Border>()
                .Single(b => b.Classes.Contains(tile) && b.DataContext == workspace).IsEffectivelyVisible;
            Assert.True(workspace.IsExpanded);
            Assert.True(Shows("tileOpen"));
            Assert.False(Shows("tileClosed"));
            workspace.IsExpanded = false;
            Settle();
            Assert.False(Shows("tileOpen"));
            Assert.True(Shows("tileClosed"));
            Capture(window, "main-closed-dark");
            workspace.IsExpanded = true;
            Settle();

            // Every terminal row: its name carries the state in words, as the picture alone says nothing.
            var rows = window.GetVisualDescendants().OfType<TreeViewItem>().Where(r => r.DataContext is TerminalItemViewModel).ToList();
            Assert.NotEmpty(rows);
            foreach (var row in rows)
            {
                var item = (TerminalItemViewModel)row.DataContext!;
                var name = ControlAutomationPeer.CreatePeerForElement(row).GetName();
                Assert.Equal(item.AccessibleName, name);
                if (item.HasState)
                    Assert.Contains(item.StateText, name);
            }

            // The agents' rows likewise, the state right after the name; and read item by item (Narrator's
            // Caps Lock + arrows) a row is its name alone: its texts said the title and the age, never the state.
            var agents = window.GetVisualDescendants().OfType<Button>().Where(b => b.DataContext is TerminalItemViewModel && b.Classes.Contains("row")).ToList();
            Assert.NotEmpty(agents);
            foreach (var agent in agents)
            {
                var item = (TerminalItemViewModel)agent.DataContext!;
                var peer = ControlAutomationPeer.CreatePeerForElement(agent);
                Assert.StartsWith($"{item.Title}, {item.StateText}, ", peer.GetName());
                static IEnumerable<AutomationPeer> Under(AutomationPeer p) => p.GetChildren().SelectMany(c => Under(c).Prepend(c));
                var heard = Under(peer).Where(c => c.IsControlElement()).Select(c => $"{(c as ControlAutomationPeer)?.Owner.GetType().Name} \"{c.GetName()}\"").ToList();
                Assert.True(heard.Count == 0, string.Join(", ", heard));
            }

            // Nothing a screen reader lands on is nameless: a button, a picture or a field with no words is
            // read as "button" or "image" and nothing more.
            AutomationControlType[] needWords = [AutomationControlType.Button, AutomationControlType.Image, AutomationControlType.Edit,
                AutomationControlType.ComboBox, AutomationControlType.CheckBox, AutomationControlType.MenuItem, AutomationControlType.TreeItem,
                AutomationControlType.List];

            // The workspace on screen says so: the sidebar marks it only in bold.
            var group = window.GetVisualDescendants().OfType<TreeViewItem>().Single(r => r.DataContext is WorkspaceGroupViewModel);
            var header = ((WorkspaceGroupViewModel)group.DataContext!).Header;
            Assert.StartsWith(Localization.Texts.Fmt(Localization.Texts.Tr.Workspaces_Shown, header), ControlAutomationPeer.CreatePeerForElement(group).GetName());
            var nameless = spoken.Where(s => needWords.Contains(s.Peer.GetAutomationControlType()) && s.Peer.IsControlElement()
                                             && !s.Peer.IsOffscreen() && string.IsNullOrWhiteSpace(s.Peer.GetName()))
                .Select(s => s.Line.Trim()).ToList();
            Assert.True(nameless.Count == 0, string.Join(Environment.NewLine, nameless));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_palette_opens_from_its_shortcut_with_focus_nowhere()
    {
        // A screen reader can leave focus on the window itself, outside the view: keys go to the window alone.
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var probe = new Button { Content = "probe" };
        var root = new Panel { Children = { view, probe } };
        var window = Show(root);
        try
        {
            // Focus nowhere in the view: on a control that then goes away.
            probe.Focus();
            root.Children.Remove(probe);
            Settle();
            Assert.False(window.FocusManager?.GetFocusedElement() is Visual f && view.IsVisualAncestorOf(f));
            window.KeyPressQwerty(PhysicalKey.P, RawInputModifiers.Control | RawInputModifiers.Shift);
            Settle();
            Assert.True(_vm.Palette.IsOpen);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Escape_closes_a_dialog_window_with_focus_anywhere()
    {
        App.ApplyTheme(Themes.Dark);
        var owner = Show(new Panel());
        Window? dialog = null;
        try
        {
            var go = new Button { Content = "Go" };
            var content = new StackPanel { Children = { new TextBlock { Text = "A dialog" }, go } };
            var shown = new WindowDialogHost(owner).ShowAsync("Dialog", _ => content);
            Settle();
            dialog = owner.OwnedWindows.Single();
            // As a step that replaces the focused button leaves it: focus nowhere.
            go.Focus();
            content.Children.Remove(go);
            Settle();
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.True(shown.IsCompleted);
            Assert.Null(await shown);
            AssertNoProblems();
        }
        finally
        {
            if (dialog is { IsVisible: true })
                dialog.Close();
            await DoneAsync(owner);
        }
    }

    [AvaloniaFact]
    public async Task Several_ways_in_are_a_choice_that_opens_on_one_that_works()
    {
        App.ApplyTheme(Themes.Dark);
        var window = Show(Pairing.PairingDialogs.PairDevice([new FakeLetIn("Relay", unavailable: "No relay is set."), new FakeLetIn()], null, () => { }), 560, 760);
        try
        {
            var choice = window.GetVisualDescendants().OfType<ComboBox>().Single();
            Assert.Equal(1, choice.SelectedIndex);   // the unavailable one is listed, not opened on
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, Localization.Texts.Tr.Pair_AddKey));

            choice.SelectedIndex = 0;
            Settle();
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "No relay is set.");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, Localization.Texts.Tr.Pair_AddKey));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task One_way_in_is_shown_without_a_choice()
    {
        App.ApplyTheme(Themes.Dark);
        var window = Show(Pairing.PairingDialogs.PairDevice([new FakeLetIn()], null, () => { }), 560, 760);
        try
        {
            Assert.Empty(window.GetVisualDescendants().OfType<ComboBox>());
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_pairing_code_cancels_back_to_the_form_taking_its_key_out_again()
    {
        App.ApplyTheme(Themes.Dark);
        var letIn = new OfferingLetIn { Refuses = true };
        var closed = false;
        var window = Show(Pairing.PairingDialogs.PairDevice([letIn], null, () => closed = true), 560, 760);
        try
        {
            Button Labelled(string text) => window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, text));
            Control? Focused() => window.FocusManager?.GetFocusedElement() as Control;
            void Click(string text)
            {
                var button = Labelled(text);
                button.Focus();
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }

            window.GetVisualDescendants().OfType<TextBox>().First().Text = "Tablet";
            Click(Localization.Texts.Tr.Pair_AddKey);
            // The code is shown, and focus is on its step (Add key went with the form), not nowhere.
            Assert.NotNull(FindIn<Pairing.QrView>(window));
            Assert.Same(Labelled(Localization.Texts.Tr.Common_Done), Focused());

            // The key cannot be taken out (Windows' prompt refused): back to the form as typed, saying why.
            Click(Localization.Texts.Tr.Common_Cancel);
            Assert.False(closed);
            Assert.Null(FindIn<Pairing.QrView>(window));
            var again = window.GetVisualDescendants().OfType<TextBox>().First();
            Assert.Equal("Tablet", again.Text);
            Assert.Same(again, Focused());
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "refused");

            // Taken out: back to the form likewise, nothing said, the dialog still open.
            letIn.Refuses = false;
            Click(Localization.Texts.Tr.Pair_AddKey);
            Click(Localization.Texts.Tr.Common_Cancel);
            Assert.Equal(["k1"], letIn.Unpaired);
            Assert.False(closed);
            Assert.Null(FindIn<Pairing.QrView>(window));
            Assert.Equal("Tablet", window.GetVisualDescendants().OfType<TextBox>().First().Text);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "refused");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_pairing_code_turns_into_a_confirmation_when_the_device_arrives()
    {
        App.ApplyTheme(Themes.Dark);
        var arrivals = new FakeArrivals();
        var window = Show(Pairing.PairingDialogs.PairDevice([new OfferingLetIn()], null, () => { }, arrivals: arrivals), 560, 760);
        try
        {
            Button Labelled(string text) => window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, text));
            bool Says(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);

            window.GetVisualDescendants().OfType<TextBox>().First().Text = "Tablet";
            var add = Labelled(Localization.Texts.Tr.Pair_AddKey);
            add.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            // The code, and the wait for that pairing's device.
            Assert.NotNull(FindIn<Pairing.QrView>(window));
            Assert.True(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_WaitingForDevice, "Tablet")));
            Assert.Equal("k1", arrivals.WaitingFor);
            // The other device's steps, numbered, and the one line to know about the code.
            Assert.True(Says(Localization.Texts.Tr.Pair_StepOpen));
            Assert.True(Says(Localization.Texts.Tr.Pair_OnlyYourOwn));
            Capture(window, "pair-code-dark");

            // It connects: the code goes, the confirmation and Done stay.
            arrivals.Arrive();
            await Task.Delay(50);
            Settle();
            Assert.Null(FindIn<Pairing.QrView>(window));
            Assert.True(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_Arrived, "Tablet")));
            Assert.Empty(window.GetVisualDescendants().OfType<Button>().Where(b => Equals(b.Content, Localization.Texts.Tr.Common_Cancel)));
            Assert.NotNull(Labelled(Localization.Texts.Tr.Common_Done));
            Capture(window, "pair-arrived-dark");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Away_from_home_fills_in_the_vpn_address_and_on_this_network_the_local_one()
    {
        App.ApplyTheme(Themes.Dark);
        var before = Pairing.PairingDialogs.Networks;
        Pairing.PairingDialogs.Networks = () => [new Transport.LocalNetwork.VirtualNetwork("ZeroTier", "10.147.17.63")];
        var window = Show(Pairing.PairingDialogs.PairDevice([new OfferingLetIn()], null, () => { }), 560, 760);
        try
        {
            RadioButton Choice(string text) => window.GetVisualDescendants().OfType<RadioButton>().Single(r => Equals(r.Content, text));
            TextBox Address() => window.GetVisualDescendants().OfType<TextBox>().Single(t => Avalonia.Automation.AutomationProperties.GetName(t) == Localization.Texts.Tr.Pair_Address);
            bool Says(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);

            // On this network by default, with this network's address.
            Assert.True(Choice(Localization.Texts.Tr.Pair_WhereHere).IsChecked);
            Assert.Equal("192.168.1.20", Address().Text);

            Choice(Localization.Texts.Tr.Pair_WhereAway).IsChecked = true;
            Settle();
            Assert.Equal("10.147.17.63", Address().Text);
            Assert.True(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_WhereVpnNote, "ZeroTier")));
            Capture(window, "pair-away-dark");

            Choice(Localization.Texts.Tr.Pair_WhereHere).IsChecked = true;
            Settle();
            Assert.Equal("192.168.1.20", Address().Text);

            // No VPN: away keeps the address and says what is needed.
            Pairing.PairingDialogs.Networks = () => [];
            var bare = Show(Pairing.PairingDialogs.PairDevice([new OfferingLetIn()], null, () => { }), 560, 760);
            try
            {
                bare.GetVisualDescendants().OfType<RadioButton>().Single(r => Equals(r.Content, Localization.Texts.Tr.Pair_WhereAway)).IsChecked = true;
                Settle();
                Assert.Contains(bare.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Localization.Texts.Tr.Pair_WhereNoVpn);
            }
            finally
            {
                await DoneAsync(bare);
            }
            AssertNoProblems();
        }
        finally
        {
            Pairing.PairingDialogs.Networks = before;
            await DoneAsync(window);
        }
    }

    sealed class FakeArrivals : Pairing.IDeviceArrivals
    {
        readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? WaitingFor { get; private set; }
        public void Arrive() => _arrived.TrySetResult();

        public Task WaitAsync(string pairingId, CancellationToken cancellationToken)
        {
            WaitingFor = pairingId;
            return _arrived.Task.WaitAsync(cancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task A_way_set_up_first_asks_for_its_setup_then_says_where_it_goes_through()
    {
        App.ApplyTheme(Themes.Dark);
        var relay = new SetUpLetIn();
        var window = Show(Pairing.PairingDialogs.PairDevice([relay], null, () => { }), 560, 760);
        try
        {
            void Click(string text)
            {
                window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, text))
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }

            // Not set up: its address and key, not this computer's address and port.
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == relay.SetupExplain);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, Localization.Texts.Tr.Pair_AddKey));
            var boxes = window.GetVisualDescendants().OfType<TextBox>().ToList();
            Assert.Equal('•', boxes[1].PasswordChar);
            (boxes[0].Text, boxes[1].Text) = ("bad", "");
            Click(Localization.Texts.Tr.Common_Save);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Not a relay.");

            (window.GetVisualDescendants().OfType<TextBox>().ToList()[0].Text, window.GetVisualDescendants().OfType<TextBox>().ToList()[1].Text) =
                ("https://relay.example.org", "a-relay-key-of-length");
            Click(Localization.Texts.Tr.Common_Save);

            // Set up: where it goes through, a way to change it, and the device's name alone to fill in.
            Assert.Equal(("https://relay.example.org", "a-relay-key-of-length"), relay.Saved);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Localization.Texts.Fmt(Localization.Texts.Tr.Pair_Through, "relay.example.org"));
            Assert.Single(window.GetVisualDescendants().OfType<TextBox>());
            Click(Localization.Texts.Tr.Pair_SetupChange);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Localization.Texts.Tr.Pair_SetupKeepKey);
            Click(Localization.Texts.Tr.Common_Back);
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, Localization.Texts.Tr.Pair_AddKey));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>A way that is set up before it offers, as a relay is.</summary>
    sealed class SetUpLetIn : Transport.IPairingMethod, Transport.IPairingSetup
    {
        public (string Address, string Key)? Saved { get; private set; }
        public string Kind => "relay";
        public string Name => "Relay";
        public string? Unavailable => null;
        public string Explain => "Through a relay you run.";
        public IReadOnlyList<string> Notes => [];
        public string DefaultHost => "relay.example.org";
        public int DefaultPort => 443;
        public Transport.PairingOffer Offer(string deviceName, string host, int port) => throw new NotSupportedException();
        public IReadOnlyList<Transport.PairedDevice> Devices() => [];
        public void Unpair(string id) { }
        public bool IsSetUp => Saved is not null;
        public string SetupExplain => "A relay is a small server you run.";
        public string AddressLabel => "Relay address";
        public string Address => Saved?.Address ?? "";
        public string KeyLabel => "Relay key";
        public string Through => "relay.example.org";
        public string? Problem => null;

        public string? SetUp(string address, string key)
        {
            if (!address.StartsWith("https://", StringComparison.Ordinal))
                return "Not a relay.";
            Saved = (address, key);
            return null;
        }
    }

    /// <summary>Lets a phone in with a code it makes up, and records what is taken out again.</summary>
    sealed class OfferingLetIn : Transport.IPairingMethod
    {
        public List<string> Unpaired { get; } = [];
        public string Kind => "ssh";
        public string Name => "SSH";
        public string? Unavailable => null;
        public string Explain => "Lets a device run hc connect --session main.";
        public IReadOnlyList<string> Notes => ["Adds one line to ~/.ssh/authorized_keys."];
        public string DefaultHost => "192.168.1.20";
        public int DefaultPort => 22;
        public Transport.PairingOffer Offer(string deviceName, string host, int port) =>
            new("k1", Transport.PairingLink.Write("ssh", "{}"u8.ToArray()), $"Connects to me@{host}.", new bool[21, 21]);
        public IReadOnlyList<Transport.PairedDevice> Devices() => [];
        public bool Refuses { get; set; }

        public void Unpair(string id)
        {
            if (Refuses)
                throw new InvalidOperationException("refused");
            Unpaired.Add(id);
        }
    }

    sealed class FakeLetIn(string name = "SSH", string? unavailable = null) : Transport.IPairingMethod
    {
        public string Kind => "ssh";
        public string Name => name;
        public string? Unavailable => unavailable;
        public string Explain => "Lets a device run hc connect --session main.";
        public IReadOnlyList<string> Notes => ["Adds one line to ~/.ssh/authorized_keys."];
        public string DefaultHost => "192.168.1.20";
        public int DefaultPort => 22;
        public Transport.PairingOffer Offer(string deviceName, string host, int port) => throw new NotSupportedException();
        public IReadOnlyList<Transport.PairedDevice> Devices() => [new("p1", "Pixel 8")];
        public void Unpair(string id) { }
    }

    sealed class FakeJoin : Pairing.IComputerJoining
    {
        public Transport.PairedMachine? Machine => null;
        public IReadOnlyList<Transport.PairedMachine> Machines => [new("desk", "192.168.1.30", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh")];
        public string? Pair(string link) => null;
        public void Switch(string id) { }
        public void Forget(string id) { }
#pragma warning disable CS0067 // never raised: nothing pairs in a view test
        public event Action? Changed;
#pragma warning restore CS0067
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
        public Task<(string? Folder, string? Error)> TemplateFolderAsync() => Task.FromResult<(string?, string?)>((null, "none"));
        public Task<(Fili.Peguwire.Templates.TemplateDocument? Template, string? Error)> ReadTemplateAsync(string name) => Task.FromResult<(Fili.Peguwire.Templates.TemplateDocument?, string?)>((null, "none"));
        public Task<string?> SaveTemplateAsync(Fili.Peguwire.Templates.TemplateDocument template) => Task.FromResult<string?>("none");
        public Task<string?> SendAsync(string address, string line) => Task.FromResult<string?>(null);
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
        public double? FontSize { get; set; }
        public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public void Focus() { }
        public Task<bool> CopyAsync(bool oneLine = false) => Task.FromResult(false);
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
