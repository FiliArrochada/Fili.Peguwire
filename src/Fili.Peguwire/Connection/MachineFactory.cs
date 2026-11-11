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
    Pairing.IJoinedCarriers? carriers = null)
{
    /// <summary>Attempts before a computer never reached waits for the person (each runs ssh and may start its core).</summary>
    public const int FirstAttempts = 3;

    /// <summary>The handshake every Peguwire connection asks for.</summary>
    public static HerdrConnectionOptions ConnectionOptions() => new()
    {
        RequiredMethods = [HerdrMethods.TerminalAttach, HerdrMethods.EventsSubscribe, HerdrMethods.TerminalList,
                           HerdrMethods.DocGet, HerdrMethods.DocSet, HerdrMethods.TerminalLabel],
    };

    public Machine Create(ConnectionProfile profile)
    {
        var options = new HerdrOptions { Command = profile.Arguments, Connection = ConnectionOptions(), FirstAttempts = FirstAttempts };
        // A joined computer goes over SSH. Never left without a carrier: with neither, the supervisor
        // would reach this machine's own core under that computer's name.
        if (profile.Paired is { } paired)
            options.Carrier = carriers?.For(paired) ?? new Pairing.NoCarrier(paired.Name);
        var supervisor = new ConnectionSupervisor(options, loggers);
        var active = new ActiveConnection(profile);
        return new Machine(Machine.ProfileKey(profile.Name), active, supervisor,
            new ConnectionViewModel(supervisor, Options.Create(options), settings, ui, active, access),
            new TerminalListViewModel(supervisor, ui),
            new WorkspaceStore(supervisor, ui, loggers.CreateLogger<WorkspaceStore>()),
            new MachinesViewModel(new CoreMachineSource(supervisor), supervisor, ui, loggers.CreateLogger<MachinesViewModel>()),
            new CoreTerminalActions(supervisor, loggers.CreateLogger<CoreTerminalActions>()));
    }
}
