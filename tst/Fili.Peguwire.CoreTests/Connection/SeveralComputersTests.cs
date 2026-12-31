using System.Buffers;
using System.Text.Json;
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
/// One window over two computers (docs/design/16, phase C): every computer in the sidebar and the
/// agents, the window showing one computer's workspace at a time, actions going to the terminal's own
/// computer, and a badge saying which.
/// </summary>
public sealed class SeveralComputersTests : IAsyncDisposable
{
    readonly TempFolder _dir = new("peguwire-several-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<ConnectionSupervisor> _supervisors = [];
    readonly Machine _here;
    readonly Machine _box;
    readonly RecordingActions _hereActions = new() { Starts = "t9" };
    readonly RecordingActions _boxActions = new() { Starts = "t9" };
    readonly MainViewModel _vm;

    public SeveralComputersTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        _here = Make(Machine.LocalKey, null, _hereActions);
        _box = Make(Machine.ProfileKey("scratch-b"), new ConnectionProfile("scratch-b", "ssh box hc connect"), _boxActions);
        _vm = new MainViewModel(new MachineRegistry(_here, _box), _settings, _ui, () => new QuietView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), _settings, _ui), new NoWindowLauncher());
        _here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "blocked") });
        _box.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "blocked"), ["t2"] = T("t2") });
    }

    Machine Make(string key, ConnectionProfile? profile, RecordingActions actions)
    {
        // A scratch session nobody runs, reached only directly: a supervisor started here (Reconcile starts
        // a new computer's) finds no core, and never reaches the person's own or starts one (hc connect would).
        var supervisor = new ConnectionSupervisor(new HerdrOptions
        {
            Session = "peguwire-unit-" + Guid.NewGuid().ToString("N"),
            Transport = HerdrTransportPreference.Direct,
        });
        _supervisors.Add(supervisor);
        var active = new ActiveConnection(profile);
        return new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments(), _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), actions);
    }

    [Fact]
    public void A_computer_not_reached_says_why_under_its_name_and_to_a_screen_reader_not_only_in_a_tooltip()
    {
        // Not connected, it is a line below the tree (D99): its note says why, as words on screen.
        IComputerLine line = _vm.MachinesPane.AwayComputers.Single(r => r.Machine == _box);
        var silent = Transport.Unreachable.ExplainAny(new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut),
            "scratch-b", "192.0.2.23", 22, Localization.Texts.Tr.Pair_RefusedSsh);

        _box.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, silent, 3, null));

        Assert.Contains("did not answer at 192.0.2.23", line.Note, StringComparison.Ordinal);
        Assert.DoesNotContain(_vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>(), n => n.Machine == _box);
    }

    [Fact]
    public async Task A_computers_row_and_the_palette_open_its_board_read_again_on_changes_until_it_closes()
    {
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, false);
        var view = new RecordingShellView();
        _vm.Attach(view);
        var node = _vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Single(n => n.Machine == _here);

        var entry = Assert.Single(_vm.RowMenu(node)!);
        Assert.Equal((Localization.Texts.Tr.Board_Open, MenuGlyph.ViewDashboardOutline), (entry.Header, entry.Glyph));
        await entry.Run!();

        var (board, closed) = Assert.Single(view.Boards);
        Assert.Equal(Localization.Texts.Fmt(Localization.Texts.Tr.Board_Title, _here.Name), board.Title);
        Assert.Equal(["t1"], board.Agents.Select(a => a.Item.Address));
        _here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1"), ["t2"] = T("t2") });
        Assert.Equal(["t1", "t2"], board.Agents.Select(a => a.Item.Address));      // read again as the terminals change

        closed();
        _here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1") });
        Assert.Equal(2, board.Agents.Count);                                         // closed: no longer followed

        // The palette offers each connected computer's board, and only those.
        _vm.OpenPalette();
        var titles = _vm.Palette.Items.Select(i => i.Title).ToList();
        var item = _vm.Palette.Items.Single(i => i.Title == board.Title);
        _vm.Palette.Close();
        Assert.DoesNotContain(Localization.Texts.Fmt(Localization.Texts.Tr.Board_Title, _box.Name), titles);
        await item.Run();
        Assert.Equal(2, view.Boards.Count);
    }

    [Fact]
    public void A_connected_computer_has_nothing_to_say_under_its_name()
    {
        _here.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connected, null, 0, null));
        _here.Connection.IsConnected = true;

        var node = _vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Single(n => n.Machine == _here);
        Assert.Null(node.Row.Problem);
    }

    [Fact]
    public void The_tree_has_a_node_per_computer_and_the_agents_mix_them_with_badges()
    {
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        Assert.Equal([_here, _box], _vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Select(n => n.Machine));
        var agents = _vm.Agents.Groups.SelectMany(g => g.Items).ToList();
        Assert.Equal(2, agents.Count(a => a.Address == "t1"));         // the same address on each computer
        Assert.All(agents, a => Assert.True(a.Owner!.Badge.IsVisible));
        Assert.Equal(("PC", "SB"), (_here.Badge.Text, _box.Badge.Text));
    }

    [Fact]
    public async Task A_line_parts_the_computers_and_none_parts_a_computers_loose_terminals_from_its_workspaces()
    {
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        // box: a workspace with t2, and t1 in none (alone, that would draw a line above t1).
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t2"));
        _box.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "blocked"),
            ["t2"] = T("t2") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-b" } },
        });

        var nodes = _vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().ToList();
        Assert.Equal([false, true], nodes.Select(n => n.StartsAfterAnother));
        Assert.NotEmpty(_box.Tree.Loose);
        Assert.All(_box.Tree.Loose.Concat(_here.Tree.Loose), t => Assert.False(t.StartsLoose));
    }

    [Fact]
    public void A_terminal_of_a_core_machine_that_is_also_a_computer_here_is_listed_once_under_that_computer()
    {
        // This computer's core added box as a machine (hc machine add, here through Peguwire's bridge): its
        // t2 comes back from this core as box-m/t2 too.
        _here.Joined.Apply([new MachineView { Name = "box-m", Target = "bridge", Id = "core-b", Host = "box", Version = "0.1.22", State = "connected" }]);
        _box.KnownCoreId = "core-b";
        _box.Connection.IsConnected = true;
        _here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "blocked"), ["box-m/t2"] = T("box-m/t2") });

        Assert.DoesNotContain(_here.Tree.Loose, t => t.Address == "box-m/t2");
        Assert.Contains(_box.Tree.Loose, t => t.Address == "t2");
        Assert.Equal(3, _vm.StatusBar.LiveCount);   // here t1, box t1 and t2: box's t2 counted once

        // box drops: its terminals are still reachable through this core's machine, so they show here again.
        _box.Connection.IsConnected = false;
        Assert.Contains(_here.Tree.Loose, t => t.Address == "box-m/t2");
        Assert.Equal(4, _vm.StatusBar.LiveCount);
    }

    [Fact]
    public async Task A_computer_the_person_disconnected_shows_none_of_its_terminals_anywhere_and_waits_with_Connect()
    {
        // D124: "the terminals should not be showing when its disconnected", also those this core reaches as one of
        // its machines (hc machine add), which a computer that merely dropped shows here again (test above).
        var off = Make(Machine.ProfileKey("away"), new ConnectionProfile("away", "ssh away hc connect") { Off = true }, new RecordingActions());
        (_here.KnownCoreId, off.KnownCoreId) = ("core-a", "core-o");
        var vm = new MainViewModel(new MachineRegistry(_here, off), _settings, _ui, () => new QuietView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), _settings, _ui), new NoWindowLauncher());
        _here.Connection.IsConnected = true;
        _here.Joined.Apply([new MachineView { Name = "away-m", Target = "bridge", Id = "core-o", Host = "away", Version = "0.1.22", State = "connected" }]);
        HereInWorkspace();
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "blocked") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-a" } },
            ["away-m/t2"] = T("away-m/t2", status: "blocked"),
        });

        Assert.DoesNotContain(_here.Tree.Loose, t => t.Address == "away-m/t2");
        Assert.Equal(1, vm.StatusBar.LiveCount);
        Assert.DoesNotContain(vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>(), n => n.Machine == off);
        IComputerLine line = Assert.Single(vm.MachinesPane.AwayComputers);
        Assert.Same(off, ((ComputerRowViewModel)line).Machine);
        Assert.Equal(Localization.Texts.Tr.Conn_Connect, line.ReconnectText);

        // A pane holding one, reached either way, shows nothing: no terminal, no note, no tab.
        vm.SelectedNode = _here.Terminals.Find("t1");
        await vm.DropAsync("away-m/t2", 0, SplitSide.Right, null);
        await vm.DropAsync("@core-o:t5", 0, SplitSide.Bottom, null);
        Assert.Equal(3, vm.Slots.Count);
        Assert.All(vm.Slots.Where(s => s.Ref != "t1"), s => Assert.Equal((null, null, "", 0), (s.Item, s.Pane, s.Note, s.Tabs.Count)));
        await vm.CloseAsync();
    }

    [Fact]
    public async Task A_saved_connections_computer_row_offers_Disconnect_and_this_computers_does_not()
    {
        List<ConnectionProfile> profiles = [new("box", "ssh box hc connect")];
        var vm = new MainViewModel(new MachineRegistry(_here, () => profiles, p => Make(Machine.ProfileKey(p.Name), p, new RecordingActions()),
                (p, off) => profiles = ConnectionProfile.Turned(profiles, p, off)),
            _settings, _ui, () => new QuietView(), NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, _ui), new NoWindowLauncher());
        var box = vm.Computers.Find("profile:box")!;
        await box.Supervisor.DisposeAsync();   // started by the registry; stopped so no late state refreshes mid-test
        (_here.Connection.IsConnected, box.Connection.IsConnected) = (true, true);
        var view = new RecordingShellView();
        vm.Attach(view);
        var nodes = vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().ToList();

        Assert.DoesNotContain(vm.RowMenu(nodes.Single(n => n.Machine == _here))!, e => e.Header == Localization.Texts.Tr.Conn_Disconnect);
        var disconnect = vm.RowMenu(nodes.Single(n => n.Machine == box))!.Single(e => e.Header == Localization.Texts.Tr.Conn_Disconnect);
        Assert.Equal(MenuGlyph.LanDisconnect, disconnect.Glyph);
        await disconnect.Run!();

        Assert.True(vm.Computers.Find("profile:box")!.IsOff);
        Assert.Equal(true, profiles.Single().Off);
        await vm.CloseAsync();
    }

    [Fact]
    public void A_computer_that_is_also_a_core_machine_waits_in_the_Machines_pane_once()
    {
        // Paired, box is a computer here and a machine of this core (hc machine add, through the bridge).
        _box.KnownCoreId = "core-b";
        _here.Connection.IsConnected = true;
        _here.Joined.Apply(
        [
            new MachineView { Name = "box-m", Target = "bridge", Id = "core-b", Host = "box", Version = "0.1.22", State = MachineStates.Unreachable },
            new MachineView { Name = "other", Target = "me@other", Id = "core-o", Host = "other", Version = "0.1.22", State = MachineStates.Unreachable },
        ]);

        // box is unavailable: one line for it (the computer, with its own Reconnect), and the core's other machine.
        Assert.Equal([_box], _vm.MachinesPane.AwayComputers.Select(r => r.Machine));
        Assert.Equal(["other"], _vm.MachinesPane.PaneMachines.Select(m => m.Name));
        Assert.Equal(Localization.Texts.Fmt(Localization.Texts.Tr.Machines_HeaderDown, 2), _vm.MachinesPane.MachinesPaneHeader);

        // box is back: it leaves the pane for the tree, and the core's machine for it is listed again.
        _box.Connection.IsConnected = true;
        Assert.Empty(_vm.MachinesPane.AwayComputers);
        Assert.Equal(["box-m", "other"], _vm.MachinesPane.PaneMachines.Select(m => m.Name));
    }

    [Fact]
    public async Task Opening_a_terminal_on_another_computer_shows_that_computers_workspace()
    {
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t-b"));
        _box.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "blocked"),
            ["t2"] = T("t2") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-b" } },
        });

        _vm.SelectedNode = _box.Terminals.Find("t2");

        Assert.Equal("t2", Assert.Single(_vm.Slots).Address);
        Assert.Same(_box, _vm.Slots[0].Item!.Owner);
        Assert.Single(_box.Store.Document.Workspaces);                // the layout change went to its own core
        Assert.Empty(_here.Store.Document.Workspaces);
        Assert.Equal(_box.Key, _settings.Current.LastComputer);
    }

    [Fact]
    public async Task An_action_goes_to_the_terminals_own_computer()
    {
        await _vm.TogglePinAsync(_box.Terminals.Find("t1")!);
        await _vm.TogglePinAsync(_here.Terminals.Find("t1")!);

        Assert.Equal(["t1"], _boxActions.Labelled.Select(l => l.Address));
        Assert.Equal(["t1"], _hereActions.Labelled.Select(l => l.Address));
    }

    [Fact]
    public async Task A_role_is_unique_on_its_own_computer_only_and_is_refused_unless_it_is_one()
    {
        _box.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1") with { Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } },
            ["t2"] = T("t2"),
        });

        var taken = await _vm.SetRoleCoreAsync(_box.Terminals.Find("t2")!, "Lead");
        var elsewhere = await _vm.SetRoleCoreAsync(_here.Terminals.Find("t1")!, " Lead ");
        var invalid = await _vm.SetRoleCoreAsync(_box.Terminals.Find("t2")!, "the lead");
        var again = await _vm.SetRoleCoreAsync(_box.Terminals.Find("t1")!, "lead");

        Assert.Contains("lead", taken, StringComparison.Ordinal);
        Assert.NotNull(invalid);
        Assert.Null(elsewhere);
        Assert.Null(again);
        Assert.Equal([("t1", "lead")], _hereActions.Labelled.Select(l => (l.Address, l.Labels[TerminalRoles.Label])));
        Assert.Equal([("t1", "lead")], _boxActions.Labelled.Select(l => (l.Address, l.Labels[TerminalRoles.Label])));
        Assert.Contains("role lead", _box.Terminals.Find("t1")!.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_empty_role_takes_it_away()
    {
        Assert.Null(await _vm.SetRoleCoreAsync(_box.Terminals.Find("t2")!, ""));

        Assert.Equal("", Assert.Single(_boxActions.Labelled).Labels[TerminalRoles.Label]);
    }

    [Fact]
    public void Start_again_leaves_a_role_another_live_terminal_took_meanwhile()
    {
        var ended = T("t1", state: "finished") with { Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } };

        Assert.Equal("lead", TerminalLifecycle.AgainOptions(ended).Labels![TerminalRoles.Label]);
        Assert.Null(TerminalLifecycle.AgainOptions(ended, roleTaken: true).Labels);
    }

    [Fact]
    public void Switching_computers_detaches_the_panes_of_the_one_left()
    {
        _vm.SelectedNode = _here.Terminals.Find("t1");
        Assert.Same(_here, _vm.Slots.Single().Item!.Owner);

        _vm.SelectedNode = _box.Terminals.Find("t1");                 // the same address, another computer

        Assert.Same(_box, _vm.Slots.Single().Item!.Owner);
    }

    [Fact]
    public async Task A_clicked_notification_opens_the_terminal_it_names_on_its_own_computer()
    {
        // The key a notification carries (AlertDesk.Of): the same address on two computers, told apart.
        var boxT1 = _box.Terminals.Find("t1")!;
        var hereT1 = _here.Terminals.Find("t1")!;
        await _vm.OpenNotifiedAsync(AlertDesk.Of(boxT1).Key);
        Assert.Same(boxT1, _vm.Slots.Single().Item);
        await _vm.OpenNotifiedAsync(AlertDesk.Of(hereT1).Key);
        Assert.Same(hereT1, _vm.Slots.Single().Item);

        // One that ended since, one no longer listed, anything else: the window only comes forward.
        var gone = AlertDesk.Of(boxT1).Key;
        _box.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", state: TerminalStates.Finished), ["t2"] = T("t2") });
        await _vm.OpenNotifiedAsync(gone);
        await _vm.OpenNotifiedAsync($"{_box.Key}/t9");
        await _vm.OpenNotifiedAsync("t2");
        Assert.Same(hereT1, _vm.Slots.Single().Item);
    }

    [Fact]
    public void A_terminal_of_a_computer_never_reached_opens_on_its_own_computer()
    {
        // Without its core id nothing here can name it: its own computer shows it, on its own.
        _vm.SelectedNode = _box.Terminals.Find("t2");

        Assert.True(_vm.IsLoose);
        Assert.Same(_box, Assert.Single(_vm.Slots).Item!.Owner);
        Assert.Empty(_box.Store.Document.Workspaces);
        Assert.Empty(_here.Store.Document.Workspaces);
    }

    // ---- Phase D: panes from any computer --------------------------------------------------

    void KnowCores() => (_here.KnownCoreId, _box.KnownCoreId) = ("core-a", "core-b");

    /// <summary>This computer's t1 in a workspace of its own: opened, it goes into that workspace's split.</summary>
    void HereInWorkspace()
    {
        _here.Store.UpdateAsync(d => d.AddWorkspace("w-a", "A", "t-a")).Wait();
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "blocked") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-a" } },
        });
    }

    [Fact]
    public void Another_computers_terminal_in_no_workspace_opens_on_its_own_here()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");
        var layout = _here.Store.Document;

        _vm.SelectedNode = _box.Terminals.Find("t2");

        // Like this computer's (owner, 2026-11-20): shown alone, nothing joins or is written anywhere.
        Assert.True(_vm.IsLoose);
        Assert.Same(layout, _here.Store.Document);
        Assert.Empty(_box.Store.Document.Workspaces);
        var slot = Assert.Single(_vm.Slots);
        Assert.Equal("@core-b:t2", slot.Ref);
        Assert.Same(_box.Terminals.Find("t2"), slot.Item);
        Assert.Same(_box, slot.Away);
        Assert.NotNull(slot.Pane);                                    // attached through its computer, waiting for it
        Assert.Equal("t2", slot.Address);
    }

    [Fact]
    public async Task A_terminal_dropped_from_another_computer_splits_the_tab()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");

        await _vm.DropAsync(_vm.PaneRefOf(_box.Terminals.Find("t1")!)!, 0, SplitSide.Right, null);

        Assert.Equal(["t1", "@core-b:t1"], Assert.Single(Assert.Single(_here.Store.Document.Workspaces).Tabs).Panes);
        Assert.Equal([_here, _box], _vm.Slots.OrderBy(s => s.Index).Select(s => s.Item!.Owner));
        Assert.Null(_vm.Slots.Single(s => s.Ref == "t1").Away);       // this computer's own: no away card
    }

    [Fact]
    public async Task Removing_a_terminal_empties_its_panes_in_every_computers_layout()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");
        await _vm.DropAsync("@core-b:t1", 0, SplitSide.Right, null);
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t-b").WithTab("w-b", "t-b", t => t.WithPane(0, "t1")));

        await _vm.RemoveConfirmedAsync(_box.Terminals.Find("t1")!);

        Assert.Empty(_here.Store.Document.Locate("@core-b:t1"));
        Assert.Empty(_box.Store.Document.Locate("t1"));
        Assert.NotEmpty(_here.Store.Document.Locate("t1"));           // this computer's t1 is another terminal
    }

    [Fact]
    public async Task A_pane_of_a_computer_this_window_lacks_keeps_its_place_and_says_so()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");

        await _vm.DropAsync("@core-z:t9", 0, SplitSide.Right, null);

        var slot = _vm.Slots.Single(s => s.Ref == "@core-z:t9");
        Assert.Null(slot.Pane);
        Assert.False(slot.IsEmpty);
        Assert.Contains("t9", slot.Note);
    }

    [Fact]
    public async Task A_terminal_started_on_another_computer_opens_here_without_this_layouts_label()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");
        var workspace = _here.Store.Document.Workspaces[0].Id;
        var options = new TerminalRunOptions { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspace } };

        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(options, workspace, Computer: _box.Key)));

        Assert.Null(Assert.Single(_boxActions.Runs).Labels);              // that core has no such workspace
        Assert.Empty(_hereActions.Runs);
        Assert.NotEmpty(_here.Store.Document.Locate("@core-b:t9"));
    }

    [Fact]
    public async Task The_new_terminal_dialog_offers_the_workspaces_of_the_computer_chosen()
    {
        KnowCores();
        HereInWorkspace();
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t-b"));
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        NewTerminal.NewTerminalViewModel? dialog = null;
        var view = new RecordingShellView();
        _vm.Attach(view);
        view.NewTerminalRequested += d => dialog = d;

        await _vm.NewTerminalCommand.ExecuteAsync(null);

        Assert.NotNull(dialog);
        Assert.Equal(["w-a", null], dialog.Workspaces.Select(w => w.Id));   // the shown computer's, then none
        dialog.Workspace = dialog.Workspaces[0];

        dialog.Computer = dialog.Computers.Single(c => c.Key == _box.Key);

        Assert.Equal(["w-b", null], dialog.Workspaces.Select(w => w.Id));   // box's own, never this computer's
        Assert.Null(dialog.Workspace.Id);                                   // w-a is not there: none
    }

    [Fact]
    public async Task A_terminal_started_into_another_computers_workspace_joins_it_there()
    {
        KnowCores();
        HereInWorkspace();
        _vm.SelectedNode = _here.Terminals.Find("t1");
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t-b"));
        var options = new TerminalRunOptions { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-b" } };

        Assert.Null(await _vm.StartTerminalAsync(new NewTerminal.NewTerminalRequest(options, "w-b", Computer: _box.Key)));

        Assert.Equal("w-b", Assert.Single(_boxActions.Runs).Labels![WorkspaceDocument.WorkspaceLabel]);
        Assert.NotEmpty(_box.Store.Document.Locate("t9"));                  // in box's own layout
        Assert.Empty(_here.Store.Document.Locate("@core-b:t9"));
        Assert.Equal(_box.Key, _settings.Current.LastComputer);             // box's workspace is shown
    }

    [Fact]
    public async Task The_computers_list_has_a_row_each_where_the_window_shows_every_computer_and_a_listed_again_row_goes_quiet()
    {
        Assert.Empty(new ComputersViewModel(new MachineRegistry(_here, _box), () => { }).Items); // a fixed pair of computers: no list

        var profile = _box.Active.Profile!;
        var added = 0;
        var registry = new MachineRegistry(_here, () => [profile], _ => _box);
        var computers = new ComputersViewModel(registry, () => added++);
        Assert.Equal([_here], computers.Items.Select(r => r.Machine));
        registry.Reconcile(); // the saved connection comes: the list follows
        await _box.Supervisor.DisposeAsync(); // no late attempt changes its state mid-test
        Assert.Equal([_here, _box], computers.Items.Select(r => r.Machine));
        Assert.Equal([true, false], computers.Items.Select(r => r.IsLocal));
        computers.AddCommand.Execute(null);
        Assert.Equal(1, added);

        var first = computers.Items[1];
        var heard = new List<string?>();
        first.PropertyChanged += (_, e) => heard.Add(e.PropertyName);
        _box.Connection.IsConnected = true;
        Assert.Equal(
            ["Detail", "Why", "Problem", "Note", "IsConnected", "CanReconnect", "ReconnectText", "ReconnectIcon"],
            heard.Distinct());
        Assert.True(first.IsConnected);
        Assert.False(first.CanReconnect);

        computers.Refresh();
        heard.Clear();
        _box.Connection.IsConnected = false;
        Assert.Empty(heard); // the old row let go of the connection
        Assert.NotSame(first, computers.Items[1]);
    }

    [Fact]
    public void A_computer_node_says_how_many_terminals_it_has_and_says_it_again_when_that_changes()
    {
        var node = new ComputerNodeViewModel(_box, new MachineRegistry(_here, _box));
        Assert.Equal(2, node.TerminalCount);
        Assert.True(node.ShowsCount);
        Assert.Equal(Localization.Texts.Count(2, Localization.Texts.Tr.Summary_TerminalsOne, Localization.Texts.Tr.Summary_TerminalsMany), node.CountWords);
        Assert.EndsWith(", " + node.CountWords, node.AccessibleName, StringComparison.Ordinal);

        var heard = new List<string?>();
        node.PropertyChanged += (_, e) => heard.Add(e.PropertyName);
        _box.Terminals.Sync(new Dictionary<string, Terminal>());

        Assert.Equal(0, node.TerminalCount);
        Assert.False(node.ShowsCount);
        Assert.DoesNotContain(node.CountWords, node.AccessibleName, StringComparison.Ordinal);
        Assert.Superset(new HashSet<string?> { "TerminalCount", "ShowsCount", "CountWords", "AccessibleName" }, heard.ToHashSet());
    }

    [Fact]
    public void A_computer_node_says_why_it_is_not_connected_and_says_it_again_when_that_changes()
    {
        var node = new ComputerNodeViewModel(_box, new MachineRegistry(_here, _box));
        Assert.Same(_box, node.Machine);
        Assert.Same(_box.Tree.Nodes, node.Nodes);
        Assert.True(node.IsExpanded);
        Assert.False(node.StartsAfterAnother);
        Assert.False(node.IsCurrent);
        var heard = new List<string?>();
        node.PropertyChanged += (_, e) => heard.Add(e.PropertyName);
        var silent = Transport.Unreachable.ExplainAny(new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut),
            "scratch-b", "192.0.2.23", 22, Localization.Texts.Tr.Pair_RefusedSsh);

        _box.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, silent, 3, null));

        Assert.Contains(nameof(ComputerNodeViewModel.AccessibleName), heard);
        var row = node.Row;
        Assert.Contains("did not answer at 192.0.2.23", row.Problem, StringComparison.Ordinal);
        Assert.Equal($"{row.Name}, {row.Detail}, {row.Problem}, {node.CountWords}", node.AccessibleName);
        Assert.Equal(row.Problem, row.Why);
        Assert.Equal(row.Problem, row.Note);
        Assert.False(row.NoteWarns);
        Assert.False(row.IsLocal);
        Assert.True(row.CanReconnect);
        Assert.Same(_box.Connection.RetryCommand, row.Reconnect);
        Assert.Equal(_box.Connection.ActionText, row.ReconnectText);
        Assert.Equal(_box.Connection.ActionIcon, row.ReconnectIcon);

        heard.Clear();
        _box.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connected, null, 0, null));

        Assert.Contains(nameof(ComputerNodeViewModel.AccessibleName), heard);
        Assert.Null(row.Problem);
        Assert.False(row.CanReconnect);
        Assert.Equal($"{row.Name}, {row.Detail}, {node.CountWords}", node.AccessibleName);
    }

    [Fact]
    public async Task One_list_moves_a_computer_that_drops_out_of_the_workspaces_to_the_computers_below()
    {
        // One list is offered only in a window showing every computer (a registry that follows the connections).
        var profile = _box.Active.Profile!;
        _settings.Update(s => s with { Sidebar = SidebarLooks.OneList, Connections = [profile] });
        await _here.Store.UpdateAsync(d => d.AddWorkspace("w-a", "A", "t-a"));
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "B", "t-b"));
        var vm = new MainViewModel(new MachineRegistry(_here, () => [profile], _ => _box), _settings, _ui, () => new QuietView(),
            NullLoggerFactory.Instance, new UpdatesViewModel(new NoUpdateClient("none"), _settings, _ui), new NoWindowLauncher());
        // The registry started box connecting; stopped before the test sets its state, or a late attempt's
        // state change refreshes the window on the supervisor's thread mid-test.
        await _box.Supervisor.DisposeAsync();
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        Assert.True(vm.Sidebar.IsOneList);
        Assert.Equal(["w-a", "w-b"], vm.Sidebar.TreeRoots.OfType<WorkspaceGroupViewModel>().Select(g => g.WorkspaceId));
        Assert.Empty(vm.MachinesPane.AwayComputers);

        _box.Connection.IsConnected = false;

        Assert.Empty(vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>());         // never a computer's row among the workspaces
        Assert.Equal(["w-a"], vm.Sidebar.TreeRoots.OfType<WorkspaceGroupViewModel>().Select(g => g.WorkspaceId));
        Assert.Same(_box, Assert.Single(vm.MachinesPane.AwayComputers).Machine);

        _box.Connection.IsConnected = true;                                 // back: its workspaces return
        Assert.Empty(vm.MachinesPane.AwayComputers);
        Assert.Equal(["w-a", "w-b"], vm.Sidebar.TreeRoots.OfType<WorkspaceGroupViewModel>().Select(g => g.WorkspaceId));
        await vm.CloseAsync();
    }

    [Fact]
    public void The_sidebar_tree_hands_the_computers_it_left_out_to_the_Machines_pane_with_their_core_ids()
    {
        var sidebar = new SidebarTreeViewModel(new MachineRegistry(_here, _box), _settings);
        _box.KnownCoreId = "core-b";
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, false);

        var (away, awayCores) = sidebar.Sync(_here, null, m => m.Terminals.Items.ToList());

        Assert.Equal([_here], sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Select(n => n.Machine));
        Assert.Same(_box, Assert.Single(away).Machine);
        Assert.Equal(["core-b"], awayCores);
    }

    [Fact]
    public void The_sidebar_tree_forgets_the_node_of_a_computer_that_left_the_window()
    {
        var sidebar = new SidebarTreeViewModel(new MachineRegistry(_here, _box), _settings);
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        IReadOnlyList<TerminalItemViewModel> Shown(Machine m) => m.Terminals.Items.ToList();
        ComputerNodeViewModel BoxNode() => sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Single(n => n.Machine == _box);

        sidebar.Sync(_here, null, Shown);
        var first = BoxNode();
        sidebar.Sync(_here, null, Shown);
        Assert.Same(first, BoxNode());                                      // kept while the computer stays

        sidebar.Keep([_here]);                                              // it left (and came back)
        sidebar.Sync(_here, null, Shown);
        Assert.NotSame(first, BoxNode());
    }

    [Fact]
    public void Saved_settings_tell_the_sidebar_its_look_may_have_changed()
    {
        var told = new List<string?>();
        _vm.Sidebar.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        _vm.ApplySettings(fontChanged: false);

        Assert.Contains(nameof(SidebarTreeViewModel.IsOneList), told);
    }

    [Theory]
    [InlineData("t1", null, "t1")]
    [InlineData("@core-b:t1", "core-b", "t1")]
    [InlineData("@core-b:machine/t3", "core-b", "machine/t3")]
    [InlineData("@nocolon", null, "@nocolon")]
    [InlineData("@:t1", null, "@:t1")]
    [InlineData("@a:b", "a", "b")] // the shortest marked value
    [InlineData("@a:", null, "@a:")] // no address after the core
    [InlineData("ab:cd", null, "ab:cd")] // a colon without the mark
    public void A_pane_value_names_a_core_and_an_address(string pane, string? core, string address) =>
        Assert.Equal((core, address), PaneRef.Parse(pane));

    [Fact]
    public void A_pane_value_is_bare_on_its_own_core_and_marked_elsewhere()
    {
        Assert.Equal("t1", PaneRef.Of("t1", "core-a", "core-a"));
        Assert.Equal("@core-b:t1", PaneRef.Of("t1", "core-b", "core-a"));
        Assert.Equal(("core-b", "t1"), PaneRef.Parse(PaneRef.Of("t1", "core-b", "core-a")));
    }

    [Fact]
    public void An_older_build_keeps_another_cores_pane_as_it_is()
    {
        var json = JsonDocument.Parse("""{"v":1,"workspaces":[{"id":"w","name":"W","tabs":[{"id":"t","panes":["t1","@core-b:t2"],"preset":"columns"}]}]}""").RootElement;
        var document = WorkspaceDocument.Parse(json);

        Assert.Equal(["t1", "@core-b:t2"], WorkspaceDocument.Parse(document.ToJson()).Workspaces[0].Tabs[0].Panes);
    }

    [Theory]
    [InlineData("local", null, "PC")]
    [InlineData("profile:scratch-b", "scratch-b", "SB")]
    [InlineData("profile:away", "away", "AW")]
    [InlineData("profile:home lab vm", "home lab vm", "HLV")]
    public void A_badge_is_the_computers_initials(string key, string? name, string text) =>
        Assert.Equal(text, Machine.BadgeText(key, name));

    async Task<NewTerminal.NewTerminalViewModel> OpenNewTerminalAsync()
    {
        (_here.Connection.IsConnected, _box.Connection.IsConnected) = (true, true);
        NewTerminal.NewTerminalViewModel? dialog = null;
        var view = new RecordingShellView();
        _vm.Attach(view);
        view.NewTerminalRequested += d => dialog = d;
        await _vm.NewTerminalCommand.ExecuteAsync(null);
        return Assert.IsType<NewTerminal.NewTerminalViewModel>(dialog);
    }

    NewTerminal.ComputerChoice Box(NewTerminal.NewTerminalViewModel dialog) => dialog.Computers.Single(c => c.Key == _box.Key);

    [Fact]
    public async Task Which_shell_a_computer_runs_is_known_here_without_asking_and_elsewhere_only_from_its_answer()
    {
        var dialog = await OpenNewTerminalAsync();
        // This computer's core gave no answer: its own system is known all the same.
        await Eventually.WaitAsync(() => dialog.AgentWindows is not null);
        Assert.Equal((OperatingSystem.IsWindows(), false), (dialog.AgentWindows, dialog.AgentNoAnswer));

        dialog.Computer = Box(dialog);

        // Another computer that gave none: no line can be quoted for its shell.
        await Eventually.WaitAsync(() => dialog.AgentNoAnswer);
        Assert.Null(dialog.AgentWindows);
    }

    [Fact]
    public async Task Each_computer_recalls_the_agent_last_started_on_it_from_this_device()
    {
        var (hereAgent, boxAgent) = (NewTerminal.AgentStart.All[0].Row.Agent, NewTerminal.AgentStart.All[1].Row.Agent);
        _settings.Update(s => s with
        {
            AgentStarts = new Dictionary<string, AgentStartMemory> { [_here.Key] = new(hereAgent, "--here", null), [_box.Key] = new(boxAgent, "--box", null) },
        });

        var dialog = await OpenNewTerminalAsync();
        Assert.Equal((hereAgent, "--here", true), (dialog.Agent.Template.Row.Agent, dialog.AgentOptions, dialog.IsAgent));

        dialog.IsCommand = true;
        dialog.Computer = Box(dialog);

        // Filled in for that computer; what to start stays the person's choice.
        Assert.Equal((boxAgent, "--box", false), (dialog.Agent.Template.Row.Agent, dialog.AgentOptions, dialog.IsAgent));
    }

    [Fact]
    public async Task An_agent_started_on_another_computer_runs_there_and_is_remembered_for_it()
    {
        var dialog = await OpenNewTerminalAsync();
        dialog.Computer = Box(dialog);
        await Eventually.WaitAsync(() => dialog.AgentNoAnswer);
        dialog.SetAgents(null, windows: false); // as box would answer: a POSIX shell
        dialog.IsAgent = true;
        var agent = dialog.Agent.Template.Row.Agent;

        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Single(_boxActions.Runs);
        Assert.Empty(_hereActions.Runs);
        Assert.Equal(agent, _settings.Current.AgentStarts![_box.Key].Agent);
        Assert.False(_settings.Current.AgentStarts.ContainsKey(_here.Key));
    }

    public async ValueTask DisposeAsync()
    {
        await _vm.CloseAsync();
        foreach (var s in _supervisors)
            await s.DisposeAsync();
        _dir.Dispose();
    }

    sealed class QuietView : ITerminalView
    {
        public object Visual { get; } = new();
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
#pragma warning disable CS0067
        public event Action<ReadOnlyMemory<byte>>? Typed;
        public event Action<ReadOnlyMemory<byte>>? Replied;
        public event Action<bool>? FocusChanged;
        public event Action<ushort, ushort>? Resized;
#pragma warning restore CS0067
    }
}
