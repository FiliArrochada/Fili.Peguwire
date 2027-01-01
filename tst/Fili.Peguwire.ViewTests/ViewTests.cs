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
    readonly TempFolder _dir = new("peguwire-views-");
    readonly ConnectionSupervisor _supervisor = new(new HerdrOptions());
    readonly TerminalListViewModel _terminals;
    readonly RecordingActions _actions = new() { TurnEnds = (false, "not here") }; // no fresh start unless a test lets one through
    readonly WorkspaceStore _store;
    readonly Pasture.FlockStore _flock;
    readonly MainViewModel _vm;
    readonly MachineRegistry _computers;
    readonly SettingsStore _settings;
    readonly ProblemSink _problems = new();
    readonly TestMachines _machineSource = new() { Connects = true };

    public ViewTests()
    {
        OpenWindows.Track();
        // The guide's pictures in another language (fra, por, spa): every test of a run draws in it. Only for
        // captures: several tests assert English words.
        if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE_LANGUAGE") is { Length: > 0 } language)
            Localization.Localizer.Instance.SetLanguage(language);
        var ui = new InlineDispatcher();
        var settings = _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        // A returning person's: no one-time tip over every view (the tips' own test clears this).
        settings.Update(s => s with { TipsSeen = [Shell.Tips.States, Shell.Tips.Palette, Shell.Tips.KeepsRunning], GetStartedHidden = true });
        _terminals = new TerminalListViewModel(ui);
        var store = _store = new WorkspaceStore(new MemoryDocuments(), ui);
        var connection = new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui);
        _flock = new Pasture.FlockStore(new MemoryDocuments(), ui, TimeProvider.System, actions: _actions);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor, connection, _terminals, store,
            new MachinesViewModel(_machineSource, ui, NullLogger.Instance), _actions, _flock);
        _vm = new MainViewModel(_computers = new MachineRegistry(machine), settings, ui, () => new BlankView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher());
    }

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public void The_board_page_shows_each_agents_line_its_lanes_checks_grants_as_hearsay_and_leases_and_show_goes_to_a_terminal(string theme)
    {
        App.ApplyTheme(theme);
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "working") with { Name = "lead", Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } },
            ["t2"] = T("t2", status: "blocked") with { Name = "api", Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "worker" } },
            ["t3"] = T("t3") with { Name = "helper" },
        });
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var board = BoardDocument.Empty.WithTask("t2", "Adding tests for the parser", now)
            .Lane("tests", "worker").Next!.Queue("tests", "Cache tests", null).Next!.Queue("tests", "Exporter", "t3").Next!.Give("tests", "1", "t2", now).Next!
            .Check("Check on the workers", now + 1_800_000).Next!
            .Grant("worker", "you may commit until noon", now + 3_600_000, now).Next!
            .Grant("t3", "you may push", now + 3_600_000, now).Next!
            .WrittenBy("t1", now);
        board = board with { Grants = new List<BoardGrant> { board.Grants[0], board.Grants[1] with { Until = now - 60_000 } } };
        var live = new HashSet<string> { "t1", "t2", "t3" };
        var leases = LeasesDocument.Empty.Take("stryker", "t2", 3_600_000, 0, null, live, now, queue: false).Next!
            .Take("stryker", "t3", 3_600_000, 0, null, live, now, queue: true).Next!;
        TerminalItemViewModel? shown = null;
        var page = new BoardViewModel("desk", () => board, () => _terminals.Items.ToList(), TimeProvider.System, item => { shown = item; return Task.CompletedTask; },
            () => leases);
        var view = new BoardView { DataContext = page };
        var window = Show(view, 720, 900);
        try
        {
            var words = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Inlines is { Count: > 0 } runs ? string.Concat(runs.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)) : t.Text).ToList();
            foreach (var expected in new[] { "Adding tests for the parser", Tr.Board_NoTask, Tr.Board_Grants, Tr.Board_GrantsNote, "you may commit until noon", Tr.Board_NoWaits })
                Assert.Contains(words, w => w is not null && w.Contains(expected, StringComparison.Ordinal));
            Assert.Contains(words, w => w is not null && w.Contains(Fmt(Tr.Board_GivenTo, "api"), StringComparison.Ordinal));
            // Leases (design 39 §2): who holds each, who waits; nothing to press.
            foreach (var expected in new[] { Tr.Board_Leases, Tr.Board_LeasesNote, "stryker", Fmt(Tr.Board_LeaseWaiting, "helper") })
                Assert.Contains(words, w => w is not null && w.Contains(expected, StringComparison.Ordinal));
            Assert.False(view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Tr.Board_NoLeases).IsVisible);
            Assert.Empty(view.FindControl<ItemsControl>("LeaseList")!.GetVisualDescendants().OfType<Button>());
            // The ended grant is dimmed through the shared class, never by hand.
            var grantRows = view.GetVisualDescendants().OfType<StackPanel>().Where(p => p.DataContext is BoardGrantRow).ToList();
            Assert.Equal(new[] { false, true }, grantRows.Select(r => r.Classes.Contains("ended")));
            // Every Show is an icon button whose name and tooltip say whose terminal it shows, and goes to it.
            var shows = view.GetVisualDescendants().OfType<Button>().Where(b => b.Command is not null && b.Name != "CloseButton").ToList();
            Assert.Equal(new[] { "lead", "api", "helper" }.Select(n => ((string?)Fmt(Tr.Board_ShowAgent, n), (string?)Fmt(Tr.Board_ShowAgent, n))),
                shows.Select(b => (AutomationProperties.GetName(b), ToolTip.GetTip(b) as string)));
            shows[1].Command!.Execute(null);
            Assert.Equal("t2", shown?.Address);
            Capture(window, $"board-{theme}");
        }
        finally
        {
            window.Close();
            App.ApplyTheme(Themes.Dark);
        }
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

    /// <summary>A button's words: its text, or, where an icon leads it, the name that says them.</summary>
    static string? Words(Button b) => b.Content as string ?? AutomationProperties.GetName(b);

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
    /// A picture the guide uses, in the dark theme the test runs in and then in the light one (as
    /// <c>&lt;name&gt;-dark</c> and <c>-light</c>), back in dark after; nothing at all when not capturing.
    /// </summary>
    static void CaptureForGuide(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("PEGUWIRE_CAPTURE") is not { Length: > 0 })
            return;
        Capture(window, name + "-dark");
        App.ApplyTheme(Themes.Light);
        Capture(window, name + "-light");
        App.ApplyTheme(Themes.Dark);
        Settle();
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
        Assert.False(_vm.Notices.NoticeIsError, _vm.Notices.RecentNotices.FirstOrDefault()?.Text); // a dialog that failed to open says so here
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
        Assert.Equal((1, 1), (_vm.StatusBar.NeedsYouCount, _vm.StatusBar.DoneCount));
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
    /// The companion's panel (design 29, 16 § 3c): its button only where a head turned it on, the panel docked at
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
                    StoreFolder = Path.Combine(_dir.Path, "companion"),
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
            companion.Notes.Draft = "the relay key rotates on Fridays";
            companion.Notes.Save();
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
            Assert.Contains(Spoken(view), s => s.Line.Contains(Tr.Companion_NobodyWaits, StringComparison.Ordinal));

            // The notes' buttons reach the notes (their bindings are by name, which only a click proves): an
            // answer copied to the draft, the note taken to edit, then deleted.
            Button Named(string name) => view.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == name);
            void Click(Button b) => b.Command!.Execute(b.CommandParameter);
            Click(view.GetVisualDescendants().OfType<Button>().Last(b => AutomationProperties.GetName(b) == Tr.Companion_CopyToNote)); // the answer
            Assert.True(companion.Notes.DraftFromConversation);
            Assert.Contains(Tr.Companion_NobodyWaits, companion.Notes.Draft, StringComparison.Ordinal);
            Click(Named(Tr.Companion_NoteEdit));
            Assert.Equal("the relay key rotates on Fridays", companion.Notes.Draft);
            Click(Named(Tr.Companion_NoteDelete));
            Settle();
            Assert.Empty(companion.Notes.Rows);
            companion.Notes.Draft = "the relay key rotates on Fridays";
            companion.Notes.Save();
            Settle();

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
    /// Peguwire's own speech model (D75) in the panel: the offer says its size, the download shows how far it is and
    /// can be cancelled, and only a downloaded one can be removed. Each control shows only in its own state.
    /// </summary>
    [AvaloniaFact]
    public async Task The_speech_model_s_offer_progress_and_removal_show_each_in_its_turn()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        Window? extra = null;
        try
        {
            var book = new Companion.Proposals.ProposalBook();
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir.Path, "companion") },
                _computers, new InlineDispatcher(), _settings, book, NullLogger.Instance);
            var ear = new DownloadableEar();
            companion.Listener = new Voice.Listener(() => ear, new Voice.Speaker(() => null));
            companion.Toggle();
            Settle();
            var pane = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "CompanionPane");
            var settings = Show(new Companion.CompanionSettingsView { DataContext = companion }, 600, 700);
            extra = settings;
            bool Shown(string name) => new[] { (Visual)pane, settings }.SelectMany(v => v.GetVisualDescendants()).OfType<Control>()
                .Single(c => c.Name == name).IsEffectivelyVisible;
            void Only(string? name)
            {
                Settle();
                foreach (var each in new[] { "DownloadVoiceButton", "VoiceModelRow", "RemoveVoiceModelButton" })
                    Assert.True(Shown(each) == (each == name), $"{each}, when only {name ?? "none"} should show");
            }
            Only(null);

            await companion.TalkAsync();
            Only("DownloadVoiceButton");
            var offer = pane.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DownloadVoiceButton");
            Assert.Contains("190", offer.Content as string, StringComparison.Ordinal);
            Assert.Equal(offer.Content, AutomationProperties.GetName(offer));
            Capture(window, "companion-voice-offer");

            var downloading = companion.VoiceDownload.DownloadAsync();
            companion.VoiceDownload.ModelProgress = 0.4;
            Only("VoiceModelRow");
            var cancel = pane.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CancelVoiceModelButton");
            Assert.InRange(cancel.TranslatePoint(new Point(cancel.Bounds.Width, 0), pane)!.Value.X, 1, pane.Bounds.Width); // not cut off
            Capture(window, "companion-voice-download");
            ear.Finish.SetResult();
            await downloading;
            Only("RemoveVoiceModelButton");
            companion.VoiceDownload.RemoveModel();
            Only(null);
            AssertNoProblems();
        }
        finally
        {
            extra?.Close();
            _vm.Companion = null;
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// Settings › Companion: the panel's button opens the Settings window at its page, which acts at once; every part is
    /// named for a screen reader; Enter in a server's box uses it, and does not press the window's Save and lose it.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task The_companion_s_settings_are_a_page_of_the_settings_window(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        Window? dialog = null;
        try
        {
            main.Dialogs = new WindowDialogHost(window);
            TabItem Page() => window.OwnedWindows.Single().GetVisualDescendants().OfType<TabItem>().Single(t => t.Name == "CompanionPage");
            _vm.OpenSettingsCommand.Execute(null);
            Settle();
            Assert.False(Page().IsVisible); // no companion: no page
            window.OwnedWindows.Single().Close();
            Settle();

            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions
                {
                    StoreFolder = Path.Combine(_dir.Path, "companion"),
                    ClaudeFound = () => true,
                    ClaudeSelfTest = _ => Task.FromResult(false),
                    MakeServer = (_, _) => null, // refuses every address, and says so
                },
                _computers, new InlineDispatcher(), _settings, new Companion.Proposals.ProposalBook(), NullLogger.Instance);
            _vm.OpenSettingsCommand.Execute(null);
            Settle();
            Assert.True(Page().IsVisible);
            Assert.False(Page().IsSelected); // from the window's own button: its first page
            window.OwnedWindows.Single().Close();
            companion.Toggle();
            Settle();

            var open = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "OpenSettingsButton" && b.IsEffectivelyVisible);
            open.Command!.Execute(null);
            Settle();
            dialog = window.OwnedWindows.Single();
            Assert.True(Page().IsSelected);
            var view = dialog.GetVisualDescendants().OfType<Companion.CompanionSettingsView>().Single();
            Assert.True(view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "TestClaudeButton").IsEffectivelyVisible);
            Capture(dialog, $"settings-companion-{theme}");
            AutomationControlType[] needWords = [AutomationControlType.Button, AutomationControlType.Edit, AutomationControlType.ComboBox,
                AutomationControlType.CheckBox, AutomationControlType.List];
            Assert.DoesNotContain(Spoken(view), s => needWords.Contains(s.Peer.GetAutomationControlType()) && s.Peer.IsControlElement()
                                                     && !s.Peer.IsOffscreen() && string.IsNullOrWhiteSpace(s.Peer.GetName()));

            var address = view.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "ServerAddressBox");
            address.Text = "http://192.0.2.1:1234/v1";
            address.Focus();
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Settle();
            Assert.Single(window.OwnedWindows); // still open
            var said = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "SettingsMessage");
            Assert.Equal(Tr.Companion_ServerRefused, said.Text);
            Assert.True(said.IsEffectivelyVisible);
            var page = view.GetVisualAncestors().OfType<TabControl>().First();
            Assert.InRange(said.TranslatePoint(new Point(0, said.Bounds.Height), page)!.Value.Y, 1, page.Bounds.Height); // in sight, not scrolled away
            AssertNoProblems();
        }
        finally
        {
            dialog?.Close();
            _vm.Companion = null;
            await DoneAsync(window);
        }
    }

    /// <summary>A BR6 setup whose model is downloaded at once.</summary>
    sealed class InstantLocal : Companion.Brains.ILocalBrainSetup
    {
        public Companion.Brains.LocalModelInfo Model { get; } = new("Tiny 1B", 1_234_000_000, "Apache-2.0", "its publisher");
        public Companion.Brains.LocalUnavailable Why => Companion.Brains.LocalUnavailable.None;
        public bool Downloaded { get; private set; }
        public Companion.Brains.IBrain? Brain => null;
        public Task<Companion.Brains.LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
        {
            Downloaded = true;
            return Task.FromResult(Companion.Brains.LocalDownload.Done);
        }
        public void Remove() => Downloaded = false;
    }

    /// <summary>
    /// BR6's block in the companion's settings, bound to its own view model: what the model is, the download
    /// button until it is here, then the remove button; a device that cannot run BR6 shows no block.
    /// </summary>
    [AvaloniaFact]
    public async Task The_local_models_block_shows_what_it_is_and_its_download_then_its_removal()
    {
        App.ApplyTheme(Themes.Dark);
        var companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions
            {
                StoreFolder = Path.Combine(_dir.Path, "companion"),
                MakeLocal = (_, _) => new InstantLocal(),
            },
            _computers, new InlineDispatcher(), _settings, new Companion.Proposals.ProposalBook(), NullLogger.Instance);
        var settings = Show(new Companion.CompanionSettingsView { DataContext = companion }, 600, 900);
        try
        {
            Control Named(string name) => settings.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name);
            Assert.True(Named("LocalAboutText").IsEffectivelyVisible);
            Assert.Contains("Tiny 1B", ((TextBlock)Named("LocalAboutText")).Text, StringComparison.Ordinal);
            Assert.True(Named("DownloadLocalButton").IsEffectivelyVisible);
            Assert.False(Named("RemoveLocalButton").IsEffectivelyVisible);

            var download = (Button)Named("DownloadLocalButton");
            download.Command!.Execute(download.CommandParameter);
            Settle();
            Assert.False(Named("DownloadLocalButton").IsEffectivelyVisible);
            Assert.True(Named("RemoveLocalButton").IsEffectivelyVisible);
            Assert.Equal(Tr.Companion_LocalReady, companion.Message);

            var remove = (Button)Named("RemoveLocalButton");
            remove.Command!.Execute(remove.CommandParameter);
            Settle();
            Assert.True(Named("DownloadLocalButton").IsEffectivelyVisible);
            Assert.Equal(Tr.Companion_LocalRemoved, companion.Message);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(settings);
        }
    }

    /// <summary>A recogniser whose model can be downloaded, and is once told to finish.</summary>
    sealed class DownloadableEar : Common.ISpeechIn, Common.ISpeechModel
    {
        public TaskCompletionSource Finish { get; } = new();
        public string Engine => "fake";
        public bool Refused => false;
        public bool Downloaded { get; private set; }
        public bool CanListen(string language) => Downloaded;
        public bool CanDownload(string language) => !Downloaded;
        public Common.ISpeechModel? Model => this;
        public Companion.Brains.LocalModelInfo Info { get; } = new("Tiny ear", 190_000_000, "MIT", "its maker");
        public Task<string?> ListenAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish = default) =>
            Task.FromResult<string?>(null);

        public async Task<Companion.Brains.LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
        {
            await Finish.Task;
            Downloaded = true;
            return Companion.Brains.LocalDownload.Done;
        }

        public void Remove() => Downloaded = false;
    }

    /// <summary>
    /// A brain's answer shows the Markdown subset (D97): bold, inline code in the monospace font and list items, its spoken
    /// name without marks, and nothing in it a link; the person's own words stay as typed.
    /// </summary>
    [AvaloniaFact]
    public async Task A_brains_answer_shows_bold_code_and_lists_and_is_said_without_marks()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        try
        {
            var book = new Companion.Proposals.ProposalBook();
            _vm.UseProposals(book, new Companion.Proposals.ConsentGate(book));
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir.Path, "companion") },
                _computers, new InlineDispatcher(), _settings, book, NullLogger.Instance);
            companion.Toggle();
            const string answer = "Two terminals need you:\n- **helper** wants you to run `git push`\n- **worker** wants you to *look*\nSee [the guide](https://example.com).";
            companion.Lines.Add(new Companion.CompanionLine(Tr.Companion_You, "**not formatted**", IsPerson: true, IsState: false, Usage: null));
            companion.Lines.Add(new Companion.CompanionLine(Tr.Companion_ClaudeName, answer, IsPerson: false, IsState: false, Usage: null));
            Settle();

            var view = window.GetVisualDescendants().OfType<Companion.CompanionView>().Single();
            var block = view.GetVisualDescendants().OfType<SelectableTextBlock>().Single(b => b.Name == "AnswerBlock" && b.IsEffectivelyVisible);
            var runs = block.Inlines!.OfType<Avalonia.Controls.Documents.Run>().ToList();
            Assert.Equal(Avalonia.Media.FontWeight.Bold, runs.Single(r => r.Text == "helper").FontWeight);
            Assert.Contains("Mono", runs.Single(r => r.Text == "git push").FontFamily.ToString(), StringComparison.Ordinal);
            Assert.Equal(Avalonia.Media.FontStyle.Italic, runs.Single(r => r.Text == "look").FontStyle);
            Assert.Equal(3, block.Inlines!.OfType<Avalonia.Controls.Documents.LineBreak>().Count());
            Assert.Contains(runs, r => r.Text!.Contains("[the guide](https://example.com)", StringComparison.Ordinal));
            Assert.Equal(Companion.AnswerMarkdown.Plain(answer), AutomationProperties.GetName(block));
            Assert.DoesNotContain("*", AutomationProperties.GetName(block), StringComparison.Ordinal);
            // The person's words: plain, marks and all.
            Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(), b => b.IsEffectivelyVisible && b.Text == "**not formatted**");
            Capture(window, "companion-answer-dark");
            AssertNoProblems();
        }
        finally
        {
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
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir.Path, "companion") },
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

    /// <summary>
    /// The stop's button reaches a dialog too (FR-17; design 29's 09, residual risks): while a turn runs, every dialog
    /// shows it above its content, and it stops as the panel's does; with no turn running it is hidden.
    /// </summary>
    [AvaloniaFact]
    public async Task The_companion_s_stop_button_shows_in_an_open_dialog_while_a_turn_runs()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        Window? dialog = null;
        try
        {
            main.Dialogs = new WindowDialogHost(window);
            var book = new Companion.Proposals.ProposalBook();
            var companion = _vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir.Path, "companion") },
                _computers, new InlineDispatcher(), _settings, book, NullLogger.Instance);
            Assert.NotNull(book.Add(new Companion.Proposals.AnswerPlan { Computer = "core-a", Address = "t2", Started = 1, Seq = 1, Agent = "claude", Text = "yes" }));

            _vm.OpenSettingsCommand.Execute(null);
            Settle();
            dialog = window.OwnedWindows.Single();
            var stop = dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DialogStopButton");
            Assert.False(stop.IsVisible); // no turn: nothing to stop
            companion.Busy = true;
            Settle();
            Assert.True(stop.IsVisible);
            Assert.Equal(Tr.Companion_Stop, AutomationProperties.GetName(stop));
            stop.Command!.Execute(null);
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

    /// <summary>
    /// A phone's or a page's dialog is an overlay in the one view: it takes keyboard focus, Tab goes round
    /// it and never reaches what is behind the scrim, and Escape closes it with focus back where it was.
    /// </summary>
    [AvaloniaFact]
    public async Task An_overlay_dialog_keeps_the_keyboard_and_gives_it_back_on_escape()
    {
        App.ApplyTheme(Themes.Dark);
        var behind = new Button { Content = "Behind" };
        var layer = new Panel { IsVisible = false };
        var window = Show(new Panel { Children = { new StackPanel { Children = { behind, new Button { Content = "Also behind" } } }, layer } }, 400, 700);
        try
        {
            behind.Focus(NavigationMethod.Tab);
            var host = new OverlayDialogHost(layer);
            var field = new TextBox { Text = "name" };
            var shown = host.ShowAsync("Rename", _ => new StackPanel { Children = { field, new Button { Content = "Cancel" }, new Button { Content = "Rename" } } });
            Settle();
            Visual? Focused() => window.FocusManager?.GetFocusedElement() as Visual;
            Assert.Same(field, Focused());

            // Round the dialog forwards past its last stop, then backwards past its first.
            var stops = new List<string>();
            foreach (var back in new[] { false, false, false, false, true, true, true, true })
            {
                window.KeyPressQwerty(PhysicalKey.Tab, back ? RawInputModifiers.Shift : RawInputModifiers.None);
                Settle();
                var now = Focused();
                stops.Add(now is ContentControl { Content: string words } ? words : now is TextBox ? "field" : now?.GetType().Name ?? "nothing");
                Assert.True(now is not null && layer.IsVisualAncestorOf(now), $"Tab went behind the dialog: {string.Join(", ", stops)}");
            }
            Assert.Equal(["Cancel", "Rename", "field", "Cancel", "field", "Rename", "Cancel", "field"], stops);

            // Escape with a modifier is someone else's chord, as in a window: the dialog stays.
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.Shift);
            Settle();
            Assert.False(shown.IsCompleted);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.True(shown.IsCompleted);
            Assert.Null(await shown);
            Assert.False(layer.IsVisible);
            Assert.Same(behind, Focused());
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// Every question built in code (<see cref="ShellDialogs"/>, <see cref="DialogParts"/>) is alike: on an overlay its
    /// title is its heading; Cancel is the default and Escape, and only the action says yes; a message's OK closes it.
    /// </summary>
    [AvaloniaFact]
    public async Task A_question_built_in_code_heads_itself_cancels_by_default_and_a_messages_ok_closes_it()
    {
        App.ApplyTheme(Themes.Dark);
        var layer = new Panel { IsVisible = false };
        var owner = new Panel { Children = { layer } };
        var window = Show(owner, 400, 700);
        try
        {
            var host = new OverlayDialogHost(layer);
            var ask = new ShellDialogs(owner, () => host);
            static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            var asked = ask.Confirm("End t1?", "It stops.", "End");
            Settle();
            var buttons = layer.GetVisualDescendants().OfType<Button>().ToList();
            var cancel = Assert.Single(buttons, b => b.IsCancel);
            var end = Assert.Single(buttons, b => Words(b) == "End");
            Assert.True(cancel.IsDefault);
            Assert.False(end.IsDefault || end.IsCancel);
            // The overlay's card heads it; the body does not say it again.
            Assert.Single(layer.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "End t1?");
            Click(end);
            Settle();
            Assert.True(await asked);

            var told = ask.Inform("Restart", "Could not.");
            Settle();
            Click(Assert.Single(layer.GetVisualDescendants().OfType<Button>()));
            Settle();
            Assert.True(told.IsCompleted);
            Assert.False(layer.IsVisible);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>New terminal opens on its folder (owner, 2026-12-16): after the computer and workspace, before the program, and it has the keyboard.</summary>
    [AvaloniaFact]
    public async Task New_terminal_opens_on_its_folder()
    {
        App.ApplyTheme(Themes.Dark);
        var layer = new Panel { IsVisible = false };
        var window = Show(layer, 560, 900);
        try
        {
            var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
                computers: [new("local", "This computer", false), new("box", "box", true)], computer: "local") { Folder = @"D:\work" };
            var shown = new OverlayDialogHost(layer).ShowAsync("New terminal", _ => new NewTerminalView { DataContext = dialog });
            Settle();

            var folder = layer.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "FolderBox");
            Assert.Same(folder, window.FocusManager?.GetFocusedElement());
            double Y(Visual v) => v.TranslatePoint(new Point(0, 0), layer)!.Value.Y;
            var visible = layer.GetVisualDescendants().OfType<InputElement>().Where(e => e.IsEffectivelyVisible).ToList();
            var dropdowns = visible.OfType<ComboBox>().Where(c => Y(c) < Y(folder)).ToList();
            Assert.Equal(2, dropdowns.Count); // the computer and the workspace
            var shell = visible.OfType<RadioButton>().First();
            Assert.True(Y(shell) > Y(folder), "the program's choice sits above the folder");

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.Null(await shown);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>Run as administrator is the shell's alone (owner, 2026-12-16): under the Shell choice, gone with Agent.</summary>
    [AvaloniaFact]
    public async Task Run_as_administrator_sits_under_the_shell_choice()
    {
        App.ApplyTheme(Themes.Dark);
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false)], computer: "local");
        var window = Show(new NewTerminalView { DataContext = dialog }, 560, 900);
        try
        {
            double Y(Visual v) => v.TranslatePoint(new Point(0, 0), window)!.Value.Y;
            var box = window.GetVisualDescendants().OfType<CheckBox>().Single();
            var (shell, agent) = (window.GetVisualDescendants().OfType<RadioButton>().First(), window.GetVisualDescendants().OfType<RadioButton>().Last());
            Assert.True(box.IsEffectivelyVisible);
            Assert.True(Y(shell) < Y(box) && Y(box) < Y(agent), "the box sits between Shell and Agent");

            dialog.IsAgent = true;
            Settle();
            Assert.False(box.IsEffectivelyVisible);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>On a phone-width view, Tab from the drawer button reaches the settings gear (an unconfirmed report said never).</summary>
    [AvaloniaFact]
    public async Task On_a_narrow_view_tab_reaches_the_settings_gear()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, 400, 800);
        try
        {
            var menu = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "MenuButton");
            Assert.True(menu.IsEffectivelyVisible); // narrow: the sidebar is a drawer
            Assert.True(menu.Focus(NavigationMethod.Tab));
            var stops = new List<string>();
            for (var i = 0; i < 12 && !stops.Contains(Tr.Main_Settings); i++)
            {
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                Settle();
                var now = window.FocusManager?.GetFocusedElement() as Control;
                stops.Add(now is null ? "nothing" : AutomationProperties.GetName(now) is { Length: > 0 } name ? name : now.GetType().Name);
            }
            Assert.True(stops.Contains(Tr.Main_Settings), $"Tab went {string.Join(", ", stops)}");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// Android's Back arrives as Escape at what has focus: with a row's menu open in the drawer, it closes
    /// the menu and keeps the drawer; the next one closes the drawer (design 14, rows 85 and 91).
    /// </summary>
    [AvaloniaFact]
    public async Task Back_closes_a_rows_menu_first_and_then_the_drawer()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, 400, 800);
        try
        {
            var drawer = view.FindControl<Panel>("DrawerLayer")!;
            view.FindControl<Button>("MenuButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(drawer.IsVisible);

            var dots = drawer.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rowMenu") && b.DataContext is TerminalItemViewModel);
            dots.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            var menu = (ContextMenu?)typeof(MainView).GetField("_openMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view);
            Assert.True(menu is { IsOpen: true });
            // Drawn from the row's entries (MainViewModel.RowMenu): one line, End with its glyph, Move to a submenu.
            var drawn = menu!.Items.OfType<Control>().ToList();
            Assert.Single(drawn.OfType<Separator>());
            var end = drawn.OfType<MenuItem>().Single(i => i.Header as string == Tr.Menu_End);
            Assert.True(end is { IsEnabled: true, Icon: PathIcon });
            Assert.NotEmpty(drawn.OfType<MenuItem>().Single(i => i.Header as string == Tr.Menu_MoveTo).Items);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.False(menu!.IsOpen);
            Assert.True(drawer.IsVisible); // the menu only

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.False(drawer.IsVisible);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaTheory]
    [InlineData(1000, true)]  // the panes' room left by the sidebar (and, at 1280, the companion's panel)
    [InlineData(1600, false)]
    public async Task The_banners_words_keep_their_room_and_its_buttons_go_under_them_when_narrow(int width, bool under)
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width, 800);
        try
        {
            // No hc: every button the banner has, beside a long reason (design 29's 19, 6d).
            var c = _vm.Connection;
            (c.Banner, c.IsNotInstalled, c.HasAction, c.ActionText, c.HasBanner) =
                ("Herdr Core was not found on this computer. Install it, or show Peguwire where it is.", true, true, "Try again", true);
            Settle();
            T Named<T>(string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);
            var words = Named<TextBlock>("BannerText");
            var actions = Named<StackPanel>("BannerActions");
            Capture(window, $"banner-{width}");

            var wordsAt = words.TranslatePoint(default, window)!.Value;
            var actionsAt = actions.TranslatePoint(default, window)!.Value;
            Assert.True(words.Bounds.Width >= 280, $"the banner's words got {words.Bounds.Width} px");
            if (under)
                Assert.True(actionsAt.Y >= wordsAt.Y + words.Bounds.Height - 1, $"the buttons at {actionsAt} sit beside words at {wordsAt}");
            else
                Assert.True(actionsAt.X >= wordsAt.X + words.Bounds.Width - 1, $"the buttons at {actionsAt} sit under words at {wordsAt}");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>An installed copy with a newer version and its notes on the feed.</summary>
    sealed class NotesUpdateClient(string? notes) : Fili.Peguwire.Updates.IUpdateClient
    {
        public string? Unavailable => null;
        public string? CurrentVersion => "0.8.0";
        public string? Notes => notes;
        public Task<string?> CheckAsync(CancellationToken cancellationToken) => Task.FromResult<string?>("0.9.0");
        public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;
        public void ApplyAfterExit(bool restart) { }
        public IReadOnlyList<string> FolderUsers() => [];
    }

    [AvaloniaFact]
    public async Task A_ready_update_says_so_across_the_sidebar_with_its_two_icons_under_the_words()
    {
        App.ApplyTheme(Themes.Dark);
        var ui = new InlineDispatcher();
        var updates = new UpdatesViewModel(new NotesUpdateClient("# 0.9.0\n\n- Sheep sit closer."), _settings, ui);
        var vm = new MainViewModel(_computers, _settings, ui, () => new BlankView(), NullLoggerFactory.Instance, updates, new NoWindowLauncher());
        var main = new MainView { DataContext = vm };
        var window = Show(main);
        try
        {
            await updates.CheckAsync(manual: false);
            Settle();

            var notice = window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "UpdateNotice");
            var words = notice.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == updates.Message);
            Button Named(string name) => notice.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);
            var whatsNew = Named("WhatsNew");
            var apply = Named("ApplyUpdate");
            Assert.True(whatsNew.IsEffectivelyVisible && apply.IsEffectivelyVisible);

            // The words have the notice's whole width, on a line of their own above the icons.
            Assert.Equal(notice.Bounds.Width, words.Bounds.Width, 0.5);
            var wordsBottom = words.TranslatePoint(new Point(0, words.Bounds.Height), notice)!.Value.Y;
            var whatsNewAt = whatsNew.TranslatePoint(default, notice)!.Value;
            var applyAt = apply.TranslatePoint(default, notice)!.Value;
            Assert.True(whatsNewAt.Y >= wordsBottom, $"icons at {whatsNewAt.Y}, words end at {wordsBottom}");

            // Side by side: one row, What's new first, each an icon with its words as tooltip and name.
            Assert.Equal(whatsNewAt.Y, applyAt.Y, 0.5);
            Assert.True(applyAt.X > whatsNewAt.X);
            Assert.Null(whatsNew.Content as string);
            Assert.Null(apply.Content as string);
            Assert.Equal(Tr.Updates_WhatsNew, ToolTip.GetTip(whatsNew));
            Assert.Equal(Tr.Updates_WhatsNew, AutomationProperties.GetName(whatsNew));
            Assert.Equal(updates.ApplyLabel, ToolTip.GetTip(apply));
            Assert.Equal(updates.ApplyLabel, AutomationProperties.GetName(apply));
            Capture(window, "update-ready-dark");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_ready_updates_notes_open_from_the_sidebar_as_words_not_markdown()
    {
        App.ApplyTheme(Themes.Dark);
        var ui = new InlineDispatcher();
        var updates = new UpdatesViewModel(new NotesUpdateClient("# 0.9.0\n\n## What changed\n\n### Improved\n\n- **Sheep sit closer.** As in the [sidebar](https://example.org/x)."), _settings, ui);
        var vm = new MainViewModel(_computers, _settings, ui, () => new BlankView(), NullLoggerFactory.Instance, updates, new NoWindowLauncher());
        var main = new MainView { DataContext = vm };
        var window = Show(main);
        Window? dialog = null;
        try
        {
            main.Dialogs = new WindowDialogHost(window);
            Button WhatsNew() => window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WhatsNew");
            Assert.False(WhatsNew().IsEffectivelyVisible); // nothing ready yet

            await updates.CheckAsync(manual: false);
            Settle();
            Assert.True(WhatsNew().IsEffectivelyVisible);
            WhatsNew().Command!.Execute(null);
            Settle();

            dialog = window.OwnedWindows.Single();
            Assert.Equal(Fmt(Tr.Updates_NotesTitle, "0.9.0"), dialog.Title);
            var words = string.Join("\n", dialog.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Inlines is { Count: > 0 } runs
                ? string.Concat(runs.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)) : t.Text));
            Assert.Contains("Sheep sit closer. As in the sidebar.", words);
            Assert.Contains("Improved", words);
            Assert.DoesNotContain("**", words);
            Assert.DoesNotContain("](", words);
            Assert.DoesNotContain("0.9.0", words.Split('\n')); // the version's own heading: the title says it
            Capture(dialog, "update-notes-dark");
            AssertNoProblems();
        }
        finally
        {
            dialog?.Close();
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
    public async Task A_closed_terminal_leaves_memory()
    {
        // The control's cursor timer keeps it alive until it is closed: every terminal ever shown stayed.
        var window = new Window { Width = 400, Height = 200 };
        window.Show();
        var shown = new List<WeakReference>();
        for (var i = 0; i < 4; i++)
            shown.Add(await ShowAndCloseAsync(window));
        // One more on screen, so nothing the window remembers of the last one counts.
        window.Content = new Border();

        for (var i = 0; i < 20 && shown.Any(s => s.IsAlive); i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame()?.Dispose();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, shown.Count(s => s.IsAlive));
        window.Close();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static async Task<WeakReference> ShowAndCloseAsync(Window window)
        {
            var view = new DevolutionsTerminalView();
            window.Content = view.Control;
            await view.StartAsync(40, 5, CancellationToken.None);
            await view.FeedAsync(new ReadOnlySequence<byte>("some text"u8.ToArray()), CancellationToken.None);
            Dispatcher.UIThread.RunJobs();
            window.Content = null;
            await view.DisposeAsync();
            return new WeakReference(view.Control);
        }
    }

    [AvaloniaFact]
    public async Task A_terminal_closed_before_its_start_runs_never_starts()
    {
        // The session gives up waiting for a start still queued on the UI thread; the start runs all the same.
        var view = new DevolutionsTerminalView();
        var window = new Window { Width = 400, Height = 200, Content = view.Control };
        window.Show();
        window.Content = null;
        await view.DisposeAsync();
        await view.DisposeAsync(); // twice does nothing more

        await view.StartAsync(40, 5, CancellationToken.None);
        view.Focus();
        Dispatcher.UIThread.RunJobs();

        Assert.False(((Devolutions.Terminal.TermControl)view.Control).IsRunning);
        Assert.False(await view.CopyAsync());
        await view.PasteAsync();
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_key_pressed_for_the_person_reaches_the_program_pressed_and_let_go()
    {
        // The touch key row has no real keys: the view raises them on its control, which encodes them for
        // the program's input mode. In win32-input-mode the program hears the press and the release apart.
        var view = new DevolutionsTerminalView();
        var window = new Window { Width = 400, Height = 200, Content = view.Control };
        window.Show();
        await view.StartAsync(40, 5, CancellationToken.None);
        var typed = new List<string>();
        view.Typed += bytes => typed.Add(System.Text.Encoding.UTF8.GetString(bytes.Span));

        view.PressKey(ChordKey.Up, ChordModifiers.None, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("ESC[A", string.Join("|", typed).Replace("\u001b", "ESC"));

        typed.Clear();
        await view.FeedAsync(new ReadOnlySequence<byte>("\u001b[?9001h"u8.ToArray()), CancellationToken.None);
        Dispatcher.UIThread.RunJobs();
        view.PressKey(ChordKey.Up, ChordModifiers.Control, null);
        Dispatcher.UIThread.RunJobs();
        // Up (virtual key 38) with Ctrl (8): pressed (1), then let go (0).
        Assert.Equal("ESC[38;0;0;1;8;1_|ESC[38;0;0;0;8;1_", string.Join("|", typed).Replace("\u001b", "ESC"));
        window.Close();
    }

    [AvaloniaFact]
    public async Task Each_panes_terminal_is_named_where_keyboard_focus_lands()
    {
        // A screen reader in a terminal hears which terminal and where its pane is: the name is on the
        // control itself, which otherwise calls itself just "Terminal".
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        try
        {
            var panes = _vm.Slots.Where(s => s.Pane is not null).ToList();
            Assert.NotEmpty(panes);
            foreach (var slot in panes)
            {
                Assert.NotEqual("", slot.AccessibleName);
                Assert.Equal(slot.AccessibleName, Avalonia.Automation.AutomationProperties.GetName((Control)slot.View!));
            }
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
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

    /// <summary>The theme menu's radio items each draw their glyph, apart from the words, and the one in use a check.</summary>
    [AvaloniaTheory]
    [InlineData(Themes.Dark)]
    [InlineData(Themes.Light)]
    [InlineData(Themes.HighContrast)]
    public async Task The_theme_menus_items_each_show_their_glyph(string theme)
    {
        App.ApplyTheme(theme);
        await FillAsync();
        // The menu marks the one chosen; saved before the view reads it (SetTheme would apply the language too).
        _settings.Update(s => s with { Theme = theme });
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var button = view.FindControl<Button>("ThemeButton")!;
            button.Flyout!.ShowAt(button);
            Settle();
            var items = button.Flyout is MenuFlyout { Items: var list } ? list.OfType<MenuItem>().ToList() : [];
            Assert.Equal(4, items.Count);
            Assert.Equal([theme], items.Where(i => i.IsChecked).Select(i => i.CommandParameter as string));
            foreach (var item in items)
            {
                var glyph = (PathIcon)item.Icon!;
                var words = item.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(p => p.Name == "PART_HeaderPresenter");
                Assert.True(glyph.IsEffectivelyVisible && glyph.Bounds.Width >= 12 && glyph.Bounds.Height >= 12, $"{item.Header}: glyph {glyph.Bounds}");
                var glyphRight = glyph.TranslatePoint(new Point(glyph.Bounds.Width, 0), item)!.Value.X;
                var wordsLeft = words.TranslatePoint(default, item)!.Value.X;
                Assert.True(glyphRight <= wordsLeft, $"{item.Header}: glyph ends at {glyphRight}, words start at {wordsLeft}");
                // The one in use shows one mark, the theme's, and keeps its words.
                var marks = CheckMarks(item);
                Assert.True(marks == (item.IsChecked ? 1 : 0), $"{item.Header}: {marks} marks, chosen {item.IsChecked}");
                Assert.Contains(words.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == item.Header as string && t.Bounds.Width > 0);
            }
            for (var i = 0; i < 40; i++) Settle(); // past the flyout's fade-in
            Capture(window, $"theme-menu-{theme}");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// The marks a menu row shows as chosen: the theme's filled radio, and any check of the app's own
    /// (a <c>chosen</c> icon) that would make it two.
    /// </summary>
    static int CheckMarks(MenuItem item)
    {
        var filled = item.TryFindResource("FiliRadioCheckedGeometry", item.ActualThemeVariant, out var g) ? g : null;
        var theme = item.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
            .Count(p => p.Name == "PART_ToggleMark" && p.IsEffectivelyVisible && filled is not null && ReferenceEquals(p.Data, filled));
        var own = item.GetVisualDescendants().OfType<PathIcon>().Count(p => p.Classes.Contains("chosen") && p.IsEffectivelyVisible);
        return theme + own;
    }

    /// <summary>The language menu, made in code as it opens, marks the language in use the same way: the system's, here.</summary>
    [AvaloniaFact]
    public async Task The_language_menu_checks_the_language_in_use()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var button = view.FindControl<Button>("LanguageButton")!;
            button.Flyout!.ShowAt(button);
            Settle();
            var items = ((MenuFlyout)button.Flyout).Items.OfType<MenuItem>().ToList();
            Assert.True(items.Count >= 5, $"{items.Count} languages"); // the system's and four
            foreach (var item in items)
            {
                var marks = CheckMarks(item);
                Assert.True(marks == (item.IsChecked ? 1 : 0), $"{item.Header}: {marks} marks, chosen {item.IsChecked}");
            }
            Assert.Equal(items[0], Assert.Single(items, i => i.IsChecked)); // nothing saved: the system's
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
    public async Task With_one_computer_the_trees_heading_has_the_board_named_for_a_screen_reader()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            // No computer row, whose menu holds the Board elsewhere: the heading's icon button opens it.
            var board = view.FindControl<Button>("TreeBoard")!;
            Assert.True(board.IsEffectivelyVisible);
            Assert.Same(_vm.OpenShownBoardCommand, board.Command);
            Assert.Equal((Tr.Board_Open, Tr.Board_Open), (AutomationProperties.GetName(board), ToolTip.GetTip(board) as string));
        }
        finally
        {
            window.Close();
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
    public async Task The_layout_menu_says_a_split_keys_character_not_its_enum_name()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var button = view.FindControl<Button>("LayoutButton")!;
            var menu = (MenuFlyout)button.Flyout!;
            menu.ShowAt(button);
            Settle();
            Assert.True(menu.IsOpen);

            // The theme's shortcut column, which MainView's MenuItem.chord style rewrites.
            string? Shortcut(string side) => menu.Items.Cast<object>().OfType<MenuItem>()
                .Single(i => (string?)i.CommandParameter == side)
                .GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_GestureText").Text;

            Assert.Equal(_vm.Chords.Gesture(ChordMap.SplitRight), Shortcut("right"));
            Assert.Equal(_vm.Chords.Gesture(ChordMap.SplitDown), Shortcut("down"));
            Assert.DoesNotContain("Oem", Shortcut("right"));
            menu.Hide();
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

    /// <summary>The app icon's badge follows the status bar's counts as they change, not only when the window opens.</summary>
    [AvaloniaFact]
    public async Task The_app_badge_follows_the_status_bars_counts()
    {
        App.ApplyTheme(Themes.Dark);
        var badge = new RecordingBadge();
        var window = new MainWindow { DataContext = _vm, Width = 1280, Height = 800, Badge = badge };
        try
        {
            window.Show();
            Settle();
            Assert.Null(badge.Shown.LastOrDefault().Picture); // nothing waits yet: no badge

            // t2 is blocked and t3's turn ended unseen.
            await FillAsync();
            Settle();

            Assert.Equal((1, 1), (_vm.StatusBar.NeedsYouCount, _vm.StatusBar.DoneCount));
            Assert.NotNull(badge.Shown.Last().Picture);
            Assert.Equal(AppBadgeArt.Description(1, 1), badge.Shown.Last().Description);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    sealed class RecordingBadge : IAppBadge
    {
        public List<(byte[]? Picture, string Description)> Shown { get; } = [];
        public void Show(Window window, byte[]? picture, string description) => Shown.Add((picture, description));
    }

    /// <summary>
    /// A machine a core added is drawn by the shared computer line (D81): its note under the detail with
    /// the warning sign, and the same icon Reconnect as every computer row, which dials it.
    /// </summary>
    [AvaloniaFact]
    public async Task A_machine_a_core_added_has_the_computer_line_and_its_icon_reconnect_dials_it()
    {
        App.ApplyTheme(Themes.Dark);
        _vm.Machines.Apply([new MachineView
        {
            Name = "gondor", Host = "gondor.lan", State = MachineStates.Unreachable, Why = "ssh: timeout",
            KeepsRunningAfterLogout = false, LogoutLingerUser = "me",
        }]);
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var panel = view.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "MachinesPanel");
            Assert.True(panel.IsEffectivelyVisible);
            ShowDownLines(panel);                                                        // behind the (i) until pressed (D109)
            Capture(window, "machines-panel");
            var gondor = _vm.Machines.Items.Single();
            Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == gondor.LogoutNote);
            Assert.Single(panel.GetVisualDescendants().OfType<PathIcon>(), i => i.IsEffectivelyVisible && i.Foreground == i.FindResource("FiliWarningTextBrush"));

            var reconnect = Assert.Single(panel.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Name != "DownToggle");
            Assert.Null(reconnect.Content as string);                                    // an icon, not a word
            Assert.Equal(Tr.Main_Reconnect, AutomationProperties.GetName(reconnect));
            Assert.Equal(Tr.Main_Reconnect, ToolTip.GetTip(reconnect));

            // The dot and the reconnect sit on the name's line, not the middle of a row the note makes tall.
            double Middle(Control c) => c.TranslatePoint(new Point(0, c.Bounds.Height / 2), panel)!.Value.Y;
            var name = panel.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "gondor");
            var dot = panel.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Single();
            Assert.InRange(Middle(dot) - Middle(name), -1, 1);
            Assert.InRange(Middle(reconnect) - Middle(name), -1, 1);
            var detail = panel.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == gondor.Detail);
            var detailAt = detail.TranslatePoint(default, panel)!.Value.Y;

            reconnect.Command!.Execute(reconnect.CommandParameter);
            Settle();
            Assert.Equal(["gondor"], _machineSource.Dialled);
            Assert.True(gondor.IsConnected);
            Assert.False(reconnect.IsEffectivelyVisible);                                // connected: nothing to reconnect
            Assert.Equal(detailAt, detail.TranslatePoint(default, panel)!.Value.Y);       // and the line under the name stays put
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// A finger on a row (<see cref="TerminalDrag"/>): a tap opens it; a long press is its menu only, and the
    /// finger lifting after it opens nothing, by Peguwire or by the tree.
    /// </summary>
    [AvaloniaFact]
    public async Task A_tap_on_a_row_opens_it_and_a_long_press_only_opens_its_menu()
    {
        App.ApplyTheme(Themes.Dark);
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1"), ["t2"] = T("t2") });
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var tree = view.GetVisualDescendants().OfType<TreeView>().Single(t => t.Name == "Tree");
            TreeViewItem RowOf(string address) => tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.DataContext == _terminals.Find(address));
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            void Press(TreeViewItem row) => row.RaiseEvent(new PointerPressedEventArgs(row, finger, window, row.TranslatePoint(new Point(20, 12), window)!.Value, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            void Lift(TreeViewItem row) => row.RaiseEvent(new PointerReleasedEventArgs(row, finger, window, row.TranslatePoint(new Point(20, 12), window)!.Value, 1,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));

            Press(RowOf("t1"));
            Lift(RowOf("t1"));
            Settle();
            Assert.Same(_terminals.Find("t1"), _vm.SelectedNode);

            Press(RowOf("t2"));
            RowOf("t2").RaiseEvent(new ContextRequestedEventArgs { RoutedEvent = Control.ContextRequestedEvent });
            Lift(RowOf("t2"));
            Settle();
            Assert.Same(_terminals.Find("t1"), _vm.SelectedNode);
            Assert.Equal("t1", Assert.Single(_vm.Slots).Ref);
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

    /// <summary>
    /// The grip on controls of its own, no main view: moving over it without a press changes nothing, a drag
    /// widens what it sizes within its bounds and keeps the width once let go, and only then.
    /// </summary>
    [AvaloniaFact]
    public async Task A_sidebar_grip_resizes_only_while_pressed_and_keeps_the_width_it_was_let_go_at()
    {
        App.ApplyTheme(Themes.Dark);
        var pane = new Border { Width = 200 };
        var grip = new Border { Width = 6, Background = Avalonia.Media.Brushes.Transparent };
        var root = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { pane, grip } };
        var saved = new List<double>();
        _ = new SidebarGripDrag(grip, pane, root, w => Math.Clamp(w, 150, 400), resetTo: 250, saved.Add);
        var window = Show(root, 800, 400);
        try
        {
            var at = grip.TranslatePoint(new Point(3, 10), window)!.Value;
            window.MouseMove(at);
            window.MouseMove(at + new Vector(80, 0)); // over it and past it, no button held
            Settle();
            Assert.Equal(200, pane.Bounds.Width);
            Assert.Empty(saved);

            window.MouseDown(at, MouseButton.Left);
            window.MouseMove(at + new Vector(60, 0));
            Settle();
            Assert.Equal(260, pane.Bounds.Width);
            Assert.Empty(saved); // nothing kept while it is still held
            window.MouseMove(at + new Vector(500, 0));
            window.MouseUp(at + new Vector(500, 0), MouseButton.Left);
            Settle();
            Assert.Equal(400, pane.Bounds.Width);
            Assert.Equal(400, saved.Last());
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// The folds on controls of their own, no main view: putting them back as kept saves nothing, a fold the
    /// person changes is saved, and a folded tree gives the agents its room.
    /// </summary>
    [AvaloniaFact]
    public async Task Sidebar_folds_put_back_save_nothing_and_a_folded_tree_gives_the_agents_its_room()
    {
        App.ApplyTheme(Themes.Dark);
        var treeFold = new Avalonia.Controls.Primitives.ToggleButton();
        var agentsFold = new Avalonia.Controls.Primitives.ToggleButton();
        var treeHost = new Border();
        var agents = new Border();
        var sections = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        sections.Children.Add(treeHost);
        sections.Children.Add(agents);
        Grid.SetRow(treeHost, 1);
        Grid.SetRow(agents, 2);
        var saved = new List<(bool Tree, bool Agents)>();
        var folds = new SidebarFolds(treeFold, agentsFold, treeHost, agents, sections, sections, (t, a) => saved.Add((t, a)));
        var window = Show(new StackPanel { Children = { treeFold, agentsFold, sections } }, 400, 600);
        try
        {
            folds.Restore(treeFolded: true, agentsFolded: false);
            Assert.Empty(saved);
            Assert.False(treeHost.IsVisible);
            Assert.True(agents.IsVisible);
            Assert.Equal(GridLength.Star, sections.RowDefinitions[2].Height);    // the agents take the tree's room
            Assert.True(double.IsPositiveInfinity(agents.MaxHeight));

            treeFold.IsChecked = false;
            Assert.Equal(new[] { (false, false) }, saved);
            Assert.True(treeHost.IsVisible);
            Assert.Equal(GridLength.Auto, sections.RowDefinitions[2].Height);
            Assert.False(double.IsPositiveInfinity(agents.MaxHeight));
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// The tree's handling on a tree of its own, no main view: a right press selects nothing, the menu key's
    /// request opens the row's menu (and says so first), a row's ⋮ opens it under the button, and Esc goes back.
    /// </summary>
    [AvaloniaFact]
    public async Task Sidebar_tree_rows_ignore_a_right_press_open_their_menus_and_go_back_on_escape()
    {
        App.ApplyTheme(Themes.Dark);
        var tree = new TreeView
        {
            ItemsSource = new[] { "one", "two" },
            ItemTemplate = new Avalonia.Controls.Templates.FuncTreeDataTemplate<string>((name, _) => new DockPanel
            {
                Children = { new Button { Classes = { "rowMenu" }, Content = "m", [DockPanel.DockProperty] = Dock.Right }, new TextBlock { Text = name } },
            }, _ => Array.Empty<string>()),
        };
        var calls = new List<string>();
        _ = new SidebarTreeRows(tree, node => new ContextMenu { Tag = node }, (menu, at) => calls.Add($"open {menu.Tag} {at?.GetType().Name}"),
            () => calls.Add("opened"), () => { calls.Add("escape"); return true; });
        var window = Show(tree, 400, 300);
        try
        {
            var row = tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.DataContext is "two");
            var at = row.TranslatePoint(new Point(20, row.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Right);
            window.MouseUp(at, MouseButton.Right);
            Settle();
            Assert.Null(tree.SelectedItem);                                     // the right press selected (opened) nothing
            Assert.Equal(2, calls.Count);                                       // the right click asked for the menu
            Assert.Equal("opened", calls[0]);                                   // told before the menu opens
            Assert.StartsWith("open two ", calls[1], StringComparison.Ordinal);  // the row clicked, wherever in it

            calls.Clear();
            row.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rowMenu")).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(new[] { "open two Button" }, calls);                    // the ⋮: under the button

            row.Focus();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Contains("escape", calls);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    sealed class RecordingDividers : IDividerTarget
    {
        public List<string> Calls { get; } = new();
        public void PreviewRatio(string path, double ratio) => Calls.Add(FormattableString.Invariant($"preview {path} {ratio:0.00}"));
        public void CancelRatioPreview() => Calls.Add("cancel");
        public Task SetRatioAsync(string path, double ratio)
        {
            Calls.Add(FormattableString.Invariant($"set {path} {ratio:0.00}"));
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// The dividers on a layer of their own, no main view: a drag previews and letting go stores, a click that
    /// moved nothing only puts the panes back, and a double-click stores the middle.
    /// </summary>
    [AvaloniaFact]
    public async Task A_divider_previews_while_dragged_stores_when_let_go_and_a_click_stores_nothing()
    {
        App.ApplyTheme(Themes.Dark);
        var divider = new DividerViewModel(new SplitDivider("", SplitDirections.Row, new UnitRect(0, 0, 1, 1), 0.5));
        var layer = new ItemsControl
        {
            ItemsSource = new[] { divider },
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DividerViewModel>((_, _) => new Avalonia.Controls.Primitives.Thumb
            {
                Width = 8, Height = 400, Background = Avalonia.Media.Brushes.Transparent,
                Template = new Avalonia.Controls.Templates.FuncControlTemplate((_, _) => new Border { Background = Avalonia.Media.Brushes.Transparent }),
            }),
        };
        var target = new RecordingDividers();
        _ = new DividerDrag(layer, () => target, (work, _) => work.GetAwaiter().GetResult());
        var window = Show(layer, 800, 400);
        try
        {
            var thumb = layer.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single();
            void Raise(Avalonia.Interactivity.RoutedEvent e, double dx) =>
                thumb.RaiseEvent(new VectorEventArgs { RoutedEvent = e, Vector = new Vector(dx, 0) });

            Raise(Avalonia.Controls.Primitives.Thumb.DragDeltaEvent, -200);              // a quarter of 800 px
            Raise(Avalonia.Controls.Primitives.Thumb.DragCompletedEvent, -200);
            Raise(Avalonia.Controls.Primitives.Thumb.DragCompletedEvent, 0.4);           // a click: moved nothing
            Assert.Equal(new[] { "preview  0.25", "set  0.25", "cancel" }, target.Calls);

            target.Calls.Clear();
            var at = thumb.TranslatePoint(new Point(4, 200), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
            Assert.Contains(FormattableString.Invariant($"set  {SplitNode.DefaultRatio:0.00}"), target.Calls);
            Assert.DoesNotContain(target.Calls, c => c.StartsWith("preview", StringComparison.Ordinal));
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
            // A hint under a field (style TextBlock.hint) wraps and is the theme's secondary text, in every dialog.
            var hints = windows.SelectMany(w => w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("hint"))).ToList();
            Assert.True(hints.Count >= 10, $"only {hints.Count} hints shown");
            Assert.All(hints, h =>
            {
                Assert.Equal(Avalonia.Media.TextWrapping.Wrap, h.TextWrapping);
                Assert.Same(h.FindResource("FiliTextSecondaryBrush"), h.Foreground);
            });
            // A form's section (style StackPanel.section) keeps its label close to its fields, in Settings, New terminal and the editor.
            foreach (var form in new[] { windows[0], windows[1], windows[3] })
                Assert.All(form.GetVisualDescendants().OfType<StackPanel>().Where(s => s.Classes.Contains("section")).ToList(), s => Assert.Equal(4, s.Spacing));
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


    [AvaloniaFact]
    public async Task Get_started_opens_from_the_palette_and_show_me_shows_each_state_with_its_word()
    {
        App.ApplyTheme(Themes.Dark);
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var card = view.FindControl<Shell.GetStartedView>("GetStartedCard")!;
            Assert.False(card.IsVisible); // put away, as a returning person's
            _vm.OpenPalette();
            await _vm.Palette!.Items.Single(i => i.Title == Tr.GetStarted_Title).Run();
            Settle();
            Assert.True(card.IsVisible); // the palette brings it back to the empty area too

            var layer = view.FindControl<Panel>("DialogLayer")!;
            Assert.True(layer.IsVisible, "Get started is open");
            var steps = layer.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("body2")).ToList();
            Assert.Equal(_vm.GetStarted.Steps.Select(s => s.Text), steps.Select(t => t.Text));
            Assert.Equal(Tr.GetStarted_Terminal, ControlAutomationPeer.CreatePeerForElement(steps[0]).GetName());
            Capture(window, "get-started-dark");

            layer.GetVisualDescendants().OfType<Button>().Single(b => Words(b) == Tr.GetStarted_ShowMe).Command!.Execute(null);
            Settle();
            var states = Assert.Single(layer.GetVisualDescendants().OfType<Shell.AgentStatesView>());
            Assert.Equal(4, states.GetVisualDescendants().OfType<Icons.PixelIcon>().Count(i => i.Art is not null));
            Assert.Contains(states.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Tr.GetStarted_NeedsYouMeans);
            Capture(window, "get-started-states-dark");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task An_agents_ask_shows_its_terminal_and_note_and_its_buttons_answer_it()
    {
        App.ApplyTheme(Themes.Dark);
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var (shown, dismissed) = (0, 0);
            _vm.Asks.Add(new Shell.AskNotice("pc|t2|5", "helper", new Workspaces.Ask { At = 5, Note = "tests failed" },
                () => { shown++; return Task.CompletedTask; }, () => { dismissed++; return Task.CompletedTask; }));
            _vm.AskList.HasAsks = true;
            Settle();

            var list = view.FindControl<ItemsControl>("AskList")!;
            Assert.True(list.IsVisible);
            var texts = list.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains(Fmt(Tr.Ask_Title, "helper"), texts);
            Assert.Contains("tests failed", texts);
            var card = list.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("paper"));
            Assert.Equal(Fmt(Tr.Ask_Title, "helper") + ": tests failed", ControlAutomationPeer.CreatePeerForElement(card).GetName());
            Capture(window, "ask-dark");

            var buttons = list.GetVisualDescendants().OfType<Button>().ToList();
            buttons.Single(b => Words(b) == Tr.Ask_Show).Command!.Execute(null);
            buttons.Single(b => Words(b) == Tr.Ask_Dismiss).Command!.Execute(null);
            Settle();
            Assert.Equal((1, 1), (shown, dismissed));
            Assert.DoesNotContain(buttons, b => b.IsVisible && Words(b) == Tr.Ask_Review);

            // A link request this window can act on: Review, beside Show and Dismiss.
            var reviewed = 0;
            _vm.Asks.Clear();
            _vm.Asks.Add(new Shell.AskNotice("pc|t2|6|desk", "helper", new Workspaces.Ask { At = 6, Link = "desk" },
                () => Task.CompletedTask, () => Task.CompletedTask, Shell.LinkReach.Here, () => { reviewed++; return Task.CompletedTask; }));
            Settle();
            Assert.Contains(Fmt(Tr.Ask_LinkTitle, "helper", "desk"), list.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            Capture(window, "ask-link-dark");
            list.GetVisualDescendants().OfType<Button>().Single(b => b.IsVisible && Words(b) == Tr.Ask_Review).Command!.Execute(null);
            Settle();
            Assert.Equal(1, reviewed);

            // A handed command (D85): word for word, with a copy button and nothing that runs it.
            var copied = new List<string>();
            const string command = "dotnet run \"H:/scratch/commit.cs\" -- --dry-run";
            _vm.Asks.Clear();
            _vm.Asks.Add(new Shell.AskNotice("pc|t2|7", "helper", new Workspaces.Ask { At = 7, Command = command },
                () => Task.CompletedTask, () => Task.CompletedTask, copy: text => { copied.Add(text); return Task.CompletedTask; }));
            Settle();
            Assert.Equal(command, list.GetVisualDescendants().OfType<SelectableTextBlock>().Single(t => t.Name == "AskCommand").Text);
            Assert.Contains(Tr.Ask_CommandNever, list.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            Capture(window, "ask-command-dark");
            list.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Words(b) == Tr.Ask_Copy).Command!.Execute(null);
            Settle();
            Assert.Equal([command], copied);

            // A question (design 39 §3): its words, a button per option named by its label, and the own-words box.
            var answers = new List<string>();
            _vm.Asks.Clear();
            var asked = new Shell.AskNotice("pc|t2|8", "helper",
                new Workspaces.Ask { At = 8, Question = "Which cache should the parser use?", Options = ["Memory", "Disk"], Own = true },
                () => Task.CompletedTask, () => Task.CompletedTask, answer: text => { answers.Add(text); return Task.CompletedTask; });
            _vm.Asks.Add(asked);
            Settle();
            var shownTexts = list.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
            Assert.Contains(Fmt(Tr.Ask_QuestionTitle, "helper"), shownTexts);
            Assert.Contains("Which cache should the parser use?", shownTexts);
            Assert.Contains(Tr.Ask_AnswerNote, shownTexts);
            var optionButtons = list.GetVisualDescendants().OfType<ItemsControl>().Single(i => i.Name == "AskOptions").GetVisualDescendants().OfType<Button>().ToList();
            Assert.Equal(new[] { "Memory", "Disk" }, optionButtons.Select(b => AutomationProperties.GetName(b)));
            Assert.Equal(new[] { "Memory", "Disk" }, optionButtons.Select(b => ToolTip.GetTip(b) as string));
            Assert.All(optionButtons, b => Assert.NotNull(b.GetVisualDescendants().OfType<PathIcon>().SingleOrDefault()));   // icons first
            Capture(window, "ask-question-dark");
            optionButtons[1].Command!.Execute(null);
            var box = list.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "AskOwnWords");
            Assert.True(box.IsEffectivelyVisible);
            Assert.Equal(Tr.Ask_OwnWords, AutomationProperties.GetName(box));
            var send = list.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AskSendOwn");
            Assert.Equal((Tr.Ask_SendOwn, Tr.Ask_SendOwn), (AutomationProperties.GetName(send), ToolTip.GetTip(send) as string));
            Assert.False(send.IsEffectivelyEnabled);
            box.Text = "Neither: the database";
            Settle();
            Assert.True(send.IsEffectivelyEnabled);
            send.Command!.Execute(null);
            Settle();
            Assert.Equal(["Disk", "Neither: the database"], answers);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>After a restart (design 36 §5): one notice, its words read, its two buttons answering it.</summary>
    [AvaloniaFact]
    public async Task After_a_restart_the_window_offers_once_to_start_its_terminals_again()
    {
        App.ApplyTheme(Themes.Dark);
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            var notice = view.FindControl<Border>("RebootedNotice")!;
            Assert.False(notice.IsVisible);
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1", state: TerminalStates.Finished) with { Reason = "stopped_by_restart" },
                ["t2"] = T("t2", state: TerminalStates.Finished) with { Reason = "host_shutdown" },
            });
            Settle();

            Assert.True(notice.IsVisible);
            var words = Fmt(Tr.Rebooted_Notice, 2);
            Assert.Contains(words, notice.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            Assert.Equal(words, ControlAutomationPeer.CreatePeerForElement(notice).GetName());
            Capture(window, "rebooted-dark");

            var buttons = notice.GetVisualDescendants().OfType<Button>().ToList();
            Assert.Contains(buttons, b => Words(b) == Tr.Rebooted_Review);
            buttons.Single(b => Words(b) == Tr.Ask_Dismiss).Command!.Execute(null);
            Settle();
            Assert.False(notice.IsVisible);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_first_state_in_the_sidebar_brings_its_one_time_tip_beside_the_row()
    {
        App.ApplyTheme(Themes.Dark);
        _settings.Update(s => s with { TipsSeen = null }); // a first run
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width: 1280, height: 800);
        try
        {
            Assert.Null(view.OpenTip); // the states were there before the view: nothing to point at yet
            var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = _store.Document.Workspaces[0].Id };
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = T("t1") with { Labels = member },
                ["t2"] = T("t2") with { Labels = member },
                ["t3"] = T("t3", status: "working", turn: 1),
                ["t4"] = T("t4", state: TerminalStates.Finished),
                ["t5"] = T("t5"),
            });
            Settle();
            var tip = Assert.IsType<Flyout>(view.OpenTip);
            // The popup fades in; the picture is taken once it has.
            for (var i = 0; i < 500 && ((Control)tip.Content!).GetVisualAncestors().Any(a => a.Opacity < 1); i++)
                Settle();
            Assert.True(tip.IsOpen);
            var words = ((StackPanel)tip.Content!).Children.OfType<TextBlock>().Single().Text;
            Assert.Equal(Tr.Tip_States, words);
            Assert.Equal([Shell.Tips.States], _settings.Current.TipsSeen);
            Capture(window, "tip-states-dark");

            var gotIt = ((StackPanel)tip.Content!).Children.OfType<Button>().Single();
            gotIt.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.False(tip.IsOpen);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task The_font_size_arrows_are_named_in_the_persons_language()
    {
        App.ApplyTheme(Themes.Dark);
        // The theme's arrows said "Increase" and "Decrease" to a screen reader in every language.
        Localization.Localizer.Instance.SetLanguage("fra");
        Window? window = null;
        try
        {
            window = Show(new SettingsView { DataContext = new SettingsViewModel(new AppSettings(), _ => { }, mac: false, keyboard: true) }, 720, 640);
            var box = window.GetVisualDescendants().OfType<NumericUpDown>().Single(n => n.Name == "FontSizeBox");
            var arrows = box.GetVisualDescendants().OfType<RepeatButton>()
                .Select(b => (b.Name, Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(b).GetName())).OrderBy(a => a.Name).ToList();
            Assert.Equal([("PART_DecreaseButton", "Plus petite"), ("PART_IncreaseButton", "Plus grande")], arrows);
        }
        finally
        {
            Localization.Localizer.Instance.SetLanguage("eng");
            if (window is not null)
                await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task A_phones_settings_offer_no_shortcuts_page_and_a_computers_do()
    {
        App.ApplyTheme(Themes.Dark);
        // design 18 UX-009: a chord needs a keyboard, which a phone seldom has.
        var phone = new SettingsViewModel(new AppSettings(), _ => { }, mac: false, onComputer: false, keyboard: false);
        var computer = new SettingsViewModel(new AppSettings(), _ => { }, mac: false, keyboard: true);
        var windows = new List<Window> { Show(new SettingsView { DataContext = phone }, 400, 800), Show(new SettingsView { DataContext = computer }, 720, 640) };
        try
        {
            IEnumerable<string?> Pages(Window w) => FindIn<TabControl>(w)!.Items.OfType<TabItem>().Where(t => t.IsVisible).Select(t => t.Header as string);
            Assert.DoesNotContain(Tr.Settings_Shortcuts, Pages(windows[0]));
            Assert.DoesNotContain(Tr.Settings_Connections, Pages(windows[0]));
            Assert.Contains(Tr.Settings_Shortcuts, Pages(windows[1]));
            Assert.Equal(computer.Chords.Count, phone.Chords.Count); // hidden, not dropped: a save keeps them
            Capture(windows[0], "settings-phone-dark");
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(windows.ToArray());
        }
    }

    [AvaloniaFact]
    public async Task A_phones_settings_offer_the_pasture_without_its_bleat()
    {
        App.ApplyTheme(Themes.Dark);
        // The Pasture is on every head, so are its settings; only the bleat needs a sound the phone and page lack.
        var phone = new SettingsViewModel(new AppSettings { PastureBleat = true }, _ => { }, mac: false, onComputer: false, keyboard: false) { HasSound = false };
        var computer = new SettingsViewModel(new AppSettings(), _ => { }, mac: false, keyboard: true);
        var windows = new List<Window> { Show(new SettingsView { DataContext = phone }, 400, 800), Show(new SettingsView { DataContext = computer }, 720, 640) };
        try
        {
            bool Shows(Window w, string words) => w.GetVisualDescendants().OfType<Control>()
                .Any(c => c.IsEffectivelyVisible && c is CheckBox { Content: string s } && s == words || c is TextBlock { Text: var t } && t == words && c.IsEffectivelyVisible);
            Assert.True(Shows(windows[0], Tr.Pasture_Title));
            Assert.True(Shows(windows[0], Tr.Settings_PastureAtStart));
            Assert.False(Shows(windows[0], Tr.Settings_PastureBleat));
            Assert.True(Shows(windows[1], Tr.Settings_PastureBleat));
            Assert.True(phone.PastureBleat); // hidden, not dropped: a save keeps it
            // Seen in a 400 px page (2026-12-24): a label that does not wrap is cut off at the edge.
            var quiet = windows[0].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Tr.Settings_PastureQuiet);
            Assert.True(quiet.TextLayout.TextLines.Count > 1);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(windows.ToArray());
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
    public async Task A_terminal_dropped_on_a_pane_showing_a_terminal_lands_though_the_terminal_takes_drags()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            WorkspaceTab Tab() => _store.Document.Workspaces[0].Tabs[0];
            Assert.DoesNotContain("t3", Tab().Panes);

            var left = window.GetVisualDescendants().OfType<DragEater>().Where(e => e.IsEffectivelyVisible)
                .OrderBy(e => e.TranslatePoint(default, window)!.Value.X).First();
            var middle = left.TranslatePoint(new Point(left.Bounds.Width / 2, left.Bounds.Height / 2), window)!.Value;

            // Over a terminal the drop is previewed, and the preview goes when the drag leaves.
            var preview = view.FindControl<Border>("DropPreview")!;
            Drag(window, middle, "t3", RawDragEventType.DragEnter);
            Drag(window, middle, "t3", RawDragEventType.DragOver);
            Assert.True(preview.IsVisible);
            Drag(window, middle, "t3", RawDragEventType.DragLeave);
            Assert.False(preview.IsVisible);

            // Onto the left edge of the left pane's terminal: a new pane there, beside t1.
            Drop(window, left.TranslatePoint(new Point(4, left.Bounds.Height / 2), window)!.Value, "t3");
            Assert.True(PumpUntil(() => Tab().Panes.Contains("t3")));
            Assert.Contains("t1", Tab().Panes);

            // Something else dragged over a terminal (text, a file): the terminal's answer stands.
            DragDropEffects? said = null;
            window.AddHandler(DragDrop.DragOverEvent, (_, e) => said = e.DragEffects, handledEventsToo: true);
            var text = new DataTransfer();
            text.Add(DataTransferItem.CreateText("echo hi"));
            var over = left.TranslatePoint(new Point(left.Bounds.Width / 2, left.Bounds.Height / 2), window)!.Value;
            window.DragDrop(over, RawDragEventType.DragEnter, text, DragDropEffects.Copy, RawInputModifiers.LeftMouseButton);
            window.DragDrop(over, RawDragEventType.DragOver, text, DragDropEffects.Copy, RawInputModifiers.LeftMouseButton);
            Settle();
            Assert.Equal(DragDropEffects.Copy, said);
            window.DragDrop(over, RawDragEventType.DragLeave, text, DragDropEffects.Copy, RawInputModifiers.LeftMouseButton);
            Settle();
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
            CaptureForGuide(window, "main-tabs");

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
                new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        }

        var here = Make(Machine.LocalKey, null, hereSupervisor);
        var box = Make(Machine.ProfileKey("scratch-b"), new ConnectionProfile("scratch-b", "ssh box hc connect"), boxSupervisor);
        var vm = new MainViewModel(new MachineRegistry(here, box), _settings, ui, () => new BlankView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        await vm.NewWorkspaceCommand.ExecuteAsync(null);
        (here.Connection.IsConnected, box.Connection.IsConnected) = (true, true); // one not connected has no row (D99)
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

            // box drops: its row leaves the tree for the Machines pane, with its Reconnect (D99): that pane, no other.
            var machines = view.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "MachinesPanel");
            Assert.False(machines.IsEffectivelyVisible);                     // nothing in it yet
            // Paired, box is also a machine of this core (box-m, the same core id), which drops with it:
            // listed once, as the computer.
            box.KnownCoreId = "core-b";
            box.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, null, 1, null));
            box.Connection.IsConnected = false;
            here.Joined.Apply([new MachineView { Name = "box-m", Target = "bridge", Id = "core-b", Host = "box", Version = "0.1.22", State = MachineStates.Unreachable }]);
            Settle();
            Assert.True(machines.IsEffectivelyVisible);
            Assert.DoesNotContain(machines.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "scratch-b");
            ShowDownLines(machines);                                                     // behind the (i) until pressed (D109)
            Capture(window, "computers-away-dark");
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<TreeViewItem>(), i => i.DataContext is ComputerNodeViewModel n && n.Machine == box);
            Assert.Single(machines.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "scratch-b");
            Assert.DoesNotContain(machines.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "box-m");
            Assert.Contains(machines.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Fmt(Tr.Machines_HeaderDown, 1));
            AssertNoProblems();
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
            await DoneAsync();
        }
    }

    /// <summary>Presses the Machines pane's (i) button, which shows the lines that are not connected (D109).</summary>
    void ShowDownLines(Control panel)
    {
        var toggle = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DownToggle");
        Assert.True(toggle.IsEffectivelyVisible);
        toggle.Command!.Execute(null);
        Settle();
    }

    /// <summary>
    /// The machines that are not connected wait behind the Machines heading's (i) button (owner, D109): hidden at
    /// first, the heading still counting them; the button shows them and hides them again, its words saying which.
    /// A connected machine is always listed.
    /// </summary>
    [AvaloniaFact]
    public async Task The_machines_that_are_not_connected_wait_behind_the_info_button()
    {
        App.ApplyTheme(Themes.Dark);
        _vm.Machines.Apply([
            new MachineView { Name = "gondor", Host = "gondor.lan", State = MachineStates.Unreachable, Why = "ssh: timeout" },
            new MachineView { Name = "rohan", Host = "rohan.lan", State = MachineStates.Connected },
        ]);
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var panel = view.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "MachinesPanel");
            var toggle = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DownToggle");
            bool Shows(string text) => panel.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text == text);

            Assert.True(panel.IsEffectivelyVisible);
            Assert.True(Shows(Fmt(Tr.Machines_HeaderDown, 1)));                         // counted while hidden
            Assert.True(Shows("rohan"));
            Assert.False(Shows("gondor"));
            Assert.True(toggle.IsEffectivelyVisible);
            Assert.Null(toggle.Content as string);                                      // an icon, not a word
            Assert.Equal(Tr.Machines_ShowDown, AutomationProperties.GetName(toggle));
            Assert.Equal(Tr.Machines_ShowDown, ToolTip.GetTip(toggle));
            Capture(window, "machines-down-hidden");

            toggle.Command!.Execute(null);
            Settle();
            Assert.True(Shows("gondor"));
            Assert.True(Shows("rohan"));
            Assert.Equal(Tr.Machines_HideDown, AutomationProperties.GetName(toggle));
            Assert.Equal(Tr.Machines_HideDown, ToolTip.GetTip(toggle));
            Capture(window, "machines-down-shown");

            toggle.Command!.Execute(null);
            Settle();
            Assert.False(Shows("gondor"));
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
        foreach (var (sheet, dye) in new[] { (Pasture.PastureSprites.Shepherd, Pasture.PastureDyes.Shirts[0]), (Pasture.PastureSprites.Shepherd, Pasture.PastureDyes.Shirts[3]) })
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

    /// <summary>
    /// Settings 400 px high, scrolled until the language field is half under the top of its scroll area: its
    /// keyboard focus ring drew over the dialog's title (2026-12-24), as the theme's ring, drawn outside its
    /// control, was clipped by nothing. It now stops at the scroll area's edge and still draws inside it.
    /// </summary>
    [AvaloniaFact]
    public async Task A_focus_ring_scrolled_half_out_stops_at_the_scroll_areas_edge()
    {
        App.ApplyTheme(Themes.Dark);
        var window = Show(new SettingsView { DataContext = new SettingsViewModel(new AppSettings(), _ => { }, mac: false, keyboard: true) }, 720, 400);
        try
        {
            var language = window.GetVisualDescendants().OfType<ComboBox>().First(c => AutomationProperties.GetName(c) == Tr.Settings_Language);
            var scroll = language.GetVisualAncestors().OfType<ScrollViewer>().First();
            var top = language.TranslatePoint(default, (Visual)scroll.Content!)!.Value.Y;
            scroll.Offset = new Vector(0, top + language.Bounds.Height / 2);
            Settle();
            var edge = (int)Math.Floor(scroll.TranslatePoint(default, window)!.Value.Y);
            Assert.True(edge > 8, $"the scroll area starts at {edge}: nothing above it to draw over");
            var before = Frame(window);

            language.Focus(NavigationMethod.Tab);
            Settle();
            var after = Frame(window);
            Capture(window, "settings-focus-ring-scrolled");

            var stride = window.ClientSize.Width is var w ? (int)w * 4 : 0;
            Assert.True(before.AsSpan(0, edge * stride).SequenceEqual(after.AsSpan(0, edge * stride)),
                "the focus ring drew above the scroll area");
            Assert.False(before.AsSpan(edge * stride).SequenceEqual(after.AsSpan(edge * stride)), "no focus ring drew at all");
        }
        finally
        {
            await DoneAsync(window);
        }

        static byte[] Frame(Window window)
        {
            Settle();
            using var frame = window.CaptureRenderedFrame()!;
            var bytes = new byte[frame.PixelSize.Width * frame.PixelSize.Height * 4];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(new PixelRect(frame.PixelSize), handle.AddrOfPinnedObject(), bytes.Length, frame.PixelSize.Width * 4);
            }
            finally
            {
                handle.Free();
            }
            return bytes;
        }
    }

    /// <summary>
    /// A list row given keyboard focus draws its whole ring inside the row: the theme at 1.2.4 clipped the ring
    /// it drew outside the row, which left only the bottom stroke (2026-12-27). Top, bottom, left and right of
    /// the row change; nothing outside it does.
    /// </summary>
    [AvaloniaFact]
    public async Task A_list_rows_focus_ring_draws_all_four_sides_inside_the_row()
    {
        App.ApplyTheme(Themes.Dark);
        var list = new ListBox { ItemsSource = new[] { "First", "Second", "Third" } };
        var window = Show(list, 320, 240);
        try
        {
            AssertRingInside(window, list.ContainerFromIndex(1)!, "list-row-focus-ring", left: list.ContainerFromIndex(0)!);
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// A tree row given keyboard focus draws its whole ring inside the row, as a list row does (theme 1.2.6,
    /// 2026-12-27): the sidebar is a tree.
    /// </summary>
    [AvaloniaFact]
    public async Task A_tree_rows_focus_ring_draws_all_four_sides_inside_the_row()
    {
        App.ApplyTheme(Themes.Dark);
        var tree = new TreeView { ItemsSource = new[] { "First", "Second", "Third" } };
        var window = Show(tree, 320, 240);
        try
        {
            AssertRingInside(window, tree.ContainerFromIndex(1)!, "tree-row-focus-ring", left: tree.ContainerFromIndex(0)!);
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// A menu row given keyboard focus draws its whole ring inside the row, as a list row does (theme 1.2.6,
    /// 2026-12-27): the row menus and the layout and language menus are all <see cref="MenuFlyout"/>s.
    /// </summary>
    [AvaloniaFact]
    public async Task A_menu_rows_focus_ring_draws_all_four_sides_inside_the_row()
    {
        App.ApplyTheme(Themes.Dark);
        var menu = new MenuFlyout();
        foreach (var words in new[] { "First", "Second", "Third" })
            menu.Items.Add(new MenuItem { Header = words });
        var button = new Button { Content = "Open", Flyout = menu, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
        var window = Show(button, 320, 240);
        try
        {
            menu.ShowAt(button);
            Settle();
            Assert.True(menu.IsOpen);
            // An opened menu focuses its first row: its ring moves to the next, as an arrow key moves it.
            var first = (MenuItem)menu.Items[0]!;
            first.Focus(NavigationMethod.Tab);
            var row = (MenuItem)menu.Items[1]!;
            AssertRingInside(TopLevel.GetTopLevel(row)!, row, "menu-row-focus-ring", left: first);
            menu.Hide();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// Focuses <paramref name="row"/> by keyboard and checks that its ring changed the top, bottom, left and right
    /// of the row and nothing outside it, in the frames <paramref name="top"/> draws. Focus goes to <paramref name="left"/>
    /// in between, which may change too.
    /// </summary>
    static void AssertRingInside(TopLevel top, Control row, string capture, Control left)
    {
        var before = Still(top);
        // The same focus with the ring off first: the state layer's tint alone, so the sides found are the ring's own.
        top.Resources["FiliFocusRing"] = false;
        row.Focus(NavigationMethod.Tab);
        var tinted = Still(top);
        left.Focus(NavigationMethod.Tab);
        top.Resources.Remove("FiliFocusRing");
        Still(top);
        row.Focus(NavigationMethod.Tab);
        var after = Still(top);
        if (top is Window window)
            Capture(window, capture);

        var width = (int)top.ClientSize.Width;
        var height = (int)top.ClientSize.Height;
        var at = row.TranslatePoint(default, top)!.Value;
        var was = new Rect(left.TranslatePoint(default, top)!.Value, left.Bounds.Size);
        var (rowLeft, firstY) = ((int)Math.Floor(at.X), (int)Math.Floor(at.Y));
        var (right, bottom) = ((int)Math.Ceiling(at.X + row.Bounds.Width), (int)Math.Ceiling(at.Y + row.Bounds.Height));
        bool Changed(int x, int y) => !before.AsSpan((y * width + x) * 4, 4).SequenceEqual(after.AsSpan((y * width + x) * 4, 4));
        bool Ring(int x, int y) => !tinted.AsSpan((y * width + x) * 4, 4).SequenceEqual(after.AsSpan((y * width + x) * 4, 4));
        bool Any(int x0, int x1, int y0, int y1)
        {
            for (var y = Math.Max(0, y0); y < Math.Min(height, y1); y++)
                for (var x = Math.Max(0, x0); x < Math.Min(width, x1); x++)
                    if (Ring(x, y))
                        return true;
            return false;
        }

        const int band = 3;
        var middleX = (rowLeft + right) / 2;
        var middleY = (firstY + bottom) / 2;
        var ringed = new List<(int X, int Y)>();
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (Ring(x, y))
                    ringed.Add((x, y));
        Assert.True(ringed.Count > 0, "no ring at all: the frame with the ring off is the same");
        var seen = $"ring in ({ringed.Min(p => p.X)},{ringed.Min(p => p.Y)})-({ringed.Max(p => p.X)},{ringed.Max(p => p.Y)}), row ({rowLeft},{firstY})-({right},{bottom})";
        Assert.True(Any(middleX - 4, middleX + 4, firstY, firstY + band), $"no ring along the row's top; {seen}");
        Assert.True(Any(middleX - 4, middleX + 4, bottom - band, bottom), $"no ring along the row's bottom; {seen}");
        Assert.True(Any(rowLeft, rowLeft + band, middleY - 2, middleY + 2), $"no ring along the row's left; {seen}");
        Assert.True(Any(right - band, right, middleY - 2, middleY + 2), $"no ring along the row's right; {seen}");
        var outside = new List<(int X, int Y)>();
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if ((x < rowLeft || x >= right || y < firstY || y >= bottom) && !was.Contains(new Point(x + 0.5, y + 0.5)) && Changed(x, y))
                    outside.Add((x, y));
        Assert.True(outside.Count == 0,
            $"the ring drew outside its row ({rowLeft},{firstY})-({right},{bottom}) of {width}x{height}: {outside.Count} pixels in "
            + (outside.Count == 0 ? "" : $"({outside.Min(p => p.X)},{outside.Min(p => p.Y)})-({outside.Max(p => p.X)},{outside.Max(p => p.Y)})"));

        // A frame once nothing moves any more: a menu fades in as it opens.
        static byte[] Still(TopLevel top)
        {
            var frame = Frame(top);
            for (var i = 0; i < 40; i++)
            {
                Thread.Sleep(25); // a menu's fade runs on the clock, not on ticks
                var again = Frame(top);
                if (again.AsSpan().SequenceEqual(frame))
                    return frame;
                frame = again;
            }
            throw new InvalidOperationException("the frame never stopped changing");
        }

        static byte[] Frame(TopLevel top)
        {
            // Drawn again whole: an open menu's fade ends without anything asking for a new frame.
            foreach (var visual in top.GetVisualDescendants())
                visual.InvalidateVisual();
            Settle();
            using var frame = top.CaptureRenderedFrame()!;
            var bytes = new byte[frame.PixelSize.Width * frame.PixelSize.Height * 4];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(new PixelRect(frame.PixelSize), handle.AddrOfPinnedObject(), bytes.Length, frame.PixelSize.Width * 4);
            }
            finally
            {
                handle.Free();
            }
            return bytes;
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
    public async Task A_pane_before_its_row_is_listed_keeps_its_title_and_shows_nothing_of_the_row()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            var slot = _vm.Slots.First(s => s.Item is not null);
            var item = slot.Item!;
            var card = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PaneCard" && b.DataContext == slot);
            // The title row's own part (not its close button): scoped to the row, which may not be listed yet.
            var row = card.GetVisualDescendants().OfType<DockPanel>().First(d => d.Classes.Contains("paneTitle"))
                .GetVisualDescendants().OfType<DockPanel>().First();
            int Marks() => row.GetVisualDescendants().OfType<Control>().Count(c => c is PathIcon or Button && c.IsEffectivelyVisible);
            TextBlock Title() => row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == slot.Title && t.IsEffectivelyVisible);

            Assert.True(Marks() > 0, "with its row, the pane says what runs there");
            Title();

            // Before the list has its row (a terminal just opened): the title stays, nothing of the row shows,
            // and none of it is a fallback-only binding (the problem sink would say so).
            slot.Item = null;
            Settle();
            Assert.Equal(0, Marks());
            Title();
            // This computer's own terminal: no away card, whatever its absent computer's bindings give.
            Assert.False(card.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "AwayHost").IsEffectivelyVisible);

            slot.Item = item;
            Settle();
            Assert.True(Marks() > 0, "the row back, its marks are back");
            AssertNoProblems();
        }
        finally
        {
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
            (_actions.TurnEnds, _actions.FileThere, _actions.Starts) = ((true, null), true, "t9");
            layer.GetVisualDescendants().OfType<Button>().Single(b => Words(b) == "Start fresh").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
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
            Assert.Equal("Working at once in the same working tree: api, api review. Their edits can overwrite each other.", _vm.Notices.Notice);

            // Show both (D103): the notice's one button, named, puts them side by side, loose.
            var button = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "NoticeAction");
            Assert.True(button.IsEffectivelyVisible);
            Assert.Equal(Tr.Notice_ShowBoth, AutomationProperties.GetName(button));
            Assert.Contains(button.GetVisualDescendants().OfType<PathIcon>(), p => p.Classes.Contains("start-icon")); // an icon leads
            button.Command!.Execute(null);
            Settle();
            Capture(window, $"shared-tree-show-both-{theme}");
            Assert.Equal(["t1", "t3"], _vm.Slots.Select(s => s.Address).Order());
            Assert.Equal(Tr.Main_SideBySide, _vm.WorkspaceName);
            Assert.False(button.IsEffectivelyVisible);
            AssertNoProblems();
        }
        finally
        {
            await DoneAsync(window);
        }
    }

    [AvaloniaFact]
    public async Task Waiting_mail_is_a_count_on_the_row_with_its_words_in_the_tooltip_and_name()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view);
        try
        {
            Settle();
            var row = _terminals.Find("t1")!;
            row.SetWaitingMail(2);
            Settle();

            var marks = view.GetVisualDescendants().OfType<StackPanel>().Where(p => p.Name == "WaitingMailMark" && p.IsEffectivelyVisible).ToList();
            var mark = Assert.Single(marks);
            Assert.Equal(Count(2, Tr.Mail_WaitingOne, Tr.Mail_WaitingMany), ToolTip.GetTip(mark));
            Assert.Contains("2", mark.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            Assert.Contains(row.WaitingMailText, row.AccessibleName);
            Capture(window, "waiting-mail-dark");

            row.SetWaitingMail(0);
            Settle();
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<StackPanel>(), p => p.Name == "WaitingMailMark" && p.IsEffectivelyVisible);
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
            Assert.Equal("api may be stuck: the same tool call keeps failing.", _vm.Notices.Notice);
            // Logged on this device as shown (design 28): what it fired on, never the terminal's name.
            var logged = await AdviceLoggedAsync();
            var entry = Assert.Single(logged).Entry;
            Assert.Equal((Fili.Peguwire.Sessions.AdviceKinds.Stuck, 3), (entry.Advice, entry.Facts.SameFails));
            Assert.DoesNotContain("api", File.ReadAllText(Directory.EnumerateFiles(Path.Combine(_dir.Path, "advice")).Single()));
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
            if (Fili.Peguwire.Sessions.AdviceLog.ReadAll(_dir.Path, []) is { Count: > 0 } logged)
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
        pc.Files["/home/dev/.claude.json"] = "{\n  \"numStartups\": 1\n}"u8.ToArray(); // Claude Code's own, as it writes it
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        // The main view's own confirmation, as Settings › Agents uses it.
        var settings = new SettingsViewModel(new AppSettings(), _ => { }, mac: false)
        {
            AgentSetup = new Fili.Peguwire.AgentSetup.AgentSetupViewModel([("dev-box", pc)],
                new LinuxReporter(), _vm.View!.ConfirmSetupAsync) { ClearAdvice = _vm.ClearAdviceLogAsync },
        };
        // A log of advice shown, to clear (design 28 §3).
        Directory.CreateDirectory(Path.Combine(_dir.Path, "advice"));
        File.WriteAllText(Path.Combine(_dir.Path, "advice", "core-1.json"), """{"v":1,"entries":[{"advice":"stuck","at":5}]}""");
        var view = new SettingsView { DataContext = settings };
        var settingsWindow = Show(view, 720, 640);
        try
        {
            var pages = view.FindControl<TabControl>("Pages")!;
            pages.SelectedItem = view.FindControl<TabItem>("AgentsPage");
            Settle();
            Capture(settingsWindow, "settings-agents-dark");

            // A row per agent; only Claude, whose folder is there, offers Set up.
            var setUp = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && Words(b) == "Set up…").ToList();
            Assert.Equal("Claude Code", ((Fili.Peguwire.AgentSetup.AgentSetupRowViewModel)Assert.Single(setUp).DataContext!).Title);
            // Each row's first line (the second is its skill's, for an agent that reads skills).
            var rows = view.GetVisualDescendants().OfType<Grid>().Where(g => g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel && g.Parent is StackPanel s && s.Children[0] == g).ToList();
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

            layer.GetVisualDescendants().OfType<Button>().Single(b => Words(b) == "Set up").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.Contains("report claude Stop", pc.Text("/home/dev/.claude/settings.json"));
            Assert.Equal("Claude Code, reporting", ControlAutomationPeer.CreatePeerForElement(rows[0]).GetName());
            Assert.True(view.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Words(b) == "Remove").IsEnabled);

            // Teach agents Peguwire (design 21 §10): Claude's skill line, apart from reporting; Teach all above.
            var skillLine = view.GetVisualDescendants().OfType<Grid>().Single(g => g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel { Agent: Fili.Peguwire.AgentSetup.SetupAgent.Claude } && g.Parent is StackPanel s && s.Children[1] == g);
            Assert.Equal("Claude Code, Peguwire skill, not taught", ControlAutomationPeer.CreatePeerForElement(skillLine).GetName());
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Words(b) == "Teach all…");
            // Only where the agent is: Codex's row says it is not found, and has no skill line.
            Assert.Single(view.GetVisualDescendants().OfType<Grid>(), g => g.IsEffectivelyVisible && g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel && g.Parent is StackPanel s && s.Children[1] == g);
            Capture(settingsWindow, "settings-agents-teach-dark");
            skillLine.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Words(b) == "Teach…").Command!.Execute(null);
            Settle();
            Assert.True(layer.IsVisible);
            Capture(window, "teach-confirm-dark");
            const string skill = "/home/dev/.claude/skills/peguwire/SKILL.md";
            Assert.Null(pc.Text(skill));
            layer.GetVisualDescendants().OfType<Button>().Single(b => Words(b) == "Teach").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.StartsWith("---\nname: peguwire\n", pc.Text(skill));
            Assert.Equal("Claude Code, Peguwire skill, taught (0.0.0)", ControlAutomationPeer.CreatePeerForElement(skillLine).GetName());
            var removeSkill = skillLine.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible);
            Assert.Equal("Remove the Peguwire skill", ControlAutomationPeer.CreatePeerForElement(removeSkill).GetName());

            // Peguwire's tools (D104): Claude's MCP line; the server shown first, then added to its own settings.
            var mcpLine = view.GetVisualDescendants().OfType<Grid>().Single(g => g.DataContext is Fili.Peguwire.AgentSetup.AgentSetupRowViewModel { Agent: Fili.Peguwire.AgentSetup.SetupAgent.Claude } && g.Parent is StackPanel s && s.Children[2] == g);
            Assert.True(mcpLine.IsEffectivelyVisible);
            Assert.Equal("Claude Code, Peguwire's tools (MCP), not added", ControlAutomationPeer.CreatePeerForElement(mcpLine).GetName());
            var claudeJson = pc.Text("/home/dev/.claude.json");
            mcpLine.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Words(b) == "Add…").Command!.Execute(null);
            Settle();
            Assert.True(layer.IsVisible);
            Capture(window, "mcp-confirm-dark");
            var mcpDiff = layer.GetVisualDescendants().OfType<SelectableTextBlock>().Single(t => t.Inlines?.Count > 0);
            Assert.Contains(string.Concat(mcpDiff.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)).Split('\n'),
                l => l.StartsWith("+ ", StringComparison.Ordinal) && l.Contains("\"mcpServers\"", StringComparison.Ordinal));
            Assert.Equal(claudeJson, pc.Text("/home/dev/.claude.json")); // nothing until Add
            layer.GetVisualDescendants().OfType<Button>().Single(b => Words(b) == "Add").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.StartsWith("{\n  \"mcpServers\": {\n    \"peguwire\": {", pc.Text("/home/dev/.claude.json"));
            Assert.Equal("Claude Code, Peguwire's tools (MCP), added", ControlAutomationPeer.CreatePeerForElement(mcpLine).GetName());
            var removeMcp = mcpLine.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible);
            Assert.Equal("Remove Peguwire's tools", ControlAutomationPeer.CreatePeerForElement(removeMcp).GetName());
            Capture(settingsWindow, "settings-agents-mcp-dark");

            // The advice log is said to exist, and Clear deletes it.
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.StartsWith("Peguwire keeps a log of the advice it shows") == true);
            var clear = view.FindControl<Button>("ClearAdviceButton")!;
            Assert.True(clear.IsEffectivelyVisible);
            clear.Command!.Execute(null);
            for (var i = 0; i < 100 && settings.AgentSetup!.AdviceMessage.Length == 0; i++)
                await Task.Delay(20);
            Settle();
            Assert.Empty(Fili.Peguwire.Sessions.AdviceLog.ReadAll(_dir.Path, []));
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

    /// <summary>
    /// The guide's pictures for agents (docs/guide/03): *Agent details* and *Settings › Agents*, in the
    /// capture language and both themes. It checks only that each is open; the two tests above check
    /// their words, in English.
    /// </summary>
    [AvaloniaFact]
    public async Task The_guides_agent_pictures_draw_in_any_language()
    {
        App.ApplyTheme(Themes.Dark);
        await FillAsync();
        var main = new MainView { DataContext = _vm };
        var window = Show(main);
        var pc = new FakeComputer();
        pc.Dirs.Add("/home/dev/.claude");
        var settings = new SettingsViewModel(new AppSettings(), _ => { }, mac: false)
        {
            AgentSetup = new Fili.Peguwire.AgentSetup.AgentSetupViewModel([("dev-box", pc)], new LinuxReporter(), _vm.View!.ConfirmSetupAsync),
        };
        var view = new SettingsView { DataContext = settings };
        Window? settingsWindow = null, compareWindow = null;
        try
        {
            var summary = main.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("agentSummary") && b.IsEffectivelyVisible);
            summary.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent, summary));
            Settle();
            Assert.True(main.FindControl<Panel>("DialogLayer")!.IsVisible);
            CaptureForGuide(window, "agent-details");

            settingsWindow = Show(view, 720, 640);
            view.FindControl<TabControl>("Pages")!.SelectedItem = view.FindControl<TabItem>("AgentsPage");
            Settle();
            // The agents page drawn: its Set up button for the computer's one agent folder.
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Words(b) == Tr.Setup_SetUpAction);
            CaptureForGuide(settingsWindow, "settings-agents");

            // Agent comparisons on its Agents tab, from the same sessions the comparisons test reads.
            var now = DateTimeOffset.Now;
            var compare = new Fili.Peguwire.Sessions.CompareViewModel(CompareEntries(now), [("core-1", "This computer")],
                new Dictionary<string, string> { ["core-1/p-api"] = "api" }, null, now, AdviceEntries(now))
            {
                Tab = (int)Fili.Peguwire.Sessions.CompareViewModel.Tabs.Agents,
            };
            compareWindow = Show(new Fili.Peguwire.Sessions.CompareView { DataContext = compare }, 1100, 640);
            Assert.NotEmpty(compare.Table.Rows);
            CaptureForGuide(compareWindow, "agent-comparisons");
            AssertNoProblems();
        }
        finally
        {
            if (compareWindow is not null)
                await DoneAsync(compareWindow);
            if (settingsWindow is not null)
                await DoneAsync(settingsWindow);
            await DoneAsync(window);
        }
    }

    /// <summary>
    /// The guide's picture of the Pasture (docs/guide/03), in the capture language and both themes:
    /// the cutaway in the panes' place. It checks only that it shows; the Pasture's tests check the rest.
    /// </summary>
    [AvaloniaFact]
    public async Task The_guides_pasture_picture_draws_in_any_language()
    {
        App.ApplyTheme(Themes.Dark);
        _vm.EnableValley(new Pasture.ValleyState(_ => true)); // this computer counts as live, with no core behind it
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm });
        try
        {
            ((Button)window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "PastureSwitch")).Command!.Execute(null);
            Settle();
            Assert.True(window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single().IsEffectivelyVisible);
            CaptureForGuide(window, "pasture");
            AssertNoProblems();
        }
        finally
        {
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
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey));

            choice.SelectedIndex = 0;
            Settle();
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "No relay is set.");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey));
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

            window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), "198.51.100.7 (ZeroTier One)"))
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

    sealed class LinkingCore : Pairing.IMachineLinker
    {
        public List<HerdrNet.Model.MachineView> Machines { get; } = [];
        public List<string> Calls { get; } = [];

        public Task AddAsync(string name, string via, CancellationToken cancellationToken = default)
        {
            Calls.Add("add " + name);
            Machines.Add(new HerdrNet.Model.MachineView { Name = name, Via = true, Target = via });
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string name, CancellationToken cancellationToken = default)
        {
            Calls.Add("rm " + name);
            Machines.RemoveAll(m => m.Name == name);
            return Task.CompletedTask;
        }

        /// <summary>Not connected from then on: the core lists nothing.</summary>
        public bool Offline { get; set; }

        public Task<IReadOnlyList<HerdrNet.Model.MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<HerdrNet.Model.MachineView>?>(Offline ? null : Machines.ToList());
    }

    [AvaloniaFact]
    public async Task A_joined_computer_is_linked_only_after_its_confirmation_and_unlinked_again()
    {
        App.ApplyTheme(Themes.Dark);
        var core = new LinkingCore();
        var links = new Pairing.ComputerLinks(core, @"C:\Peguwire\Fili.Peguwire.Desktop.exe");
        var window = Show(new StackPanel { Children = { Pairing.PairingDialogs.LinkLine(links, "desk") } }, 560, 400);
        try
        {
            var tr = Localization.Texts.Tr;
            IEnumerable<string> Texts() => window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "");
            void Click(string text)
            {
                window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), text) && b.IsEffectivelyVisible)
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }

            Settle();
            Click(tr.Pair_Link);
            // Asked first, naming the computer: nothing is added by the first click.
            Assert.Contains(Localization.Texts.Fmt(tr.Pair_LinkConfirm, "desk"), Texts());
            Assert.Empty(core.Calls);

            Click(tr.Common_Cancel);
            Assert.Empty(core.Calls);

            Click(tr.Pair_Link);
            Click(tr.Pair_LinkYes);
            Assert.Equal(["add desk"], core.Calls);
            Assert.Contains(tr.Pair_Linked, Texts());

            Click(tr.Pair_Unlink);
            Assert.Equal(["add desk", "rm desk"], core.Calls);
            Assert.DoesNotContain(tr.Pair_Linked, Texts());

            // Unlinked with the core out of reach: the link may stay there, but its confirmation is gone, so the
            // line says why and offers Link, as reopening Pair would, never an Unlink that is no longer true.
            Click(tr.Pair_Link);
            Click(tr.Pair_LinkYes);
            core.Offline = true;
            Click(tr.Pair_Unlink);
            Assert.Contains(Localization.Texts.Fmt(tr.Pair_LinkFailed, "Not connected."), Texts());
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), tr.Pair_Unlink));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), tr.Pair_Link));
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
            Button Labelled(string text) => window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), text));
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
            Button Labelled(string text) => window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), text));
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
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Common_Cancel));
            Assert.NotNull(Labelled(Localization.Texts.Tr.Common_Done));
            CaptureForGuide(window, "pair-arrived");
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
            CaptureForGuide(window, "pair-away");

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
            window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey))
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

    [AvaloniaFact]
    public async Task Unpairing_the_device_that_just_arrived_takes_back_that_it_is_paired()
    {
        App.ApplyTheme(Themes.Dark);
        var arrivals = new FakeArrivals();
        var letIn = new OfferingLetIn { ListsLetIn = true };
        var window = Show(Pairing.PairingDialogs.PairDevice([letIn], null, () => { }, arrivals: arrivals), 560, 760);
        try
        {
            void Click(string text)
            {
                window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), text))
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }
            bool Says(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);

            window.GetVisualDescendants().OfType<TextBox>().First().Text = "Tablet";
            Click(Localization.Texts.Tr.Pair_AddKey);
            arrivals.Arrive();
            await Task.Delay(50);
            Settle();
            Assert.True(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_Arrived, "Tablet")));

            // Unpaired right there: no longer said to be paired, and the form is back for another.
            Click(Localization.Texts.Tr.Pair_Unpair);
            Assert.Equal(["k1"], letIn.Unpaired);
            Assert.False(Says(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_Arrived, "Tablet")));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey));
            AssertNoProblems();
        }
        finally
        {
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
                window.GetVisualDescendants().OfType<Button>().Single(b => Equals(Words(b), text))
                    .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Settle();
            }

            // Not set up: its address and key, not this computer's address and port.
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == relay.SetupExplain);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey));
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
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => Equals(Words(b), Localization.Texts.Tr.Pair_AddKey));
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
        /// <summary>Lists each device it let in until unpaired (off: lists none).</summary>
        public bool ListsLetIn { get; init; }
        readonly List<Transport.PairedDevice> _letIn = [];
        public Transport.PairingOffer Offer(string deviceName, string host, int port)
        {
            _letIn.Add(new Transport.PairedDevice("k1", deviceName));
            return new("k1", Transport.PairingLink.Write("ssh", "{}"u8.ToArray()), $"Connects to me@{host}.", new bool[21, 21]);
        }
        public IReadOnlyList<Transport.PairedDevice> Devices() =>
            ListsLetIn ? _letIn.Where(d => !Unpaired.Contains(d.Id)).ToList() : [];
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
        await OpenWindows.CloseAllAsync(); // a window left open (a failed test, a dialog the app opened) keeps its surface alive
        await _supervisor.DisposeAsync();
        _dir.Dispose();
    }

    /// <summary>
    /// Avalonia reports a failed binding or a broken template to its log, never as an exception. A binding's
    /// warning counts too: a path through something null for now (no companion, a pane's row not listed yet,
    /// a terminal on this computer) is still logged with a fallback, once per element, and filled the
    /// debug output at every start. Such a binding is scoped to its object's own DataContext instead, whose
    /// absence Avalonia does not report.
    /// </summary>
    sealed class ProblemSink : ILogSink, IDisposable
    {
        readonly ILogSink? _before = Logger.Sink;
        public List<string> Seen { get; } = [];

        public ProblemSink() => Logger.Sink = this;

        public bool IsEnabled(LogEventLevel level, string area) =>
            level >= LogEventLevel.Error || (level == LogEventLevel.Warning && area == LogArea.Binding);

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
            Seen.Add($"{level} {area} {source?.GetType().Name}: {messageTemplate}");

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
            Seen.Add($"{level} {area} {source?.GetType().Name}: {messageTemplate} [{string.Join(", ", propertyValues)}]");

        public void Dispose() => Logger.Sink = _before;
    }

    /// <summary>Takes every drag over it and refuses it, as the terminal control does (seen on Linux, 2026-12-14).</summary>
    sealed class DragEater : Border
    {
        public DragEater()
        {
            Background = Avalonia.Media.Brushes.Transparent;
            DragDrop.SetAllowDrop(this, true);
            // Plain text it would take (as a terminal takes a dropped file); anything else, refused.
            AddHandler(DragDrop.DragOverEvent, (_, e) =>
            {
                e.DragEffects = e.DataTransfer.Contains(DataFormat.Text) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            });
            AddHandler(DragDrop.DragLeaveEvent, (_, e) => e.Handled = true);
            AddHandler(DragDrop.DropEvent, (_, e) => e.Handled = true);
        }
    }

    sealed class BlankView : ITerminalView
    {
        readonly Control _control = new DragEater();
        public object Visual => _control;
        public void SetAccessibleName(string name) => TerminalControl.SetAccessibleName(_control, name);
        public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol) => TerminalControl.PressKey(_control, key, modifiers, symbol);
        public Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken) =>
            Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith<(ushort, ushort)>(_ => (80, 24), TaskScheduler.Default);
        public string? ColorScheme { get; set; }
        public double? FontSize { get; set; }
        public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public void Focus() { }
        public Task<bool> CopyAsync(bool oneLine = false) => Task.FromResult(false);
        public Task PasteAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Func<int, int, Task<bool>>? ConfirmPaste { get; set; }
#pragma warning disable CS0067 // never raised: nothing types into a view in a test
        public event Action<ReadOnlyMemory<byte>>? Typed;
        public event Action<ReadOnlyMemory<byte>>? Replied;
        public event Action<bool>? FocusChanged;
        public event Action<ushort, ushort>? Resized;
#pragma warning restore CS0067
    }

    [AvaloniaFact]
    public async Task A_yards_fence_meets_at_its_corners_with_no_rail_sticking_out()
    {
        App.ApplyTheme(Themes.Dark);
        // 112 by 52 art pixels: a bottom rail at 36, not a whole number of cells down.
        var yard = new Pasture.ValleyCutawayView.HutYard { Width = 224, Height = 104 };
        var window = Show(yard, 240, 120);
        try
        {
            Settle();
            var pixels = Pixels(yard);
            bool Ink(int x, int y) => pixels[(y * 2 * 224 + x * 2) * 4 + 3] > 0;
            // No rail outside a corner post (the rail tile's rails run its whole width; its post is columns 6 to 10).
            Assert.False(Ink(2, 8));
            Assert.False(Ink(109, 8));
            Assert.False(Ink(2, 44));
            Assert.False(Ink(109, 44));
            // The side posts start a cell down and the last ends at the bottom rail, never running on under it.
            Assert.Equal([16, 20], Pasture.ValleyCutawayView.HutYard.SidePosts(36));
            Assert.Equal([16, 32], Pasture.ValleyCutawayView.HutYard.SidePosts(48));
            Assert.Empty(Pasture.ValleyCutawayView.HutYard.SidePosts(16));
            // The side posts run unbroken from the top rail's post to the bottom rail's, on both sides.
            foreach (var y in Enumerable.Range(14, 28))
            {
                Assert.True(Ink(7, y), $"left side, row {y}");
                Assert.True(Ink(103, y), $"right side, row {y}");
            }
        }
        finally
        {
            await DoneAsync(window);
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
            new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions) { KnownCoreId = "east" };
        var west = _computers.Primary;
        west.KnownCoreId = "west";
        var vm = new MainViewModel(new MachineRegistry(west, east), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        var eastLive = true;
        vm.EnableValley(new Pasture.ValleyState(m => m == west || eastLive, demo: true));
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
        Terminal Grazer(string address, string name) =>
            T(address, status: "working") with { Name = name, Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "green" } };
        // Done: it reported idle after a turn nobody has looked at yet.
        var pine = T("t6", status: "idle", turn: 1) with { Name = "Pine", Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "green" } };
        west.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = birch, ["t4"] = Grazer("t4", "Oak"), ["t5"] = Grazer("t5", "Elm"), ["t6"] = pine });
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
            Button CardAction(string label) => cutaway.PreviewContent!.GetLogicalDescendants().OfType<Button>().Single(b => Equals(Words(b), label));
            void Click(Button button)
            {
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                Settle();
            }
            // Alder takes the Workshop's first spot and Ash the next; when Alder leaves, Ash moves up, no gap left behind.
            var alder = Agent("t0", "Alder", "shop", "question", "?");
            east.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = birch, ["t0"] = alder });
            window.UpdateLayout();
            Settle();
            east.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = birch, ["t0"] = alder, ["t2"] = ash });
            window.UpdateLayout();
            Settle();
            AgentAt("Alder", "East Farm / Workshop");
            Report(ash);
            window.UpdateLayout();
            Settle();
            var marker = AgentAt("Birch", "East Farm / Greenhouse");
            var permission = AgentAt("Ash", "East Farm / Workshop");
            Assert.DoesNotContain(cutaway.GetVisualDescendants().OfType<Button>(), b => (AutomationProperties.GetName(b) ?? "").StartsWith("Alder", StringComparison.Ordinal));
            Assert.All(cutaway.GetVisualDescendants().OfType<WrapPanel>().Where(p => p.Children.Contains(permission)),
                floor => Assert.All(floor.Children, c => Assert.IsType<Button>(c)));
            Assert.Contains(Tr.Pasture_StudyQuestion, AutomationProperties.GetItemStatus(marker));
            Assert.Contains(Tr.Pasture_StudyPermission, AutomationProperties.GetItemStatus(permission));
            if (theme == Themes.Dark)
            {
                // A sheep's state icon is the sidebar's: a question and a permission are both "needs you", working is working.
                Icons.PixelArt? StateIcon(Button sheep) =>
                    Assert.Single(sheep.GetVisualDescendants().OfType<Icons.PixelIcon>(), i => i.IsEffectivelyVisible).Art;
                Assert.Same(Icons.StateArt.NeedsYou, StateIcon(marker));
                Assert.Same(Icons.StateArt.NeedsYou, StateIcon(permission));
                Assert.Same(Icons.StateArt.Working, StateIcon(AgentAt("Oak", "This computer / Greenhouse")));
                // Each sheep stands on one tile of the grid the fence is drawn on, whether it paces, grazes or stands;
                // and each yard is as tall as its sheep need (rails and one row), no taller.
                const double tile = Pasture.ValleyCutawayView.HutYard.Tile;
                foreach (var (sheep, tiles, pose) in new[]
                {
                    (marker, 1, Pasture.ValleyCutawayView.PenSheep.Poses.Pace), (permission, 1, Pasture.ValleyCutawayView.PenSheep.Poses.Pace),
                    (AgentAt("Oak", "This computer / Greenhouse"), 1, Pasture.ValleyCutawayView.PenSheep.Poses.Graze),
                    (AgentAt("Pine", "This computer / Greenhouse"), 1, Pasture.ValleyCutawayView.PenSheep.Poses.Hop),
                })
                {
                    var room = sheep.GetVisualAncestors().OfType<Grid>().First(g => g.Children.OfType<Pasture.ValleyCutawayView.HutYard>().Any());
                    var yard = room.Children.OfType<Pasture.ValleyCutawayView.HutYard>().Single();
                    var at = sheep.TranslatePoint(default, yard)!.Value;
                    Assert.Equal((tiles * tile, tile), (sheep.Bounds.Width, sheep.Bounds.Height));
                    Assert.Equal(pose, sheep.GetVisualDescendants().OfType<Pasture.ValleyCutawayView.PenSheep>().Single().Pose);
                    Assert.True(at.X > 0 && at.X % tile == 0 && at.Y % tile == 0, $"a sheep stands at {at}, off the fence's tiles");
                    Assert.Equal(3 * tile, yard.Bounds.Height);
                    // ...and as wide as its row of sheep and the two side rails, not its whole column.
                    var row = sheep.GetVisualAncestors().OfType<WrapPanel>().First();
                    Assert.Equal((2 + row.Children.Count) * tile, yard.Bounds.Width);
                }
                // A farm's rooms stand side by side, a small gap apart, not each in half the farm's width; every hut on a
                // farm is its computer's: windowed here, timber on East Farm.
                Grid RoomOf(Button sheep) => sheep.GetVisualAncestors().OfType<Grid>().First(g => g.Children.OfType<Pasture.ValleyCutawayView.HutYard>().Any());
                var eastRooms = ((Panel)RoomOf(permission).Parent!).Children.ToList();
                Assert.Equal(2, eastRooms.Count);
                Assert.Equal(eastRooms[0].Bounds.Right + Pasture.ValleyCutawayView.RoomGap, eastRooms[1].Bounds.X, 3);
                Assert.Equal(eastRooms[0].Bounds.Y, eastRooms[1].Bounds.Y);
                Assert.All(eastRooms, r => Assert.Same(Pasture.PastureSprites.TimberHut, ((Grid)r).Children.OfType<Pasture.ValleyCutawayView.HutYard>().Single().Hut));
                Assert.Same(Pasture.PastureSprites.WindowHut, RoomOf(AgentAt("Oak", "This computer / Greenhouse")).Children.OfType<Pasture.ValleyCutawayView.HutYard>().Single().Hut);
                // The done sheep hops in the yard: over one round of the clock it is both up and on the ground.
                var hopper = AgentAt("Pine", "This computer / Greenhouse").GetVisualDescendants().OfType<Pasture.ValleyCutawayView.PenSheep>().Single();
                var lifts = new List<int>();
                for (var step = 0; step < 48; step++)
                {
                    Icons.PixelMotion.Advance();
                    lifts.Add(hopper.Lift);
                }
                Assert.Contains(-Pasture.ValleyCutawayView.PenSheep.HopHeight, lifts);
                Assert.Contains(0, lifts);
                // Two grazing neighbours face opposite ways.
                bool GrazesLeft(string name) =>
                    AgentAt(name, "This computer / Greenhouse").GetVisualDescendants().OfType<Pasture.ValleyCutawayView.PenSheep>().Single().GrazesLeft;
                Assert.NotEqual(GrazesLeft("Oak"), GrazesLeft("Elm"));
                Assert.Contains(cutaway.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "SSH" && t.IsEffectivelyVisible);
            }
            // The companion is the shepherd by this computer's house, and only there; it opens and closes its panel.
            Button[] Shepherds() => cutaway.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "CompanionShepherd" && b.IsEffectivelyVisible).ToArray();
            Assert.Empty(Shepherds());
            var companion = vm.Companion = Companion.CompanionSetup.Create(new Companion.CompanionOptions { StoreFolder = Path.Combine(_dir.Path, "companion") },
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
            for (var step = 1; step <= 48 && theme == Themes.Dark; step++)
            {
                Icons.PixelMotion.Advance();
                Capture(window, $"pasture-native-cutaway-{width}-{theme}-step{step}");
            }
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
            var back = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(Words(b), Tr.Common_Back));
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
                b => b.IsEffectivelyVisible && Equals(Words(b), Tr.Main_Reconnect));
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

    /// <summary>
    /// D107: a page paired with no computer shows the empty meadow with one line and the pair button
    /// (the banner's, so it opens the same dialog); once paired, the computer's farm replaces them.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(1100, Themes.Dark)]
    [InlineData(390, Themes.HighContrast)]
    public async Task An_unpaired_pasture_shows_an_empty_meadow_that_says_how_to_pair(int width, string theme)
    {
        App.ApplyTheme(theme);
        var ui = new InlineDispatcher();
        await using var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var pairing = new NoComputerYet();
        var connection = new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, ui,
            access: new CoreAccess(OnComputer: false), pairing: pairing, browser: true);
        var page = new Machine(Machine.LocalKey, new ActiveConnection(null, Elsewhere: true), supervisor, connection,
            new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
            new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var vm = new MainViewModel(new MachineRegistry(page), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher(), computer: pairing);
        var asked = 0;
        connection.PairRequested += () => asked++;
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, width, 700);
        try
        {
            var cutaway = window.GetVisualDescendants().OfType<Pasture.ValleyCutawayView>().Single();
            var hint = cutaway.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Tr.Pasture_PairHint);
            var pair = cutaway.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PastureEmptyPair");
            Assert.True(hint.IsEffectivelyVisible);
            Assert.True(pair.IsEffectivelyVisible);
            Assert.Equal(Tr.Conn_Pair, AutomationProperties.GetName(pair));
            Assert.DoesNotContain(cutaway.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && Equals(Words(b), Tr.Main_Reconnect));
            // The meadow under it, unless High Contrast shows the words alone.
            Assert.Equal(theme != Themes.HighContrast,
                cutaway.GetVisualDescendants().OfType<Pasture.ValleyPictures.GrassPicture>().Single().IsEffectivelyVisible);
            Capture(window, $"pasture-unpaired-{width}-{theme}");

            pair.Command!.Execute(pair.CommandParameter);
            Assert.Equal(1, asked);

            pairing.PairWith("desk");
            page.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
            Settle();
            Assert.False(hint.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
            App.ApplyTheme(Themes.Dark);
        }
    }

    [AvaloniaTheory]
    [InlineData(1100, Themes.Dark)]
    [InlineData(390, Themes.HighContrast)]
    public async Task A_farm_shows_its_board_queue_as_plots_under_its_rooms_only_while_it_has_a_flock(int width, string theme)
    {
        App.ApplyTheme(theme);
        var ui = new InlineDispatcher();
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var board = BoardDocument.Empty.Lane("tests", "lead").Next!
            .Queue("tests", "Parser tests", null).Next!                 // #1, given
            .Queue("tests", "Release notes", null, [1]).Next!           // #2, waits on #1
            .Queue("tests", "Cache tests", null).Next!                  // #3, ready
            .Queue("tests", "Old item", null).Next!;                    // #4, done below
        board = board.Give("tests", "#1", "t1", now).Next!.Done("tests", "#4").Next!;
        var documents = new MemoryDocuments { Value = board.ToJson(), Version = 1 };
        var store = new BoardStore(documents, ui);
        await store.RefreshAsync();
        var here = _computers.Primary;
        var vm = new MainViewModel(new MachineRegistry(here), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher(), boardStores: _ => store);
        vm.EnableValley(new Pasture.ValleyState(_ => true));
        await here.Store.UpdateAsync(d => d.AddWorkspace("green", "Greenhouse", "tab").WithTab("green", "tab", t => t.WithPane(0, "t1")));
        var oak = T("t1", status: "working") with { Name = "Oak", Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "green" } };
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, width, 700);
        try
        {
            var cutaway = window.GetVisualDescendants().OfType<Pasture.ValleyCutawayView>().Single();
            var field = cutaway.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "PastureWork");
            Assert.False(field.IsVisible);                                  // no flock yet: no field

            here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = oak });
            window.UpdateLayout();
            Settle();
            Assert.True(field.IsEffectivelyVisible);
            Button Plot(int id) => field.GetVisualDescendants().OfType<Button>().Single(b => (AutomationProperties.GetName(b) ?? "").StartsWith($"#{id} ", StringComparison.Ordinal));
            Assert.Equal("#1 Parser tests", AutomationProperties.GetName(Plot(1)));
            Assert.Equal(Fmt(Tr.Board_GivenTo, "Oak"), AutomationProperties.GetItemStatus(Plot(1)));
            Assert.Equal(Fmt(Tr.Pasture_WorkWaits, "#1"), AutomationProperties.GetItemStatus(Plot(2)));
            Assert.Equal(Tr.Pasture_WorkReady, AutomationProperties.GetItemStatus(Plot(3)));
            Assert.DoesNotContain(field.GetVisualDescendants().OfType<Button>(), b => (AutomationProperties.GetName(b) ?? "").StartsWith("#4 ", StringComparison.Ordinal));
            Assert.Contains(field.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Fmt(Tr.Pasture_WorkDone, 1));
            Assert.Equal(Fmt(Tr.Pasture_WorkField, here.Name), AutomationProperties.GetName(field));
            var pictures = field.GetVisualDescendants().OfType<Pasture.ValleyCutawayView.PlotPicture>().ToList();
            if (theme == Themes.HighContrast)
            {
                // Words alone: no picture, each plot its id, words and state.
                Assert.Empty(pictures);
                Assert.Contains(field.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"#3 Cache tests · {Tr.Pasture_WorkReady}");
            }
            else
            {
                Assert.Equal([BoardItemState.Given, BoardItemState.Blocked, BoardItemState.Ready], pictures.Select(p => p.State));
                Assert.Equal(Pasture.ValleyCutawayView.HutYard.Tile, Plot(3).Bounds.Width);
            }
            Capture(window, $"pasture-work-{width}-{theme}");

            // A plot's card frames the words as an agent's; Start is offered only for a ready item on a connected computer.
            Plot(3).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            Settle();
            var card = cutaway.PreviewContent!;
            Assert.Contains(card.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == Tr.Board_AgentsNote);
            var start = card.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "PastureWorkStart");
            Assert.Equal(here.Connection.IsConnected, start.IsVisible);
            Assert.Equal(Tr.Pasture_WorkStart, AutomationProperties.GetName(start));
            cutaway.DismissPreview();

            // The flock leaves: the field goes with it.
            here.Terminals.Sync(new Dictionary<string, Terminal>());
            window.UpdateLayout();
            Settle();
            Assert.False(field.IsVisible);
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
            App.ApplyTheme(Themes.Dark);
        }
    }

    /// <summary>A head that cannot reach a core at all has nothing to pair with: an empty meadow, no hint.</summary>
    [AvaloniaFact]
    public async Task A_pasture_with_no_way_to_a_core_offers_no_pairing()
    {
        App.ApplyTheme(Themes.Dark);
        var ui = new InlineDispatcher();
        await using var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var connection = new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, ui,
            access: new CoreAccess("This platform cannot reach Herdr Core.", OnComputer: false));
        var page = new Machine(Machine.LocalKey, new ActiveConnection(null, Elsewhere: true), supervisor, connection,
            new TerminalListViewModel(ui), new WorkspaceStore(new MemoryDocuments(), ui),
            new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var vm = new MainViewModel(new MachineRegistry(page), _settings, ui, () => new BlankView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, ui), new NoWindowLauncher());
        vm.SwitchPastureCommand.Execute(null);
        var window = Show(new MainView { DataContext = vm }, 1100, 700);
        try
        {
            var cutaway = window.GetVisualDescendants().OfType<Pasture.ValleyCutawayView>().Single();
            Assert.True(cutaway.GetVisualDescendants().OfType<Pasture.ValleyPictures.GrassPicture>().Single().IsEffectivelyVisible);
            Assert.DoesNotContain(cutaway.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == Tr.Pasture_PairHint && t.IsEffectivelyVisible);
            Assert.DoesNotContain(cutaway.GetVisualDescendants().OfType<Button>(), b => b.Name == "PastureEmptyPair" && b.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
            await vm.CloseAsync();
        }
    }

    sealed class NoComputerYet : Pairing.IComputerPairing
    {
        public Transport.PairedMachine? Machine { get; private set; }
        public IReadOnlyList<Transport.PairedMachine> Machines => Machine is { } m ? [m] : [];
        public string? Pair(string link) => null;
        public Task<Pairing.PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Pairing.PairingCheckResult(true, null, null, null, ""));
        public void Switch(string id) { }
        public void Forget(string id) { }
        public event Action? Changed;

        public void PairWith(string name)
        {
            Machine = new(name, "127.0.0.1", 22, "me", "ssh-ed25519 AAAA", name, "ssh");
            Changed?.Invoke();
        }
    }

    [AvaloniaFact]
    public async Task A_closed_pasture_draws_nothing_until_it_shows_again()
    {
        App.ApplyTheme(Themes.Dark);
        _vm.EnableValley(new Pasture.ValleyState(_ => true));
        await FillAsync();
        var window = Show(new MainView { DataContext = _vm }, 1200, 800);
        try
        {
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            var pasture = window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single();
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.False(_vm.ShowsPasture);
            var drawn = pasture.Redraws;

            // An agent comes to need the person while the panes show: the valley's data follows (the inbox
            // count, the bleat), but the hidden Pasture draws nothing (PR-16).
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = _terminals.Find("t1")!.Terminal, ["t2"] = _terminals.Find("t2")!.Terminal,
                ["t3"] = T("t3", status: "blocked", turn: 1),
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            Settle();
            Assert.Contains(_terminals.Find("t3")!, _vm.Valley.Waiting);
            Assert.Equal(drawn, pasture.Redraws);

            // Shown again: it draws once, with what changed.
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            Assert.Equal(drawn + 1, pasture.Redraws);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(1200, 800)] // a computer
    [InlineData(400, 800)]  // a phone
    public async Task The_app_bars_sheep_switches_the_view_to_the_pasture_and_a_sheeps_terminal_switches_it_back(int width, int height)
    {
        App.ApplyTheme(Themes.Dark);
        _vm.EnableValley(new Pasture.ValleyState(_ => true)); // this computer counts as live, with no core behind it
        await FillAsync();
        var view = new MainView { DataContext = _vm };
        var window = Show(view, width, height);
        try
        {
            Control Named(string name) => window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name);
            Assert.Empty(window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>()); // made only once asked for
            Assert.True(Named("PaneArea").IsVisible);

            // The sheep in the app bar: the Pasture in the panes' place, never beside them.
            ((Button)Named("PastureSwitch")).Command!.Execute(null);
            Settle();
            Assert.True(_vm.ShowsPasture);
            var pasture = window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single();
            Assert.True(pasture.IsEffectivelyVisible);
            Assert.False(Named("PaneArea").IsVisible);
            Assert.False(Named("PastureSwitch").IsVisible);
            Assert.True(Named("PanesSwitch").IsVisible); // the way back, in the same place
            Assert.True(pasture.Bounds.Width >= width - 300, $"{pasture.Bounds.Width} wide"); // the panes' room, not a card
            Capture(window, $"pasture-in-view-{width}");

            // PR-02: an agent coming to need the person is said in the window's notice while the Pasture shows.
            _vm.CheckAlerts();
            _terminals.Sync(new Dictionary<string, Terminal>
            {
                ["t1"] = _terminals.Find("t1")!.Terminal, ["t2"] = _terminals.Find("t2")!.Terminal,
                ["t3"] = T("t3", status: "blocked", turn: 1),
                ["t4"] = _terminals.Find("t4")!.Terminal, ["t5"] = _terminals.Find("t5")!.Terminal,
            });
            _vm.CheckAlerts();
            Settle();
            var needing = _terminals.Find("t3")!;
            Assert.Equal(AgentAlertWatch.Line(new AgentAlert(AgentAlertKind.NeedsYou, "", needing.Title, needing.StateText)), _vm.Notices.Notice);

            // The same button goes back; Escape does too, and the palette names the switch both ways.
            ((Button)Named("PanesSwitch")).Command!.Execute(null);
            Settle();
            Assert.Equal((false, true), (_vm.ShowsPasture, Named("PaneArea").IsVisible));
            Assert.Same(pasture, window.GetVisualDescendants().OfType<Pasture.ValleyStudyView>().Single()); // kept, not made again
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Settle();
            Assert.False(_vm.ShowsPasture);

            // A tapped agent opens its card; its Open terminal opens the terminal, and the panes come back.
            _vm.SwitchPastureCommand.Execute(null);
            Settle();
            var cutaway = window.GetVisualDescendants().OfType<Pasture.ValleyCutawayView>().Single();
            // t3 is the one agent in no workspace (t1 and t2 are in the split's), so its place names none.
            var agent = cutaway.GetVisualDescendants().OfType<Button>().Single(b =>
                (AutomationProperties.GetName(b) ?? "").EndsWith(" / " + Tr.Workspaces_None, StringComparison.Ordinal));
            agent.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(_vm.ShowsPasture); // the card, not the terminal yet
            cutaway.PreviewContent!.GetLogicalDescendants().OfType<Button>().Single(b => Equals(Words(b), Tr.Pasture_OpenTerminal))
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
}
