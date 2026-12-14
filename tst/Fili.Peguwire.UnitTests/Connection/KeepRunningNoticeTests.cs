using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>22d #23: the phone's background notice says a line is lost instead of that it watches.</summary>
public sealed class KeepRunningNoticeTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-notice-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>Records what the notice was told.</summary>
    sealed class Told : ISystemNotifications
    {
        public readonly List<bool> Lost = [];
        public bool OnByDefault => true;
        public bool CanKeepRunning => true;
        public void Show(string key, string title, string body, string? open) { }
        public void Withdraw(string key) { }
        public void KeepRunning(bool on) { }
        public void KeepRunningLost(bool lost) { lock (Lost) Lost.Add(lost); }
        public bool? Last { get { lock (Lost) return Lost.Count == 0 ? null : Lost[^1]; } }
    }

    [Fact]
    public async Task A_line_lost_and_waiting_for_the_person_turns_the_notice_once_and_only_then()
    {
        var core = new ScriptedCore();
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var options = new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1, MirrorTerminals = false };
        await using var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(null);
        var machine = new Machine(Machine.LocalKey, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), settings, ui, active),
            new TerminalListViewModel(ui), new WorkspaceStore(new MachineRegistryTests.NoDocuments(), ui), new MachinesViewModel(new MachineRegistryTests.NoMachines(), ui, NullLogger.Instance),
            new MachineRegistryTests.NoActions());
        using var computers = new MachineRegistry(machine);
        var told = new Told();
        new KeepRunningNotice(computers, told).Start();

        supervisor.Start();
        await WebGatewayTests.WaitAsync(() => supervisor.State == HerdrConnectionState.Connected);
        Assert.False(told.Last); // watching

        await core.DisposeAsync(); // the line drops; the next dial finds nothing
        await WebGatewayTests.WaitAsync(() => told.Last == true);
        Assert.True(CarrierWatch.WaitsForPerson(supervisor.StateDetails));
        lock (told.Lost)
            Assert.Equal([false, true], told.Lost); // said once each, never repeated
    }

    /// <summary>A computer on <paramref name="carrier"/>, as the window makes one.</summary>
    Machine On(HerdrNet.Transport.IHerdrTransport carrier, string key, ConnectionProfile? profile, SettingsStore settings, InlineDispatcher ui)
    {
        var options = new HerdrOptions { Carrier = carrier, FirstAttempts = 1, MirrorTerminals = false };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        return new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), settings, ui, active),
            new TerminalListViewModel(ui), new WorkspaceStore(new MachineRegistryTests.NoDocuments(), ui), new MachinesViewModel(new MachineRegistryTests.NoMachines(), ui, NullLogger.Instance),
            new MachineRegistryTests.NoActions());
    }

    [Fact]
    public async Task A_lost_computer_that_is_removed_no_longer_keeps_the_notice_saying_lost()
    {
        await using var core = new ScriptedCore();
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        List<ConnectionProfile> profiles = [new("box", "ssh box hc connect")];
        var here = On(core.Transport, Machine.LocalKey, null, settings, ui);
        using var computers = new MachineRegistry(here, () => profiles, p => On(new MachineRegistryTests.Nowhere(), Machine.ProfileKey(p.Name), p, settings, ui));
        here.Supervisor.Start();
        await WebGatewayTests.WaitAsync(() => here.Supervisor.State == HerdrConnectionState.Connected);
        var told = new Told();
        new KeepRunningNotice(computers, told).Start();
        Assert.False(told.Last);

        computers.Reconcile(); // box joins; its line never answers
        await WebGatewayTests.WaitAsync(() => told.Last == true);

        profiles = [];
        computers.Reconcile(); // box leaves (Settings); this computer is still connected
        Assert.Equal(false, told.Last);
        await Task.Delay(200); // box's supervisor, disposed as it left, says nothing more
        Assert.Equal(false, told.Last);
    }
}
