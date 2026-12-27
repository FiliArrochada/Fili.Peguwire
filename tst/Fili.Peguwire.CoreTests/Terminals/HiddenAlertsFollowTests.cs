using System.Text;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Out of sight, every computer's own list of terminals is watched (design 22 step 4): a change while the app is
/// hidden is looked at once a burst settles, and a computer that connects later, or is saved later, is watched too.
/// </summary>
public sealed class HiddenAlertsFollowTests : IAsyncDisposable
{
    const uint Events = 7;
    static CancellationToken Token => TestContext.Current.CancellationToken;
    readonly TempFolder _dir = new("peguwire-hidden-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    readonly List<ScriptedCore> _cores = [];
    readonly RecordingNotifications _phone = new();
    readonly RecordingLogger _log = new(LogLevel.Debug);
    readonly AlertDesk _desk;

    public HiddenAlertsFollowTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        _desk = new AlertDesk(() => _phone, () => true);
    }

    static string Agent(string status) =>
        ScriptedCore.TerminalJson("t1").Replace("\"reported\":false", $$"""
            "reported":true,"status":{"state":"{{status}}"}
            """.Trim(), StringComparison.Ordinal);

    /// <summary>A core whose events carry one agent's terminal, working at first.</summary>
    ScriptedCore Core()
    {
        var core = new ScriptedCore();
        core.Answers[HerdrMethods.EventsSubscribe] = _ => new($$"""{"seq":1,"terminals":[{{Agent("working")}}],"channel":{{Events}}}""");
        _cores.Add(core);
        return core;
    }

    static Task SayAsync(ScriptedCore core, long seq, string status) =>
        core.SendAsync(Events, ScriptedCore.Kind.Data, Encoding.UTF8.GetBytes(
            "{\"jsonrpc\":\"2.0\",\"method\":\"missed\",\"params\":{\"seq\":" + seq + ",\"terminals\":[" + Agent(status) + "]}}\n"));

    Machine Make(string key, ScriptedCore core, ConnectionProfile? profile = null)
    {
        var options = new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1, MirrorTerminals = true };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        var machine = new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments { Away = true }, _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        _made.Add(machine);
        return machine;
    }

    static async Task ConnectedAsync(Machine machine)
    {
        machine.Supervisor.Start();
        await machine.Supervisor.WaitForConnectionAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
        await Eventually.WaitAsync(() => machine.Supervisor.Mirror?.Terminals.Count == 1);
    }

    int Looks()
    {
        lock (_log.Lines)
            return _log.Lines.Count(l => l.Text.StartsWith("Hidden look:", StringComparison.Ordinal));
    }

    /// <summary>The first look sees the agent working, the next sees it needing the person.</summary>
    async Task NeedsYouAsync(ScriptedCore core)
    {
        await SayAsync(core, 2, "working");
        await Eventually.WaitAsync(() => Looks() >= 1);
        await SayAsync(core, 3, "blocked");
    }

    [Fact]
    public async Task Out_of_sight_an_agent_coming_to_need_the_person_reaches_the_system_with_no_window()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core);
        await ConnectedAsync(machine);
        using var hidden = new HiddenAlerts(new MachineRegistry(machine), _desk, _log);
        hidden.Start();
        _desk.Hidden = true;

        await NeedsYouAsync(core);

        await Eventually.WaitAsync(() => _phone.Shown.Count == 1);
        Assert.Equal(Machine.LocalKey + "/t1", _phone.Shown[0].Key); // its computer named: the row knows its owner
    }

    [Fact]
    public async Task In_front_a_change_is_not_looked_at_here()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core);
        await ConnectedAsync(machine);
        using var hidden = new HiddenAlerts(new MachineRegistry(machine), _desk, _log);
        hidden.Start();

        await SayAsync(core, 2, "working");
        await SayAsync(core, 3, "blocked");
        await Eventually.WaitAsync(() => machine.Supervisor.Mirror!.Seq == 3);
        await Task.Delay(500, Token);

        Assert.Equal(0, Looks());
        Assert.Empty(_phone.Shown);
    }

    [Fact]
    public async Task A_burst_of_changes_is_looked_at_once()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core);
        await ConnectedAsync(machine);
        using var hidden = new HiddenAlerts(new MachineRegistry(machine), _desk, _log);
        hidden.Start();
        _desk.Hidden = true;

        for (var seq = 2; seq < 7; seq++)
            await SayAsync(core, seq, "working");
        await Eventually.WaitAsync(() => machine.Supervisor.Mirror!.Seq == 6);
        await Task.Delay(500, Token);

        Assert.Equal(1, Looks());

        // Settled: the next change is looked at again.
        await SayAsync(core, 7, "working");
        await Eventually.WaitAsync(() => Looks() == 2);
    }

    [Fact]
    public async Task A_computer_that_connects_after_the_start_is_watched_once_it_does()
    {
        var core = Core();
        var machine = Make(Machine.LocalKey, core);
        using var hidden = new HiddenAlerts(new MachineRegistry(machine), _desk, _log);
        hidden.Start();
        _desk.Hidden = true;

        await ConnectedAsync(machine);
        await NeedsYouAsync(core);

        await Eventually.WaitAsync(() => _phone.Shown.Count == 1);
    }

    [Fact]
    public async Task A_computer_saved_after_the_start_is_watched_too()
    {
        var core = Core();
        List<ConnectionProfile> profiles = [];
        using var registry = new MachineRegistry(Make(Machine.LocalKey, Core()), () => profiles, p => Make(Machine.ProfileKey(p.Name), core, p));
        using var hidden = new HiddenAlerts(registry, _desk, _log);
        hidden.Start();
        _desk.Hidden = true;

        var box = await SavedAsync(registry, () => profiles = [new ConnectionProfile("box", "ssh box hc connect")]);
        await NeedsYouAsync(core);

        await Eventually.WaitAsync(() => _phone.Shown.Count == 1);
    }

    [Fact]
    public async Task Once_the_watch_ends_a_computer_saved_later_is_not_watched()
    {
        var core = Core();
        List<ConnectionProfile> profiles = [];
        using var registry = new MachineRegistry(Make(Machine.LocalKey, Core()), () => profiles, p => Make(Machine.ProfileKey(p.Name), core, p));
        var hidden = new HiddenAlerts(registry, _desk, _log);
        hidden.Start();
        _desk.Hidden = true;

        hidden.Dispose();
        var box = await SavedAsync(registry, () => profiles = [new ConnectionProfile("box", "ssh box hc connect")]);
        await SayAsync(core, 2, "working");
        await Eventually.WaitAsync(() => box.Supervisor.Mirror!.Seq == 2);
        await Task.Delay(500, Token);

        Assert.Equal(0, Looks());
    }

    static async Task<Machine> SavedAsync(MachineRegistry registry, Action save)
    {
        save();
        registry.Reconcile();
        var box = registry.Find(Machine.ProfileKey("box"))!;
        await box.Supervisor.WaitForConnectionAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
        await Eventually.WaitAsync(() => box.Supervisor.Mirror?.Terminals.Count == 1);
        return box;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var m in _made)
            await m.Supervisor.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        foreach (var core in _cores)
            await core.DisposeAsync();
        _dir.Dispose();
    }
}
