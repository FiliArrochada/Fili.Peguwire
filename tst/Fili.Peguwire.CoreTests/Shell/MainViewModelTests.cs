using System.Buffers;
using System.Text.Json;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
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
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The main view model over one computer (docs/design/16, phase A): the safety net before it learns
/// about several. A real supervisor that never connects, an in-memory layout document, a terminal list
/// fed directly, and actions that only record what was asked.
/// </summary>
public sealed partial class MainViewModelTests : IAsyncDisposable
{
    readonly TempFolder _dir = new("peguwire-main-");
    readonly ConnectionSupervisor _supervisor = new(new HerdrOptions());
    readonly MemoryDocuments _documents = new();
    readonly RecordingActions _actions = new();
    readonly TerminalListViewModel _terminals;
    readonly WorkspaceStore _store;
    readonly MainViewModel _vm;
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;

    public MainViewModelTests()
    {
        var ui = _ui;
        var settings = _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        _terminals = new TerminalListViewModel(ui);
        _store = new WorkspaceStore(_documents, ui);
        var connection = new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var joined = new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor, connection, _terminals, _store, joined, _actions);
        _vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => { var v = new SilentView(); _made.Add(v); return v; }, NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), processes: _running);
        _vm.Attach(_view);
    }

    /// <summary>The view the view model under test asks things of.</summary>
    readonly RecordingShellView _view = new();

    /// <inheritdoc cref="_view"/>
    internal RecordingShellView View => _view;

    /// <summary>The view model under test, for a class that must run in another collection (<see cref="LanguageSwitch"/>).</summary>
    internal MainViewModel Vm => _vm;

    /// <summary>The settings file, as the next start reads it.</summary>
    internal AppSettings Stored => new SettingsStore(Path.Combine(_dir.Path, "settings.json")).Current;

    /// <summary>What runs under each shell on "this computer": nothing unless a test says.</summary>
    readonly Running _running = new();

    /// <summary>Every terminal view made, oldest first: the last one made for a terminal is the one on screen.</summary>
    readonly List<SilentView> _made = [];

    /// <summary>Prompts answer <paramref name="answers"/> in turn, then cancel.</summary>
    void Answering(params string?[] answers)
    {
        foreach (var answer in answers)
            _view.Answers.Enqueue(answer);
    }

    static MenuEntry Entry(IReadOnlyList<MenuEntry> menu, string header) => Assert.Single(menu, e => e.Header == header);

    [Fact]
    public void With_one_computer_there_is_no_computer_row_so_the_trees_heading_opens_its_board()
    {
        // No computer level, so no row whose menu holds the Board: the heading's button is the way in.
        Assert.False(_vm.Sidebar.ShowsComputerNodes);
        Assert.Empty(_vm.Sidebar.TreeRoots.OfType<Connection.ComputerNodeViewModel>());

        _vm.OpenShownBoardCommand.Execute(null);

        var (board, _) = Assert.Single(_view.Boards);
        Assert.Equal(Fmt(Tr.Board_Title, Tr.Main_ThisComputer), board.Title);
    }

    [Fact]
    public async Task A_live_terminals_menu_ends_it_only_through_the_views_question_below_the_line_and_never_removes_it()
    {
        var w = await InWorkspace("t1");
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var other = _store.Document.Workspaces[^1].Id;

        var menu = _vm.RowMenu(Row("t1"))!;

        var line = menu.ToList().FindIndex(e => e.IsSeparator);
        Assert.True(line > 0);
        Assert.True(menu.ToList().FindIndex(e => e.Header == Tr.Menu_End) > line);
        Assert.True(Entry(menu, Tr.Menu_End).Enabled);
        Assert.False(Entry(menu, Tr.Menu_RemoveFromList).Enabled);
        Assert.False(Entry(menu, Tr.Menu_StartAgain).Enabled);
        // Its own workspace is where it is; the others it can go to.
        var moves = Entry(menu, Tr.Menu_MoveTo).Children!;
        Assert.Equal([(w, false), (other, true)], _store.Document.Workspaces.Select(ws => (ws.Id, moves.Single(m => m.Header == ws.Name).Enabled)));
        Assert.Contains(menu, e => e.Header == Tr.Menu_RemoveFromWorkspace);

        await Entry(menu, Tr.Menu_End).Run!();
        await Entry(menu, Tr.Menu_CopyAddress).Run!();
        Assert.Equal(["end:t1", "copy:t1"], _view.Did);
    }

    [Fact]
    public void An_ended_terminals_menu_offers_removing_its_record_not_ending_it()
    {
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", state: TerminalStates.Finished) });

        var menu = _vm.RowMenu(Row("t1"))!;

        Assert.False(Entry(menu, Tr.Menu_End).Enabled);
        Assert.True(Entry(menu, Tr.Menu_RemoveFromList).Enabled);
        Assert.DoesNotContain(menu, e => e.Header == Tr.Menu_RemoveFromWorkspace); // in no workspace
    }

    [Fact]
    public async Task Renaming_from_a_rows_menu_asks_the_view_and_a_cancelled_question_renames_nothing()
    {
        await InWorkspace("t1");
        Answering(null, "Nightly build");
        var menu = _vm.RowMenu(Row("t1"))!;

        await Entry(menu, Tr.Menu_Rename).Run!();
        Assert.False(_store.Document.Names.ContainsKey("t1"));
        await Entry(menu, Tr.Menu_Rename).Run!();

        Assert.Equal("Nightly build", _store.Document.Names["t1"]);
        Assert.Equal(["prompt", "prompt"], _view.Did);
    }

    [Fact]
    public void A_row_that_is_neither_a_terminal_nor_a_workspace_has_no_menu() =>
        Assert.Null(_vm.RowMenu(new object()));


    Chord KeyOf(string id) => _vm.Chords.KeyOf(id) ?? throw new InvalidOperationException(id + " has no key");

    [Fact]
    public void A_chord_asks_the_view_for_what_only_it_does_and_none_is_taken_while_the_palette_is_open()
    {
        _vm.ChordAction(KeyOf(ChordMap.Palette))!();
        _vm.ChordAction(KeyOf(ChordMap.FocusSidebar))!();
        Assert.Equal(["palette", "sidebar"], _view.Did);

        _vm.Palette.Open([]);
        Assert.Null(_vm.ChordAction(KeyOf(ChordMap.Palette)));
        Assert.Null(_vm.ChordAction(KeyOf(ChordMap.NewTerminal)));
    }

    [Fact]
    public void The_companions_chords_and_Alt_digit_go_to_the_program_when_there_is_nothing_for_them_here()
    {
        _vm.Chords = new ChordMap(new Dictionary<string, string> { [ChordMap.Companion] = "Ctrl+Alt+C" });

        Assert.Null(_vm.ChordAction(KeyOf(ChordMap.Companion))); // no companion in this window
        Assert.Null(_vm.ChordAction(new Chord(ChordKey.D2, ChordModifiers.Alt))); // no pane with tabs
        Assert.NotNull(_vm.ChordAction(KeyOf(ChordMap.NewTerminal)));
        Assert.Empty(_view.Did);
    }

    [Fact]
    public async Task A_terminal_can_have_its_own_colours_and_font_size_and_only_its_pane_attaches_again()
    {
        var w = await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");
        await _vm.SplitFocusedAsync(SplitSide.Right);
        _vm.SelectedNode = Row("t2");
        await _vm.SetSchemeAsync(w, TerminalSchemes.OneHalfDark);
        var before = _made.Count;
        Assert.All(_made.TakeLast(2), v => Assert.Equal(TerminalSchemes.OneHalfDark, v.ColorScheme));

        await _vm.SetTerminalSchemeAsync(Row("t1"), TerminalSchemes.SolarizedDark);
        await _vm.SetTerminalFontSizeAsync(Row("t1"), 11);

        // t1 attached again with its own; t2 untouched, still in its workspace's colours and Settings' size.
        Assert.Equal(before + 2, _made.Count);
        Assert.Equal((TerminalSchemes.SolarizedDark, 11.0), (_made[^1].ColorScheme, _made[^1].FontSize));
        Assert.Equal(new TerminalLook { Scheme = TerminalSchemes.SolarizedDark, FontSize = 11 }, _vm.LookOf(Row("t1"))! with { Extra = null });
        Assert.Null(_vm.LookOf(Row("t2")));
        Assert.Empty(_actions.Ended);

        // Back to the workspace's and Settings': nothing is stored for it any more.
        await _vm.SetTerminalSchemeAsync(Row("t1"), null);
        await _vm.SetTerminalFontSizeAsync(Row("t1"), null);
        Assert.Null(_store.Document.Looks);
        Assert.Equal((TerminalSchemes.OneHalfDark, (double?)null), (_made[^1].ColorScheme, _made[^1].FontSize));
    }

    TerminalItemViewModel Row(string address) => _terminals.Find(address)!;

    // ---- One-time tips (design 19 §4 D) --------------------------------------------------------

    [Fact]
    public async Task A_tip_is_spent_only_once_shown_and_one_a_run()
    {
        var shown = new List<string>();
        var onScreen = false;
        _view.ShowTip = tip =>
        {
            if (!onScreen)
                return false;
            shown.Add(tip);
            return true;
        };

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", "working") });
        Assert.Empty(shown); // not on screen: kept for later
        Assert.Null(_settings.Current.TipsSeen);

        onScreen = true;
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", "blocked") });
        Assert.Equal([Tips.States], shown);
        Assert.Equal([Tips.States], new SettingsStore(Path.Combine(_dir.Path, "settings.json")).Current.TipsSeen); // kept for every run

        // Another tip reached in the same run waits for the next: closing a running pane teaches nothing now.
        _vm.SelectedNode = Row("t1");
        await _vm.CloseFocusedPaneAsync();
        Assert.Single(shown);
    }

    [Fact]
    public async Task Get_started_follows_the_terminals_listed_and_the_palette_opens_it()
    {
        var opened = 0;
        _view.GetStartedRequested += () => opened++;
        Assert.Equal(3, _vm.GetStarted.Steps.Count); // nothing to let a device in with here: no pairing step

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", "working") });
        Assert.Equal([GetStartedViewModel.Terminal, GetStartedViewModel.Agent], _settings.Current.GetStartedDone);
        Assert.Equal([Pasture.FlockDocument.NewId(Row("t1").Terminal)], _settings.Current.GetStartedTerminals);

        _vm.OpenPalette();
        await _vm.Palette!.Items.Single(i => i.Title == Fili.Peguwire.Localization.Texts.Tr.GetStarted_Title).Run();
        Assert.Equal(1, opened);
    }

    [Fact]
    public async Task A_tip_already_seen_here_is_never_shown_again_and_closing_a_running_pane_teaches_it_goes_on()
    {
        _settings.Update(s => s with { TipsSeen = [Tips.States, Tips.Palette] });
        var shown = new List<string>();
        _view.ShowTip = tip =>
        {
            shown.Add(tip);
            return true;
        };
        var w = await InWorkspace("t1");
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", "working") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = w } },
        });
        Assert.Empty(shown);

        _vm.SelectedNode = Row("t1");
        await _vm.CloseFocusedPaneAsync();
        Assert.Equal([Tips.KeepsRunning], shown);
        Assert.Empty(_actions.Ended); // closing only detached
    }

    [Fact]
    public void Work_nobody_waits_for_shows_its_failure_and_the_app_goes_on()
    {
        _vm.Fire(Task.FromException(new IOException("disk gone")), "test work");

        Assert.True(_vm.Notices.HasNotice);
        Assert.True(_vm.Notices.NoticeIsError);
        Assert.Contains("disk gone", _vm.Notices.Notice);
    }

    [Fact]
    public void An_error_stays_until_dismissed_and_is_kept()
    {
        _vm.ReportDialogFailure(new InvalidOperationException("boom"));

        Assert.True(_vm.Notices.HasNotice);
        Assert.True(_vm.Notices.NoticeIsError);
        Assert.Equal(0, _ui.FireDue()); // no timer: it waits for the person
        Assert.True(_vm.Notices.HasNotice);

        _vm.Notices.DismissNoticeCommand.Execute(null);
        Assert.False(_vm.Notices.HasNotice);
        Assert.True(Assert.Single(_vm.Notices.RecentNotices).IsError);
        Assert.True(_vm.Notices.HasRecentNotices);
    }

    [Fact]
    public async Task Next_needing_you_goes_longest_wait_first_as_the_sheepdog_does()
    {
        static Terminal Waiting(string address, long? since) => T(address, "blocked") with { StatusMs = since };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = Waiting("t1", 3000), ["t2"] = Waiting("t2", 1000), ["t3"] = Waiting("t3", null), ["t4"] = T("t4", "working"),
        });

        var visited = new List<string?>();
        for (var i = 0; i < 4; i++)
        {
            await _vm.JumpToNextNeedsYouAsync();
            visited.Add(_vm.FocusedTerminal?.Address);
        }

        // The longest wait first (where the dog sits), an unknown wait last, then round again.
        Assert.Equal(["t2", "t1", "t3", "t2"], visited);
    }

    [Fact]
    public async Task Anything_else_clears_itself_but_can_be_read_again()
    {
        await _vm.JumpToNextNeedsYouAsync(); // nothing needs you: a notice, not an error

        Assert.True(_vm.Notices.HasNotice);
        Assert.False(_vm.Notices.NoticeIsError);
        _ui.FireDue();
        Assert.False(_vm.Notices.HasNotice);
        Assert.False(Assert.Single(_vm.Notices.RecentNotices).IsError);

        var asked = false;
        _view.RecentNoticesRequested += () => asked = true;
        _vm.OpenPalette();
        await _vm.Palette.Items.Single(i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Palette_RecentNotices).Run();
        Assert.True(asked);
    }

    [Fact]
    public void The_last_ten_notices_are_kept_newest_first()
    {
        for (var i = 0; i < 12; i++)
            _vm.ReportDialogFailure(new InvalidOperationException($"n{i}"));

        Assert.Equal(NoticesViewModel.RecentNoticeCount, _vm.Notices.RecentNotices.Count);
        Assert.Contains("n11", _vm.Notices.RecentNotices[0].Text);
        Assert.Contains("n2", _vm.Notices.RecentNotices[^1].Text);
    }

    [Fact]
    public void With_nothing_to_read_again_the_palette_does_not_offer_it()
    {
        _vm.OpenPalette();
        Assert.DoesNotContain(_vm.Palette.Items, i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Palette_RecentNotices);
    }

    [Fact]
    public void The_registry_holds_the_one_computer()
    {
        Assert.Equal(Machine.LocalKey, Assert.Single(_vm.Computers.All).Key);
        Assert.Same(_vm.Connection, _vm.Computers.Primary.Connection);
        Assert.Same(_vm.Terminals, _vm.Computers.Primary.Terminals);
    }

    [Fact]
    public async Task A_new_workspace_is_one_layout_and_shows()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);

        var workspace = Assert.Single(_store.Document.Workspaces);
        Assert.Single(workspace.Tabs); // its layout, stored as one tab
        Assert.True(_vm.HasTab);
    }

    /// <summary>A new workspace, shown, holding <paramref name="addresses"/> (labelled into it); the list is only them.</summary>
    async Task<string> InWorkspace(params string[] addresses)
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var id = _store.Document.Workspaces[^1].Id;
        _terminals.Sync(addresses.ToDictionary(a => a, a => T(a) with
        {
            Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = id },
        }));
        return id;
    }

    [Fact]
    public async Task Opening_a_terminal_from_the_sidebar_puts_it_in_a_pane_of_its_workspace()
    {
        await InWorkspace("t1");

        _vm.SelectedNode = Row("t1");

        Assert.Equal("t1", Assert.Single(_vm.Slots).Address);
        Assert.Contains(_store.Document.Workspaces.SelectMany(w => w.Tabs), t => t.Panes.Contains("t1"));
        Assert.False(_vm.IsLoose);
    }

    [Fact]
    public async Task A_terminal_in_no_workspace_opens_on_its_own_and_leaves_the_workspace_as_it_is()
    {
        // A workspace showing t1 in a pane with tabs; t2 in no workspace (owner, 2026-11-20).
        var a = await InWorkspace("t1", "t3");
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = Row("t1").Terminal, ["t3"] = Row("t3").Terminal, ["t2"] = T("t2"),
        });
        _vm.SelectedNode = Row("t1");
        await _vm.OpenAsTabCommand.ExecuteAsync(Row("t3"));
        var document = _store.Document;

        _vm.SelectedNode = Row("t2");

        Assert.True(_vm.IsLoose);
        Assert.Equal("t2", Assert.Single(_vm.Slots).Address);
        Assert.Same(document, _store.Document);          // nothing joined, nothing replaced
        Assert.Empty(_actions.Labelled);
        _vm.OpenPalette();
        Assert.DoesNotContain(_vm.Palette.Items, i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Main_SplitRight);
        _vm.Palette.Close();

        // Closing its pane goes back to the workspace, tabs and all; the program runs on.
        await _vm.CloseFocusedPaneAsync();
        Assert.False(_vm.IsLoose);
        Assert.Equal(["t1", "t3"], Assert.Single(_vm.Slots).Tabs.Select(t => t.Ref));
        Assert.Same(document, _store.Document);
        Assert.Empty(_actions.Ended);

        // Started in no workspace: shown on its own at once, before the list has it.
        _actions.Starts = "t9";
        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(new TerminalRunOptions(), null)));
        Assert.True(_vm.IsLoose);
        Assert.Equal("t9", Assert.Single(_vm.Slots).Ref);
        Assert.Same(document, _store.Document);

        // Opening the workspace ends it.
        _vm.SelectedNode = _vm.Tree.Groups.Single(g => g.WorkspaceId == a);
        Assert.False(_vm.IsLoose);
        Assert.Same(document, _store.Document);
    }

    [Fact]
    public async Task Show_both_puts_two_terminals_of_different_workspaces_side_by_side_and_writes_no_layout()
    {
        // D103: t1 in workspace a, t2 in workspace b, both shown loose, side by side.
        var a = await InWorkspace("t1");
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var b = _store.Document.Workspaces[^1].Id;
        Terminal In(string address, string workspace) =>
            T(address) with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspace } };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = In("t1", a), ["t2"] = In("t2", b) });
        _vm.SelectedNode = Row("t1");
        var document = _store.Document;

        _vm.ShowBoth(Row("t1"), Row("t2"));

        Assert.True(_vm.IsLoose);
        Assert.Equal(["t1", "t2"], _vm.Slots.Select(s => s.Address));
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Main_SideBySide, _vm.WorkspaceName);
        Assert.Same(document, _store.Document); // no workspace's layout written
        Assert.Empty(_actions.Labelled);         // and nobody moved
        _vm.OpenPalette();
        Assert.DoesNotContain(_vm.Palette.Items, i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Main_SplitRight);
        _vm.Palette.Close();
        await _vm.SetPresetCommand.ExecuteAsync("rows"); // a layout edit by chord or menu reaches no workspace
        Assert.Same(document, _store.Document);

        // Closing a pane goes back to the workspace from before; both run on.
        await _vm.CloseFocusedPaneAsync();
        Assert.False(_vm.IsLoose);
        Assert.Equal("t1", Assert.Single(_vm.Slots).Address);
        Assert.Same(document, _store.Document);
        Assert.Empty(_actions.Ended);

        // One of them gone: the workspace from before comes back.
        _vm.ShowBoth(Row("t1"), Row("t2"));
        Assert.Equal(2, _vm.Slots.Count);
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = In("t1", a) });
        Assert.False(_vm.IsLoose);
        Assert.Equal("t1", Assert.Single(_vm.Slots).Address);

        // Opening a workspace ends it.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = In("t1", a), ["t2"] = In("t2", b) });
        _vm.ShowBoth(Row("t1"), Row("t2"));
        _vm.SelectedNode = _vm.Tree.Groups.Single(g => g.WorkspaceId == b);
        Assert.False(_vm.IsLoose);
        Assert.Same(document, _store.Document);
    }

    [Fact]
    public async Task A_split_adds_a_pane_and_closing_one_never_ends_its_program()
    {
        await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");


        await _vm.SplitFocusedAsync(SplitSide.Right);
        Assert.Equal(2, _vm.Slots.Count);

        await _vm.ClosePaneCommand.ExecuteAsync(_vm.Slots.First(s => s.Address == "t1"));

        Assert.Single(_vm.Slots);
        Assert.Empty(_actions.Ended);                    // ADR-0009: closing detaches, nothing more
        Assert.NotNull(_terminals.Find("t1"));
    }

    [Fact]
    public async Task One_pane_at_a_time_shows_the_focused_pane_whole_and_leaves_the_split_alone()
    {
        await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");
        await _vm.SplitFocusedAsync(SplitSide.Right);
        var document = _store.Document;

        _vm.OnePane = true;

        Assert.True(_vm.ShowsPaneSwitcher);
        var shown = Assert.Single(_vm.Slots, s => s.IsShown);
        Assert.Equal(new UnitRect(0, 0, 1, 1), shown.ShownRect);
        Assert.All(_vm.Slots, s => Assert.False(s.IsSplit || s.ShowsHeader)); // the switcher names it; no focus accent
        // A split focuses its new pane, on the right: the second as read.
        Assert.EndsWith(Fili.Peguwire.Localization.Texts.Fmt(Fili.Peguwire.Localization.Texts.Tr.Main_PaneOf, 2, 2), _vm.PaneSwitcherText);

        var first = shown.Index;
        _vm.NextPaneCommand.Execute(null);
        Assert.NotEqual(first, Assert.Single(_vm.Slots, s => s.IsShown).Index);
        _vm.NextPaneCommand.Execute(null);                            // wraps round
        Assert.Equal(first, Assert.Single(_vm.Slots, s => s.IsShown).Index);

        Assert.Same(document, _store.Document);                      // the shared layout was never edited

        _vm.OnePane = false;
        Assert.All(_vm.Slots, s => Assert.True(s.IsShown && s.IsSplit && s.ShowsHeader));
        Assert.False(_vm.ShowsPaneSwitcher);
    }

    [Fact]
    public void A_lone_pane_says_which_terminal_it_shows()
    {
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });

        _vm.SelectedNode = Row("t1");

        var slot = Assert.Single(_vm.Slots);
        Assert.True(slot.ShowsHeader);   // name, address and state above it, as in a split
        Assert.False(slot.ShowsFocus);   // but no focus border: there is nothing else to focus
    }

    [Fact]
    public async Task A_terminal_dropped_on_the_sidebar_goes_where_it_lands_and_back()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var (a, b) = (_store.Document.Workspaces[0].Id, _store.Document.Workspaces[1].Id);
        Terminal In(string address, string? workspace) => T(address) with
        {
            Labels = workspace is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspace },
        };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = In("t1", a), ["t2"] = In("t2", null), ["t3"] = In("t3", b), ["t4"] = In("t4", "w-gone"),
        });
        var groupA = new WorkspaceGroupViewModel(a);
        var groupB = new WorkspaceGroupViewModel(b);

        // Where it lands: no row or a terminal in no workspace is none; a workspace or a terminal in it is that one.
        Assert.Equal("", _vm.SidebarDropTarget("t1", null));
        Assert.Equal("", _vm.SidebarDropTarget("t1", Row("t2")));
        Assert.Equal("", _vm.SidebarDropTarget("t1", Row("t4")));   // a workspace that is gone counts as none
        Assert.Equal(b, _vm.SidebarDropTarget("t1", groupB));
        Assert.Equal(b, _vm.SidebarDropTarget("t1", Row("t3")));
        Assert.Equal(a, _vm.SidebarDropTarget("t2", groupA));      // back in: the way the owner could not go
        // Where it already is changes nothing.
        Assert.Null(_vm.SidebarDropTarget("t1", groupA));
        Assert.Null(_vm.SidebarDropTarget("t2", null));
        Assert.Null(_vm.SidebarDropTarget("t2", Row("t4")));
        Assert.Null(_vm.SidebarDropTarget("t1", new WorkspaceGroupViewModel("w-gone")));
        Assert.Null(_vm.SidebarDropTarget("gone", null));

        await _vm.DropOnSidebarAsync("t1", null);
        await _vm.DropOnSidebarAsync("t2", groupA);
        await _vm.DropOnSidebarAsync("t2", null);                  // where it is: nothing sent

        Assert.Equal([("t1", ""), ("t2", a)], _actions.Labelled.Select(l => (l.Address, l.Labels[WorkspaceDocument.WorkspaceLabel])));
        Assert.Empty(_actions.Ended);
    }

    [Fact]
    public async Task A_workspace_split_holds_only_its_own_terminals()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var a = _store.Document.Workspaces[0].Id;
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = a };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1") with { Labels = member }, ["t2"] = T("t2"), ["t3"] = T("t3"),
        });
        (string, string)[] Sent() => [.. _actions.Labelled.Select(l => (l.Address, l.Labels[WorkspaceDocument.WorkspaceLabel]))];
        string?[] Panes() => _store.Document.Workspaces[0].Tabs[0].Panes.ToArray();

        // A member opened sends nothing.
        _vm.SelectedNode = Row("t1");
        Assert.Empty(_actions.Labelled);

        // A terminal in no workspace dropped on one of its panes joins it (opened, it shows on its own).
        await _vm.SplitFocusedAsync(SplitSide.Right);
        var empty = _vm.Slots.Single(s => s.IsEmpty).Index;
        await _vm.DropAsync("t2", empty, null, null);
        Assert.Contains("t2", Panes());
        Assert.Equal([("t2", a)], Sent());

        // Out of the workspace: its pane empties there, and the program runs on.
        Assert.Contains("t1", Panes());
        await _vm.MoveToWorkspaceAsync(Row("t1"), null);
        Assert.DoesNotContain("t1", Panes());
        Assert.Equal(("t1", ""), Sent()[^1]);
        Assert.Empty(_actions.Ended);

        // Started in no workspace: it goes into no split.
        var before = _store.Document;
        _actions.Starts = "t9";
        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(new TerminalRunOptions(), null)));
        Assert.Same(before, _store.Document);
    }

    [Fact]
    public async Task An_ended_terminal_starts_again_in_its_place_and_the_old_one_is_removed()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var a = _store.Document.Workspaces[0].Id;
        var labels = new Dictionary<string, string>
        {
            [WorkspaceDocument.WorkspaceLabel] = a, [TerminalDisplayRules.PinnedLabel] = "1", [TerminalDisplayRules.SeenLabel] = "4",
        };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", state: TerminalStates.Finished) with
            {
                Name = "build", Argv = ["pwsh", "-NoLogo"], Cwd = @"D:\work", Labels = labels, Keep = true, Reason = "host_shutdown",
            },
        });
        _vm.SelectedNode = Row("t1");
        await _vm.RenameTerminalAsync(Row("t1"), "Nightly build");
        Assert.Equal("t1", _store.Document.Workspaces[0].Tabs[0].Panes[0]);

        _actions.Starts = "t9";
        await _vm.StartAgainAsync(Row("t1"));

        // Its command, folder, name, labels but the read mark, and keep.
        var run = Assert.Single(_actions.Runs);
        Assert.Equal(["pwsh", "-NoLogo"], run.Argv);
        Assert.Equal(@"D:\work", run.Cwd);
        Assert.Equal("build", run.Name);
        Assert.Equal(a, run.Labels![WorkspaceDocument.WorkspaceLabel]);
        Assert.Equal("1", run.Labels[TerminalDisplayRules.PinnedLabel]);
        Assert.False(run.Labels.ContainsKey(TerminalDisplayRules.SeenLabel));
        Assert.True(run.Keep);
        Assert.Null(run.On);

        // In its pane, with its name; the ended one's record is removed (nothing killed) and forgotten.
        Assert.Equal("t9", _store.Document.Workspaces[0].Tabs[0].Panes[0]);
        Assert.Equal("Nightly build", _store.Document.Names["t9"]);
        Assert.Equal(["t1"], _actions.Removed);
        Assert.Equal(["t1"], _actions.Ended); // the fake records a removal there too: no kill besides it
        Assert.False(_store.Document.Names.ContainsKey("t1"));

        // A start that fails leaves the ended one listed.
        _actions.Removed.Clear();
        _actions.Starts = null;
        _terminals.Sync(new Dictionary<string, Terminal> { ["t2"] = T("t2", state: TerminalStates.Finished) });
        await _vm.StartAgainAsync(Row("t2"));
        Assert.Empty(_actions.Removed);
        _actions.Runs.Clear();

        // A live one is not started again.
        _actions.Runs.Clear();
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1"), });
        await _vm.StartAgainAsync(Row("t1"));
        Assert.Empty(_actions.Runs);
    }

    Dictionary<string, Terminal> Rebooted() => new()
    {
        ["t1"] = T("t1", state: TerminalStates.Finished) with { Name = "api", Argv = ["pwsh"], Reason = "stopped_by_restart" },
        ["t2"] = T("t2", state: TerminalStates.Finished) with { Name = "web", Argv = ["pwsh"], Reason = "host_shutdown" },
        // Its agent reported, but no session was recorded: it cannot resume.
        ["t3"] = T("t3", state: TerminalStates.Finished) with { Name = "docs", Reason = "stopped_by_restart", Reported = true },
        ["t4"] = T("t4", state: TerminalStates.Finished) with { Name = "quit", Argv = ["pwsh"], Reason = "exited" },
    };

    [Fact]
    public async Task After_a_restart_one_offer_starts_again_each_terminal_it_ended_that_can_resume()
    {
        _terminals.Sync(Rebooted());
        Assert.True(_vm.Rebooted.IsOpen);
        Assert.Equal(Fmt(Tr.Rebooted_Notice, 3), _vm.Rebooted.Text);

        Question? asked = null;
        _view.Confirm = q => { asked = q; return Task.FromResult(true); };
        _actions.Starts = "t9";
        await _vm.Rebooted.ReviewCommand.ExecuteAsync(null);

        // The confirmation names each, and says why one cannot resume; only the two that can start, each
        // ended record going once its new one runs; the one a program quit is not among them.
        Assert.Equal(Fmt(Tr.Rebooted_Title, 2), asked!.Title);
        Assert.Contains(Fmt(Tr.Notice_NotResumable, Row("t3").Title), asked.Body);
        Assert.Contains("• " + Row("t1").Title, asked.Body);
        Assert.DoesNotContain(Row("t4").Title, asked.Body);
        Assert.Equal(["t1", "t2"], _actions.Removed);
        Assert.False(_vm.Notices.HasNotice && _vm.Notices.NoticeIsError); // the one that cannot resume was already said, not an error now
        Assert.False(_vm.Rebooted.IsOpen);

        // Offered once: listed again, it is not offered again.
        _terminals.Sync(Rebooted());
        Assert.False(_vm.Rebooted.IsOpen);
    }

    [Fact]
    public void Another_computers_restart_is_said_with_its_name()
    {
        _terminals.Sync(Rebooted());
        var machine = _vm.Computers.Primary;
        var elsewhere = new RebootedOffer(_ => Task.CompletedTask, _ => false);
        elsewhere.Seen(machine);
        Assert.Equal(Fmt(Tr.Rebooted_NoticeOn, 3, machine.Name), elsewhere.Text);
    }

    [Fact]
    public async Task One_terminal_ended_by_a_restart_or_a_no_starts_nothing()
    {
        var one = Rebooted();
        one.Remove("t2");
        one.Remove("t3");
        _terminals.Sync(one);
        Assert.False(_vm.Rebooted.IsOpen); // its own row's Start again is enough

        _terminals.Sync(Rebooted());
        Assert.True(_vm.Rebooted.IsOpen);
        _view.Confirm = _ => Task.FromResult(false);
        await _vm.Rebooted.ReviewCommand.ExecuteAsync(null);
        Assert.Empty(_actions.Runs);
        Assert.Empty(_actions.Removed);
    }

    [Fact]
    public async Task An_ended_terminal_shown_on_its_own_is_replaced_there_by_the_one_started_again()
    {
        // t2 in no workspace, ended, shown on its own (no layout holds it).
        _terminals.Sync(new Dictionary<string, Terminal> { ["t2"] = T("t2", state: TerminalStates.Finished) });
        _vm.SelectedNode = Row("t2");
        Assert.True(_vm.IsLoose);

        _actions.Starts = "t9";
        await _vm.StartAgainAsync(Row("t2"));

        // On screen at once, before the list has heard of it; the ended one is gone.
        Assert.True(_vm.IsLoose);
        Assert.Equal("t9", Assert.Single(_vm.Slots).Ref);
        Assert.Equal(["t2"], _actions.Removed);
    }

    /// <summary>An agent that is t4's own program, between turns, reporting, shown in its workspace's one pane.</summary>
    async Task<TerminalItemViewModel> FreshReady(string program)
    {
        var w = await InWorkspace("t4");
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t4"] = AgentReportTests.WithReport(T("t4", status: "done") with
            {
                Argv = [program], Cwd = "C:/src/app",
                Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = w },
            }, AgentReportTests.Full),
        });
        _vm.SelectedNode = Row("t4");
        Assert.Equal("t4", _store.Document.Workspaces[0].Tabs[0].Panes[0]);
        return Row("t4");
    }

    [Fact]
    public async Task A_fresh_start_takes_the_old_terminals_pane_and_ends_it_once_the_fresh_agent_has_the_handoff()
    {
        var old = await FreshReady("claude");
        (_actions.FileThere, _actions.Starts) = (true, "t9");

        await _vm.StartFreshConfirmedAsync(old, _vm.PlanStartFresh(old, DateTimeOffset.Now)!);

        Assert.Equal("t9", _store.Document.Workspaces[0].Tabs[0].Panes[0]);
        Assert.Equal(["t4"], _actions.Ended); // ended (the person confirmed it), and kept listed: not removed
        Assert.Empty(_actions.Removed);
    }

    [Fact]
    public async Task A_fresh_agent_that_did_not_come_up_takes_the_pane_but_the_old_one_keeps_running()
    {
        var old = await FreshReady("aider"); // no first prompt: the read request waits for it to come up
        (_actions.FileThere, _actions.Starts, _actions.ComesUp) = (true, "t9", null);

        await _vm.StartFreshConfirmedAsync(old, _vm.PlanStartFresh(old, DateTimeOffset.Now)!);

        Assert.Equal("t9", _store.Document.Workspaces[0].Tabs[0].Panes[0]); // where the person must look
        Assert.Empty(_actions.Ended);
    }

    [Fact]
    public async Task A_handoff_not_written_starts_nothing_moves_nothing_and_ends_nothing()
    {
        var old = await FreshReady("claude");
        (_actions.FileThere, _actions.Starts) = (false, "t9");

        await _vm.StartFreshConfirmedAsync(old, _vm.PlanStartFresh(old, DateTimeOffset.Now)!);

        Assert.Empty(_actions.Runs);
        Assert.Equal("t4", _store.Document.Workspaces[0].Tabs[0].Panes[0]);
        Assert.Empty(_actions.Ended);
    }

    static Terminal Agent(string address, string state, ForegroundProcess? foreground, string app = "claude") =>
        T(address) with { Pid = 100, Argv = [@"C:\Program Files\PowerShell\7\pwsh.exe", "-NoExit"], Cwd = @"C:\Users\me",
            Status = new TerminalStatus { State = state, App = app }, Reported = true, Foreground = foreground };

    static ForegroundProcess Claude => new() { Pid = 200, Name = "claude.exe", Argv = [@"C:\Users\me\.local\bin\claude.exe", "--continue"], Cwd = @"D:\work" };

    [Fact]
    public void An_agent_is_recognised_by_its_name_or_its_script_and_nothing_else_is()
    {
        Assert.Equal(Claude.Argv, AgentPrograms.Of(Agent("t1", "working", Claude))!.Argv);
        Assert.Equal(@"D:\work", AgentPrograms.Of(Agent("t1", "working", Claude))!.Cwd);
        // Run by an interpreter, its script names the app; an app that says more of its name still matches.
        var node = new ForegroundProcess { Pid = 201, Name = "node.exe", Argv = ["node", @"C:\npm\node_modules\@anthropic-ai\claude-code\cli.js"] };
        Assert.NotNull(AgentPrograms.Of(Agent("t1", "working", node)));
        Assert.NotNull(AgentPrograms.Of(Agent("t1", "working", Claude, app: "claude-code")));
        // Something the agent runs for itself, the shell itself, an ended terminal, a report without an app: nothing.
        Assert.Null(AgentPrograms.Of(Agent("t1", "working", new ForegroundProcess { Pid = 202, Name = "npm.cmd", Argv = ["npm", "test"] })));
        // On Windows the core names the shell whatever runs in it: the reporting app is the command, in the
        // shell's folder of the moment; a name that is no command gives nothing.
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe", "-NoExit"], Cwd = @"D:\repo" };
        var windows = AgentPrograms.Of(Agent("t1", "working", shell))!;
        Assert.Equal(["claude"], windows.Argv);
        Assert.Equal(@"D:\repo", windows.Cwd);
        Assert.Null(AgentPrograms.Of(Agent("t1", "working", shell, app: "Claude Code")));
        Assert.Null(AgentPrograms.Of(Agent("t1", "working", Claude) with { State = TerminalStates.Finished }));
        Assert.Null(AgentPrograms.Of(Agent("t1", "working", Claude) with { Status = new TerminalStatus { State = "working" } }));
    }

    sealed class Running(params LocalProcess[] under) : ILocalProcesses
    {
        public (int Pid, string Name)? Asked;

        /// <summary>What <see cref="Under"/> answers from now on.</summary>
        public LocalProcess[] Now { get; set; } = under;

        public IReadOnlyList<LocalProcess> Under(int pid, string name)
        {
            Asked = (pid, name);
            return Now;
        }

        /// <summary>The conversation each Claude's session file names, by process number.</summary>
        public Dictionary<int, string> Conversations { get; } = [];

        public string? ClaudeConversation(LocalProcess agent) => Conversations.GetValueOrDefault(agent.Pid);
    }

    [Fact]
    public void A_claude_session_file_names_the_conversation_only_for_its_own_process()
    {
        var at = DateTimeOffset.FromFileTime(134403716803640392);
        var claude = new LocalProcess("claude.exe", ["claude.exe"], @"D:\repo", at, Pid: 23396);
        const string id = "cba30285-391a-4d1c-9c09-de897fadcf48";
        static string File(int pid, string start, string session) =>
            $$"""{"pid":{{pid}},"sessionId":"{{session}}","cwd":"D:\\repo","startedAt":1795898080724,"procStart":"{{start}}","kind":"interactive"}""";

        Assert.Equal(id, ClaudeSessions.FromSessionFile(File(23396, "134403716803640392", id), claude));
        // Another process's number, an earlier process with the same number, no id, no JSON: nothing.
        Assert.Null(ClaudeSessions.FromSessionFile(File(23397, "134403716803640392", id), claude));
        Assert.Null(ClaudeSessions.FromSessionFile(File(23396, "134403716803640391", id), claude));
        Assert.Null(ClaudeSessions.FromSessionFile(File(23396, "134403716803640392", "not-an-id"), claude));
        Assert.Null(ClaudeSessions.FromSessionFile("{", claude));
        Assert.Null(ClaudeSessions.FromSessionFile(File(23396, "134403716803640392", id), claude with { Started = null }));

        // Its folder: the Claude's own CLAUDE_CONFIG_DIR, else .claude at home.
        Assert.Equal(Path.Combine(@"H:\claude", "sessions", "23396.json"),
            ClaudeSessions.SessionFile(claude with { Environment = new Dictionary<string, string> { ["CLAUDE_CONFIG_DIR"] = @"H:\claude" } }, @"C:\Users\me"));
        Assert.Equal(Path.Combine(@"C:\Users\me", ".claude", "sessions", "23396.json"), ClaudeSessions.SessionFile(claude, @"C:\Users\me"));
    }

    [Fact]
    public void A_claudes_session_file_comes_before_what_it_started()
    {
        const string inFile = "cba30285-391a-4d1c-9c09-de897fadcf48", inChild = "0e7a4c1e-58f1-4d2b-9c33-6a1f0d2b7e10";
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe"], Cwd = @"D:\repo" };
        var at = DateTimeOffset.Parse("2026-11-28T10:00:00Z");
        var claude = new LocalProcess("claude.exe", ["claude.exe"], @"D:\repo", at, Pid: 200, Parent: 100);
        var child = new LocalProcess("bash.exe", ["bash"], @"D:\repo", at.AddMinutes(1),
            new Dictionary<string, string> { ["CLAUDE_CODE_SESSION_ID"] = inChild }, Pid: 201, Parent: 200);

        // Idle, nothing started: the file alone says.
        var idle = new Running(claude);
        idle.Conversations[200] = inFile;
        Assert.Equal(["claude.exe", "--resume", inFile], AgentPrograms.Of(Agent("t1", "done", shell), idle)!.Argv);
        // Both: the file.
        var both = new Running(claude, child);
        both.Conversations[200] = inFile;
        Assert.Equal(["claude.exe", "--resume", inFile], AgentPrograms.Of(Agent("t1", "done", shell), both)!.Argv);
        // No file: what it started, as before.
        Assert.Equal(["claude.exe", "--resume", inChild], AgentPrograms.Of(Agent("t1", "done", shell), new Running(claude, child))!.Argv);
    }

    [Fact]
    public async Task An_idle_claude_on_this_computer_is_looked_at_again_without_a_fresh_report()
    {
        const string id = "cba30285-391a-4d1c-9c09-de897fadcf48";
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe"], Cwd = @"D:\repo" };
        var claude = new LocalProcess("claude.exe", ["claude.exe"], @"D:\repo", DateTimeOffset.Parse("2026-11-28T10:00:00Z"), Pid: 200, Parent: 100);
        _running.Now = [claude];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "idle", shell) });
        await Task.Yield();
        Assert.Equal(["claude.exe"], _store.Document.Programs!["t1"].Argv); // its conversation not known yet

        // Its file appears; it reports nothing new. Not due yet: nothing changes.
        _running.Conversations[200] = id;
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "idle", shell), ["t2"] = T("t2") });
        await Task.Yield();
        Assert.Equal(["claude.exe"], _store.Document.Programs!["t1"].Argv);

        // Due: looked at again, its conversation recorded.
        _vm.RecheckEvery = TimeSpan.Zero;
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "idle", shell), ["t2"] = T("t2"), ["t3"] = T("t3") });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", id], _store.Document.Programs!["t1"].Argv);

        // It quit; the shell runs something else under its last report: not taken for it, nothing written.
        _running.Now = [new LocalProcess("git.exe", ["git", "log"], @"D:\repo", Pid: 300, Parent: 100)];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "idle", shell), ["t2"] = T("t2") });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", id], _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public void On_this_computer_the_agent_under_the_shell_says_what_runs_and_where()
    {
        // cd D:\repo\app; claude --continue: the shell's folder is still D:\repo, Claude's is the app's.
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe", "-NoExit"], Cwd = @"D:\repo" };
        var claude = new LocalProcess("claude.exe", [@"C:\Users\me\.local\bin\claude.exe", "--continue"], @"D:\repo\app");
        var running = new Running(new LocalProcess("git.exe", ["git", "status"], @"D:\repo\app"), claude);

        var found = AgentPrograms.Of(Agent("t1", "working", shell), running)!;

        Assert.Equal(claude.Argv, found.Argv);
        Assert.Equal(@"D:\repo\app", found.Cwd);
        Assert.Equal((100, "pwsh.exe"), running.Asked);
        // Through a shim, the script names it (cmd /c claude.cmd, then node …\claude-code\cli.js): the nearest.
        var shim = new LocalProcess("cmd.exe", ["cmd.exe", "/d", "/c", @"C:\npm\claude.cmd"], @"D:\repo\app");
        var node = new LocalProcess("node.exe", ["node", @"C:\npm\node_modules\@anthropic-ai\claude-code\cli.js"], @"D:\repo\app");
        Assert.Equal(shim.Argv, AgentPrograms.Of(Agent("t1", "working", shell), new Running(shim, node))!.Argv);
        // Nothing of it under the shell: the app's name, in the shell's folder.
        var fallback = AgentPrograms.Of(Agent("t1", "working", shell), new Running(new LocalProcess("git.exe", ["git"], @"D:\x")))!;
        Assert.Equal(["claude"], fallback.Argv);
        Assert.Equal(@"D:\repo", fallback.Cwd);
    }

    [Fact]
    public void A_claude_is_recorded_resuming_the_conversation_it_is_in()
    {
        // claude --resume, a conversation picked from its list: the id is only in the environment of what it starts.
        const string first = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885", now = "0e7a4c1e-58f1-4d2b-9c33-6a1f0d2b7e10";
        static Dictionary<string, string> In(string id) => new() { ["CLAUDE_CODE_SESSION_ID"] = id };
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe"], Cwd = @"D:\repo" };
        var at = DateTimeOffset.Parse("2026-11-20T10:00:00Z");
        // Claude's own environment is what it inherited: here another conversation's, from the Claude that started the core.
        var claude = new LocalProcess("claude.exe", [@"C:\bin\claude.exe", "--resume", "--model", "opus"], @"D:\repo", at, In(first), Pid: 200, Parent: 100);
        var child = new LocalProcess("bash.exe", ["bash"], @"D:\repo", at.AddMinutes(1), In(first), Pid: 201, Parent: 200);
        // A shell it started later, after /resume moved it to another conversation: the newest says.
        var later = new LocalProcess("bash.exe", ["bash"], @"D:\repo", at.AddMinutes(5), In(now), Pid: 202, Parent: 200);
        var grandchild = new LocalProcess("git.exe", ["git"], @"D:\repo", at.AddMinutes(6), In(now), Pid: 203, Parent: 202);

        var found = AgentPrograms.Of(Agent("t1", "working", shell), new Running(claude, child, later, grandchild), out var started)!;

        Assert.Equal([@"C:\bin\claude.exe", "--model", "opus", "--resume", now], found.Argv);
        Assert.Equal(at, started);
        Assert.Equal([@"C:\bin\claude.exe", "--resume", first], AgentPrograms.Of(Agent("t1", "working", shell), new Running(claude with { Argv = [@"C:\bin\claude.exe", "-c"] }, child))!.Argv);
        // A new Claude that has started nothing yet: its inherited id says nothing, the command is as typed.
        Assert.Equal(["claude.exe"], AgentPrograms.Of(Agent("t1", "working", shell), new Running(claude with { Argv = ["claude.exe"] }))!.Argv);
        // Something beside Claude (not started by it) does not speak for it either.
        var beside = new LocalProcess("node.exe", ["node", "x.js"], @"D:\repo", at.AddMinutes(9), In(now), Pid: 300, Parent: 100);
        Assert.Equal(["claude.exe"], AgentPrograms.Of(Agent("t1", "working", shell), new Running(claude with { Argv = ["claude.exe"] }, beside))!.Argv);
        // Without an id the command is as it was.
        Assert.Equal(claude.Argv, AgentPrograms.Of(Agent("t1", "working", shell), new Running(claude, child with { Environment = null }))!.Argv);
    }

    [Theory]
    [InlineData("claude|--resume|old-words", "claude|--resume|ID")]
    [InlineData("claude|-r|--verbose", "claude|--verbose|--resume|ID")]
    [InlineData("claude|--session-id|x|--continue|-p", "claude|-p|--resume|ID")]
    [InlineData("claude|--resume=x", "claude|--resume|ID")]
    [InlineData(@"C:\bin\copilot.exe|-i|do X|--model|gpt", @"C:\bin\copilot.exe|--model|gpt|--resume|ID")]
    [InlineData("copilot|--interactive=do X|--continue", "copilot|--resume|ID")]
    public void Resuming_replaces_whatever_chose_the_conversation(string argv, string expected) =>
        Assert.Equal(expected.Split('|').Select(a => a == "ID" ? AgentSessionsTests.Guid1 : a), AgentSessions.Resuming(argv.Split('|'), AgentSessionsTests.Guid1));

    [Fact]
    public async Task A_new_terminal_at_a_gone_terminals_address_is_recorded_though_it_reports_the_same()
    {
        // A core reuses addresses: what was kept about the terminal that left must go with it, or the new one's
        // first report looks like the old one's last and what it runs is never recorded.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", Claude) });
        await Task.Yield();
        Assert.Equal(Claude.Argv, _store.Document.Programs!["t1"].Argv);

        _terminals.Sync(new Dictionary<string, Terminal>());
        await Task.Yield();
        var other = Claude with { Argv = ["claude", "--model", "haiku"] };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", other) });
        await Task.Yield();
        Assert.Equal(other.Argv, _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public async Task Nothing_is_kept_about_terminals_once_they_are_gone()
    {
        // Each of what is kept per terminal (its report, conversation, last look, the Claude seen in it) filled,
        // then the terminals leave: a window open for days must not grow with every terminal it ever saw.
        const string id = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885";
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe"], Cwd = @"D:\repo" };
        var claude = new LocalProcess("claude.exe", ["claude.exe"], @"D:\repo", DateTimeOffset.Parse("2026-11-21T10:00:00Z"),
            new Dictionary<string, string> { ["CLAUDE_CODE_SESSION_ID"] = id }, Pid: 200, Parent: 100);
        _running.Now = [claude];
        _running.Conversations[200] = id;
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", shell), ["t2"] = Agent("t2", "working", Claude) });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", id], _store.Document.Programs!["t1"].Argv);
        Assert.True(_vm.ProgramsKept >= 6, $"kept {_vm.ProgramsKept}");

        _terminals.Sync(new Dictionary<string, Terminal> { ["t2"] = Agent("t2", "done", Claude) });
        await Task.Yield();
        Assert.True(_vm.ProgramsKept is > 0 and < 6, $"kept {_vm.ProgramsKept}");
        _terminals.Sync(new Dictionary<string, Terminal>());
        await Task.Yield();
        Assert.Equal(0, _vm.ProgramsKept);
    }

    [Fact]
    public async Task A_claude_whose_conversation_is_not_seen_keeps_the_one_seen_before()
    {
        const string id = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885";
        var claude = Claude with { Argv = [@"C:\Users\me\.local\bin\claude.exe", "--resume", id] };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", claude) });
        await Task.Yield();
        Assert.Equal(claude.Argv, _store.Document.Programs!["t1"].Argv);

        // Its next report names none (no process carried it this time): the id stays.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "done", Claude with { Argv = [@"C:\Users\me\.local\bin\claude.exe", "--resume"] }) });
        await Task.Yield();
        Assert.Equal(claude.Argv, _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public async Task A_new_claude_in_the_same_terminal_does_not_take_the_last_ones_conversation()
    {
        const string old = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885", mine = "0e7a4c1e-58f1-4d2b-9c33-6a1f0d2b7e10";
        static Dictionary<string, string> In(string id) => new() { ["CLAUDE_CODE_SESSION_ID"] = id };
        var shell = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe"], Cwd = @"D:\repo" };
        var at = DateTimeOffset.Parse("2026-11-21T10:00:00Z");
        // A Claude whose conversation its shell shows: recorded resuming it.
        var first = new LocalProcess("claude.exe", ["claude.exe"], @"D:\repo", at, In(old), Pid: 200, Parent: 100);
        _running.Now = [first, new LocalProcess("bash.exe", ["bash"], @"D:\repo", at.AddMinutes(1), In(old), Pid: 201, Parent: 200)];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", shell) });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", old], _store.Document.Programs!["t1"].Argv);

        // The same Claude with nothing under it for now: it keeps it.
        _running.Now = [first];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "done", shell) });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", old], _store.Document.Programs!["t1"].Argv);

        // It quit; a new one, carrying the old id it inherited, started nothing yet: a new conversation, as typed.
        var second = first with { Started = at.AddHours(1), Pid = 300 };
        _running.Now = [second];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", shell) });
        await Task.Yield();
        Assert.Equal(["claude.exe"], _store.Document.Programs!["t1"].Argv);

        // Once it runs something, its own.
        _running.Now = [second, new LocalProcess("bash.exe", ["bash"], @"D:\repo", at.AddHours(2), In(mine), Pid: 301, Parent: 300)];
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "done", shell) });
        await Task.Yield();
        Assert.Equal(["claude.exe", "--resume", mine], _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public async Task A_claude_is_recorded_resuming_the_conversation_its_hooks_report_and_a_new_one_records_again()
    {
        const string first = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885", cleared = "0e7a4c1e-58f1-4d2b-9c33-6a1f0d2b7e10";
        static Terminal Reporting(string state, string session) =>
            AgentReportTests.WithReport(Agent("t1", state, Claude), $$"""{"v":1,"agent":"claude","session":"{{session}}"}""");

        // No processes read (another computer's Claude): the conversation is the one it reported.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Reporting("done", first) });
        await Task.Yield();
        Assert.Equal([@"C:\Users\me\.local\bin\claude.exe", "--resume", first], _store.Document.Programs!["t1"].Argv);

        // /clear: a new conversation, the state unchanged: recorded again.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Reporting("done", cleared) });
        await Task.Yield();
        Assert.Equal([@"C:\Users\me\.local\bin\claude.exe", "--resume", cleared], _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public async Task A_copilot_is_recorded_resuming_the_session_its_hooks_report()
    {
        const string session = "0d76938b-0fdb-49d1-8738-951ea1092400";
        var copilot = Claude with { Name = "copilot.exe", Argv = [@"C:\Users\me\AppData\Local\copilot.exe", "-i", "do X"] };
        var reported = AgentReportTests.WithReport(Agent("t1", "done", copilot, app: "copilot"),$$"""{"v":1,"agent":"copilot","session":"{{session}}"}""");

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = reported });
        await Task.Yield();

        Assert.Equal([@"C:\Users\me\AppData\Local\copilot.exe", "--resume", session], _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public void A_gemini_session_counts_only_once_a_model_has_answered_in_it()
    {
        const string session = "06a6dd2c-bc1f-44a4-b675-bf7c64e82295";
        // Started, or its first turn failed: Gemini has not saved it, so --resume would fail (seen live).
        Assert.Null(AgentPrograms.ReportedConversation(new AgentReport { Agent = "gemini", Session = session, Turns = 1 }));
        Assert.Equal(session, AgentPrograms.ReportedConversation(new AgentReport { Agent = "gemini", Session = session, Model = "gemini-3.8-flash" }));
        Assert.Equal(session, AgentPrograms.ReportedConversation(new AgentReport { Agent = "gemini", Session = session, ContextUsed = 10964 }));
        // Other agents save a session as it starts.
        Assert.Equal(session, AgentPrograms.ReportedConversation(new AgentReport { Agent = "codex", Session = session }));
    }

    [Fact]
    public async Task A_session_reported_since_replaces_the_one_its_command_line_resumed()
    {
        const string resumed = "b6fe5ed3-baf1-4383-9906-9a7bb3c14885", cleared = "0e7a4c1e-58f1-4d2b-9c33-6a1f0d2b7e10";
        // Started again resuming one session, then /clear: the command line still names the first.
        var started = Claude with { Argv = [@"C:\Users\me\.local\bin\claude.exe", "--resume", resumed] };
        var reported = AgentReportTests.WithReport(Agent("t1", "done", started), $$"""{"v":1,"agent":"claude","session":"{{cleared}}"}""");

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = reported });
        await Task.Yield();

        Assert.Equal([@"C:\Users\me\.local\bin\claude.exe", "--resume", cleared], _store.Document.Programs!["t1"].Argv);
    }

    [Theory]
    [InlineData("claude", "not-an-id")] // only what --resume takes
    [InlineData("gemini", "b6fe5ed3-baf1-4383-9906-9a7bb3c14885")] // an agent whose --resume is not known to take it
    [InlineData("copilot", "b6fe5ed3-baf1-4383-9906-9a7bb3c14885")] // another agent's session, not the program's
    public async Task Only_a_resumable_conversation_id_is_taken_from_a_report(string agent, string session)
    {
        var reported = AgentReportTests.WithReport(Agent("t1", "done", Claude), $$"""{"v":1,"agent":"{{agent}}","session":"{{session}}"}""");

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = reported });
        await Task.Yield();

        Assert.Equal(Claude.Argv, _store.Document.Programs!["t1"].Argv);
    }

    [Fact]
    public async Task A_command_that_cannot_be_typed_safely_starts_nothing_and_says_why()
    {
        // The recorded program comes from the layout document, which any client of the core can write.
        await _store.UpdateAsync(d => d.WithProgram("t1", new TerminalProgram { Argv = ["claude", "x\" & calc & \""], Cwd = @"D:\work" }));
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", state: TerminalStates.Finished) with { Reported = true, Argv = [@"C:\Windows\System32\cmd.exe"] },
        });
        _actions.Starts = "t9";

        await _vm.StartAgainAsync(Row("t1"));

        Assert.Empty(_actions.Runs);
        Assert.Empty(_actions.Sent);
        Assert.True(_vm.Notices.HasNotice);
        Assert.NotNull(Row("t1")); // the ended one stays
    }

    [Fact]
    public async Task A_shell_started_as_administrator_has_sudo_typed_into_it_once_it_is_known()
    {
        // Started as administrator: nothing is typed before the list says which shell it is.
        _actions.Starts = "t9";
        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(new TerminalRunOptions(), null, AsAdministrator: true)));
        Assert.Empty(_actions.Sent);

        _terminals.Sync(new Dictionary<string, Terminal> { ["t9"] = T("t9") with { Argv = [@"C:\Program Files\PowerShell\7\pwsh.exe", "-NoExit"] } });
        for (var i = 0; i < 20 && _actions.Sent.Count == 0; i++)
            await Task.Delay(10);
        Assert.Equal([("t9", "sudo pwsh")], _actions.Sent);
    }

    [Fact]
    public void Each_shell_becomes_an_administrators_its_own_way()
    {
        Assert.Equal("sudo pwsh", NewTerminalFlow.AdministratorLine(@"C:\Program Files\PowerShell\7\pwsh.exe"));
        Assert.Equal("sudo powershell", NewTerminalFlow.AdministratorLine(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"));
        Assert.Equal("sudo cmd", NewTerminalFlow.AdministratorLine("cmd.exe"));
        Assert.Equal("sudo -s", NewTerminalFlow.AdministratorLine("/bin/bash"));
        Assert.Equal("sudo -s", NewTerminalFlow.AdministratorLine("zsh"));

        // Only the shell: a template or a command starts as the core says.
        var dialog = new NewTerminal.NewTerminalViewModel([], _ => Task.FromResult<string?>(null)) { AsAdministrator = true };
        Assert.True(dialog.Build()!.AsAdministrator);
        dialog.IsCommand = true;
        dialog.CommandLine = "top";
        Assert.False(dialog.CanBeAdministrator);
        Assert.False(dialog.Build()!.AsAdministrator);
    }

    [Fact]
    public async Task What_an_agent_ran_is_remembered_and_started_again_in_its_shell()
    {
        // Claude reports while it runs: what runs is noted in the layout.
        var claude = Claude with { Argv = [@"C:\Users\me\.local\bin\claude.exe", "--resume", "0f8e5a8c-3b1d-4c55-9f0e-2a6d7c1b9e44"] };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", claude) });
        await Task.Yield();
        var noted = Assert.Single(_store.Document.Programs!);
        Assert.Equal(("t1", @"D:\work"), (noted.Key, noted.Value.Cwd));
        Assert.Equal(claude.Argv, noted.Value.Argv);

        // It quits; the shell runs something else under the last report it left: not taken for the agent.
        var cat = new ForegroundProcess { Pid = 300, Name = "cat", Argv = ["cat", "claude.md"] };
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", cat) });
        await Task.Yield();
        Assert.Equal(claude.Argv, _store.Document.Programs!["t1"].Argv);

        // A reboot ends it. Started again: its shell, where Claude ran, with Claude typed into it.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Agent("t1", "working", null) with { State = TerminalStates.Finished } });
        _actions.Starts = "t9";
        await _vm.StartAgainAsync(Row("t1"));

        var run = Assert.Single(_actions.Runs);
        Assert.Equal([@"C:\Program Files\PowerShell\7\pwsh.exe", "-NoExit"], run.Argv);
        Assert.Equal(@"D:\work", run.Cwd);
        Assert.Equal([("t9", @"C:\Users\me\.local\bin\claude.exe --resume 0f8e5a8c-3b1d-4c55-9f0e-2a6d7c1b9e44")], _actions.Sent);
        Assert.Equal(claude.Argv, _store.Document.Programs!["t9"].Argv); // known to the new one, for next time
        Assert.False(_vm.Notices.HasNotice);
        Assert.Equal(["t1"], _actions.Removed); // what it ran is known: the ended one goes
    }

    [Fact]
    public async Task An_agent_that_was_its_terminals_own_program_starts_again_as_recorded_and_is_not_typed_into()
    {
        // `hc run claude` on a Linux core: the agent is the program, and what it ran (its conversation) recorded.
        var recorded = new TerminalProgram { Argv = ["claude", "--resume", "0f8e5a8c-3b1d-4c55-9f0e-2a6d7c1b9e44"], Cwd = "/home/dev/app" };
        await _store.UpdateAsync(d => d.WithProgram("t1", recorded));
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", state: TerminalStates.Finished) with { Reported = true, Argv = ["/home/dev/.local/bin/claude"] },
        });
        _actions.Starts = "t9";

        await _vm.StartAgainAsync(Row("t1"));

        var run = Assert.Single(_actions.Runs);
        Assert.Equal(recorded.Argv, run.Argv); // its conversation back, as the program itself
        Assert.Equal("/home/dev/app", run.Cwd);
        Assert.Empty(_actions.Sent); // never "claude" typed into claude
    }

    [Fact]
    public async Task An_agent_whose_session_was_never_recorded_is_not_started_again_and_says_why()
    {
        // An agent reported in it, but nothing it ran was noted: Start again would begin a new session.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", state: TerminalStates.Finished) with { Reported = true } });
        _actions.Starts = "t9";
        Assert.NotNull(_vm.NotResumable(Row("t1")));
        await _vm.StartAgainAsync(Row("t1"));

        Assert.Empty(_actions.Runs);
        Assert.Empty(_actions.Sent);
        Assert.True(_vm.Notices.HasNotice);
        Assert.Empty(_actions.Removed);
        Assert.NotNull(Row("t1"));
    }

    [Theory]
    // An agent's command naming no session, or one it cannot resume by (--continue picks by folder); an
    // agent with no resume of its own (Hermes reports, but is not in AgentSessions).
    [InlineData("codex", true)]
    [InlineData("hermes|--yolo", true)]
    [InlineData("claude|--continue", true)]
    [InlineData("gemini|--resume|latest", true)]
    // Its session recorded: resumable.
    [InlineData("claude|--resume|0f8e5a8c-3b1d-4c55-9f0e-2a6d7c1b9e44", false)]
    [InlineData("codex|resume|0199a7c4-5b2e-7c31-9d4f-3e8a1b6c2d70", false)]
    public void Start_again_is_offered_only_for_an_agent_whose_session_was_recorded(string argv, bool blocked)
    {
        var terminal = T("t1", state: TerminalStates.Finished) with { Reported = true };
        Assert.Equal(blocked, TerminalLifecycle.ResumesNothing(terminal, new TerminalProgram { Argv = argv.Split('|') }));
    }

    [Fact]
    public void A_terminal_no_agent_reported_in_starts_again_as_it_was()
    {
        Assert.False(TerminalLifecycle.ResumesNothing(T("t1", state: TerminalStates.Finished), null));
        Assert.True(TerminalLifecycle.ResumesNothing(T("t1", state: TerminalStates.Finished) with { Reported = true }, null));
    }

    [Fact]
    public async Task End_and_remove_waits_for_the_core_to_finish_it_then_removes_it()
    {
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
        var ending = _vm.EndConfirmedAsync(Row("t1"), remove: true);
        Assert.Equal(["t1"], _actions.Ended);   // ended; not removed while still live
        Assert.False(ending.IsCompleted);

        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", state: TerminalStates.Finished) });
        await ending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(["t1", "t1"], _actions.Ended); // then removed (the fake records both)

        // One that does not finish in time is ended, kept, and the person told.
        _terminals.Sync(new Dictionary<string, Terminal> { ["t2"] = T("t2") });
        _vm.EndWait = TimeSpan.FromMilliseconds(50);
        await _vm.EndConfirmedAsync(Row("t2"), remove: true);
        Assert.Equal(["t1", "t1", "t2"], _actions.Ended);
        Assert.True(_vm.Notices.NoticeIsError);
    }

    [Fact]
    public void Starting_again_leaves_off_a_name_now_taken_and_runs_on_its_machine()
    {
        var ended = T("box/t3", state: TerminalStates.Finished) with { Name = "agent", Argv = [] };

        var options = TerminalLifecycle.AgainOptions(ended, nameTaken: true);

        Assert.Null(options.Name);
        Assert.Null(options.Argv); // none recorded: the machine's shell
        Assert.Equal("box", options.On);
        Assert.Null(options.Keep);
    }

    [Fact]
    public void Starting_again_leaves_the_old_report_behind_and_keeps_the_other_labels()
    {
        var ended = T("t3", state: TerminalStates.Finished) with
        {
            Labels = new Dictionary<string, string>
            {
                [AgentReport.Label] = "old report",
                [TerminalDisplayRules.SeenLabel] = "1",
                ["peguwire.sheep"] = "s",
            },
        };

        var labels = TerminalLifecycle.AgainOptions(ended).Labels!;

        Assert.Equal(["peguwire.sheep"], labels.Keys);
    }

    [Fact]
    public async Task A_workspace_starts_all_its_ended_terminals_again()
    {
        await _vm.NewWorkspaceCommand.ExecuteAsync(null);
        var a = _store.Document.Workspaces[0].Id;
        var member = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = a };
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", state: TerminalStates.Finished) with { Labels = member },
            ["t2"] = T("t2") with { Labels = member },
            ["t3"] = T("t3", state: TerminalStates.Finished) with { Labels = member },
            ["t4"] = T("t4", state: TerminalStates.Finished),
        });
        _actions.StartsNext.Enqueue("t8");
        _actions.StartsNext.Enqueue("t9");

        await _vm.StartAllAgainAsync(_vm.Tree.Groups.Single(g => g.WorkspaceId == a));

        // The two ended members, not the live one nor one outside the workspace.
        Assert.Equal(2, _actions.Runs.Count);
        Assert.All(_actions.Runs, r => Assert.Equal(a, r.Labels![WorkspaceDocument.WorkspaceLabel]));
    }

    [Fact]
    public async Task Only_the_focused_panes_terminal_is_marked_and_the_mark_follows_focus()
    {
        await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");
        await _vm.SplitFocusedAsync(SplitSide.Right);
        _vm.SelectedNode = Row("t2"); // into the new, focused pane

        Assert.True(Row("t2").IsInFocusedPane);
        Assert.False(Row("t1").IsInFocusedPane);

        _vm.FocusPane(_vm.Slots.Single(s => s.Item == Row("t1")).Index);
        Assert.True(Row("t1").IsInFocusedPane);
        Assert.False(Row("t2").IsInFocusedPane);
    }

    [Fact]
    public async Task One_pane_at_a_time_the_palette_moves_between_panes_and_offers_no_split()
    {
        await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");
        await _vm.SplitFocusedAsync(SplitSide.Right);
        var tr = Fili.Peguwire.Localization.Texts.Tr;

        _vm.OnePane = true;
        _vm.OpenPalette();
        var titles = _vm.Palette.Items.Select(i => i.Title).ToList();

        Assert.Contains(tr.Main_NextPane, titles);
        Assert.DoesNotContain(tr.Main_SplitRight, titles);
        Assert.DoesNotContain(tr.Main_ClosePaneTip, titles);
    }

    [Fact]
    public void The_theme_menu_saves_and_applies_a_choice_at_once()
    {
        AppSettings? applied = null;
        _view.SettingsApplied += s => applied = s;
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _vm.SetThemeCommand.Execute(Themes.HighContrast);

        Assert.Equal(Themes.HighContrast, _vm.Theme);
        Assert.Equal(Themes.HighContrast, applied?.Theme);
        Assert.Contains(nameof(MainViewModel.Theme), changed);
        Assert.Equal(Themes.HighContrast, new SettingsStore(Path.Combine(_dir.Path, "settings.json")).Current.Theme);
    }

    [Fact]
    public void The_theme_menu_ignores_a_word_it_does_not_offer_and_the_one_in_use()
    {
        _vm.SetThemeCommand.Execute(Themes.Light);
        var applied = 0;
        _view.SettingsApplied += _ => applied++;

        _vm.SetThemeCommand.Execute("sepia");
        _vm.SetThemeCommand.Execute(Themes.Light);

        Assert.Equal((Themes.Light, 0), (_vm.Theme, applied));
    }

    [Theory]
    [InlineData(null, Themes.Dark)]
    [InlineData("sepia", Themes.Dark)]
    [InlineData(Themes.HighContrast, Themes.HighContrast)]
    [InlineData(Themes.System, Themes.System)]
    public void A_stored_theme_word_is_read_as_one_the_app_offers(string? stored, string expected) =>
        Assert.Equal(expected, Themes.Normalize(stored));

    [Fact]
    public void The_registry_finds_a_computer_by_key_and_none_by_core_before_it_connects()
    {
        Assert.Same(_vm.Computers.Primary, _vm.Computers.Find(Machine.LocalKey));
        Assert.Null(_vm.Computers.Find("elsewhere"));
        Assert.Null(_vm.Computers.Primary.CoreId);
        Assert.Null(_vm.Computers.FindByCore("core-1"));
    }

    [Fact]
    public async Task A_phone_switching_computers_shows_nothing_of_the_old_one()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "phone.json"));
        var terminals = new TerminalListViewModel(ui);
        var store = new WorkspaceStore(new MemoryDocuments(), ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), terminals, store,
            new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var pairing = new FakeComputers();
        var phone = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), computer: pairing);
        terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
        phone.SelectedNode = terminals.Find("t1");
        Assert.Single(phone.Slots);

        pairing.SwitchTo("other");

        Assert.Empty(terminals.Items);
        Assert.Empty(store.Document.Workspaces);
        Assert.All(phone.Slots, s => Assert.Null(s.Address));
        await phone.CloseAsync();
    }

    /// <summary>
    /// A page paired with nothing has no core of its own: the cutaway drew a "This computer · Offline"
    /// house with Reconnect (seen 2026-12-24). Paired, the house is the computer, by its own name.
    /// </summary>
    [Fact]
    public async Task A_device_paired_with_nothing_draws_no_house_and_a_paired_one_goes_by_its_computers_name()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "unpaired.json"));
        var pairing = new FakeComputers();
        pairing.SwitchTo(null);
        var terminals = new TerminalListViewModel(ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null, Elsewhere: true), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui,
                access: new CoreAccess(OnComputer: false), pairing: pairing),
            terminals, new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var page = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), computer: pairing);

        terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
        Assert.Empty(page.Valley.Farms);
        Assert.Equal("This computer", machine.Name);

        pairing.SwitchTo("desk");
        terminals.Sync(new Dictionary<string, Terminal> { ["t2"] = T("t2") });
        Assert.Equal("desk", Assert.Single(page.Valley.Farms).Machine.Name);
        await page.CloseAsync();
    }

    [Fact]
    public async Task The_plus_beside_computers_and_the_palette_open_pair_a_device()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "pairing.json"));
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), computer: new FakeComputers());
        var asked = new List<string?>();
        var view = new RecordingShellView();
        vm.Attach(view);
        view.PairRequested += asked.Add;

        vm.ComputerRows.AddCommand.Execute(null);
        vm.OpenPalette();

        Assert.Equal([null], asked);
        Assert.Single(vm.Palette.Items, i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Palette_PairDevice);
        await vm.CloseAsync();
    }

    [Fact]
    public async Task A_joined_computer_removed_in_settings_takes_its_key_with_it()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "joined.json"));
        var paired = new Transport.PairedMachine("box", "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh");
        settings.Update(s => s with { Connections = [new Connection.ConnectionProfile("box", "") { Paired = paired }] });
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var joins = new FakeJoins();
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), joins: joins);
        SettingsViewModel? dialog = null;
        var view = new RecordingShellView();
        vm.Attach(view);
        view.SettingsRequested += d => dialog = d;
        vm.OpenSettingsCommand.Execute(null);

        dialog!.Connections.Single().RemoveCommand.Execute(null);
        dialog.SaveCommand.Execute(null);

        Assert.Equal(["a1"], joins.Forgotten);
        Assert.Empty(settings.Current.Connections);
        await vm.CloseAsync();
    }

    [Fact]
    public async Task A_joined_computer_renamed_in_settings_loses_the_link_kept_under_its_old_name()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "renamed.json"));
        var paired = new Transport.PairedMachine("box", "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh");
        settings.Update(s => s with { Connections = [new Connection.ConnectionProfile("box", "") { Paired = paired }] });
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var core = new OneLinkCore("box");
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), joins: new FakeJoins())
        {
            Links = new Pairing.ComputerLinks(core, "/opt/peguwire/Fili.Peguwire.Desktop"),
        };
        SettingsViewModel? dialog = null;
        var view = new RecordingShellView();
        vm.Attach(view);
        view.SettingsRequested += d => dialog = d;
        vm.OpenSettingsCommand.Execute(null);

        dialog!.Connections.Single().Name = "homelab";
        dialog.SaveCommand.Execute(null);

        // The link named the computer "box": a computer joined later as "box" would have inherited it.
        Assert.True(SpinWait.SpinUntil(() => core.Removed.Count > 0, TimeSpan.FromSeconds(5)));
        Assert.Equal(["box"], core.Removed);
        Assert.Equal("homelab", settings.Current.Connections.Single().Name);
        await vm.CloseAsync();
    }

    [Fact]
    public async Task Settings_saved_keep_what_happened_to_joined_computers_while_the_window_was_open()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "meanwhile.json"));
        Transport.PairedMachine Paired(string name, string id) => new(name, "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", id, "ssh");
        settings.Update(s => s with { Connections = [new Connection.ConnectionProfile("box", "") { Paired = Paired("box", "a1") }] });
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), _actions);
        var joins = new FakeJoins();
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), joins: joins);
        SettingsViewModel? dialog = null;
        var view = new RecordingShellView();
        vm.Attach(view);
        view.SettingsRequested += d => dialog = d;
        vm.OpenSettingsCommand.Execute(null);

        // While it is open, box unpairs this desktop (forgotten, key gone) and laptop is joined.
        settings.Update(s => s with { Connections = [new Connection.ConnectionProfile("laptop", "") { Paired = Paired("laptop", "b2") }] });
        dialog!.SaveCommand.Execute(null);

        Assert.Equal(["laptop"], settings.Current.Connections.Select(c => c.Name)); // box not back without its key
        Assert.Empty(joins.Forgotten); // laptop, never listed in the window, is not taken as removed there
        await vm.CloseAsync();
    }

    [Fact]
    public void A_link_confirmed_or_taken_back_while_settings_were_open_stays_so_and_a_rename_still_drops_it()
    {
        static Connection.ConnectionProfile Joined(string name, string id, bool? linked) =>
            new(name, "") { Paired = new(name, "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", id, "ssh"), Linked = linked };
        // While the window is open, box is linked and desk unlinked elsewhere; lab is renamed in the window.
        IReadOnlyList<Connection.ConnectionProfile> opened = [Joined("box", "a1", null), Joined("desk", "d1", true), Joined("lab", "l1", true)];
        IReadOnlyList<Connection.ConnectionProfile> now = [Joined("box", "a1", true), Joined("desk", "d1", null), Joined("lab", "l1", true)];
        IReadOnlyList<Connection.ConnectionProfile> saved = [Joined("box", "a1", null), Joined("desk", "d1", true), Joined("lab2", "l1", null)];

        var kept = SettingsFlow.SavedConnections(opened, saved, now);

        Assert.Equal([("box", (bool?)true), ("desk", null), ("lab2", null)], kept.Select(c => (c.Name, c.Linked)));
    }

    [Fact]
    public void A_computer_disconnected_or_connected_again_while_settings_were_open_stays_so_whatever_the_window_changed()
    {
        // D124: Settings never shows the mark, so it keeps the store's, for a joined computer (by pairing id) and a
        // command connection renamed in the window (by its command) or with its command changed (by its name).
        static Connection.ConnectionProfile Joined(string name, string id, bool? off) =>
            new(name, "") { Paired = new(name, "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", id, "ssh"), Off = off };
        IReadOnlyList<Connection.ConnectionProfile> opened = [Joined("box", "a1", null), new("vm", "ssh vm hc connect"), new("lab", "ssh lab hc connect") { Off = true }];
        IReadOnlyList<Connection.ConnectionProfile> now = [Joined("box", "a1", true), new("vm", "ssh vm hc connect") { Off = true }, new("lab", "ssh lab hc connect")];
        IReadOnlyList<Connection.ConnectionProfile> saved = [Joined("box", "a1", null), new("vm2", "ssh vm hc connect"), new("lab", "ssh -p 2 lab hc connect") { Off = true }];

        var kept = SettingsFlow.SavedConnections(opened, saved, now);

        Assert.Equal([("box", (bool?)true), ("vm2", true), ("lab", null)], kept.Select(c => (c.Name, c.Off)));
    }

    /// <summary>A core holding one link, to the computer <paramref name="computer"/>, as hc lists it.</summary>
    sealed class OneLinkCore(string computer) : Pairing.IMachineLinker
    {
        public List<string> Removed { get; } = [];
        public Task AddAsync(string name, string via, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveAsync(string name, CancellationToken cancellationToken = default)
        {
            lock (Removed)
                Removed.Add(name);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<HerdrNet.Model.MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<HerdrNet.Model.MachineView>?>(Removed.Count > 0 ? [] :
                [new HerdrNet.Model.MachineView { Name = computer, Via = true, Target = $"/opt/peguwire/Fili.Peguwire.Desktop bridge {computer}" }]);
    }

    sealed class FakeJoins : Pairing.IComputerJoining
    {
        public List<string> Forgotten { get; } = [];
        public Transport.PairedMachine? Machine => null;
        public IReadOnlyList<Transport.PairedMachine> Machines => [];
        public string? Pair(string link) => null;
        public Task<Pairing.PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Pairing.PairingCheckResult(true, null, null, null, ""));
        public void Switch(string id) { }
        public void Forget(string id) => Forgotten.Add(id);
        public event Action? Changed { add { } remove { } }
    }

    [Fact]
    public void Where_nothing_pairs_the_plus_opens_the_connections()
    {
        var opened = false;
        _view.SettingsRequested += _ => opened = true;

        _vm.ComputerRows.AddCommand.Execute(null);

        Assert.True(opened);
    }

    /// <summary>A phone's computers, switched by the test.</summary>
    sealed class FakeComputers : Pairing.IComputerPairing
    {
        Transport.PairedMachine? _machine = new("desk", "127.0.0.1", 22, "me", "ssh-ed25519 AAAA", "desk", "ssh");
        public Transport.PairedMachine? Machine => _machine;
        public IReadOnlyList<Transport.PairedMachine> Machines => _machine is { } m ? [m] : [];
        public string? Pair(string link) => null;
        public Task<Pairing.PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Pairing.PairingCheckResult(true, null, null, null, ""));
        public void Switch(string id) => SwitchTo(id);
        public void Forget(string id) => SwitchTo(null);
        public event Action? Changed;

        public void SwitchTo(string? id)
        {
            _machine = id is null ? null : new(id, "127.0.0.1", 22, "me", "ssh-ed25519 AAAA", id, "ssh");
            Changed?.Invoke();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _vm.CloseAsync();
        await _supervisor.DisposeAsync();
        _dir.Dispose();
    }

    /// <summary>A view that is never laid out: measuring waits forever, so no pane attaches in a test.</summary>
    sealed class SilentView : ITerminalView
    {
        public object Visual { get; } = new(); // never shown in a test
        public void SetAccessibleName(string name) { }
        public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol) { }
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
}
