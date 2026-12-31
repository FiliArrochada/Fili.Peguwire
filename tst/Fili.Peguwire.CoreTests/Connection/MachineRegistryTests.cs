using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>A desktop window's computers follow the saved connections (docs/design/16, phase B).</summary>
public sealed class MachineRegistryTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-registry-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    List<ConnectionProfile> _profiles = [];

    public MachineRegistryTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    /// <summary>A computer whose connection never answers: nothing is run, nothing is reached.</summary>
    Machine Make(string key, ConnectionProfile? profile, IHerdrTransport? carrier = null)
    {
        var options = new HerdrOptions { Carrier = carrier ?? new Nowhere(), FirstAttempts = 1, MirrorTerminals = false };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        var machine = new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments { Away = true }, _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        _made.Add(machine);
        return machine;
    }

    MachineRegistry Registry() =>
        new(Make(Machine.LocalKey, null), () => _profiles, p => Make(Machine.ProfileKey(p.Name), p));

    [Fact]
    public void Saved_connections_join_after_this_computer_in_the_persons_order()
    {
        _profiles = [new("box", "ssh box hc connect"), new("vm", "ssh vm hc connect")];
        using var registry = Registry();
        var changed = 0;
        registry.Changed += () => changed++;

        registry.Reconcile();

        Assert.Equal([Machine.LocalKey, "profile:box", "profile:vm"], registry.All.Select(m => m.Key));
        Assert.Equal(1, changed);
        Assert.True(registry.ShowsComputers);
    }

    [Fact]
    public void This_computers_core_is_found_and_a_one_computer_run_of_a_saved_connection_has_none()
    {
        _profiles = [new("box", "ssh box hc connect")];
        using var registry = Registry();
        registry.Reconcile();
        Assert.Same(registry.Primary, registry.Local);
        Assert.Equal(Machine.LocalKey, registry.Local!.Key);

        // --profile box: the window's first computer is box, and this computer's core is not in it.
        using var remoteOnly = new MachineRegistry(Make(Machine.ProfileKey("box"), new("box", "ssh box hc connect")));
        Assert.Null(remoteOnly.Local);
    }

    [Fact]
    public void A_removed_connection_leaves_a_changed_one_is_made_again_and_this_computer_stays()
    {
        _profiles = [new("box", "ssh box hc connect"), new("vm", "ssh vm hc connect")];
        using var registry = Registry();
        registry.Reconcile();
        var box = registry.Find("profile:box");

        _profiles = [new("box", "ssh -p 2222 box hc connect")];
        registry.Reconcile();

        Assert.Equal([Machine.LocalKey, "profile:box"], registry.All.Select(m => m.Key));
        Assert.NotSame(box, registry.Find("profile:box"));
        Assert.Equal(Machine.LocalKey, registry.Primary.Key);
    }

    [Fact]
    public void Nothing_changes_when_the_connections_did_not()
    {
        _profiles = [new("box", "ssh box hc connect")];
        using var registry = Registry();
        registry.Reconcile();
        var changed = 0;
        registry.Changed += () => changed++;

        registry.Reconcile();

        Assert.Equal(0, changed);
    }

    [Fact]
    public void A_connection_without_a_usable_command_is_left_out()
    {
        _profiles = [new("broken", "ssh 'box"), new("box", "ssh box hc connect")];
        using var registry = Registry();

        registry.Reconcile();

        Assert.Equal([Machine.LocalKey, "profile:box"], registry.All.Select(m => m.Key));
    }

    [Fact]
    public void A_computer_joined_by_a_code_is_one_more_computer_though_it_has_no_command()
    {
        _profiles = [new("joined", "") { Paired = new("joined", "10.0.0.5", 22, "me", "ssh-ed25519 AAAA", "a1", "ssh") }];
        using var registry = Registry();

        registry.Reconcile();

        Assert.Equal([Machine.LocalKey, "profile:joined"], registry.All.Select(m => m.Key));
        Assert.True(registry.All[1].Active.IsRemote);
    }

    [Fact]
    public void Changing_only_a_badge_keeps_the_connection()
    {
        _profiles = [new("box", "ssh box hc connect")];
        using var registry = Registry();
        registry.Reconcile();
        var box = registry.Find("profile:box");

        _profiles = [new("box", "ssh box hc connect") { Badge = "BX", Accent = 1 }];
        registry.Reconcile();

        Assert.Same(box, registry.Find("profile:box"));
    }

    /// <summary>
    /// The window over <paramref name="registry"/>, its computers' supervisors stopped once it has started them: their
    /// first attempt fails on another thread, and a failure landing after the test set a state would undo it mid-test.
    /// </summary>
    async Task<MainViewModel> WindowAsync(MachineRegistry registry)
    {
        var vm = new MainViewModel(registry, _settings, _ui, () => throw new InvalidOperationException("no pane attaches here"), NullLoggerFactory.Instance,
            new Fili.Peguwire.Updates.UpdatesViewModel(new Fili.Peguwire.Updates.NoUpdateClient("none"), _settings, _ui), new NoWindowLauncher());
        foreach (var machine in registry.All)
            await machine.Supervisor.DisposeAsync();
        return vm;
    }

    [Fact]
    public async Task The_window_opens_on_the_computer_shown_last_and_takes_each_badge_from_settings()
    {
        _profiles = [new("box", "ssh box hc connect") { Badge = "bx", Accent = 2 }];
        _settings.Update(s => s with { LastComputer = "profile:box", Connections = _profiles, LocalBadge = "ME" });
        using var registry = Registry();

        var vm = await WindowAsync(registry);
        foreach (var machine in registry.All)
            machine.Connection.IsConnected = true;   // a computer not connected has no node (D99)

        var nodes = vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().ToList();
        Assert.Equal([false, true], nodes.Select(n => n.IsCurrent));
        Assert.Equal(("ME", "BX", 2), (registry.Primary.Badge.Text, nodes[1].Machine.Badge.Text, nodes[1].Machine.Badge.Accent));
        Assert.True(vm.Sidebar.ShowsComputerNodes);
        await vm.CloseAsync();
    }

    [Fact]
    public async Task One_list_puts_each_computer_that_is_away_below_the_tree_never_among_the_workspaces()
    {
        _profiles = [new("box", "ssh box hc connect")];
        _settings.Update(s => s with { Sidebar = SidebarLooks.OneList, Connections = _profiles });
        using var registry = Registry();

        var vm = await WindowAsync(registry);

        Assert.True(vm.Sidebar.IsOneList);
        Assert.False(vm.Sidebar.ShowsComputerNodes);                     // the header says Workspaces again
        Assert.Empty(vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>());   // neither is connected: no computer row in the list
        Assert.Equal([Machine.LocalKey, "profile:box"], vm.MachinesPane.AwayComputers.Select(r => r.Machine.Key));
        Assert.True(vm.MachinesPane.HasAwayComputers);
        // Its line (D81) reconnects as its connection's banner does: the same command, words and icon.
        IComputerLine box = vm.MachinesPane.AwayComputers[1];
        var connection = vm.MachinesPane.AwayComputers[1].Machine.Connection;
        Assert.Same(connection.RetryCommand, box.Reconnect);
        Assert.Equal((connection.ActionText, connection.ActionIcon, false), (box.ReconnectText, box.ReconnectIcon, box.NoteWarns));
        await vm.CloseAsync();
    }

    /// <summary>
    /// With a node per computer too, one that is not connected leaves the tree for the computers below it, with its
    /// Reconnect, and comes back once connected (owner, D99): never a row sticking out among the connected ones.
    /// </summary>
    [Fact]
    public async Task A_node_per_computer_puts_one_not_connected_below_the_tree_until_it_connects()
    {
        _profiles = [new("box", "ssh box hc connect")];
        _settings.Update(s => s with { Connections = _profiles });
        using var registry = Registry();
        var vm = await WindowAsync(registry);
        var box = registry.All.Single(m => m.Key == "profile:box");
        string[] Nodes() => vm.Sidebar.TreeRoots.OfType<ComputerNodeViewModel>().Select(n => n.Machine.Key).ToArray();
        string[] Away() => vm.MachinesPane.AwayComputers.Select(r => r.Machine.Key).ToArray();

        Assert.True(vm.Sidebar.ShowsComputerNodes);
        Assert.Empty(Nodes());                                      // neither is connected yet
        Assert.Equal([Machine.LocalKey, "profile:box"], Away());
        Assert.True(vm.MachinesPane.HasAwayComputers);
        Assert.True(vm.MachinesPane.ShowsMachinesPane);                         // they wait in the Machines pane, counted in its heading
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 2), vm.MachinesPane.MachinesPaneHeader);

        registry.Primary.Connection.IsConnected = true;
        Assert.Equal([Machine.LocalKey], Nodes());
        Assert.Equal(["profile:box"], Away());
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 1), vm.MachinesPane.MachinesPaneHeader);

        box.Connection.IsConnected = true;
        Assert.Equal([Machine.LocalKey, "profile:box"], Nodes());
        Assert.Empty(Away());
        Assert.False(vm.MachinesPane.HasAwayComputers);
        Assert.False(vm.MachinesPane.ShowsMachinesPane);                        // no machine of the core's either
        Assert.Equal(Tr.Machines_Header, vm.MachinesPane.MachinesPaneHeader);

        box.Connection.IsConnected = false;                         // drops: below the tree again
        Assert.Equal([Machine.LocalKey], Nodes());
        Assert.Equal(["profile:box"], Away());
        await vm.CloseAsync();
    }

    [Fact]
    public void A_fixed_registry_shows_one_computer_and_ignores_the_connections()
    {
        _profiles = [new("box", "ssh box hc connect")];
        using var registry = new MachineRegistry(Make(Machine.LocalKey, null));

        registry.Reconcile();

        Assert.Single(registry.All);
        Assert.False(registry.ShowsComputers);
    }

    public void Dispose()
    {
        foreach (var m in _made)
            m.Supervisor.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
        _dir.Dispose();
    }

    internal sealed class Nowhere : IHerdrTransport
    {
        public string Description => "nowhere";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new IOException("No route to host.");
    }

    /// <summary>Counts every dial of the computers it carries; none answers.</summary>
    sealed class Counting : IHerdrTransport
    {
        int _dials;
        public int Dials => Volatile.Read(ref _dials);
        public string Description => "counting";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _dials);
            throw new IOException("No route to host.");
        }
    }

    /// <summary>A window that keeps disconnections as Settings does (<see cref="ConnectionProfile.Turned"/>), its computers on <paramref name="carrier"/>.</summary>
    MachineRegistry TurningRegistry(IHerdrTransport carrier) =>
        new(Make(Machine.LocalKey, null), () => _profiles, p => Make(Machine.ProfileKey(p.Name), p, carrier),
            (p, off) => _profiles = ConnectionProfile.Turned(_profiles, p, off));

    [Fact]
    public async Task A_computer_the_person_disconnected_is_never_dialled_even_after_a_restart_until_they_connect_it()
    {
        // D124: "i wnat to disconnect it, and not connect until i [do] it".
        var carrier = new Counting();
        _profiles = [new("box", "ssh box hc connect") { Off = true }];
        using (var registry = TurningRegistry(carrier))
        {
            registry.Reconcile();
            var box = registry.Find("profile:box")!;
            Assert.True(box.IsOff);
            Assert.Equal(Tr.Conn_TurnedOff, box.Connection.Footer);
            Assert.Equal(Tr.Conn_Connect, box.Connection.ActionText);
            Assert.False(registry.CanTurnOff(box));
            await Task.Delay(200);
            Assert.Equal(0, carrier.Dials);
        }

        // A restart reads the same connections: still not dialled.
        using var again = TurningRegistry(carrier);
        again.Reconcile();
        await Task.Delay(200);
        Assert.Equal(0, carrier.Dials);

        // Its Connect (the Machines pane's button) brings it back: a new computer, dialled, and so saved.
        again.Find("profile:box")!.Connection.RetryCommand.Execute(null);
        var back = again.Find("profile:box")!;
        Assert.False(back.IsOff);
        Assert.Null(_profiles.Single().Off);
        for (var i = 0; i < 100 && carrier.Dials == 0; i++)
            await Task.Delay(20);
        Assert.True(carrier.Dials > 0);
    }

    [Fact]
    public void Disconnect_leaves_a_saved_connections_computer_and_keeps_it_so_but_never_this_computer()
    {
        _profiles = [new("box", "ssh box hc connect"), new("vm", "ssh vm hc connect")];
        using var registry = TurningRegistry(new Nowhere());
        registry.Reconcile();
        var box = registry.Find("profile:box")!;
        var changed = 0;
        registry.Changed += () => changed++;
        Assert.True(registry.CanTurnOff(box));
        Assert.False(registry.CanTurnOff(registry.Primary));

        registry.Turn(box, off: true);

        Assert.Equal(1, changed);
        Assert.NotSame(box, registry.Find("profile:box"));
        Assert.True(registry.Find("profile:box")!.IsOff);
        Assert.Equal([true, null], _profiles.Select(p => p.Off));
        // This computer is never disconnected this way: nothing to keep it in.
        registry.Turn(registry.Primary, off: true);
        Assert.False(registry.Primary.IsOff);
        Assert.Equal(1, changed);
    }
}
