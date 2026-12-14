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
}
