using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A phone's app back in front dials again, once per trip, each computer waiting for the person, and one whose
/// loss is noticed within the grace after coming back (owner, 2026-11-30; ADR-0011).
/// </summary>
public sealed class ResumeReconnectTests : IAsyncDisposable
{
    static CancellationToken Token => TestContext.Current.CancellationToken;
    readonly TempFolder _dir = new("peguwire-resume-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    readonly Clock _clock = new();

    public ResumeReconnectTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Never connects; counts its attempts.</summary>
    sealed class Away : IHerdrTransport
    {
        int _attempts;
        public int Attempts => Volatile.Read(ref _attempts);
        public string Description => "away";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _attempts);
            throw new HerdrConnectionException("away");
        }
    }

    /// <summary>Like <see cref="Away"/>, each attempt failing only once <paramref name="gate"/> is open.</summary>
    sealed class Held(TaskCompletionSource gate) : IHerdrTransport
    {
        int _attempts;
        public int Attempts => Volatile.Read(ref _attempts);
        public string Description => "held";

        public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _attempts);
            await gate.Task.WaitAsync(cancellationToken);
            throw new HerdrConnectionException("held");
        }
    }

    Machine Make(string key, IHerdrTransport carrier, ConnectionProfile? profile = null)
    {
        var options = new HerdrOptions { Carrier = carrier, FirstAttempts = 1, MirrorTerminals = false, ReconnectDelays = [TimeSpan.FromMilliseconds(10)] };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        var machine = new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments { Away = true }, _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        _made.Add(machine);
        return machine;
    }

    static async Task WaitingAsync(Machine machine, Away carrier, int attempts) =>
        await Eventually.WaitAsync(() => CarrierWatch.WaitsForPerson(machine.Supervisor.StateDetails) && carrier.Attempts == attempts);

    [Fact]
    public async Task Coming_back_dials_each_computer_waiting_for_the_person_once_and_no_other()
    {
        var (waiting, idle) = (new Away(), new Away());
        var first = Make(Machine.LocalKey, waiting);
        var second = Make(Machine.ProfileKey("idle"), idle);
        var resume = new ResumeReconnect(new MachineRegistry(first, second), _clock);
        resume.Start();
        first.Supervisor.Start();
        await WaitingAsync(first, waiting, 1);

        resume.Resumed();

        // The dial at resume is that computer's one attempt of the trip (D110): failing again inside the grace,
        // it waits for the person.
        await WaitingAsync(first, waiting, 2);
        await Task.Delay(300, Token);
        Assert.Equal(2, waiting.Attempts);
        Assert.Equal(0, idle.Attempts);
        Assert.Equal(HerdrConnectionState.Stopped, second.Supervisor.State);
    }

    [Fact]
    public async Task A_loss_noticed_within_the_grace_is_dialled_again_once_per_trip()
    {
        var carrier = new Away();
        var machine = Make(Machine.LocalKey, carrier);
        var resume = new ResumeReconnect(new MachineRegistry(machine), _clock);
        resume.Start();

        resume.Resumed();
        _clock.Now += ResumeReconnect.Grace;
        machine.Supervisor.Start();

        await WaitingAsync(machine, carrier, 2);
        await Task.Delay(200, Token);
        Assert.Equal(2, carrier.Attempts);
    }

    [Fact]
    public async Task Each_trip_back_dials_once_again()
    {
        var carrier = new Away();
        var machine = Make(Machine.LocalKey, carrier);
        var resume = new ResumeReconnect(new MachineRegistry(machine), _clock);
        resume.Start();
        machine.Supervisor.Start();
        await WaitingAsync(machine, carrier, 1);

        resume.Resumed();
        await WaitingAsync(machine, carrier, 2);
        _clock.Now += TimeSpan.FromMinutes(5);
        resume.Resumed();
        await WaitingAsync(machine, carrier, 3);

        await Task.Delay(300, Token);
        Assert.Equal(3, carrier.Attempts);
    }

    [Fact]
    public async Task Two_computers_lost_within_one_grace_are_each_dialled_again_once()
    {
        var (one, two) = (new Away(), new Away());
        var first = Make(Machine.LocalKey, one);
        var second = Make(Machine.ProfileKey("two"), two);
        var resume = new ResumeReconnect(new MachineRegistry(first, second), _clock);
        resume.Start();

        resume.Resumed();
        first.Supervisor.Start();
        await WaitingAsync(first, one, 2);
        second.Supervisor.Start();
        await WaitingAsync(second, two, 2);

        await Task.Delay(300, Token);
        Assert.Equal((2, 2), (one.Attempts, two.Attempts));
    }

    [Fact]
    public async Task A_computer_lost_before_it_is_followed_is_still_dialled_again_once()
    {
        var carrier = new Away();
        List<ConnectionProfile> profiles = [];
        using var registry = new MachineRegistry(Make(Machine.LocalKey, new Away()), () => profiles,
            p => Make(Machine.ProfileKey(p.Name), carrier, p));
        Machine? box = null;
        // The registry starts a new computer before it says one came: here its first attempt has failed and it
        // waits for the person before the resume hears of it.
        registry.Changed += () =>
        {
            box = registry.Find(Machine.ProfileKey("box"));
            Assert.True(SpinWait.SpinUntil(() => CarrierWatch.WaitsForPerson(box!.Supervisor.StateDetails), TimeSpan.FromSeconds(5)));
        };
        var resume = new ResumeReconnect(registry, _clock);
        resume.Start();

        resume.Resumed();
        profiles = [new ConnectionProfile("box", "ssh box hc connect")];
        registry.Reconcile();

        await WaitingAsync(box!, carrier, 2);
        await Task.Delay(300, Token);
        Assert.Equal(2, carrier.Attempts);
    }

    [Fact]
    public async Task A_loss_noticed_after_the_grace_waits_for_the_person()
    {
        var carrier = new Away();
        var machine = Make(Machine.LocalKey, carrier);
        var resume = new ResumeReconnect(new MachineRegistry(machine), _clock);
        resume.Start();

        resume.Resumed();
        _clock.Now += ResumeReconnect.Grace + TimeSpan.FromMilliseconds(1);
        machine.Supervisor.Start();

        await WaitingAsync(machine, carrier, 1);
        await Task.Delay(200, Token);
        Assert.Equal(1, carrier.Attempts);
    }

    [Fact]
    public async Task Without_coming_back_a_loss_waits_for_the_person()
    {
        var carrier = new Away();
        var machine = Make(Machine.LocalKey, carrier);
        new ResumeReconnect(new MachineRegistry(machine), _clock).Start();

        machine.Supervisor.Start();

        await WaitingAsync(machine, carrier, 1);
        await Task.Delay(200, Token);
        Assert.Equal(1, carrier.Attempts);
    }

    [Fact]
    public async Task A_computer_saved_after_the_start_is_followed_too()
    {
        // The registry starts a new computer before it says one came: its first attempt is held until then.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var carrier = new Held(gate);
        List<ConnectionProfile> profiles = [];
        using var registry = new MachineRegistry(Make(Machine.LocalKey, new Away()), () => profiles,
            p => Make(Machine.ProfileKey(p.Name), carrier, p));
        var resume = new ResumeReconnect(registry, _clock);
        resume.Start();
        registry.Changed += () => gate.TrySetResult(); // after the resume's own handler

        resume.Resumed();
        profiles = [new ConnectionProfile("box", "ssh box hc connect")];
        registry.Reconcile();

        await Eventually.WaitAsync(() => carrier.Attempts == 2);
        await Task.Delay(200, Token);
        Assert.Equal(2, carrier.Attempts);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var m in _made)
            await m.Supervisor.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        _dir.Dispose();
    }
}
