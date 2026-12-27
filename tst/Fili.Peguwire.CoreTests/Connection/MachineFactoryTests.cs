using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>Another computer's machine, built from its saved connection (docs/design/16, 17; ADR-0016).</summary>
public sealed class MachineFactoryTests : IDisposable
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    readonly TempFolder _dir = new("peguwire-factory-");
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];

    public MachineFactoryTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    static PairedMachine Joined(string name = "den") =>
        new(name, "den.example", 22, "me", "ssh-ed25519 AAAA", "pair-1", "ssh");

    Machine Create(ConnectionProfile profile, IJoinedCarriers? carriers = null, ICommandEnvironment? commands = null)
    {
        var machine = new MachineFactory(_settings, new InlineDispatcher(), NullLoggerFactory.Instance, CoreAccess.Available,
            carriers, commands).Create(profile);
        _made.Add(machine);
        return machine;
    }

    [Fact]
    public void Every_connection_asks_the_core_for_the_six_methods_Peguwire_uses()
    {
        var options = MachineFactory.ConnectionOptions();

        Assert.Equal(
            new[] { HerdrMethods.TerminalAttach, HerdrMethods.EventsSubscribe, HerdrMethods.TerminalList,
                    HerdrMethods.DocGet, HerdrMethods.DocSet, HerdrMethods.TerminalLabel },
            options.RequiredMethods);
        Assert.NotSame(options, MachineFactory.ConnectionOptions());
    }

    [Fact]
    public void A_command_whose_head_can_ask_gets_the_questions_and_time_to_answer()
    {
        var commands = new Commands(new Dictionary<string, string?> { ["SSH_ASKPASS"] = "ask" });
        var options = new HerdrOptions { Command = ["ssh", "box", "hc", "connect"], Connection = MachineFactory.ConnectionOptions() };

        MachineFactory.AskThrough(options, "box", commands);

        Assert.Equal(["box"], commands.Asked);
        Assert.Same(commands.Environment, options.CommandEnvironment);
        Assert.Equal(MachineFactory.AskingHandshake, options.Connection.HandshakeTimeout);
        Assert.Equal(MachineFactory.ConnectionOptions().RequiredMethods, options.Connection.RequiredMethods);
        Assert.Equal(TimeSpan.FromMinutes(5), MachineFactory.AskingHandshake);
    }

    [Fact]
    public void Without_a_command_a_head_that_asks_or_variables_to_give_nothing_changes()
    {
        var shortWait = new HerdrConnectionOptions().HandshakeTimeout;
        var commands = new Commands(new Dictionary<string, string?> { ["SSH_ASKPASS"] = "ask" });

        var noCommand = new HerdrOptions();
        MachineFactory.AskThrough(noCommand, "box", commands);
        Assert.Null(noCommand.CommandEnvironment);
        Assert.Equal(shortWait, noCommand.Connection.HandshakeTimeout);
        Assert.Empty(commands.Asked);

        var noHead = new HerdrOptions { Command = ["ssh", "box"] };
        MachineFactory.AskThrough(noHead, "box", null);
        Assert.Null(noHead.CommandEnvironment);
        Assert.Equal(shortWait, noHead.Connection.HandshakeTimeout);

        var nothing = new Commands(null);
        var noVariables = new HerdrOptions { Command = ["ssh", "box"] };
        MachineFactory.AskThrough(noVariables, "box", nothing);
        Assert.Equal(["box"], nothing.Asked);
        Assert.Null(noVariables.CommandEnvironment);
        Assert.Equal(shortWait, noVariables.Connection.HandshakeTimeout);
    }

    [Fact]
    public void A_saved_command_becomes_a_machine_of_its_own_that_is_not_started()
    {
        var profile = new ConnectionProfile("box", "ssh box hc connect");
        var commands = new Commands(null);

        var machine = Create(profile, commands: commands);

        Assert.Equal(Machine.ProfileKey("box"), machine.Key);
        Assert.Same(profile, machine.Active.Profile);
        Assert.Equal(HerdrConnectionState.Stopped, machine.Supervisor.State);
        Assert.Equal(["box"], commands.Asked);
    }

    [Fact]
    public async Task A_joined_computer_goes_through_its_own_carrier_and_never_asks_a_command_head()
    {
        var carrier = new Recording();
        var carriers = new Carriers(carrier);
        var commands = new Commands(new Dictionary<string, string?> { ["SSH_ASKPASS"] = "ask" });
        var den = Joined();

        var machine = Create(new ConnectionProfile("den", "") { Paired = den }, carriers, commands);
        machine.Supervisor.Start();

        await carrier.Opened.Task.WaitAsync(Timeout);
        Assert.Equal([den], carriers.Asked);
        Assert.Empty(commands.Asked);
    }

    [Fact]
    public async Task A_joined_computer_with_no_carrier_fails_saying_its_key_is_missing_never_reaching_this_core()
    {
        var failed = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var machine = Create(new ConnectionProfile("den", "") { Paired = Joined() });
        machine.Supervisor.StateChanged += change =>
        {
            if (change.Error is not null)
                failed.TrySetResult(change.Error);
        };
        machine.Supervisor.Start();

        var error = await failed.Task.WaitAsync(Timeout);
        var cause = error as HerdrConnectionException ?? error.InnerException as HerdrConnectionException;
        Assert.NotNull(cause);
        Assert.Equal(Fmt(Tr.Pair_NoKey, "den"), cause.Message);
    }

    public void Dispose()
    {
        foreach (var m in _made)
            m.Supervisor.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
        _dir.Dispose();
    }

    sealed class Commands(IReadOnlyDictionary<string, string?>? environment) : ICommandEnvironment
    {
        public IReadOnlyDictionary<string, string?>? Environment => environment;
        public List<string> Asked { get; } = [];

        public IReadOnlyDictionary<string, string?>? For(string connection)
        {
            Asked.Add(connection);
            return environment;
        }
    }

    sealed class Carriers(IHerdrTransport carrier) : IJoinedCarriers
    {
        public List<PairedMachine> Asked { get; } = [];

        public IHerdrTransport For(PairedMachine machine)
        {
            Asked.Add(machine);
            return carrier;
        }
    }

    sealed class Recording : IHerdrTransport
    {
        public TaskCompletionSource Opened { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Description => "recording";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Opened.TrySetResult();
            throw new IOException("No route to host.");
        }
    }
}
