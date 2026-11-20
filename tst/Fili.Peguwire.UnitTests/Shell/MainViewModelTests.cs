using System.Buffers;
using System.Text.Json;
using Avalonia.Controls;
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
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The main view model over one computer (docs/design/16, phase A): the safety net before it learns
/// about several. A real supervisor that never connects, an in-memory layout document, a terminal list
/// fed directly, and actions that only record what was asked.
/// </summary>
public sealed class MainViewModelTests : IAsyncDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-main-").FullName;
    readonly ConnectionSupervisor _supervisor = new(new HerdrOptions());
    readonly MemoryDocuments _documents = new();
    readonly RecordingActions _actions = new();
    readonly TerminalListViewModel _terminals;
    readonly WorkspaceStore _store;
    readonly MainViewModel _vm;
    readonly InlineDispatcher _ui = new();

    public MainViewModelTests()
    {
        var ui = _ui;
        var settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _terminals = new TerminalListViewModel(ui);
        _store = new WorkspaceStore(_documents, ui);
        var connection = new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var joined = new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor, connection, _terminals, _store, joined, _actions);
        _vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher());
    }

    TerminalItemViewModel Row(string address) => _terminals.Find(address)!;

    [Fact]
    public void An_error_stays_until_dismissed_and_is_kept()
    {
        _vm.ReportDialogFailure(new InvalidOperationException("boom"));

        Assert.True(_vm.HasNotice);
        Assert.True(_vm.NoticeIsError);
        Assert.Equal(0, _ui.FireDue()); // no timer: it waits for the person
        Assert.True(_vm.HasNotice);

        _vm.DismissNoticeCommand.Execute(null);
        Assert.False(_vm.HasNotice);
        Assert.True(Assert.Single(_vm.RecentNotices).IsError);
        Assert.True(_vm.HasRecentNotices);
    }

    [Fact]
    public async Task Anything_else_clears_itself_but_can_be_read_again()
    {
        await _vm.JumpToNextNeedsYouAsync(); // nothing needs you: a notice, not an error

        Assert.True(_vm.HasNotice);
        Assert.False(_vm.NoticeIsError);
        _ui.FireDue();
        Assert.False(_vm.HasNotice);
        Assert.False(Assert.Single(_vm.RecentNotices).IsError);

        var asked = false;
        _vm.RecentNoticesRequested += () => asked = true;
        _vm.OpenPalette();
        await _vm.Palette.Items.Single(i => i.Title == Fili.Peguwire.Localization.Texts.Tr.Palette_RecentNotices).Run();
        Assert.True(asked);
    }

    [Fact]
    public void The_last_ten_notices_are_kept_newest_first()
    {
        for (var i = 0; i < 12; i++)
            _vm.ReportDialogFailure(new InvalidOperationException($"n{i}"));

        Assert.Equal(MainViewModel.RecentNoticeCount, _vm.RecentNotices.Count);
        Assert.Contains("n11", _vm.RecentNotices[0].Text);
        Assert.Contains("n2", _vm.RecentNotices[^1].Text);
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
    public void Settings_saved_from_the_window_are_kept_language_included()
    {
        SettingsViewModel? dialog = null;
        _vm.SettingsRequested += d => dialog = d;
        _vm.OpenSettingsCommand.Execute(null);

        dialog!.Language = dialog.LanguageChoices.Single(c => c.Code == "fra");
        dialog.Theme = dialog.ThemeChoices.First(t => t != dialog.Theme);
        var theme = dialog.Theme;
        dialog.SaveCommand.Execute(null);

        var stored = new SettingsStore(Path.Combine(_dir, "settings.json")).Current; // as the next start reads it
        Assert.Equal(("fra", theme), (stored.Language, stored.Theme));
    }

    [Fact]
    public void The_theme_menu_saves_and_applies_a_choice_at_once()
    {
        AppSettings? applied = null;
        _vm.SettingsApplied += s => applied = s;
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _vm.SetThemeCommand.Execute(Themes.HighContrast);

        Assert.Equal(Themes.HighContrast, _vm.Theme);
        Assert.Equal(Themes.HighContrast, applied?.Theme);
        Assert.Contains(nameof(MainViewModel.Theme), changed);
        Assert.Equal(Themes.HighContrast, new SettingsStore(Path.Combine(_dir, "settings.json")).Current.Theme);
    }

    [Fact]
    public void The_language_menu_saves_a_choice_at_once_and_marks_it()
    {
        AppSettings? applied = null;
        _vm.SettingsApplied += s => applied = s;

        _vm.SetLanguageCommand.Execute("por");

        Assert.Equal(("por", "por"), (_vm.Language, applied?.Language));
        Assert.Equal("por", new SettingsStore(Path.Combine(_dir, "settings.json")).Current.Language);
        Assert.Equal(["por"], _vm.LanguageMenu.Where(e => e.IsCurrent).Select(e => e.Code));
        // Every language offered has its flag; following the system has none (a glyph instead).
        Assert.All(_vm.LanguageMenu.Skip(1), e => Assert.False(string.IsNullOrEmpty(e.FlagCountry)));
        Assert.Null(_vm.LanguageMenu[0].FlagCountry);

        _vm.SetLanguageCommand.Execute("");

        Assert.Null(_vm.Language);
        Assert.True(_vm.LanguageMenu[0].IsCurrent);
    }

    [Fact]
    public void The_theme_menu_ignores_a_word_it_does_not_offer_and_the_one_in_use()
    {
        _vm.SetThemeCommand.Execute(Themes.Light);
        var applied = 0;
        _vm.SettingsApplied += _ => applied++;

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
        var settings = new SettingsStore(Path.Combine(_dir, "phone.json"));
        var terminals = new TerminalListViewModel(ui);
        var store = new WorkspaceStore(new MemoryDocuments(), ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), terminals, store,
            new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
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

    [Fact]
    public async Task The_plus_beside_computers_and_the_palette_open_pair_a_device()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir, "pairing.json"));
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), computer: new FakeComputers());
        var asked = new List<string?>();
        vm.PairRequested += asked.Add;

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
        var settings = new SettingsStore(Path.Combine(_dir, "joined.json"));
        var paired = new Transport.PairedMachine("box", "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh");
        settings.Update(s => s with { Connections = [new Connection.ConnectionProfile("box", "") { Paired = paired }] });
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), _supervisor,
            new ConnectionViewModel(_supervisor, Options.Create(new HerdrOptions()), settings, ui), new TerminalListViewModel(ui),
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new NoMachines(), ui, NullLogger.Instance), _actions);
        var joins = new FakeJoins();
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(), joins: joins);
        SettingsViewModel? dialog = null;
        vm.SettingsRequested += d => dialog = d;
        vm.OpenSettingsCommand.Execute(null);

        dialog!.Connections.Single().RemoveCommand.Execute(null);
        dialog.SaveCommand.Execute(null);

        Assert.Equal(["a1"], joins.Forgotten);
        Assert.Empty(settings.Current.Connections);
        await vm.CloseAsync();
    }

    sealed class FakeJoins : Pairing.IComputerJoining
    {
        public List<string> Forgotten { get; } = [];
        public Transport.PairedMachine? Machine => null;
        public IReadOnlyList<Transport.PairedMachine> Machines => [];
        public string? Pair(string link) => null;
        public void Switch(string id) { }
        public void Forget(string id) => Forgotten.Add(id);
        public event Action? Changed { add { } remove { } }
    }

    [Fact]
    public void Where_nothing_pairs_the_plus_opens_the_connections()
    {
        var opened = false;
        _vm.SettingsRequested += _ => opened = true;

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
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>The core's document, in memory.</summary>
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

    /// <summary>Records what was asked; ends and removes nothing.</summary>
    sealed class RecordingActions : ITerminalActions
    {
        public List<string> Ended { get; } = [];
        public List<(string Address, IReadOnlyDictionary<string, string> Labels)> Labelled { get; } = [];

        public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels)
        {
            Labelled.Add((address, labels));
            return Task.FromResult<string?>(null);
        }

        public Task<string?> KeepAsync(string address, bool keep) => Task.FromResult<string?>(null);

        public Task<string?> EndAsync(string address)
        {
            Ended.Add(address);
            return Task.FromResult<string?>(null);
        }

        public Task<string?> RemoveAsync(string address)
        {
            Ended.Add(address);
            return Task.FromResult<string?>(null);
        }

        /// <summary>The address <see cref="RunAsync"/> starts; null: it refuses.</summary>
        public string? Starts { get; set; }

        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options) =>
            Task.FromResult<(string?, string?)>(Starts is { } address ? (address, null) : (null, "not here"));
        public Task<IReadOnlyList<TemplateInfo>> TemplatesAsync() => Task.FromResult<IReadOnlyList<TemplateInfo>>([]);
    }

    sealed class NoMachines : IMachineSource
    {
        public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MachineView>?>(null);
        public Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>A view that is never laid out: measuring waits forever, so no pane attaches in a test.</summary>
    sealed class SilentView : ITerminalView
    {
        public Control Control { get; } = new Border(); // named for screen readers, never shown in a test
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
