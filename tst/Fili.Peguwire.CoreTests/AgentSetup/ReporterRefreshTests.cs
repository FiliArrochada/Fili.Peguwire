using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Each computer's reporter is refreshed when it connects (D23): every computer in the window, those added
/// later too, once per connection, and a computer that refuses costs only a line in the log.
/// </summary>
public sealed class ReporterRefreshTests : IAsyncDisposable
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    readonly TempFolder _dir = new("peguwire-refresh-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    readonly List<ScriptedCore> _cores = [];
    readonly RecordingLogger _log = new(LogLevel.Debug);

    public ReporterRefreshTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    /// <summary>A core whose <c>machine.exec</c>, the first thing a refresh asks, is refused.</summary>
    ScriptedCore Core()
    {
        var core = new ScriptedCore();
        core.Answers[HerdrMethods.MachineExec] = _ => ScriptedCore.Scripted.Fails("internal", "refused here");
        _cores.Add(core);
        return core;
    }

    Machine Make(string key, IHerdrTransport carrier, ConnectionProfile? profile = null)
    {
        var options = new HerdrOptions { Carrier = carrier, FirstAttempts = 1, MirrorTerminals = false };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        var machine = new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments { Away = true }, _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        _made.Add(machine);
        return machine;
    }

    static int Asked(ScriptedCore core)
    {
        lock (core.Requests)
            return core.Requests.Count(r => r.Method == HerdrMethods.MachineExec);
    }

    static async Task Until(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(10, limit.Token);
    }

    static async Task ConnectedAsync(Machine machine)
    {
        machine.Supervisor.Start();
        await machine.Supervisor.WaitForConnectionAsync().WaitAsync(Timeout);
    }

    ReporterRefresh Refresh(MachineRegistry registry) => new(registry, new Binaries(), _log);

    bool Refused()
    {
        lock (_log.Lines)
            return _log.Lines.Any(l => l.Level == LogLevel.Debug && l.Text.StartsWith("Reporter not refreshed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_computer_connected_before_the_start_is_refreshed_at_once_and_a_refusal_costs_only_a_line()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core.Transport);
        await ConnectedAsync(machine);

        Refresh(new MachineRegistry(machine)).Start();

        await Until(() => Asked(core) == 1 && Refused());
        Assert.Equal(HerdrConnectionState.Connected, machine.Supervisor.State);
    }

    [Fact]
    public async Task A_computer_not_yet_connected_is_refreshed_when_it_connects()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core.Transport);

        Refresh(new MachineRegistry(machine)).Start();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(0, Asked(core));
        Assert.False(Refused());

        await ConnectedAsync(machine);
        await Until(() => Asked(core) == 1 && Refused());
    }

    [Fact]
    public async Task A_computer_saved_after_the_start_is_followed_too_and_each_only_once()
    {
        var first = Core();
        var second = Core();
        List<ConnectionProfile> profiles = [];
        var carriers = new Dictionary<string, IHerdrTransport> { ["one"] = first.Transport, ["two"] = second.Transport };
        using var registry = new MachineRegistry(Make(Machine.LocalKey, new MachineRegistryTests.Nowhere()), () => profiles,
            p => Make(Machine.ProfileKey(p.Name), carriers[p.Name], p));
        Refresh(registry).Start();

        profiles = [new ConnectionProfile("one", "ssh one hc connect")];
        registry.Reconcile();
        await Until(() => Asked(first) == 1);

        // The window changes again: the computer already followed is not refreshed a second time.
        profiles = [new ConnectionProfile("one", "ssh one hc connect"), new ConnectionProfile("two", "ssh two hc connect")];
        registry.Reconcile();
        await Until(() => Asked(second) == 1);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.Equal(1, Asked(first));
        Assert.Equal(1, Asked(second));
    }

    [Fact]
    public async Task A_test_run_leaves_every_computers_reporter_alone()
    {
        // D123: a --session run on a scratch core shares the person's own Peguwire folder; it must not replace the
        // reporter their agents run, connected at the start or later.
        var core = Core();
        var machine = Make(Machine.LocalKey, core.Transport);
        await ConnectedAsync(machine);
        var later = Core();
        List<ConnectionProfile> profiles = [];
        using var registry = new MachineRegistry(machine, () => profiles, p => Make(Machine.ProfileKey(p.Name), later.Transport, p));

        new ReporterRefresh(registry, new Binaries(), _log, testRun: true).Start();
        profiles = [new ConnectionProfile("one", "ssh one hc connect")];
        registry.Reconcile();
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(0, Asked(core));
        Assert.Equal(0, Asked(later));
        Assert.False(Refused());
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var m in _made)
            await m.Supervisor.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        foreach (var core in _cores)
            await core.DisposeAsync();
        _dir.Dispose();
    }

    sealed class Binaries : IReporterBinaries
    {
        public byte[]? For(string rid) => [1, 2, 3];
        public Version? Version => new(1, 0, 0);
    }
}
