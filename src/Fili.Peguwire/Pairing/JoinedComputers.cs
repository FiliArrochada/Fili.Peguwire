using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// A desktop joining computers by pairing code (docs/design/17). Each joined computer is a saved
/// connection carrying the pairing (<see cref="ConnectionProfile.Paired"/>), shown in the window beside
/// every other computer (ADR-0015); its key is kept in the platform's secret store, never in the settings,
/// and it is reached through the transport of its kind. Unlike a phone there is no computer "in use":
/// the window shows them all. A computer that closes the line saying it unpaired this desktop is
/// forgotten, as a phone forgets it (<see cref="IUnpairingCarrier"/>).
/// </summary>
/// <param name="onUi">Runs an action on the UI thread (the app's dispatcher; tests run it at once).</param>
public sealed class JoinedComputers(SettingsStore settings, ISecretStore secrets, IEnumerable<IPairingTransport> transports,
    ILogger<JoinedComputers> logger, Action<Action>? onUi = null) : IComputerJoining, IJoinedCarriers
{
    readonly IReadOnlyList<IPairingTransport> _transports = [.. transports];
    readonly Action<Action> _onUi = onUi ?? (a => Avalonia.Threading.Dispatcher.UIThread.Post(a));

    /// <summary>Every joined computer, by its connection's name.</summary>
    public IReadOnlyList<PairedMachine> Machines =>
        [.. settings.Current.Connections.Where(c => c.Paired is not null).Select(c => c.Paired! with { Name = c.Name })];

    /// <summary>None: a desktop shows every computer at once.</summary>
    public PairedMachine? Machine => null;

    public event Action? Changed;

    public string? Pair(string link)
    {
        if (PairingTransports.Read(_transports, link) is not { } code)
            return Tr.Pair_NotACode;
        var machine = code.Machine;
        var connections = settings.Current.Connections;
        // The same computer and account joined again: the new key replaces the old one, keeping its name and badge.
        var replaced = connections.FirstOrDefault(c => c.Paired is { } p && p.SamePlace(machine));
        try
        {
            secrets.Save(machine.Id, code.Secret);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or System.Security.Cryptography.CryptographicException)
        {
            logger.LogWarning("The key for {Id} could not be kept: {Kind}", machine.Id, e.GetType().Name);
            return Fmt(Tr.Pair_KeyNotKept, e.Message);
        }

        if (replaced?.Paired is { } old && old.Id != machine.Id)
            secrets.Delete(old.Id);
        var name = replaced?.Name ?? FreeName(machine.Name, connections);
        var profile = (replaced ?? new ConnectionProfile(name, "")) with { Paired = machine };
        settings.Update(s => s with { Connections = [.. s.Connections.Where(c => c != replaced), profile] });
        logger.LogInformation("Joined a computer ({Id})", machine.Id);
        Changed?.Invoke();
        return null;
    }

    public Task<PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
        PairingCheck.RunAsync(_transports, link, logger, cancellationToken);

    /// <summary>Nothing to switch: every joined computer is already in the window.</summary>
    public void Switch(string id)
    {
    }

    /// <summary>
    /// A joined computer was forgotten, by its connection's name: anything kept under that name (this core's
    /// link to it) goes too, or a computer joined later with the same name would inherit it unconfirmed.
    /// </summary>
    public event Action<string>? Forgotten;

    /// <summary>Forgets a joined computer and its key (that computer still lists this one until it unpairs it).</summary>
    public void Forget(string id)
    {
        secrets.Delete(id);
        var names = settings.Current.Connections.Where(c => c.Paired?.Id == id).Select(c => c.Name).ToList();
        if (names.Count > 0)
            settings.Update(s => s with { Connections = s.Connections.Where(c => c.Paired?.Id != id).ToList() });
        logger.LogInformation("Forgot computer {Id}", id);
        foreach (var name in names)
            Forgotten?.Invoke(name);
        Changed?.Invoke();
    }

    /// <summary>
    /// The carrier to a joined computer. Its key is read at the first dial, never here: this runs on the
    /// UI thread as the window lists the computer, and a locked keyring would make it wait on an unlock
    /// prompt (owner, 2026-12-14).
    /// </summary>
    public IHerdrTransport For(PairedMachine machine)
    {
        string? key = null;
        var carrier = PairingTransports.For(_transports, machine, () => key = secrets.Load(machine.Id), logger);
        if (Carriers.Find<DeferredCarrier>(carrier) is { } deferred)
            deferred.Made += real =>
            {
                if (key is { } used && Carriers.Find<IUnpairingCarrier>(real) is { } heard)
                    heard.Unpaired += () => _onUi(() => Unpaired(machine.Id, used));
            };
        return carrier;
    }

    /// <summary>
    /// Computer <paramref name="id"/> said it unpaired the key <paramref name="key"/>: that key will never
    /// be taken again, so the computer is forgotten rather than left offering a Reconnect that cannot
    /// work. Not when the person has joined it again since, with another key.
    /// </summary>
    void Unpaired(string id, string key)
    {
        if (secrets.Load(id) != key || !settings.Current.Connections.Any(c => c.Paired?.Id == id))
            return;
        logger.LogInformation("Computer {Id} unpaired this desktop: forgetting it", id);
        Forget(id);
    }


    /// <summary>The computer's name, or with a number when a connection already has it (names are keys).</summary>
    static string FreeName(string name, IReadOnlyList<ConnectionProfile> connections)
    {
        var taken = connections.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name))
            return name;
        for (var n = 2; ; n++)
            if (!taken.Contains($"{name} {n}"))
                return $"{name} {n}";
    }
}
