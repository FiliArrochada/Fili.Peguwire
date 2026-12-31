using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.Connection;

/// <summary>
/// Builds another computer's <see cref="Machine"/> from a saved connection (docs/design/16): its own
/// supervisor over the profile's command, or over SSH for a computer joined by a pairing code
/// (docs/design/17), and everything that follows that core. Not started: the registry starts it.
/// </summary>
public sealed class MachineFactory(SettingsStore settings, IUiDispatcher ui, ILoggerFactory loggers, CoreAccess access,
    Pairing.IJoinedCarriers? carriers = null, ICommandEnvironment? commands = null, SshQuestions? questions = null)
{
    /// <summary>Attempts before a computer never reached waits for the person (each runs ssh and may start its core).</summary>
    public const int FirstAttempts = 3;

    /// <summary>
    /// How long a command that may ask the person something (ADR-0016) has to finish the handshake: the
    /// clock runs while they read a fingerprint or type a password. When it runs out the attempt ends,
    /// ssh with it, and the question's dialog closes.
    /// </summary>
    public static readonly TimeSpan AskingHandshake = TimeSpan.FromMinutes(5);

    /// <summary>The handshake every Peguwire connection asks for.</summary>
    public static HerdrConnectionOptions ConnectionOptions() => new()
    {
        RequiredMethods = [HerdrMethods.TerminalAttach, HerdrMethods.EventsSubscribe, HerdrMethods.TerminalList,
                           HerdrMethods.DocGet, HerdrMethods.DocSet, HerdrMethods.TerminalLabel],
    };

    /// <summary>
    /// The settings a saved connection's command runs with: ssh's questions reach the person through
    /// <paramref name="commands"/> when the head has it (the desktop), with time to answer.
    /// </summary>
    public static void AskThrough(HerdrOptions options, string connection, ICommandEnvironment? commands)
    {
        if (options.Command is null || commands?.For(connection) is not { } environment)
            return;
        options.CommandEnvironment = environment;
        options.Connection = options.Connection with { HandshakeTimeout = AskingHandshake };
    }

    public Machine Create(ConnectionProfile profile)
    {
        var options = new HerdrOptions { Command = profile.Arguments, Connection = ConnectionOptions(), FirstAttempts = FirstAttempts };
        // A joined computer goes over SSH. Never left without a carrier: with neither, the supervisor
        // would reach this machine's own core under that computer's name.
        if (profile.Paired is { } paired)
            options.Carrier = carriers?.For(paired) ?? new Transport.NoCarrier(paired.Name);
        else
            AskThrough(options, profile.Name, commands);
        var supervisor = new ConnectionSupervisor(options, loggers);
        // A joined computer's Give access dialog waits to see this device arrive.
        if (profile.Paired is { } joined)
            Pairing.DeviceArrival.Announce(supervisor, () => joined.Id, loggers.CreateLogger(typeof(Pairing.DeviceArrival)));
        // A computer reached through an open Remote Desktop session is dialled again when one opens; never one
        // the person disconnected (D124).
        if (profile.Off != true)
            CarrierWatch.For(supervisor, options.Carrier);
        var active = new ActiveConnection(profile);
        var actions = new CoreTerminalActions(supervisor, loggers.CreateLogger<CoreTerminalActions>());
        return new Machine(Machine.ProfileKey(profile.Name), active, supervisor,
            new ConnectionViewModel(supervisor, Options.Create(options), settings, ui, active, access, questions: questions),
            new TerminalListViewModel(supervisor, ui),
            new WorkspaceStore(supervisor, ui, loggers.CreateLogger<WorkspaceStore>()),
            new MachinesViewModel(new CoreMachineSource(supervisor), supervisor, ui, loggers.CreateLogger<MachinesViewModel>()),
            actions, new Pasture.FlockStore(supervisor, actions, ui, loggers.CreateLogger<Pasture.FlockStore>()));
    }
}
