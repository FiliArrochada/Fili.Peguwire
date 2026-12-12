using System.Buffers;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Logging;
using Avalonia.LogicalTree;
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
using static Fili.Peguwire.Localization.Texts;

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
    readonly Pasture.FlockStore _flock;
    readonly MainViewModel _vm;
    readonly MachineRegistry _computers;
    readonly SettingsStore _settings;
    readonly ProblemSink _problems = new();

    public ViewTests()
    {
        var ui = new InlineDispatcher();
        var settings = _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _terminals = new TerminalListViewModel(ui);
        var store = _store = new WorkspaceStore(new MemoryDocuments(), ui);
        var connection = new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui);
        _flock = new Pasture.FlockStore(new MemoryDocuments(), ui, TimeProvider.System, actions: _actions);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor, connection, _terminals, store,
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions, _flock);
        _vm = new MainViewModel(_computers = new MachineRegistry(machine), settings, ui, () => new BlankView(), NullLoggerFactory.Instance,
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

    /// <summary>
    /// Saves <paramref name="control"/> alone as drawn (a popup's content: its host roots its own tree, which a
    /// window's frame does not show faithfully), when <c>PEGUWIRE_CAPTURE</c> is set.
    /// </summary>
    static void CaptureControl(Control control, string name)
    {
        if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE") is not { Length: > 0 } dir)
            return;
        Directory.CreateDirectory(dir);
        Settle();
        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(control.Bounds.Width)), Math.Max(1, (int)Math.Ceiling(control.Bounds.Height)));
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
        bitmap.Render(control);
        bitmap.Save(Path.Combine(dir, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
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

    /// <summary>
    /// The companion's panel (design 29, 16 Â§ 3c): its button only where a head turned it on, the panel docked at
    /// the right (a drawer when narrow), every part built in each theme and named for a screen reader.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_companion_panel_opens_beside_the_panes_or_as_a_drawer_and_names_everything(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        try
        {
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompanionButton");
            Assert.False(button.IsVisible); // no companion: no button
            var book = new Companion.Proposals.ProposalBook();
            _vm.UseProposals(book, new Companion.Proposals.ConsentGate(book));
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions
                {
                    StoreFolder = Path.Combine(_dir, "companion"),
                    ClaudeFound = () => true, // its self-test button shows, and is checked for a name with the rest
                    ClaudeSelfTest = _ => Task.FromResult(false),
                },
                _computers, new InlineDispatcher(), _settings, book, NullLogger.Instance);
            Settle();
            Assert.True(button.IsVisible);

            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(companion.IsOpen);
            var pane = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "CompanionPane");
            Assert.True(pane.IsVisible);
            var view = pane.GetVisualDescendants().OfType<Companion.CompanionView>().Single();
            await companion.AskQuestionAsync(Companion.Br5Question.NeedsMe);
            companion.NoteDraft = "the relay key rotates on Fridays";
            companion.SaveNote();
            foreach (var expander in view.GetVisualDescendants().OfType<Expander>())
                expander.IsExpanded = true;
            Settle();
            Capture(window, $"companion-{theme}");

            AutomationControlType[] needWords = [AutomationControlType.Button, AutomationControlType.Image, AutomationControlType.Edit,
                AutomationControlType.ComboBox, AutomationControlType.CheckBox, AutomationControlType.List];
            var nameless = Spoken(view).Where(s => needWords.Contains(s.Peer.GetAutomationControlType()) && s.Peer.IsControlElement()
                                                   && !s.Peer.IsOffscreen() && string.IsNullOrWhiteSpace(s.Peer.GetName()))
                .Select(s => s.Line.Trim()).ToList();
            Assert.True(nameless.Count == 0, string.Join(Environment.NewLine, nameless));
            Assert.True(view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "TestClaudeButton").IsEffectivelyVisible);
            Assert.Contains(Spoken(view), s => s.Line.Contains(Tr.Companion_NobodyWaits, StringComparison.Ordinal));

            // Narrow: the same panel as a drawer over a scrim, the docked one hidden.
            window.Width = 700;
            Settle();
            Assert.False(pane.IsVisible);
            Assert.True(window.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "CompanionLayer").IsVisible);
            Capture(window, $"companion-drawer-{theme}");
            companion.Toggle();
            Settle();
            Assert.False(window.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "CompanionLayer").IsVisible);
            AssertNoProblems();
        }
        finally
        {
            _vm.Companion = null;
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// The stop works wherever the person is (FR-17): with a dialog open in a window of its own, as on the
    /// desktop, its chord there stops the companion and withdraws every pending proposal.
    /// </summary>
    [AvaloniaFact]
    public async Task The_companion_s_stop_chord_works_inside_an_open_dialog_window()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        Window? dialog = null;
        try
        {
            main.Dialogs = new WindowDialogHost(window);
            var book = new Companion.Proposals.ProposalBook(); // the companion's own, as the app's runner holds it
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir, "companion") },
                _computers, new InlineDispatcher(), _settings, book, NullLogger.Instance);
            Assert.NotNull(book.Add(new Companion.Proposals.AnswerPlan { Computer = "core-a", Address = "t2", Started = 1, Seq = 1, Agent = "claude", Text = "yes" }));

            _vm.OpenSettingsCommand.Execute(null);
            Settle();
            dialog = window.OwnedWindows.Single();
            dialog.KeyPressQwerty(PhysicalKey.Period, RawInputModifiers.Control | RawInputModifiers.Shift);
            Settle();

            Assert.Empty(book.Pending);
            Assert.Equal(Tr.Companion_Stopped, companion.Lines[^1].Text);
            AssertNoProblems();
        }
        finally
        {
            dialog?.Close();
            _vm.Companion = null;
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
    public void A_proposed_new_terminal_shows_the_task_whole_and_Enter_does_not_start_it()
    {
        // Design 29 (D36): only the Start button confirms a companion's plan; Enter in the dialog must not.
        App.ApplyTheme(Themes.Dark);
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false)], computer: "local");
        var window = Show(new NewTerminalView { DataContext = dialog }, 560, 640);
        try
        {
            var start = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "StartButton");
            var proposal = window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "Proposal");
            Assert.True(start.IsDefault); // the person's own dialog starts on Enter
            Assert.False(proposal.IsVisible);

            dialog.Propose(new ProposedStart("local", @"D:\work", "claude \"fix the test\"", "claude", "fix the test", _ => null, () => { }));
            Settle();

            Assert.False(start.IsDefault);
            Assert.True(proposal.IsVisible);
            Assert.Equal("fix the test", window.GetVisualDescendants().OfType<SelectableTextBlock>().Single(t => t.Name == "ProposalTask").Text);
            AssertNoProblems();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_agent_chosen_stays_chosen_and_shown_when_the_computer_answers_again()
    {
        // The list of agents is replaced each time the computer answers; its ComboBox writes null into the
        // choice first, which once broke every binding on the chosen agent.
        App.ApplyTheme(Themes.Dark);
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false)], computer: "local") { IsAgent = true };
        var window = Show(new NewTerminalView { DataContext = dialog }, 560, 760);
        try
        {
            var agents = window.GetVisualDescendants().OfType<ComboBox>().Single(c => ReferenceEquals(c.ItemsSource, dialog.Agents));
            dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "kimi");
            Settle();
            // Avalonia logs a broken binding only as a warning, which AssertNoProblems does not see: count the nulls.
            var nulls = 0;
            dialog.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(dialog.Agent) && dialog.Agent is null) nulls++; };

            dialog.SetAgents(new HashSet<string> { "kimi" }, windows: true);
            Settle();
            dialog.SetAgents(new HashSet<string> { "kimi" }, windows: true);   // an equal answer: an equal choice
            Settle();

            Assert.Equal(0, nulls);
            Assert.Equal("kimi", dialog.Agent.Template.Row.Agent);
            Assert.Equal(dialog.Agent, agents.SelectedItem);   // shown, not left empty
            Assert.False(dialog.AgentTakesTask);
            AssertNoProblems();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void An_agent_from_its_template_shows_the_line_it_runs_word_for_word()
    {
        // Design 33 §4.2: the line its computer's shell runs is shown before Start, and a task file is said.
        App.ApplyTheme(Themes.Dark);
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false)], computer: "local") { IsAgent = true, Folder = @"D:\work" };
        var window = Show(new NewTerminalView { DataContext = dialog }, 560, 760);
        try
        {
            var section = window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "AgentSection");
            var line = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "AgentLine");
            Assert.True(section.IsVisible);

            dialog.SetAgents(new HashSet<string> { "claude", "copilot" }, windows: true);
            dialog.Agent = dialog.Agents.Single(a => a.Template.Row.Agent == "copilot");
            dialog.AgentOptions = "--model gpt-6";
            dialog.AgentTask = "Fix the build; then run the tests & report.";
            Settle();

            Assert.Equal("copilot --model gpt-6 -i \"Fix the build; then run the tests & report.\"", line.Text);
            Assert.True(line.IsEffectivelyVisible);
            AssertNoProblems();
            Capture(window, "new-terminal-agent");

            dialog.AgentTask = "100% of them";
            Settle();
            Assert.Contains(".peguwire/task-", dialog.AgentFileNote);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == dialog.AgentFileNote && t.IsEffectivelyVisible);
            AssertNoProblems();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_controls_answer_to_a_query_goes_as_a_reply_never_as_typing()
    {
        // ADR-0005: an engine reply sent as typed input would count as the person's activity (and mark
        // the terminal read). The published control tells them apart since 2026.3.8 (ADR-0004).
        var view = new DevolutionsTerminalView();
        var typed = new List<byte[]>();
        var replied = new List<byte[]>();
        view.Typed += b => typed.Add(b.ToArray());
        view.Replied += b => replied.Add(b.ToArray());
        var window = new Window { Width = 400, Height = 200, Content = view.Control };
        window.Show();
        await view.StartAsync(40, 5, CancellationToken.None);

        await view.FeedAsync(new ReadOnlySequence<byte>("\u001b[6n"u8.ToArray()), CancellationToken.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(typed);
        Assert.Equal("\u001b[1;1R", System.Text.Encoding.ASCII.GetString(replied.SelectMany(b => b).ToArray()));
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
    public async Task The_sidebar_folds_are_kept_on_this_device_and_come_back_at_the_next_start()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        // As an earlier run left them: both folded.
        _vm.SaveSidebarFolds(treeFolded: true, agentsFolded: true);
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var treeFold = view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("TreeFold")!;
            var agentsFold = view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("AgentsFold")!;

            // Both come back folded, and putting the first back saved nothing over the second.
            Assert.True(treeFold.IsChecked == true && agentsFold.IsChecked == true);
            Assert.False(view.FindControl<Panel>("TreeHost")!.IsVisible);
            Assert.False(view.FindControl<ScrollViewer>("AgentsScroll")!.IsVisible);
            Assert.True(_settings.Current.SidebarTreeFolded == true && _settings.Current.SidebarAgentsFolded == true);

            // Opening one keeps that, and only that.
            treeFold.IsChecked = false;
            Settle();
            Assert.True(_settings.Current.SidebarTreeFolded is null && _settings.Current.SidebarAgentsFolded == true);
            agentsFold.IsChecked = false;
            Settle();
            Assert.True(_settings.Current.SidebarTreeFolded is null && _settings.Current.SidebarAgentsFolded is null);
            AssertNoProblems();
        }
        finally
        {
            _vm.SaveSidebarFolds(false, false);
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

    /// <summary>Archived sessions for the Agents window: enough of each to be shown, and some too few or not reported.</summary>
    static IReadOnlyList<Fili.Peguwire.Sessions.ArchivedEntry> CompareEntries(DateTimeOffset now)
    {
        var end = now.AddDays(-2).ToUnixTimeMilliseconds();
        Fili.Peguwire.Agents.HistoryEntry S(string agent, string session, int turns, long ctx, string project, string model, double? cost = null, long? active = null,
            string? origin = null, string? from = null, long? lastCtx = null, long? baseCtx = null) => new()
        {
            Agent = agent, Session = session, Turns = turns, Start = end - 3_600_000, End = end, CtxSum = ctx * turns, CtxTurns = turns, Project = project,
            Models = new() { [model] = turns }, Cost = cost, Active = active ?? turns * 40_000L, Compactions = turns / 20, Origin = origin, From = from,
            LastCtx = lastCtx, BaseCtx = baseCtx,
        };
        var all = new List<Fili.Peguwire.Agents.HistoryEntry>();
        for (var i = 0; i < 8; i++)
        {
            all.Add(S("claude", $"c{i}", 20 + 3 * i, 60_000 + 4_000 * i, i % 2 == 0 ? "p-api" : "p-web", i < 6 ? "opus" : "sonnet", cost: 1.2 + i * 0.3,
                lastCtx: 90_000 + 5_000 * i));
            all.Add(S("claude", $"f{i}", 6 + i, 28_000 + 1_000 * i, "p-api", "opus", cost: 0.3, origin: "handoff", from: $"claude:c{i}", baseCtx: 14_000 + 500 * i));
            all.Add(S("codex", $"x{i}", 12 + i, 70_000 + 2_000 * i, "p-web", "gpt-5.5"));
        }
        all.AddRange(Enumerable.Range(0, 3).Select(i => S("gemini", $"g{i}", 9, 40_000, "p-api", "gemini-3-pro")));
        return [.. all.Select(e => new Fili.Peguwire.Sessions.ArchivedEntry("core-1", e))];
    }

    /// <summary>Advice shown on this device, against <see cref="CompareEntries"/>' sessions: fresh starts taken and not, stuck turns, a shared tree.</summary>
    static IReadOnlyList<(string, Fili.Peguwire.Sessions.AdviceEntry)> AdviceEntries(DateTimeOffset now)
    {
        var at = now.AddDays(-2).AddHours(-2).ToUnixTimeMilliseconds();
        Fili.Peguwire.Sessions.AdviceEntry A(string advice, string session, int turns, string? acted = null, int minutes = 3) => new()
        {
            Advice = advice, At = at, Agent = "claude", Session = session,
            Facts = new Fili.Peguwire.Sessions.AdviceFacts { Context = 55, Turns = turns, Cost = 0.4, SameFails = advice == "stuck" ? 3 : 0 },
            Acted = acted, ActedAt = acted is null ? null : at + 60_000,
            Cleared = "turnEnded", ClearedAt = at + minutes * 60_000L,
            After = new Dictionary<string, long> { ["turnEnded"] = at + minutes * 60_000L },
        };
        var all = new List<(string, Fili.Peguwire.Sessions.AdviceEntry)>();
        for (var i = 0; i < 8; i++)
        {
            all.Add(("core-1", A("fresh", $"c{i}", 10 + i, acted: i < 6 ? "startedFresh" : null, minutes: 2 + i)));
            all.Add(("core-1", A("stuck", $"c{i}", 5 + i, minutes: 1 + i)));
        }
        all.Add(("core-1", A("sharedTree", "x1", 4, acted: "opened")));
        return all;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_agents_window_shows_measured_numbers_an_x_where_none_were_reported_and_sorts_by_a_heading(string theme)
    {
        App.ApplyTheme(theme);
        var now = DateTimeOffset.UtcNow;
        var compare = new Fili.Peguwire.Sessions.CompareViewModel(CompareEntries(now), [("core-1", "This computer")],
            new Dictionary<string, string> { ["core-1/p-api"] = "api" }, null, now, AdviceEntries(now));
        var view = new Fili.Peguwire.Sessions.CompareView { DataContext = compare };
        var window = Show(view, 1100, 640);
        try
        {
            AssertNoProblems();
            Capture(window, $"compare-fresh-{theme}");
            compare.Tab = (int)Fili.Peguwire.Sessions.CompareViewModel.Tabs.Agents;
            Settle();
            AssertNoProblems();
            Capture(window, $"compare-agents-{theme}");

            // Gemini says no cost: an X, heard as "Not reported", never 0.
            var marks = view.GetVisualDescendants().OfType<PathIcon>().Where(p => AutomationProperties.GetName(p) == "Not reported").ToList();
            Assert.NotEmpty(marks);
            // Three Gemini sessions are too few for a value.
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "too few (3)");
            // Each agent's name has its dot, in its own colour; the dots are drawn only, never heard.
            var dots = view.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Where(e => e.Classes.Contains("agentDot")).ToList();
            Assert.Equal(3, dots.Count);
            Assert.Equal(3, dots.Select(d => ((Avalonia.Media.ISolidColorBrush)d.Fill!).Color).Distinct().Count());
            Assert.All(dots, d => Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(d)));
            // Every value is drawn in a colour: none left without one (an explicit null hides the text).
            Assert.All(view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("cell")), t => Assert.NotNull(t.Foreground));
            // A value is heard in full.
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => AutomationProperties.GetName(t) is { } n && n.StartsWith("Median ") && n.EndsWith("from 8 sessions"));

            // A heading sorts its column: turns per session, longest first on the second click.
            var turns = view.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b)?.StartsWith("Turns per session.") == true);
            turns.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            view.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b)?.StartsWith("Turns per session.") == true)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Equal(["claude", "codex", "gemini"], compare.Table.Rows.Select(r => r.Cells[0].Text));

            compare.Tab = (int)Fili.Peguwire.Sessions.CompareViewModel.Tabs.Projects;
            Settle();
            AssertNoProblems();
            Capture(window, $"compare-projects-{theme}");
            // Each project can be renamed; the one named on this device is shown by its name.
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => AutomationProperties.GetName(b) == "Rename api");

            // The advice this device showed (design 28 §4), acted on and not, and that the two are not comparable.
            compare.Tab = (int)Fili.Peguwire.Sessions.CompareViewModel.Tabs.Advice;
            Settle();
            AssertNoProblems();
            Capture(window, $"compare-advice-{theme}");
            Assert.Equal(["Start fresh", "Start fresh", "May be stuck", "Shared working tree"], compare.Table.Rows.Select(r => r.Cells[0].Text));
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.StartsWith("Acted on and not acted on are not comparable groups") == true);
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_dialogs_build_in_every_theme(string theme)
    {
        App.ApplyTheme(theme);
        // With a log, as on a desktop: its section builds too (nothing is written: the file is never opened).
        var settings = new SettingsViewModel(new AppSettings { Connections = [new("vm", "ssh vm hc connect")] }, _ => { }, mac: false)
        {
            Log = new Fili.Peguwire.Common.RunLog(Path.Combine(Path.GetTempPath(), "peguwire-view-test.log"), detailed: false),
            Diagnostics = () => "",
        };
        var newTerminal = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false), new("vm", "vm", false)], computer: "local");
        // A saved template chosen: the Agent section, its note and the template buttons show.
        var reviewer = new Fili.Peguwire.Templates.SavedTemplate
        {
            Id = "r1", Name = "Reviewer", Description = "Reviews a diff, read-only", Agent = "claude", Options = "--model opus",
            Instructions = "Read only; don't edit files.\nReport findings, most serious first.",
        };
        newTerminal.SetAgents(null, windows: false);
        newTerminal.SetSavedTemplates([reviewer], select: "r1");
        var editor = new Fili.Peguwire.Templates.TemplateEditorViewModel(_ => Task.FromResult(true), _ => Task.FromResult(true), [reviewer], reviewer);

        var windows = new List<Window>();
        try
        {
            windows.Add(Show(new SettingsView { DataContext = settings }, 720, 640));
            windows.Add(Show(new NewTerminalView { DataContext = newTerminal }, 560, 640));
            windows.Add(Show(new AboutView("1.0.0", () => { }), 720, 640));
            windows.Add(Show(new Fili.Peguwire.Templates.TemplateEditorView { DataContext = editor }, 600, 760));
            AssertNoProblems();
            // The editor shows the template's agent, and the dialog its saved template, chosen.
            var agentChoice = windows[3].GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "AgentChoice");
            Assert.Equal("claude", Assert.IsType<Fili.Peguwire.NewTerminal.AgentTemplate>(agentChoice.SelectedItem).Row.Agent);
            var templateChoice = windows[1].GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "SavedTemplateChoice");
            Assert.True(templateChoice.IsEffectivelyVisible);
            Assert.Equal("Reviewer", Assert.IsType<Fili.Peguwire.NewTerminal.SavedTemplateChoice>(templateChoice.SelectedItem).Label);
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
    [InlineData(1120, Themes.Dark)]
    [InlineData(390, Themes.HighContrast)]
    public async Task Cutaway_anchors_live_agents_to_rooms_and_never_opens_their_cached_sessions(int width, string theme)
    {
        App.ApplyTheme(theme);
        var ui = new InlineDispatcher();
        await using var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var active = new ActiveConnection(new ConnectionProfile("East Farm", "ssh box hc connect"));
        var east = new Machine(Machine.ProfileKey("East Farm"), active, supervisor,
            new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, ui, active),
            new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions) { KnownCoreId = "east" };
        var west = _computers.Primary;
        west.KnownCoreId = "west";
        var vm = new MainViewModel(new MachineRegistry(west, east), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        var eastLive = true;
        vm.EnableValley(new Pasture.ValleyState(m => m == west || eastLive, demo: true, cutaway: true));
        foreach (var machine in new[] { west, east })
            await machine.Store.UpdateAsync(d => d.AddWorkspace("green", "Greenhouse", "tab").WithTab("green", "tab", t => t.WithPane(0, "t1")));
        await east.Store.UpdateAsync(d => d.AddWorkspace("shop", "Workshop", "tab").WithTab("shop", "tab", t => t.WithPane(0, "t2")));
        Terminal Agent(string address, string name, string room, string kind, string message) =>
            T(address, status: "blocked") with
            {
                Name = name,
                Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = room },
                Status = new TerminalStatus { State = "blocked", Kind = kind, Message = message },
            };
        var birch = Agent("t1", "Birch", "green", "question", Pasture.ValleyStudySample.Question);
        var ash = Agent("t2", "Ash", "shop", "permission", Pasture.ValleyStudySample.Permission);
        west.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = birch });
        void Report(Terminal report) => east.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = birch, ["t2"] = report });
        Report(ash);
        var sidebarWasHidden = vm.SidebarHidden;
        vm.SaveSidebarHidden(true);
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, width, 700);
        try
        {
            var cutaway = window.GetVisualDescendants().OfType<Pasture.ValleyCutawayView>().Single();
            Button AgentAt(string name, string room) => cutaway.GetVisualDescendants().OfType<Button>().Single(b =>
                (AutomationProperties.GetName(b) ?? "").StartsWith(name, StringComparison.Ordinal) &&
                (AutomationProperties.GetName(b) ?? "").Contains(room, StringComparison.Ordinal));
            Button CardAction(string label) => cutaway.PreviewContent!.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, label));
            void Click(Button button)
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                Settle();
            }
            var marker = AgentAt("Birch", "East Farm / Greenhouse");
            var permission = AgentAt("Ash", "East Farm / Workshop");
            Assert.Contains(Tr.Pasture_StudyQuestion, AutomationProperties.GetItemStatus(marker));
            Assert.Contains(Tr.Pasture_StudyPermission, AutomationProperties.GetItemStatus(permission));
            if (theme == Themes.Dark)
            {
                Assert.Contains(marker.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == $"? {Tr.Pasture_CutawayQuestion}");
                Assert.Contains(permission.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == $"! {Tr.Pasture_CutawayPermission}");
                Assert.Contains(cutaway.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "SSH" && t.IsEffectivelyVisible);
            }
            // The companion is the shepherd by this computer's house, and only there; it opens and closes its panel.
            Button[] Shepherds() => cutaway.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "CompanionShepherd" && b.IsEffectivelyVisible).ToArray();
            Assert.Empty(Shepherds());
            var companion = vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir, "companion") },
                new MachineRegistry(west, east), ui, _settings, new Companion.Proposals.ProposalBook(), NullLogger.Instance);
            Settle();
            var shepherd = Assert.Single(Shepherds());
            Assert.Equal(Tr.Companion_Title, AutomationProperties.GetName(shepherd));
            Assert.True(shepherd.TranslatePoint(default, cutaway)!.Value.X < cutaway.Bounds.Width / 2 || width < 780); // this computer's side
            Control CompanionShown() => window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == (width < 780 ? "CompanionLayer" : "CompanionPane"));
            Click(shepherd);
            Assert.True(companion.IsOpen);
            Assert.True(CompanionShown().IsVisible);
            Click(shepherd);
            Assert.False(companion.IsOpen);
            Assert.False(CompanionShown().IsVisible);
            Capture(window, $"pasture-native-cutaway-{width}-{theme}");
            Click(marker);
            Assert.Contains(cutaway.PreviewContent!.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == Pasture.ValleyStudySample.Question);
            Click(CardAction(Tr.Pasture_OpenTerminal));
            Assert.False(vm.ShowsPasture);
            Assert.Same(east.Terminals.Find("t1"), vm.FocusedTerminal);
            vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.True(marker.IsFocused);
            Click(permission);
            Click(CardAction(Tr.Pasture_StudyRead));
            Assert.False(cutaway.IsEffectivelyVisible);
            Assert.Contains(window.GetVisualDescendants().OfType<SelectableTextBlock>(), t => t.IsEffectivelyVisible && t.Text == Pasture.ValleyStudySample.Request);
            var back = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, Tr.Common_Back));
            Click(back);
            Assert.True(cutaway.IsEffectivelyVisible);
            var lateOpen = CardAction(Tr.Pasture_OpenTerminal);
            var land = (Control)cutaway.GetVisualDescendants().OfType<ScrollViewer>().First().Content!;
            var liveRoomPosition = permission.TranslatePoint(default, land);
            eastLive = false;
            Click(lateOpen);
            Assert.True(vm.ShowsPasture);
            Report(ash with { Status = new TerminalStatus { State = "working" } });
            Settle();
            Assert.Same(permission, AgentAt("Ash", "East Farm / Workshop"));
            Assert.Equal(liveRoomPosition, permission.TranslatePoint(default, land));
            Assert.Contains(cutaway.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && Equals(b.Content, Tr.Main_Reconnect));
            Assert.Contains(Tr.Pasture_StudyPermission, AutomationProperties.GetItemStatus(permission));
            Click(permission);
            Assert.False(CardAction(Tr.Pasture_OpenTerminal).IsVisible);
            Assert.Contains(cutaway.PreviewContent!.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text?.Contains(Tr.Pasture_StudyPermission) == true);
            cutaway.DismissPreview();
            Settle();
            Capture(window, $"pasture-native-cutaway-fog-{width}-{theme}");
            Click(permission);
            window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single().Inbox();
            Settle();
            Assert.Null(cutaway.PreviewContent);
        }
        finally
        {
            window.Close();
            vm.Companion = null;
            vm.SaveSidebarHidden(sidebarWasHidden);
            await vm.CloseAsync();
            App.ApplyTheme(Themes.Dark);
        }
    }

    [AvaloniaTheory]
    [InlineData(390, Themes.Dark, 0)]
    [InlineData(1120, Themes.Dark, 0)]
    [InlineData(390, Themes.Dark, 1)]
    [InlineData(1120, Themes.HighContrast, 1)]
    [InlineData(1120, Themes.Dark, 2)]
    public async Task Valley_research_keeps_reading_context_and_opens_only_the_intended_live_session(int width, string theme, int layout)
    {
        App.ApplyTheme(theme);
        var ui = new InlineDispatcher();
        await using var awaySupervisor = new ConnectionSupervisor(new HerdrOptions());
        var active = new ActiveConnection(new ConnectionProfile("East Farm", "ssh box hc connect"));
        var away = new Machine(Machine.ProfileKey("East Farm"), active, awaySupervisor,
            new ConnectionViewModel(awaySupervisor, Options.Create(new HerdrOptions()), _settings, ui, active),
            new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions) { KnownCoreId = "east-core" };
        var here = _computers.Primary;
        here.KnownCoreId = "west-core";
        var vm = new MainViewModel(new MachineRegistry(here, away), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        var eastLive = true;
        var state = new Pasture.ValleyState(m => m == here || eastLive, demo: true, research: true);
        vm.EnableValley(state);
        var labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "garden" };
        foreach (var machine in new[] { here, away })
            await machine.Store.UpdateAsync(d => d.AddWorkspace("garden", "Garden", "tab").WithTab("garden", "tab", t => t.WithPane(0, "t1")));
        Terminal Agent(string address, string name, string kind, string message) =>
            T(address, status: "blocked") with
            {
                Name = name, Labels = labels, Status = new TerminalStatus { State = "blocked", Kind = kind, Message = message },
            };
        var question = Agent("t1", "Birch", "question", Pasture.ValleyStudySample.Question);
        var permission = Agent("t2", "Ash", "permission", Pasture.ValleyStudySample.Permission) with { CreatedMs = 1 };
        void ReportWest(bool newRequest) => here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = Agent("t1", "Birch", "question", "This is the other Birch."),
            ["t3"] = newRequest ? Agent("t3", "Fern", "question", "Which schema should I use?") : T("t3", status: "working"),
        });
        void ReportEast(Terminal ash) => away.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = question, ["t2"] = ash });
        ReportWest(false);
        ReportEast(permission);
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, width, 720);
        try
        {
            var study = window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single();
            var map = study.GetVisualDescendants().OfType<Pasture.ValleyView>().Single();
            IEnumerable<T> Controls<T>() where T : Control => study.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);
            Button Button(string label) => Controls<Button>().First(b => Equals(b.Content, label));
            Button Named(string label, string text) => Controls<Button>().Single(b =>
                (AutomationProperties.GetName(b) ?? "").StartsWith(label, StringComparison.Ordinal) &&
                (AutomationProperties.GetName(b) ?? "").Contains(text, StringComparison.Ordinal));
            ComboBox Picker(string name) => Controls<ComboBox>().Single(c => AutomationProperties.GetName(c) == name);
            void Click(Button b)
            {
                b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                window.UpdateLayout();
                Settle();
            }
            void Back() => Click(Button(Tr.Common_Back));
            var research = state.Research!;
            var eastQuestion = research.Sessions.Single(s => s.Key.Machine == away && s.Key.Address == "t1");
            Assert.Equal(2, research.Sessions.Count(s => s.Name == "Birch" && s.Key.Address == "t1"));
            Assert.Single(research.Sessions, s => s.Matches("east garden t1"));
            Picker(Tr.Pasture_Valley).SelectedIndex = layout;
            window.UpdateLayout();
            Settle();
            ScrollViewer? mapScroll = null;
            Vector camera = default;
            if (layout == 2)
            {
                Controls<TextBox>().Single(t => AutomationProperties.GetName(t) == Tr.Pasture_StudyFind).Text = "east garden";
                Settle();
                Click(Named(Tr.Pasture_StudyInspect, "Birch"));
            }
            else
            {
                Picker(Tr.Pasture_StudyOverlay).SelectedIndex = 1;
                Picker(Tr.Pasture_StudyZoom).SelectedIndex = 1;
                mapScroll = map.GetVisualDescendants().OfType<ScrollViewer>().First();
                window.UpdateLayout();
                mapScroll.Offset = new Vector(28, 80);
                Settle();
                camera = mapScroll.Offset;
                Click(Named("Birch", "East Farm"));
            }
            Assert.Contains(Controls<SelectableTextBlock>(), t => t.Text == Pasture.ValleyStudySample.Question);
            var questionOpen = Controls<Button>().Single(b => Equals(b.Content, Tr.Pasture_OpenTerminal) && !map.IsVisualAncestorOf(b));
            Assert.True(questionOpen.IsFocused);
            if (layout == 0 && width == 390)
            {
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Settle();
            }
            else
                Click(questionOpen);
            Assert.False(vm.ShowsPasture);
            Assert.Same(away.Terminals.Find("t1"), vm.FocusedTerminal);
            vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.Contains(Controls<SelectableTextBlock>(), t => t.Text == Pasture.ValleyStudySample.Question);
            Back();
            if (layout != 2)
            {
                Assert.Equal(1, Picker(Tr.Pasture_StudyOverlay).SelectedIndex);
                Assert.Equal(1, Picker(Tr.Pasture_StudyZoom).SelectedIndex);
                Assert.Equal(camera, mapScroll!.Offset);
                Click(Named("Ash", "East Farm"));
                if (layout == 1 || width == 390)
                    Click(Button(Tr.Pasture_StudyRead));
            }
            else
            {
                Assert.Equal("east garden", Controls<TextBox>().Single(t => AutomationProperties.GetName(t) == Tr.Pasture_StudyFind).Text);
                Click(Named(Tr.Pasture_StudyInspect, "Ash"));
            }

            var prose = Controls<SelectableTextBlock>().Single(t => t.Text == Pasture.ValleyStudySample.Request);
            var diff = Controls<SelectableTextBlock>().Single(t => t.Text?.StartsWith("diff --git", StringComparison.Ordinal) == true);
            Assert.True(prose.Text!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length >= 500);
            Assert.True(diff.Text!.Split('\n').Length >= 200);
            Assert.Equal(8, diff.Text.Split('\n').Count(line => line.StartsWith("diff --git", StringComparison.Ordinal)));
            Assert.Equal(layout == 0 && width >= 720, map.IsEffectivelyVisible);
            var reading = Controls<ScrollViewer>().Single(s => AutomationProperties.GetName(s) == Tr.Pasture_StudyInspect);
            var diffScroll = diff.GetVisualAncestors().OfType<ScrollViewer>().First();
            Assert.True(diffScroll.Extent.Width > diffScroll.Viewport.Width);
            diffScroll.Offset = new Vector(100, 0);
            Assert.True(diffScroll.Offset.X > 0);
            reading.Offset = new Vector(0, 160);
            Settle();
            var offset = reading.Offset;
            Assert.True(offset.Y > 0);
            Capture(window, $"pasture-study-{layout}-{width}-{theme}");
            ReportWest(true);
            Settle();
            Assert.Same(prose, Controls<SelectableTextBlock>().Single(t => t.Text == Pasture.ValleyStudySample.Request));
            Assert.Equal(offset, reading.Offset);
            Assert.True(Button(Fmt(Tr.Pasture_StudyInbox, 4)).IsEffectivelyVisible);

            var pinnedOpen = Controls<Button>().Single(b => Equals(b.Content, Tr.Pasture_OpenTerminal) &&
                !map.IsVisualAncestorOf(b) && string.IsNullOrEmpty(AutomationProperties.GetName(b)));
            Click(pinnedOpen);
            Assert.False(vm.ShowsPasture);
            Assert.Same(away.Terminals.Find("t2"), vm.FocusedTerminal);
            vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.Equal(offset, reading.Offset);
            eastLive = false;
            Click(pinnedOpen);
            Assert.True(vm.ShowsPasture);
            ReportEast(T("t2", status: "working") with { Name = "Ash", Labels = labels });
            Settle();
            var stale = research.Sessions.Single(s => s.Key.Machine == away && s.Key.Address == "t2");
            Assert.False(stale.Live);
            Assert.Null(stale.Target);
            Assert.Equal(Pasture.ValleyActivity.Permission, stale.Activity);
            Assert.False(pinnedOpen.IsEnabled);
            Assert.Contains(Controls<TextBlock>(), t => t.Text?.Contains(Pasture.ValleyStudyView.Connection(stale), StringComparison.Ordinal) == true);
            Assert.True(Button(Fmt(Tr.Pasture_StudyInbox, 2)).IsEffectivelyVisible);
            eastLive = true;
            ReportEast(permission with { CreatedMs = 2 });
            Settle();
            Assert.Null(research.Find(stale.Key));
            Assert.False(pinnedOpen.IsEnabled);
            away.KnownCoreId = "replacement-core";
            ReportEast(permission with { CreatedMs = 2 });
            Settle();
            Assert.Null(research.Find(eastQuestion.Key));
            Assert.False(pinnedOpen.IsEnabled);
            Assert.True(vm.ShowsPasture);
            if (layout == 1)
            {
                Click(Button(Fmt(Tr.Pasture_StudyInbox, 4)));
                Click(Named(Tr.Pasture_StudyInspect, "Fern"));
                Assert.Contains(Controls<SelectableTextBlock>(), t => t.Text == "Which schema should I use?");
                if (width >= 720)
                    Click(Named(Tr.Pasture_StudyInspect, "Ash"));
                else
                {
                    Back();
                    Click(Named(Tr.Pasture_StudyInspect, "Ash"));
                }
                Assert.Contains(Controls<SelectableTextBlock>(), t => t.Text == Pasture.ValleyStudySample.Request);
            }
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
            App.ApplyTheme(Themes.Dark);
        }
    }

    [AvaloniaTheory]
    [InlineData(390, Themes.Dark)]
    [InlineData(980, Themes.Dark)]
    [InlineData(980, Themes.HighContrast)]
    public async Task Valley_opens_the_other_farms_waiting_terminal_but_never_a_stale_one(int width, string theme)
    {
        App.ApplyTheme(theme);
        var oldMotion = Icons.PixelMotion.Enabled;
        Icons.PixelMotion.Enabled = false;
        var ui = new InlineDispatcher();
        await using var awaySupervisor = new ConnectionSupervisor(new HerdrOptions());
        var active = new ActiveConnection(new ConnectionProfile("East Farm", "ssh box hc connect"));
        var away = new Machine(Machine.ProfileKey("East Farm"), active, awaySupervisor,
            new ConnectionViewModel(awaySupervisor, Options.Create(new HerdrOptions()), _settings, ui, active),
            new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
        var here = _computers.Primary;
        var vm = new MainViewModel(new MachineRegistry(here, away), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        var awayFresh = false;
        var state = new Pasture.ValleyState(m => m == here || awayFresh, demo: true);
        vm.EnableValley(state);
        const string garden = "garden";
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = garden };
        await here.Store.UpdateAsync(d => d.AddWorkspace(garden, "Garden", "tab").WithTab(garden, "tab", t => t.WithPane(0, "local")));
        await away.Store.UpdateAsync(d => d.AddWorkspace(garden, "Garden", "tab").WithTab(garden, "tab", t => t.WithPane(0, "birch")));
        here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["local"] = T("local", status: "working") with { Name = "Clover", Labels = member },
        });
        void Report(string status) => away.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["birch"] = T("birch", status: status, turn: 1) with { Name = "Birch", Labels = member },
        });
        Report("blocked");
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, width, 640);
        try
        {
            var valley = window.GetVisualDescendants().OfType<Pasture.ValleyView>().Single();
            var open = valley.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, Tr.Pasture_OpenTerminal));
            Button Farm(Machine m) => valley.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == m.Name);
            void Click(Button b)
            {
                b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }

            var east = state.Farms.Single(f => f.Machine == away);
            Assert.False(open.IsVisible);
            Assert.Null(east.LastSeen);
            awayFresh = true;
            Report("blocked");
            window.UpdateLayout();
            Settle();
            Assert.True(open.IsEffectivelyVisible);
            Assert.Contains("Birch", AutomationProperties.GetName(open));
            var yard = valley.GetLogicalDescendants().OfType<Pasture.ValleyYardView>().First();
            var edit = yard.GetLogicalDescendants().OfType<CheckBox>().Single();
            edit.IsChecked = true;
            Settle();
            yard.GetLogicalDescendants().OfType<ComboBox>().First().SelectedIndex = 1;
            Click(yard.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, Tr.Pasture_ValleyDemoMemento)));
            var saved = new SettingsStore(Path.Combine(_dir, "settings.json")).Current.ValleyYards![here.Key];
            Assert.Equal("tree", saved.Props[0]);
            Assert.Null(Assert.IsType<Pasture.ValleyMemento>(saved.Memento).RunUrl);
            edit.IsChecked = false;
            Settle();
            var mapScroll = valley.GetVisualDescendants().OfType<ScrollViewer>().First();
            var pens = mapScroll.GetVisualDescendants().OfType<Pasture.PaddockField>().ToArray();
            if (theme == Themes.Dark)
            {
                Assert.Equal(2, pens.Count(p => p.IsEffectivelyVisible));
                var positions = pens.Select(p => p.TranslatePoint(default, mapScroll)!.Value).ToArray();
                if (width == 390)
                    Assert.True(Math.Abs(positions[0].Y - positions[1].Y) > 50);
                else
                    Assert.True(Math.Abs(positions[0].X - positions[1].X) > 50);
            }
            Assert.Equal(Tr.Pasture_ValleySelected, AutomationProperties.GetItemStatus(Farm(here)));
            Assert.InRange(open.Bounds.Right, 1, width);
            Click(open);
            Assert.False(vm.ShowsPasture);
            Assert.Same(away.Terminals.Find("birch"), vm.FocusedTerminal);
            vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.True(open.IsFocused);
            Assert.Equal(Tr.Pasture_ValleySelected, AutomationProperties.GetItemStatus(Farm(here)));
            Assert.Contains(yard.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text?.StartsWith(Tr.Pasture_ValleyDemoMemento, StringComparison.Ordinal) == true);
            Capture(window, $"valley-map-live-{width}-{theme}");

            awayFresh = false;
            Click(open); // the connection has gone away before the visual update arrives
            Assert.True(vm.ShowsPasture);
            Report("working");
            Click(Farm(away));
            Assert.Equal(Tr.Pasture_ValleySelected, AutomationProperties.GetItemStatus(Farm(away)));
            Assert.False(open.IsVisible);
            Assert.NotNull(east.LastSeen);
            var stale = valley.GetVisualDescendants().OfType<Expander>().Single();
            stale.IsExpanded = true;
            Settle();
            Assert.Equal(Tr.Terminal_NeedsYou, Assert.IsType<TextBlock>(stale.Content).Text);
            if (theme == Themes.Dark)
                Assert.Single(valley.GetVisualDescendants().OfType<Pasture.SpriteSheepView>().Where(s => s.IsEffectivelyVisible));
            Capture(window, $"valley-map-fog-{width}-{theme}");

            away.Connection.IsConnected = true; // the transport connected, but the terminal mirror has not caught up
            Settle();
            Assert.False(open.IsVisible);
            Assert.Same(stale, valley.GetVisualDescendants().OfType<Expander>().Single());
            Assert.Contains(valley.GetVisualDescendants().OfType<TextBlock>(),
                t => t.Text?.Contains(Fmt(Tr.Pasture_ValleySyncing, "SSH"), StringComparison.Ordinal) == true);
            awayFresh = true;
            Report("working");
            Assert.False(open.IsVisible);
            Assert.Empty(valley.GetVisualDescendants().OfType<Expander>());
            Report("blocked");
            Assert.True(open.IsVisible);
            AssertNoProblems();
        }
        finally
        {
            window.Close();
            Icons.PixelMotion.Enabled = oldMotion;
            await vm.CloseAsync();
            await DoneAsync();
        }
    }

    static List<string> ButtonsOf(Pasture.SheepCard card) =>
        [.. card.GetLogicalDescendants().OfType<Button>().Select(b => b.Content as string ?? "")];

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task A_sheep_s_card_says_who_it_is_and_offers_only_what_it_may(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Settle();
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t1");
            sheep.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            var card = sheep.Card!;
            // Past the flyout's fade-in, so the capture shows it as it stays.
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(60);
            Settle();
            CaptureControl(card.GetVisualAncestors().OfType<FlyoutPresenter>().First(), $"pasture-card-{theme}");

            // Open terminal first and focused; nothing ends, removes or answers (ADR-0009); a live one has nothing to start again.
            Assert.Equal([Tr.Pasture_OpenTerminal, Tr.Common_Save], ButtonsOf(card));
            Assert.True(card.GetLogicalDescendants().OfType<Button>().First().IsFocused);
            // What its agent reported is said in words.
            var words = card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
            Assert.Contains(words, w => w.Contains("opus", StringComparison.Ordinal));
            Assert.Contains(Tr.Pasture_LiveGroup, words);
            Assert.Contains(Tr.Pasture_LooksGroup, words);
            Assert.Equal(Fmt(Tr.Pasture_Card, _terminals.Find("t1")!.Title), AutomationProperties.GetName(card));
            Assert.Equal(Tr.Pasture_SheepName, AutomationProperties.GetName(card.GetLogicalDescendants().OfType<TextBox>().Single()));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_double_click_on_a_sheep_opens_its_terminal_and_leaves_no_card()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var opened = 0;
        // Tall enough for the card to open below the sheep, as it does on a screen, rather than over it.
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm, () => opened++)), 720, 1000);
        try
        {
            Settle();
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t1");
            var at = sheep.TranslatePoint(new Point(sheep.Bounds.Width / 2, sheep.Bounds.Height / 2), window)!.Value;
            // The headless platform stamps a press when the test sends it, by a real stopwatch, and the second
            // press waits on the card the first one opens: on a slow machine (CI) that outlasts the double-click
            // time and the pair becomes two single clicks. A card opened and closed once first takes the slow
            // first build (template, layout, JIT) out of the pair.
            sheep.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            sheep.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Null(sheep.Card);

            // What each press met, said when the pair does not open the terminal.
            var presses = new List<string>();
            var stamps = new List<ulong>();
            window.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
            {
                presses.Add($"clicks={e.ClickCount} at={e.Timestamp}ms on={e.Source?.GetType().Name}");
                stamps.Add(e.Timestamp);
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);

            // One click: its card, nothing opened yet.
            var gap = System.Diagnostics.Stopwatch.StartNew();
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.NotNull(sheep.Card);
            Assert.Equal(0, opened);
            var card = sheep.Card!.GetVisualAncestors().OfType<FlyoutPresenter>().FirstOrDefault() is { } presenter
                ? presenter.TranslatePoint(default, window) is { } corner ? new Rect(corner, presenter.Bounds.Size).ToString() : "?"
                : "not shown";
            // The second press of a double-click: through the card's dismissal to the sheep, straight to its terminal.
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            // Avalonia's double-click time is 500 ms, counted between the presses' own stamps. A machine that stalls
            // between them (CI stamped 514 ms after a clock check at under 400) made two single clicks, not a slow
            // double-click: judged by those stamps, after the fact, never by a clock read before the press.
            Assert.SkipWhen(stamps.Count == 2 && stamps[1] - stamps[0] >= 500,
                $"the presses were stamped {stamps[1] - stamps[0]} ms apart, too slow here for a double-click.");
            Assert.True(opened == 1,
                $"opened {opened} times; pressed at {at}, the card at {card}, {gap.ElapsedMilliseconds} ms after the first press; presses: {string.Join("; ", presses)}");
            Assert.Null(sheep.Card);
            Assert.Equal("t1", _vm.FocusedTerminal?.Address);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_name_given_on_the_card_is_the_sheep_s_and_leaves_its_terminal_s()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Settle();
            Pasture.SheepButton Sheep() => window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t1");
            Sheep().ShowCard();
            Settle();
            var card = Sheep().Card!;
            card.GetLogicalDescendants().OfType<TextBox>().Single().Text = "Dolly";
            card.GetLogicalDescendants().OfType<Button>().Single(b => (string?)b.Content == Tr.Common_Save)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();

            var t1 = _terminals.Find("t1")!.Terminal;
            Assert.Equal("Dolly", _flock.Document.Sheep[Pasture.FlockDocument.SheepIdOf(t1)!].Name);
            Assert.Null(Sheep().Card); // saved: the card closed
            var shown = (Pasture.SheepViewModel)Sheep().DataContext!;
            Assert.Equal(("Dolly", "Dolly"), (shown.SheepName, shown.DisplayName));
            Assert.StartsWith("Dolly, ", AutomationProperties.GetName(Sheep()));
            Assert.Equal("shell", _terminals.Find("t1")!.Title); // the terminal keeps its own name
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task Ended_agents_rest_in_the_barn_and_the_house_holds_the_pasture_s_settings(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var now = _terminals.Items.ToDictionary(i => i.Address, i => i.Terminal);
        now["t1"] = now["t1"] with { State = TerminalStates.Finished };
        _terminals.Sync(now);
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 560);
        try
        {
            Settle();
            Capture(window, $"pasture-barn-{theme}");

            // t1 ended: in the barn, not in its paddock; the barn and the house are named for a screen reader.
            var barn = window.GetVisualDescendants().OfType<Pasture.BarnView>().Single();
            Assert.Equal(["t1"], barn.GetVisualDescendants().OfType<Pasture.SheepButton>().Select(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Pasture.PaddockView>().SelectMany(p => p.GetVisualDescendants().OfType<Pasture.SheepButton>()),
                b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t1");
            var spoken = Spoken(window).Select(s => s.Line).ToList();
            Assert.Contains(spoken, l => l.Contains(Tr.Pasture_House, StringComparison.Ordinal));
            Assert.Contains(spoken, l => l.Contains(Fmt(Tr.Pasture_BarnOne, 1), StringComparison.Ordinal));

            // The house: bells on, as Settings › Pasture would, at once and kept.
            var house = window.GetVisualDescendants().OfType<Pasture.HouseButton>().Single();
            house.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            var card = house.Card!;
            CaptureControl(card.GetVisualAncestors().OfType<FlyoutPresenter>().First(), $"pasture-house-{theme}");
            card.GetLogicalDescendants().OfType<CheckBox>().Single(c => (string?)c.Content == Tr.Settings_PastureBells).IsChecked = true;
            Settle();
            Assert.True(Pasture.PastureLooks.Bells);
            Assert.True(_settings.Current.PastureBells);
            Assert.Null(_settings.Current.PastureAtStart); // nothing else changed
            AssertNoProblems();
        }
        finally
        {
            Pasture.PastureLooks.Apply(new AppSettings());
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_fleece_picked_on_the_card_dresses_the_sheep_and_a_shirt_picked_in_the_house_the_shepherd()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 1000);
        try
        {
            Settle();
            _vm.Pasture.Watch(null, mainActive: false); // the shepherd at the house door
            Settle();
            Pasture.SheepButton Sheep() => window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t3"); // done: lying still, so only its fleece changes its picture
            var view = (Pasture.SpriteSheepView)Sheep().Content!;

            // The house first (an open card takes the shepherd to its sheep): a red shirt for the shepherd at its door,
            // kept in this device's settings.
            var house = window.GetVisualDescendants().OfType<Pasture.HouseButton>().Single();
            Assert.True(house.Picture.ShowsShepherd);
            var undyed = Pixels(house.Picture);
            house.ShowCard();
            Settle();
            var shirt = house.Card!.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == Tr.Settings_PastureShirt);
            shirt.SelectedItem = ((IEnumerable<ShirtChoice>)shirt.ItemsSource!).Single(c => c.Value == "red");
            Settle();
            Assert.Equal("red", _settings.Current.PastureShirt);
            Assert.Equal("red", Pasture.PastureLooks.Shirt?.Key);
            Assert.NotEqual(undyed, Pixels(house.Picture));

            // The card: black, stored in the flock at once, the card left open; the sheep is drawn black, said the same.
            _vm.Pasture.Watch(null, mainActive: true); // back at Peguwire: the card brings the shepherd to the sheep
            Sheep().ShowCard();
            Settle();
            Assert.True(((Pasture.SheepViewModel)Sheep().DataContext!).HasShepherd);
            var (white, name) = (Pixels(view), AutomationProperties.GetName(Sheep())); // the shepherd beside it, as after
            var fleece = Sheep().Card!.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == Tr.Pasture_Fleece);
            fleece.SelectedItem = ((IEnumerable<Pasture.SheepCard.FleeceChoice>)fleece.ItemsSource!).Single(c => c.Key == "black");
            Settle();
            var t3 = _terminals.Find("t3")!.Terminal;
            Assert.Equal("black", _flock.Document.Sheep[Pasture.FlockDocument.SheepIdOf(t3)!].Look);
            Assert.NotNull(Sheep().Card);
            Assert.Equal("black", ((Pasture.SheepViewModel)Sheep().DataContext!).Fleece);
            Assert.NotEqual(white, Pixels(view));
            Assert.Equal(name, AutomationProperties.GetName(Sheep())); // a look: nothing new to hear
            Capture(window, "pasture-black-sheep");

            // Its breed, the same way: black-faced, then curly, each drawn and kept.
            var black = Pixels(view);
            var breed = Sheep().Card!.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == Tr.Pasture_Breed);
            var breeds = ((IEnumerable<Pasture.SheepCard.FleeceChoice>)breed.ItemsSource!).ToList();
            breed.SelectedItem = breeds.Single(c => c.Key == Pasture.PastureDyes.BlackFaced);
            Settle();
            Assert.Equal("blackface", _flock.Document.Sheep[Pasture.FlockDocument.SheepIdOf(t3)!].Breed);
            var blackFaced = Pixels(view);
            Assert.NotEqual(black, blackFaced);
            breed.SelectedItem = breeds.Single(c => c.Key == Pasture.PastureDyes.Curly);
            Settle();
            Assert.Equal("curly", ((Pasture.SheepViewModel)Sheep().DataContext!).Breed);
            Assert.NotEqual(black, Pixels(view));
            Assert.NotEqual(blackFaced, Pixels(view));

            AssertNoProblems();
        }
        finally
        {
            Pasture.PastureLooks.Apply(new AppSettings());
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_workspace_s_quest_board_lists_the_person_s_quests_and_a_sheep_s_card_gives_it_one()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 1000);
        try
        {
            Settle();
            var paddocks = window.GetVisualDescendants().OfType<Pasture.PaddockView>().ToList();
            var workspace = paddocks.Single(p => p.Board is not null);
            Assert.Contains(paddocks, p => p.Board is null); // the hillside belongs to no workspace: no board
            var board = workspace.Board!;
            Assert.Equal(Pasture.PastureSprites.BoardBare, board.Picture.Building);

            // Two quests added on the board's card: kept in the flock, the board says so and pins notes.
            board.ShowCard();
            Settle();
            var card = board.Card!;
            Capture(window, "pasture-quests-empty");
            async Task Add(string words)
            {
                card.GetLogicalDescendants().OfType<TextBox>().Single(t => AutomationProperties.GetName(t) == Tr.Pasture_NewQuest).Text = words;
                card.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == Tr.Pasture_AddQuest)
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
                await Task.Yield();
                Settle();
            }
            await Add("Ship the release notes");
            await Add("Fix the flaky test");
            var ws = _store.Document.Workspaces[0].Id;
            Assert.Equal(["Ship the release notes", "Fix the flaky test"], _flock.Document.QuestsOf(ws).Select(q => q.Quest.Text));
            Assert.Equal(Fmt(Tr.Pasture_QuestsMany, 2), AutomationProperties.GetName(board)!.Split(", ")[0]);
            Assert.Equal(Pasture.PastureSprites.BoardNotes, board.Picture.Building);
            Assert.Equal("", card.GetLogicalDescendants().OfType<TextBox>().Single(t => AutomationProperties.GetName(t) == Tr.Pasture_NewQuest).Text);
            CaptureControl(card.GetVisualAncestors().OfType<FlyoutPresenter>().First(), "pasture-quests");

            // Ticked done: one open, one note.
            card.GetLogicalDescendants().OfType<CheckBox>().First(c => AutomationProperties.GetName(c) == "Ship the release notes").IsChecked = true;
            Settle();
            await Task.Yield();
            Settle();
            Assert.NotNull(_flock.Document.QuestsOf(ws).Single(q => q.Quest.Text == "Ship the release notes").Quest.Done);
            Assert.Equal(Pasture.PastureSprites.BoardNote, board.Picture.Building);

            // A sheep's card gives it the open quest: said in its name and on its card.
            Pasture.SheepButton Sheep() => workspace.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t2");
            Sheep().ShowCard();
            Settle();
            var pick = Sheep().Card!.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == Tr.Pasture_Quest);
            var choices = ((IEnumerable<Pasture.SheepCard.QuestChoice>)pick.ItemsSource!).ToList();
            Assert.Equal([Tr.Pasture_NoQuest, "Fix the flaky test"], choices.Select(c => c.Name)); // open quests only
            pick.SelectedItem = choices[1];
            Settle();
            await Task.Yield();
            Settle();
            var t2 = _terminals.Find("t2")!.Terminal;
            Assert.Equal("Fix the flaky test", _flock.Document.QuestOfSheep(Pasture.FlockDocument.SheepIdOf(t2)!)?.Quest.Text);
            Assert.Contains(Fmt(Tr.Pasture_OnQuest, "Fix the flaky test"), AutomationProperties.GetName(Sheep()));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>The main window's host, but its computer's shell answers as <c>gh</c> would, and says what it was asked.</summary>
    sealed class GhHost(Pasture.MainPastureHost main, string issues, string merged = "[]", string releases = "[]", string runs = "[]") : Pasture.IPastureHost
    {
        public readonly List<string> Lines = [];

        public Task<(int Code, string Output)?> ShellAsync(Machine? owner, string line)
        {
            Lines.Add(line);
            var printed = line.StartsWith("gh pr list", StringComparison.Ordinal) ? merged
                : line.StartsWith("gh release list", StringComparison.Ordinal) ? releases
                : line.StartsWith("gh run list", StringComparison.Ordinal) ? runs
                : issues;
            return Task.FromResult<(int, string)?>((0, printed));
        }

        public void Open(TerminalItemViewModel item) => main.Open(item);
        public string? PaneRefOf(TerminalItemViewModel item) => main.PaneRefOf(item);
        public string? DropTarget(string pane, Pasture.PaddockViewModel paddock) => main.DropTarget(pane, paddock);
        public Task DropAsync(string pane, Pasture.PaddockViewModel paddock) => main.DropAsync(pane, paddock);
        public Task StartAgainAsync(TerminalItemViewModel item) => main.StartAgainAsync(item);
        public Task<bool> RenameSheepAsync(TerminalItemViewModel item, string? name) => main.RenameSheepAsync(item, name);
        public Task<bool> SetFleeceAsync(TerminalItemViewModel item, string? fleece) => main.SetFleeceAsync(item, fleece);
        public Pasture.FlockDocument? FlockOf(Machine? owner) => main.FlockOf(owner);
        public Task<bool> EditFlockAsync(Machine? owner, Func<Pasture.FlockDocument, Pasture.FlockDocument> edit) => main.EditFlockAsync(owner, edit);
        public AppSettings Settings => main.Settings;
        public void ChangePastureSettings(Func<AppSettings, AppSettings> change) => main.ChangePastureSettings(change);
    }

    [AvaloniaFact]
    public async Task A_workspace_follows_a_github_repository_and_its_issues_are_quests_done_as_github_says()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        // One pull request merged long before the workspace follows the repository, one long after (in the future): only
        // the second is a keepsake.
        var host = new GhHost(new Pasture.MainPastureHost(_vm),
            """[{"number":12,"title":"Crash on start","state":"OPEN"},{"number":4,"title":"Typo in About","state":"CLOSED"}]""",
            """[{"mergedAt":"2099-01-01T00:00:00Z","number":20,"title":"Fix the crash"},{"mergedAt":"2020-01-01T00:00:00Z","number":2,"title":"Old work"}]""",
            """[{"publishedAt":"2099-01-02T00:00:00Z","tagName":"v2.0"}]""",
            """[{"createdAt":"2099-01-02T00:00:00Z","databaseId":7,"headBranch":"v2.0"},{"createdAt":"2099-01-02T00:00:01Z","databaseId":8,"headBranch":"v2.0"},{"createdAt":"2099-01-02T00:00:00Z","databaseId":9,"headBranch":"master"}]""");
        var window = Show(new Pasture.PastureView(_vm.Pasture, host), 720, 1000);
        try
        {
            Settle();
            var board = window.GetVisualDescendants().OfType<Pasture.PaddockView>().Single(p => p.Board is not null).Board!;
            board.ShowCard();
            Settle();
            var card = board.Card!;
            TextBox Source() => card.GetLogicalDescendants().OfType<TextBox>().Single(t => AutomationProperties.GetName(t) == Tr.Pasture_QuestSource);
            Button Labelled(string words) => card.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == words);
            async Task Press(string words)
            {
                Labelled(words).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
                await card.Reading;
                Settle();
            }

            // Not owner/name: refused before anything runs.
            Source().Text = "owner/name; calc";
            await Press(Tr.Pasture_QuestSourceFollow);
            Assert.Empty(host.Lines);
            Assert.Null(_flock.Document.QuestSourceOf(_store.Document.Workspaces[0].Id));

            // Followed: kept in the flock, read with gh on the workspace's computer, open first, the closed one done.
            Source().Text = "FiliArrochada/peguwire";
            await Press(Tr.Pasture_QuestSourceFollow);
            var ws = _store.Document.Workspaces[0].Id;
            Assert.Equal("FiliArrochada/peguwire", _flock.Document.QuestSourceOf(ws)?.Where);
            Assert.Equal(["gh issue list --repo FiliArrochada/peguwire --state all --limit 30 --json number,title,state",
                "gh pr list --repo FiliArrochada/peguwire --state merged --limit 30 --json number,title,mergedAt",
                "gh release list --repo FiliArrochada/peguwire --limit 30 --json tagName,publishedAt",
                "gh run list --repo FiliArrochada/peguwire --event push --status success --limit 100 --json databaseId,headBranch,createdAt"], host.Lines);
            // Only what happened after following: the later pull request, and the release whose tag's CI passed (once, for
            // two green runs); a branch's green run is no keepsake.
            Assert.Equal(["github:FiliArrochada/peguwire#pr20", "github:FiliArrochada/peguwire#tag:v2.0"], _flock.Document.Keepsakes!.Keys.Order());
            Assert.Equal(2, _vm.Pasture.Paddocks.Single(p => p.WorkspaceId == ws).Keepsakes);
            var rows = card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains(Fmt(Tr.Pasture_FromTracker, "GitHub", "FiliArrochada/peguwire"), rows);
            var open = rows.IndexOf("#12 Crash on start");
            var closed = rows.IndexOf($"#4 Typo in About ({Fmt(Tr.Pasture_TrackerDone, "GitHub")})");
            Assert.True(open >= 0 && closed > open, string.Join(" | ", rows));
            Assert.Equal(Fmt(Tr.Pasture_QuestsOne, 1), AutomationProperties.GetName(board)!.Split(", ")[0]); // its open issue counts
            Assert.Equal(Fmt(Tr.Pasture_KeepsakesMany, 2), AutomationProperties.GetName(board)!.Split(", ")[1]); // and its keepsakes

            // Read again: the same pull request earns nothing twice.
            Labelled(Tr.Pasture_QuestSourceFollow).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            await card.Reading;
            Settle();
            Assert.Equal(2, _flock.Document.Keepsakes!.Count);
            CaptureControl(card.GetVisualAncestors().OfType<FlyoutPresenter>().First(), "pasture-quests-github");

            // Another tracker: GitLab, with a subgroup, read with glab.
            var kind = card.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == Tr.Pasture_Tracker);
            kind.SelectedItem = Pasture.QuestSources.Of(Pasture.GitLabQuestSource.Name);
            Source().Text = "group/sub/project";
            await Press(Tr.Pasture_QuestSourceFollow);
            Assert.Equal(("gitlab", "group/sub/project"), (_flock.Document.QuestSourceOf(ws)!.Kind, _flock.Document.QuestSourceOf(ws)!.Where));
            Assert.StartsWith("glab issue list --repo group/sub/project ", host.Lines[^2]);
            Assert.StartsWith("glab mr list --repo group/sub/project --merged ", host.Lines[^1]); // its keepsakes
            Assert.Contains(Fmt(Tr.Pasture_FromTracker, "GitLab", "group/sub/project"), card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));

            // Stopped: nothing kept, nothing shown, nothing counted.
            await Press(Tr.Pasture_QuestSourceStop);
            Assert.Null(_flock.Document.QuestSourceOf(ws));
            Assert.DoesNotContain("#12 Crash on start", card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));
            Assert.Equal(Tr.Pasture_Quests, AutomationProperties.GetName(board)!.Split(", ")[0]);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public void A_dyed_sheet_keeps_every_outline_and_clear_pixel_where_it_was()
    {
        foreach (var (sheet, dye) in new[] { (Pasture.PastureSprites.Sheep, Pasture.PastureDyes.Fleeces[1]), (Pasture.PastureSprites.SheepPoses, Pasture.PastureDyes.Fleeces[0]), (Pasture.PastureSprites.Shepherd, Pasture.PastureDyes.Shirts[0]) })
        {
            var (plain, dyed) = (Bytes(Pasture.PastureScene.Sheet(sheet)), Bytes(Pasture.PastureScene.Sheet(sheet, dye)));
            Assert.Equal(plain.Length, dyed.Length);
            var changed = 0;
            for (var i = 0; i < plain.Length; i += 4)
            {
                var same = plain.AsSpan(i, 4).SequenceEqual(dyed.AsSpan(i, 4));
                if (plain[i + 3] == 0 || (plain[i] == plain[i + 1] && plain[i + 1] == plain[i + 2] && plain[i] < 30))
                    Assert.True(same, $"{sheet.Path}: an outline or clear pixel changed at {i / 4}");
                else if (!same)
                    changed++;
            }
            Assert.True(changed > 20, $"{sheet.Path}: only {changed} pixels dyed");

            // A colour the dye swaps comes out as exactly the dye's colour, in the bitmap's own byte order.
            var (from, to) = dye.Swaps.First();
            var dyedSheet = Pasture.PastureScene.Sheet(sheet, dye);
            var rgba = dyedSheet.Format == Avalonia.Platform.PixelFormats.Rgba8888;
            var plainSheet = Pasture.PastureScene.Sheet(sheet);
            var plainRgba = plainSheet.Format == Avalonia.Platform.PixelFormats.Rgba8888;
            var at = Enumerable.Range(0, plain.Length / 4).Select(i => i * 4).First(i => plain[i + 3] == 255
                && (plainRgba ? (plain[i], plain[i + 2]) : (plain[i + 2], plain[i])) == (from.R, from.B) && plain[i + 1] == from.G);
            Assert.Equal(rgba ? new[] { to.R, to.G, to.B } : [to.B, to.G, to.R], dyed.AsSpan(at, 3).ToArray());
        }

        static byte[] Bytes(Avalonia.Media.Imaging.Bitmap bitmap)
        {
            var bytes = new byte[bitmap.PixelSize.Width * bitmap.PixelSize.Height * 4];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), handle.AddrOfPinnedObject(), bytes.Length, bitmap.PixelSize.Width * 4);
            }
            finally
            {
                handle.Free();
            }
            return bytes;
        }
    }

    [AvaloniaFact]
    public async Task An_ended_sheep_s_card_offers_to_start_it_again()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var now = _terminals.Items.ToDictionary(i => i.Address, i => i.Terminal);
        now["t1"] = now["t1"] with { State = TerminalStates.Finished };
        _terminals.Sync(now);
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Settle();
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t1");
            sheep.ShowCard();
            Settle();

            Assert.Equal([Tr.Pasture_OpenTerminal, Tr.Menu_StartAgain, Tr.Common_Save], ButtonsOf(sheep.Card!));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_sheepdog_and_the_gate_stand_by_the_sheep_waiting_on_you(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        // t2 asks to be allowed something: it waits at the gate, and as the only one waiting, the dog sits by it.
        var now = _terminals.Items.ToDictionary(i => i.Address, i => i.Terminal);
        now["t2"] = now["t2"] with { Status = now["t2"].Status! with { Kind = Pasture.SheepViewModel.PermissionKind } };
        _terminals.Sync(now);
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Settle();
            Capture(window, $"pasture-dog-{theme}");

            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>().Select(b => (Pasture.SheepViewModel)b.DataContext!).ToList();
            Assert.Equal(["t2"], sheep.Where(s => s.HasDog).Select(s => s.Item.Address));
            Assert.Equal(["t2"], sheep.Where(s => s.AtGate).Select(s => s.Item.Address));
            Assert.Single(Spoken(window), s => s.Line.Contains(Fili.Peguwire.Localization.Texts.Tr.Pasture_DogBeside, StringComparison.Ordinal));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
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

            // The grass takes the season's (the code-drawn Pasture's wash in High Contrast, the season's sprite ground in
            // the others); what a screen reader hears is unchanged: looks add no information.
            if (theme == Themes.HighContrast)
                Assert.All(window.GetVisualDescendants().OfType<Pasture.PaddockView>(),
                    p => Assert.NotEqual(Avalonia.Media.Colors.Transparent, ((Avalonia.Media.ISolidColorBrush)p.Background!).Color));
            else
            {
                Assert.NotEmpty(window.GetVisualDescendants().OfType<Pasture.PaddockField>());
                Assert.NotEqual(Pasture.PastureSprites.GrassTiles, Pasture.PaddockField.Ground);
            }
            Assert.Equal(plain, Spoken(window).Select(s => s.Line));
            AssertNoProblems();
        }
        finally
        {
            Pasture.PastureLooks.Apply(new AppSettings());
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [InlineData(1200, 800)] // a computer
    [InlineData(400, 800)]  // a phone
    public async Task The_app_bars_sheep_switches_the_view_to_the_pasture_and_a_sheeps_terminal_switches_it_back(int width, int height)
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width, height);
        try
        {
            Control Named(string name) => window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name);
            Assert.Empty(window.GetVisualDescendants().OfType<Pasture.PastureView>()); // made only once asked for
            Assert.True(Named("PaneArea").IsVisible);

            // The sheep in the app bar: the Pasture in the panes' place, never beside them.
            ((Button)Named("PastureSwitch")).Command!.Execute(null);
            Settle();
            Assert.True(_vm.ShowsPasture);
            var pasture = window.GetVisualDescendants().OfType<Pasture.PastureView>().Single();
            Assert.True(pasture.IsEffectivelyVisible);
            Assert.False(Named("PaneArea").IsVisible);
            Assert.False(Named("PastureSwitch").IsVisible);
            Assert.True(Named("PanesSwitch").IsVisible); // the way back, in the same place
            Assert.True(pasture.Bounds.Width >= width - 300, $"{pasture.Bounds.Width} wide"); // the panes' room, not a card
            Capture(window, $"pasture-in-view-{width}");

            // The same button goes back; Escape does too, and the palette names the switch both ways.
            ((Button)Named("PanesSwitch")).Command!.Execute(null);
            Settle();
            Assert.Equal((false, true), (_vm.ShowsPasture, Named("PaneArea").IsVisible));
            Assert.Same(pasture, window.GetVisualDescendants().OfType<Pasture.PastureView>().Single()); // kept, not made again
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.False(_vm.ShowsPasture);

            // A tapped sheep opens its card; its first action opens the terminal, and the panes come back.
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            var sheep = window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t3");
            sheep.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(_vm.ShowsPasture); // the card, not the terminal yet
            sheep.Card!.GetLogicalDescendants().OfType<Button>().First()
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();

            Assert.False(_vm.ShowsPasture);
            Assert.True(Named("PaneArea").IsVisible);
            Assert.Contains(_vm.Slots, s => s.Address == "t3");

            // Opening a workspace brings the panes back too.
            _vm.SwitchPastureCommand.Execute(null);
            await _vm.NewWorkspaceCommand.ExecuteAsync(null);
            Settle();
            Assert.Equal((false, true), (_vm.ShowsPasture, Named("PaneArea").IsVisible));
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
        // Tall enough for every paddock to be on screen, so each drop lands on the one named.
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 1000);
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
            // Sprites in every theme but High Contrast, which keeps the code-drawn Pasture; the buildings' pictures with them.
            var sprites = theme != Themes.HighContrast;
            Assert.All(sheep, b => Assert.Equal(sprites, b.Content is Pasture.SpriteSheepView));
            Assert.Equal(sprites, window.GetVisualDescendants().OfType<Pasture.PaddockField>().Any());
            Assert.Equal(!sprites, window.GetVisualDescendants().OfType<Pasture.FenceView>().Any());
            Assert.All(window.GetVisualDescendants().OfType<Pasture.BuildingPicture>(), p => Assert.Equal(sprites, p.IsVisible));
            var nameless = spoken.Where(s => s.Peer.GetAutomationControlType() is AutomationControlType.Button or AutomationControlType.Image or AutomationControlType.List
                                             && s.Peer.IsControlElement() && !s.Peer.IsOffscreen() && string.IsNullOrWhiteSpace(s.Peer.GetName()))
                .Select(s => s.Line.Trim()).ToList();
            Assert.True(nameless.Count == 0, string.Join(Environment.NewLine, nameless));

            // A click opens its card; the card's first action opens its terminal in the main view, as its sidebar row would.
            var t3 = sheep.Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == "t3");
            t3.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.DoesNotContain(_vm.Slots, s => s.Address == "t3");
            t3.Card!.GetLogicalDescendants().OfType<Button>().First().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Contains(_vm.Slots, s => s.Address == "t3");
            Assert.Null(t3.Card); // the card closed behind it
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_sheep_with_nothing_to_report_ambles_in_its_spot_and_a_fact_stands_it_at_home()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "idle") with { Labels = member },
            ["t2"] = T("t2", status: "working") with { Labels = member },
        });
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        var motion = Icons.PixelMotion.Enabled;
        try
        {
            Settle();
            Pasture.SpriteSheepView View(string address) => (Pasture.SpriteSheepView)window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == address).Content!;
            var (idle, working) = (View("t1"), View("t2"));
            var home = (Pasture.SheepLife.HomeX, Pasture.SheepLife.HomeY);
            void Tick(int times)
            {
                for (var i = 0; i < times; i++)
                {
                    ((Icons.IPixelStepper)idle).Step();
                    ((Icons.IPixelStepper)working).Step();
                }
            }

            // Idle: nothing to show but itself, so it ambles about its spot. Working: a fact, it stays home, grazing.
            Icons.PixelMotion.Enabled = true;
            var places = new HashSet<(int, int)>();
            for (var i = 0; i < 300; i++)
            {
                Tick(1);
                places.Add((idle.Life.X, idle.Life.Y));
            }
            Assert.True(places.Count > 3, $"{places.Count} places");
            Assert.True(idle.Ambles);
            Assert.False(working.Ambles);
            Assert.Equal(home, (working.Life.X, working.Life.Y));

            // A fact arrives (it starts working): home at once, no walk to wait for.
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1", status: "working") with { Labels = member },
                ["t2"] = T("t2", status: "working") with { Labels = member },
            });
            Settle();
            Assert.False(idle.Ambles);
            Assert.Equal(home, (idle.Life.X, idle.Life.Y));

            // Idle again, with motion off: life rests where it is.
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1", status: "idle") with { Labels = member },
                ["t2"] = T("t2", status: "working") with { Labels = member },
            });
            Settle();
            Icons.PixelMotion.Enabled = false;
            Tick(300);
            Assert.Equal(home, (idle.Life.X, idle.Life.Y));

            // Quiet, motion on: a sheep out on a walk goes home at once and stays there.
            Icons.PixelMotion.Enabled = true;
            for (var i = 0; i < 600 && !(idle.Life.Walking && (idle.Life.X, idle.Life.Y) != home); i++)
                Tick(1);
            Assert.True(idle.Life.Walking && (idle.Life.X, idle.Life.Y) != home, "out on a walk");
            try
            {
                Pasture.PastureLooks.Apply(new AppSettings { PastureQuiet = true });
                Assert.False(idle.Ambles);
                Assert.Equal(home, (idle.Life.X, idle.Life.Y));
                Tick(300);
                Assert.Equal(home, (idle.Life.X, idle.Life.Y));
            }
            finally
            {
                Pasture.PastureLooks.Apply(new AppSettings());
            }
            Icons.PixelMotion.Enabled = false;

            // High Contrast: the same sheep, code-drawn.
            App.ApplyTheme(Themes.HighContrast);
            Settle();
            Assert.All(window.GetVisualDescendants().OfType<Pasture.SheepButton>(), b => Assert.IsType<Pasture.SheepView>(b.Content));
            Assert.Empty(window.GetVisualDescendants().OfType<Pasture.PaddockField>());
            AssertNoProblems();
        }
        finally
        {
            Icons.PixelMotion.Enabled = motion;
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Opening_a_sheeps_card_brings_the_shepherd_from_the_house_and_the_sheep_waits_for_it()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "idle") with { Labels = member },
            ["t2"] = T("t2", status: "blocked") with { Labels = member, Status = new TerminalStatus { State = "blocked", Kind = Pasture.SheepViewModel.PermissionKind } },
        });
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 1000);
        try
        {
            Settle();
            _vm.Pasture.Watch(null, mainActive: true); // looking at no sheep
            Settle();
            var house = window.GetVisualDescendants().OfType<Pasture.HouseButton>().Single();
            Pasture.SheepButton Button(string address) => window.GetVisualDescendants().OfType<Pasture.SheepButton>()
                .Single(b => ((Pasture.SheepViewModel)b.DataContext!).Item.Address == address);
            var idle = Button("t1");
            Assert.True(house.Picture.ShowsShepherd);
            Assert.True(((Pasture.SpriteSheepView)idle.Content!).Ambles);
            Capture(window, "shepherd-home");

            // Its card opens: the shepherd leaves the house for that sheep, which stops ambling and waits at home.
            idle.ShowCard();
            Settle();
            var sheep = (Pasture.SheepViewModel)idle.DataContext!;
            Assert.True(sheep.HasShepherd);
            Assert.False(house.Picture.ShowsShepherd);
            var view = (Pasture.SpriteSheepView)idle.Content!;
            Assert.False(view.Ambles);
            Assert.Equal((Pasture.SheepLife.HomeX, Pasture.SheepLife.HomeY), (view.Life.X, view.Life.Y));

            // Closed: back to the house, and the sheep may amble again.
            idle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent)); // a click on the sheep closes its open card
            Settle();
            Assert.False(sheep.HasShepherd);
            Assert.True(house.Picture.ShowsShepherd);
            Assert.True(view.Ambles);

            // The one waiting to be allowed something, in the focused pane: the shepherd leans on its gate.
            _vm.Pasture.Watch(((Pasture.SheepViewModel)Button("t2").DataContext!).Item, mainActive: true);
            Settle();
            Assert.True(((Pasture.SheepViewModel)Button("t2").DataContext!).HasShepherd);
            Capture(window, "shepherd-at-gate");
            _vm.Pasture.Watch(sheep.Item, mainActive: true);
            Capture(window, "shepherd-beside");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>A control drawn on its own, as BGRA bytes: to tell whether something was drawn, not how it looks.</summary>
    static byte[] Pixels(Control control)
    {
        var size = new PixelSize((int)control.Bounds.Width, (int)control.Bounds.Height);
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
        bitmap.Render(control);
        var bytes = new byte[size.Width * size.Height * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), bytes.Length, size.Width * 4);
        }
        finally
        {
            handle.Free();
        }
        return bytes;
    }

    [AvaloniaFact]
    public async Task A_sheep_s_fleece_grows_with_its_context_is_shorn_once_when_compacted_and_a_trough_stands_by_it_when_limited()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        void Report(double percent, int compactions, bool limited)
        {
            var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            var stop = limited ? $",\"rateLimitedAt\":{now - 60_000},\"limits\":[{{\"name\":\"5h\",\"minutes\":300,\"pct\":100,\"resetsAt\":{now + 3_600_000}}}]" : "";
            var json = $"{{\"v\":1,\"agent\":\"claude\",\"compactions\":{compactions},\"ctx\":{{\"pct\":{percent}}}{stop}}}";
            var labels = new Dictionary<string, string>(member) { [AgentReport.Label] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)) };
            _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "done") with { Labels = labels } }); // lying still
            Settle();
        }
        Report(10, compactions: 1, limited: false);
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        var motion = Icons.PixelMotion.Enabled;
        try
        {
            Settle();
            var view = window.GetVisualDescendants().OfType<Pasture.SpriteSheepView>().Single();
            var shortFleece = Pixels(view);

            // Nine tenths full: the fullest fleece, the same words as its row's ("context 90 % full").
            Report(90, compactions: 1, limited: false);
            var full = Pixels(view);
            Assert.NotEqual(shortFleece, full);
            Capture(window, "pasture-fleece-full");

            // Rate limited: a dry trough beside it; nothing else about it changes.
            Report(90, compactions: 1, limited: true);
            Assert.NotEqual(full, Pixels(view));
            Capture(window, "pasture-trough");

            // Compacted: one shorn frame, then short again; with motion off, no frame at all.
            Icons.PixelMotion.Enabled = true;
            Report(10, compactions: 2, limited: false);
            Assert.True(view.Shorn);
            var shorn = Pixels(view);
            Assert.NotEqual(shortFleece, shorn);
            for (var i = 0; i < Pasture.SpriteSheepView.ShornSteps + 1; i++)
                Icons.PixelMotion.Advance();
            Assert.False(view.Shorn);
            Assert.Equal(shortFleece, Pixels(view));
            Icons.PixelMotion.Enabled = false;
            Report(10, compactions: 3, limited: false);
            Assert.False(view.Shorn);
            AssertNoProblems();
        }
        finally
        {
            Icons.PixelMotion.Enabled = motion;
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Night_darkens_the_field_but_never_a_sheep_and_day_comes_back_with_the_clock()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "done") with { Labels = member } });
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 1000);
        var clock = Pasture.PastureLooks.Clock;
        try
        {
            Pasture.PastureLooks.Clock = () => new DateTime(2026, 12, 1, 23, 0, 0);
            Settle();
            var field = window.GetVisualDescendants().OfType<Pasture.PaddockField>().Single();
            var sheep = window.GetVisualDescendants().OfType<Pasture.SpriteSheepView>().Single();
            var button = window.GetVisualDescendants().OfType<Pasture.SheepButton>().Single();
            var (dayField, daySheep, spoken) = (Pixels(field), Pixels(sheep), Avalonia.Automation.AutomationProperties.GetName(button));

            // Chosen in the house: night falls at once over the grass; the sheep and its picture are drawn as by day.
            var house = window.GetVisualDescendants().OfType<Pasture.HouseButton>().Single();
            house.ShowCard();
            Settle();
            house.Card!.GetLogicalDescendants().OfType<CheckBox>().Single(c => (string?)c.Content == Tr.Settings_PastureDayNight).IsChecked = true;
            Settle();
            Assert.True(_settings.Current.PastureDayNight);
            Assert.Equal(Pasture.DayLight.Night, Pasture.PastureLooks.Light);
            Assert.NotEqual(dayField, Pixels(field));
            Assert.Equal(daySheep, Pixels(sheep));
            Assert.Equal(spoken, Avalonia.Automation.AutomationProperties.GetName(button)); // a look: nothing new to hear
            Capture(window, "pasture-night");

            // Morning comes: the clock's check redraws once, bringing the day back without anything else happening; a
            // check while the light holds redraws nothing.
            var redraws = 0;
            void Count() => redraws++;
            Pasture.PastureLooks.Changed += Count;
            Pasture.PastureLooks.CheckLight();
            Assert.Equal(0, redraws);
            Pasture.PastureLooks.Clock = () => new DateTime(2026, 12, 2, 9, 0, 0);
            Pasture.PastureLooks.CheckLight();
            Pasture.PastureLooks.CheckLight();
            Pasture.PastureLooks.Changed -= Count;
            Assert.Equal(1, redraws);
            Settle();
            Assert.Equal(dayField, Pixels(field));
            AssertNoProblems();
        }
        finally
        {
            Pasture.PastureLooks.Clock = clock;
            Pasture.PastureLooks.Apply(new AppSettings());
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_terminal_an_agent_started_runs_as_a_lamb_at_its_sheeps_feet_until_it_ends()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        Dictionary<string, Terminal> Flock(bool lambRuns) => new()
        {
            ["t1"] = T("t1", status: "done") with { Labels = member }, // still: its picture changes only with its lambs
            ["t2"] = T("t2") with { Parent = "t1", State = lambRuns ? TerminalStates.Live : TerminalStates.Finished },
        };
        _terminals.Sync(Flock(lambRuns: false));
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 720, 480);
        try
        {
            Settle();
            var button = window.GetVisualDescendants().OfType<Pasture.SheepButton>().Single();
            var sheep = (Pasture.SheepViewModel)button.DataContext!;
            var view = (Pasture.SpriteSheepView)button.Content!;
            Assert.Equal(0, sheep.Lambs);
            var without = Pixels(view);

            _terminals.Sync(Flock(lambRuns: true));
            Settle();
            Assert.Equal(1, sheep.Lambs);
            Assert.Contains(Localization.Texts.Fmt(Localization.Texts.Tr.Pasture_LambOne, 1, _terminals.Find("t2")!.Title), Avalonia.Automation.AutomationProperties.GetName(button));
            Assert.NotEqual(without, Pixels(view)); // drawn at its feet
            Capture(window, "lamb");

            // It ends: the lamb goes, and the picture is as before.
            _terminals.Sync(Flock(lambRuns: false));
            Settle();
            Assert.Equal(0, sheep.Lambs);
            Assert.Equal(without, Pixels(view));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_big_idle_flock_walks_a_few_at_a_time_and_takes_turns()
    {
        App.ApplyTheme(Themes.Dark);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
        _terminals.Sync(Enumerable.Range(1, 30).ToDictionary(i => $"t{i}", i => T($"t{i}", status: "idle") with { Labels = member }));
        var window = Show(new Pasture.PastureView(_vm.Pasture, new Pasture.MainPastureHost(_vm)), 1280, 1600);
        var motion = Icons.PixelMotion.Enabled;
        try
        {
            Settle();
            Icons.PixelMotion.Enabled = true;
            var flock = window.GetVisualDescendants().OfType<Pasture.SheepButton>().Select(b => b.Content).OfType<Pasture.SpriteSheepView>().ToList();
            Assert.Equal(30, flock.Count);
            Assert.All(flock, s => Assert.True(s.Ambles));

            var most = 0;
            var walked = new HashSet<Pasture.SpriteSheepView>();
            for (var tick = 0; tick < 1500; tick++)
            {
                foreach (var sheep in flock)
                    ((Icons.IPixelStepper)sheep).Step();
                var walking = flock.Where(s => s.Life.Walking).ToList();
                Assert.True(walking.Count <= Pasture.SpriteSheepView.MostWalking, $"{walking.Count} walking at tick {tick}");
                most = Math.Max(most, walking.Count);
                walked.UnionWith(walking);
            }

            // The cap is reached, and the turns go round: far more sheep walked than may walk at once.
            Assert.Equal(Pasture.SpriteSheepView.MostWalking, most);
            Assert.True(walked.Count >= 25, $"only {walked.Count} sheep ever walked");
            AssertNoProblems();
        }
        finally
        {
            Icons.PixelMotion.Enabled = motion;
            await DoneAsync(window);
        }
        Assert.Equal(0, Pasture.SpriteSheepView.WalkingNow);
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
                ["t1"] = T("t1", status: "done", turn: 1) with { Labels = labels, Argv = ["claude"] }, // its own program: what runs is known
                ["t2"] = _terminals.Find("t2")!.Terminal, ["t3"] = _terminals.Find("t3")!.Terminal,
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            _terminals.Find("t1")!.SetFreshSize(30_000);
            _vm.Computers.All.Single().KnownCoreId = "core-1"; // the advice log files by it
            _vm.CheckAlerts();
            Settle();
            Capture(window, "fresh-cue-dark");

            var cue = Assert.Single(Cues(view));
            Assert.Equal("≈ 30k", cue.GetVisualDescendants().OfType<TextBlock>().Single().Text);
            // Just appeared: the line runs round it, over the button and as large, and is not spoken.
            var outline = ((Panel)cue.GetVisualParent()!).Children.OfType<Fili.Peguwire.Icons.TraceOutline>().Single();
            Assert.Equal(_terminals.Find("t1")!.FreshCueSince, outline.Since);
            Assert.NotNull(Fili.Peguwire.Icons.TraceOutline.Head(DateTimeOffset.UtcNow - outline.Since!.Value));
            Assert.Equal(cue.Bounds.Size, outline.Bounds.Size);
            Assert.Equal(cue.CornerRadius, outline.CornerRadius);
            Assert.Equal("Start fresh with handoff: every request sends 84k tokens now; fresh, about 30k tokens. Writing the handoff and starting a new cache pays back after about 3 requests.",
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
            Capture(window, "fresh-confirm-dark");
            Assert.Contains(layer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } s && s.StartsWith("Start ") && s.EndsWith(" fresh with a handoff?"));
            // It shows what it will type and run, word for word (design 22d step 4), each in the terminal's
            // font and framed, apart from the dialog's own words, after a caption saying where it goes.
            var literals = layer.GetVisualDescendants().OfType<SelectableTextBlock>()
                .Where(t => t.FontFamily.Name == Fili.Peguwire.Common.PlatformDefaults.TerminalFont && t.Parent is Border).Select(t => t.Text).ToList();
            Assert.Equal(2, literals.Count);
            Assert.StartsWith("Write a handoff for a fresh session into the file .peguwire/handoff-", literals[0]);
            Assert.StartsWith("claude 'Read the handoff in .peguwire/handoff-", literals[1]);
            Assert.Contains(layer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Typed into claude first:");
            Assert.Contains(layer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Then run in the new terminal:");

            // Started fresh, its handoff written: the cue's entry in the advice log was acted on (design 28).
            _actions.FreshStarts = true;
            layer.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Start fresh").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            for (var i = 0; i < 100 && (await AdviceLoggedAsync()).FirstOrDefault().Entry?.Acted is null; i++)
                await Task.Delay(20);
            var entry = Assert.Single(await AdviceLoggedAsync()).Entry;
            Assert.Equal((Fili.Peguwire.Sessions.AdviceKinds.Fresh, Fili.Peguwire.Sessions.AdviceEvents.StartedFresh), (entry.Advice, entry.Acted));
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

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task Agents_in_one_working_tree_are_marked_quietly_and_in_the_warning_colour_while_both_work(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            // t1 (claude) and t3 (codex) report the same working tree; t1 works, t3 waits.
            string Label(string agent) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
                $$"""{"v":1,"agent":"{{agent}}","tree":"aaaa000011112222"}"""));
            Terminal With(string address, string agent, string status) => _terminals.Find(address)!.Terminal with
            {
                Name = address == "t1" ? "api" : "api review",
                Labels = new Dictionary<string, string>(_terminals.Find(address)!.Terminal.Labels) { [AgentReport.Label] = Label(agent) },
                Status = new TerminalStatus { State = status }, Reported = true,
            };
            void Sync(string t3Status) => _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = With("t1", "claude", "working"), ["t2"] = _terminals.Find("t2")!.Terminal,
                ["t3"] = With("t3", "codex", t3Status),
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            Sync("idle");
            _vm.CheckAlerts();
            Settle();
            Capture(window, $"shared-tree-quiet-{theme}");

            List<PathIcon> Marks() => [.. view.GetVisualDescendants().OfType<PathIcon>().Where(p => p.Classes.Contains("sharedTree") && p.IsEffectivelyVisible)];
            var quiet = Marks();
            Assert.True(quiet.Count >= 4, $"marked on both agents' rows, tree and list ({quiet.Count})");
            Assert.All(quiet, p => Assert.Same(window.FindResource("FiliTextSecondaryBrush"), p.Foreground));
            Assert.All(quiet, p => Assert.Contains("working tree with", ToolTip.GetTip(p) as string));

            // Both working: the warning colour, and once, a notice naming both.
            Sync("working");
            _vm.CheckAlerts();
            Settle();
            Capture(window, $"shared-tree-working-{theme}");
            Assert.All(Marks(), p => Assert.Same(window.FindResource("FiliWarningTextBrush"), p.Foreground));
            Assert.Equal("Working at once in the same working tree: api, api review. Their edits can overwrite each other.", _vm.Notice);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task An_agent_whose_same_call_keeps_failing_is_marked_quietly_and_said_once(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            // t1 (claude) works, and the same tool call failed twice, then a third time.
            void Sync(int sameFails) => _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = _terminals.Find("t1")!.Terminal with
                {
                    Name = "api",
                    Labels = new Dictionary<string, string>(_terminals.Find("t1")!.Terminal.Labels)
                    {
                        [AgentReport.Label] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
                            $$"""{"v":1,"agent":"claude","sameFails":{{sameFails}}}""")),
                    },
                    Status = new TerminalStatus { State = "working" }, Reported = true,
                },
                ["t2"] = _terminals.Find("t2")!.Terminal, ["t3"] = _terminals.Find("t3")!.Terminal,
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            List<PathIcon> Marks() => [.. view.GetVisualDescendants().OfType<PathIcon>().Where(p => p.Classes.Contains("mayBeStuck") && p.IsEffectivelyVisible)];
            _vm.Computers.All.Single().KnownCoreId = "core-1"; // as when its core was last reached: the advice log files by it

            Sync(2);
            _vm.CheckAlerts();
            Settle();
            Assert.Empty(Marks()); // twice may be a retry

            Sync(3);
            _vm.CheckAlerts();
            Settle();
            Capture(window, $"may-be-stuck-{theme}");
            var marks = Marks();
            Assert.True(marks.Count >= 2, $"marked on the tree's row and the agents list's ({marks.Count})");
            Assert.Contains(marks, p => p.FindAncestorOfType<TreeView>()?.Name == "Tree"); // the tree's row itself
            Assert.All(marks, p => Assert.Same(window.FindResource("FiliTextSecondaryBrush"), p.Foreground));
            Assert.All(marks, p => Assert.Equal("May be stuck: the same tool call failed 3 times this turn.", ToolTip.GetTip(p) as string));
            Assert.Equal("api may be stuck: the same tool call keeps failing.", _vm.Notice);
            // Logged on this device as shown (design 28): what it fired on, never the terminal's name.
            var logged = await AdviceLoggedAsync();
            var entry = Assert.Single(logged).Entry;
            Assert.Equal((Fili.Peguwire.Sessions.AdviceKinds.Stuck, 3), (entry.Advice, entry.Facts.SameFails));
            Assert.DoesNotContain("api", File.ReadAllText(Directory.EnumerateFiles(Path.Combine(_dir, "advice")).Single()));
            Assert.Null(entry.Acted);

            // The person opens api: the advice was acted on, opened.
            _vm.SelectedNode = _terminals.Find("t1");
            Settle();
            _vm.CheckAlerts();
            for (var i = 0; i < 100 && (await AdviceLoggedAsync()).Single().Entry.Acted is null; i++)
                await Task.Delay(20);
            Assert.Equal(Fili.Peguwire.Sessions.AdviceEvents.Opened, (await AdviceLoggedAsync()).Single().Entry.Acted);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>The advice this device logged, once a write has landed (it is written off the UI thread).</summary>
    async Task<IReadOnlyList<(string CoreId, Fili.Peguwire.Sessions.AdviceEntry Entry)>> AdviceLoggedAsync()
    {
        for (var i = 0; i < 100; i++)
        {
            if (Fili.Peguwire.Sessions.AdviceLog.ReadAll(_dir, []) is { Count: > 0 } logged)
                return logged;
            await Task.Delay(20);
        }
        return [];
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
                new LinuxReporter(), _vm.ConfirmSetup!) { ClearAdvice = _vm.ClearAdviceLogAsync },
        };
        // A log of advice shown, to clear (design 28 §3).
        Directory.CreateDirectory(Path.Combine(_dir, "advice"));
        File.WriteAllText(Path.Combine(_dir, "advice", "core-1.json"), """{"v":1,"entries":[{"advice":"stuck","at":5}]}""");
        var view = new SettingsView { DataContext = settings };
        var settingsWindow = Show(view, 720, 640);
        try
        {
            var pages = view.FindControl<TabControl>("Pages")!;
            pages.SelectedItem = view.FindControl<TabItem>("AgentsPage");
            Settle();
            Capture(settingsWindow, "settings-agents-dark");

            // A row per agent; only Claude, whose folder is there, offers Set up.
            var setUp = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Content as string == "Set up…").ToList();
            Assert.Equal("Claude Code", ((Fili.Peguwire.AgentSetup.AgentSetupRowViewModel)Assert.Single(setUp).DataContext!).Title);
            var rows = view.GetVisualDescendants().OfType<Grid>().Where(g => g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel && g.Parent is StackPanel).ToList();
            Assert.Equal(Enum.GetValues<Fili.Peguwire.AgentSetup.SetupAgent>().Length, rows.Count);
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

            // The advice log is said to exist, and Clear deletes it.
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.StartsWith("Peguwire keeps a log of the advice it shows") == true);
            var clear = view.FindControl<Button>("ClearAdviceButton")!;
            Assert.True(clear.IsEffectivelyVisible);
            clear.Command!.Execute(null);
            for (var i = 0; i < 100 && settings.AgentSetup!.AdviceMessage.Length == 0; i++)
                await Task.Delay(20);
            Settle();
            Assert.Empty(Fili.Peguwire.Sessions.AdviceLog.ReadAll(_dir, []));
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "The advice log is cleared.");
            Capture(settingsWindow, "settings-agents-advice-cleared-dark");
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
    public async Task Giving_access_says_which_network_the_address_is_on_and_warns_before_a_public_one()
    {
        App.ApplyTheme(Themes.Dark);
        var window = Show(Pairing.PairingDialogs.PairDevice([new NetworkLetIn()], null, () => { }), 560, 900);
        try
        {
            TextBlock Shown(string text) => window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == text);
            Assert.True(Shown(NetworkLetIn.ServerWarning).IsEffectivelyVisible);
            Assert.True(Shown(NetworkLetIn.PrivateNote).IsEffectivelyVisible);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == NetworkLetIn.PublicNote);

            window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "198.51.100.7 (ZeroTier One)"))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Capture(window, "pair-give-public-network");

            Assert.Contains(window.GetVisualDescendants().OfType<TextBox>(), b => b.Text == "198.51.100.7");
            Assert.True(Shown(NetworkLetIn.PublicNote).IsEffectivelyVisible);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == NetworkLetIn.PrivateNote && t.IsVisible);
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
        Pairing.PairingDialogs.Networks = () => [new Transport.LocalNetwork.VirtualNetwork("ZeroTier", "198.51.100.63")];
        var window = Show(Pairing.PairingDialogs.PairDevice([new OfferingLetIn()], null, () => { }), 560, 760);
        try
        {
            RadioButton Choice(string text) => window.GetVisualDescendants().OfType<RadioButton>().Single(r => Equals(r.Content, text));
            TextBox Address() => window.GetVisualDescendants().OfType<TextBox>().Single(t => Avalonia.Automation.AutomationProperties.GetName(t) == Localization.Texts.Tr.Pair_Address);
            bool Says(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);

            // On this network by default, with this network's address.
            Assert.True(Choice(Localization.Texts.Tr.Pair_WhereHere).IsChecked);
            Assert.Equal("192.0.2.20", Address().Text);

            Choice(Localization.Texts.Tr.Pair_WhereAway).IsChecked = true;
            Settle();
            Assert.Equal("198.51.100.63", Address().Text);
            Assert.True(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_WhereVpnNote, "ZeroTier")));
            Capture(window, "pair-away-dark");

            Choice(Localization.Texts.Tr.Pair_WhereHere).IsChecked = true;
            Settle();
            Assert.Equal("192.0.2.20", Address().Text);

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

    [AvaloniaFact]
    public async Task While_the_code_waits_it_says_what_the_server_saw_and_stops_asking_once_closed()
    {
        App.ApplyTheme(Themes.Dark);
        var letIn = new OfferingLetIn { Seen = new("198.51.100.7 reached this computer's SSH server at 18:00:46, but its key was not accepted.", true) };
        var window = Show(Pairing.PairingDialogs.PairDevice([letIn], null, () => { }, arrivals: new FakeArrivals()), 560, 860);
        var closed = false;
        try
        {
            window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, Localization.Texts.Tr.Pair_AddKey))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            TextBlock? Said() => window.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Text == letIn.Seen!.Text && t.IsVisible);
            for (var i = 0; i < 60 && Said() is null; i++)
            {
                await Task.Delay(100);
                Settle();
            }

            Assert.NotNull(Said());
            Capture(window, "pair-code-server-saw");
            AssertNoProblems();

            window.Close();
            closed = true;
            // A question already on its way when it closed may still land; none may start after.
            await Task.Delay(500);
            Settle();
            var asked = Volatile.Read(ref letIn.Asked);
            for (var i = 0; i < 40; i++)
            {
                await Task.Delay(100);
                Settle();
            }

            Assert.Equal(asked, Volatile.Read(ref letIn.Asked));
        }
        finally
        {
            if (!closed)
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
        public string DefaultHost => "192.0.2.20";
        public int DefaultPort => 22;
        public Transport.PairingOffer Offer(string deviceName, string host, int port) =>
            new("k1", Transport.PairingLink.Write("ssh", "{}"u8.ToArray()), $"Connects to me@{host}.", new bool[21, 21]);
        public IReadOnlyList<Transport.PairedDevice> Devices() => [];
        public bool Refuses { get; set; }

        /// <summary>What the server is said to have seen, and how often it was asked.</summary>
        public Transport.AddressNote? Seen { get; set; }
        public int Asked;
        public Transport.AddressNote? ServerNote(DateTimeOffset since, TimeSpan waited)
        {
            Interlocked.Increment(ref Asked);
            return Seen;
        }

        public void Unpair(string id)
        {
            if (Refuses)
                throw new InvalidOperationException("refused");
            Unpaired.Add(id);
        }
    }

    /// <summary>An SSH way in whose server limits accounts, on a machine with Wi-Fi (Private) and ZeroTier (Public).</summary>
    sealed class NetworkLetIn : Transport.IPairingMethod
    {
        public const string ServerWarning = "The SSH server lets in only some groups.";
        public const string PrivateNote = "192.0.2.20 is on Wi-Fi, a private network.";
        public const string PublicNote = "198.51.100.7 is on ZeroTier One, a public network.";
        public string Kind => "ssh";
        public string Name => "SSH";
        public string? Unavailable => null;
        public string Explain => "Lets a device run hc connect --session main.";
        public IReadOnlyList<string> Notes => [];
        public IReadOnlyList<string> Warnings => [ServerWarning];
        public string DefaultHost => "192.0.2.20";
        public int DefaultPort => 22;
        public IReadOnlyList<Transport.LocalNetwork.LocalAddress> Addresses =>
            [new("192.0.2.20", "Wi-Fi", "{A}"), new("198.51.100.7", "ZeroTier One", "{B}")];
        public Transport.AddressNote? DescribeAddress(string host) => host switch
        {
            "192.0.2.20" => new(PrivateNote, false),
            "198.51.100.7" => new(PublicNote, true),
            _ => null,
        };
        public Transport.PairingOffer Offer(string deviceName, string host, int port) => throw new NotSupportedException();
        public IReadOnlyList<Transport.PairedDevice> Devices() => [];
        public void Unpair(string id) { }
    }

    sealed class FakeLetIn(string name = "SSH", string? unavailable = null) : Transport.IPairingMethod
    {
        public string Kind => "ssh";
        public string Name => name;
        public string? Unavailable => unavailable;
        public string Explain => "Lets a device run hc connect --session main.";
        public IReadOnlyList<string> Notes => ["Adds one line to ~/.ssh/authorized_keys."];
        public string DefaultHost => "192.0.2.20";
        public int DefaultPort => 22;
        public Transport.PairingOffer Offer(string deviceName, string host, int port) => throw new NotSupportedException();
        public IReadOnlyList<Transport.PairedDevice> Devices() => [new("p1", "Pixel 8")];
        public void Unpair(string id) { }
    }

    sealed class FakeJoin : Pairing.IComputerJoining
    {
        public Transport.PairedMachine? Machine => null;
        public IReadOnlyList<Transport.PairedMachine> Machines => [new("desk", "192.0.2.30", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh")];
        public string? Pair(string link) => null;
        public Task<Pairing.PairingCheckResult> CheckAsync(string link, CancellationToken ct = default) =>
            Task.FromResult(new Pairing.PairingCheckResult(false, null, null, null, ""));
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
        public Task<string?> SendAsync(string address, string line) => Task.FromResult<string?>(null);

        /// <summary>A fresh start goes through: the agent ends its turn, its handoff is there, and the new terminal starts.</summary>
        public bool FreshStarts { get; set; }

        public Task<(bool Ended, string? Error)> SendAndWaitAsync(string address, string line, TimeSpan limit, CancellationToken cancellationToken = default) =>
            Task.FromResult(FreshStarts ? (true, (string?)null) : (false, (string?)"not here"));

        public Task<bool?> FileExistsAsync(string path, string? cwd, string? on) => Task.FromResult<bool?>(FreshStarts ? true : null);

        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options) =>
            Task.FromResult<(string?, string?)>(FreshStarts ? ("t9", null) : (null, "not here"));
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
