using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// A phone's pairings with computers: each link's key goes to the encrypted store (by the pairing's
/// id), the rest to the settings, and the connection runs to the computer in use through the transport
/// of its kind (<see cref="IPairingTransport"/>). The supervisor starts once there is a computer; pairing or switching
/// leaves the current core and connects to the chosen one (one core at a time, ADR-0011).
/// </summary>
public sealed class ComputerPairing : IComputerPairing
{
    readonly SettingsStore _settings;
    readonly ISecretStore _secrets;
    readonly HerdrOptions _options;
    readonly ConnectionSupervisor _supervisor;
    readonly IReadOnlyList<IPairingTransport> _transports;
    readonly ILogger _logger;
    readonly Action<Action> _onUi;
    IUnpairingCarrier? _heard;
    bool _started;

    /// <param name="onUi">Runs an action on the UI thread (the app's dispatcher; tests run it at once).</param>
    public ComputerPairing(SettingsStore settings, ISecretStore secrets, IOptions<HerdrOptions> options, ConnectionSupervisor supervisor,
        IEnumerable<IPairingTransport> transports, ILogger<ComputerPairing> logger, Action<Action>? onUi = null)
    {
        (_settings, _secrets, _options, _supervisor, _logger) = (settings, secrets, options.Value, supervisor, logger);
        _onUi = onUi ?? (a => Avalonia.Threading.Dispatcher.UIThread.Post(a));
        _transports = [.. transports];
        // Until there is a computer nothing can be reached; a phone has no core of its own to try.
        UseCarrier();
        // The computer's Give access dialog waits to see this device arrive.
        DeviceArrival.Announce(supervisor, () => Machine?.Id, logger);
    }

    public IReadOnlyList<PairedMachine> Machines => _settings.Current.Computers ?? [];

    public PairedMachine? Machine => _options.Carrier is NotPaired ? null : Active;

    PairedMachine? Active => Machines.FirstOrDefault(m => m.Id == _settings.Current.ActiveComputer);

    public event Action? Changed;

    public event Action<PairedMachine>? Removed;

    /// <summary>Starts the connection when a computer is paired (the head calls this once the app is up).</summary>
    public void StartIfPaired()
    {
        if (Machine is null || _started)
            return;
        _started = true;
        _supervisor.Start();
    }

    public string? Pair(string link)
    {
        if (PairingTransports.Read(_transports, link) is not { } code)
            return Tr.Pair_NotACode;
        var machine = code.Machine;
        // The same computer and account paired again: the new key replaces the old one, which goes only once
        // the new one is kept. Keeping can fail (a locked store): said, and the pairing already there stays.
        var replaced = Machines.Where(m => m.Id != machine.Id && m.SamePlace(machine)).ToList();
        try
        {
            _secrets.Save(machine.Id, code.Secret);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or System.Security.Cryptography.CryptographicException)
        {
            _logger.LogWarning("The key for {Id} could not be kept: {Kind}", machine.Id, e.GetType().Name);
            return Fmt(Tr.Pair_KeyNotKept, e.Message);
        }
        foreach (var old in replaced)
            _secrets.Delete(old.Id);
        _settings.Update(s => s with
        {
            Computers = [.. (s.Computers ?? []).Where(m => m.Id != machine.Id && !replaced.Any(r => r.Id == m.Id)), machine],
            ActiveComputer = machine.Id,
        });
        _logger.LogInformation("Paired with a computer ({Id})", machine.Id);
        Connect();
        return null;
    }

    public Task<PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
        PairingCheck.RunAsync(_transports, link, _logger, cancellationToken);

    public void Switch(string id)
    {
        if (id == _settings.Current.ActiveComputer && Machine is not null || Machines.All(m => m.Id != id))
            return;
        _settings.Update(s => s with { ActiveComputer = id });
        _logger.LogInformation("Switched to computer {Id}", id);
        Connect();
    }

    public void Forget(string id)
    {
        _secrets.Delete(id);
        var wasActive = id == _settings.Current.ActiveComputer;
        _settings.Update(s =>
        {
            var left = (s.Computers ?? []).Where(m => m.Id != id).ToList();
            return s with { Computers = left, ActiveComputer = wasActive ? left.LastOrDefault()?.Id : s.ActiveComputer };
        });
        _logger.LogInformation("Forgot computer {Id}", id);
        if (wasActive)
            Connect();
        else
            Changed?.Invoke();
    }

    /// <summary>Sets the carrier for the computer in use and leaves the current core for it.</summary>
    void Connect()
    {
        UseCarrier();
        Changed?.Invoke();
        if (Machine is null)
        {
            // No computer left: drop the old one's connection; the carrier answers nothing now.
            if (_started)
                _supervisor.Reconnect();
            return;
        }

        // The person chose this computer: its core may be started (hc connect), as on a first pairing.
        if (_started)
            _supervisor.Reconnect(startCore: true);
        else
            StartIfPaired();
    }

    void UseCarrier()
    {
        if (_heard is not null)
            _heard.Unpaired -= OnUnpaired;
        _options.Carrier = Active is { } machine && _secrets.Load(machine.Id) is { } key
            ? PairingTransports.For(_transports, machine, key, _logger)
            : NotPaired.Instance;
        _heard = Carriers.Find<IUnpairingCarrier>(_options.Carrier);
        if (_heard is not null)
            _heard.Unpaired += OnUnpaired;
    }

    /// <summary>
    /// The computer in use closed the connection saying it unpaired this device: its key will never be taken
    /// again, so the computer is forgotten (back to not paired, or to another computer) rather than left
    /// offering a Reconnect that cannot work.
    /// </summary>
    void OnUnpaired()
    {
        var (carrier, machine) = (_options.Carrier, Active);
        _onUi(() =>
        {
            // Still the computer whose carrier said so: a switch or a new pairing in between wins.
            if (machine is null || !ReferenceEquals(_options.Carrier, carrier) || Active?.Id != machine.Id)
                return;
            _logger.LogInformation("Computer {Id} unpaired this device: forgetting it", machine.Id);
            Forget(machine.Id);
            Removed?.Invoke(machine);
        });
    }


    /// <summary>The carrier while there is no computer: nothing answers.</summary>
    sealed class NotPaired : IHerdrTransport
    {
        public static NotPaired Instance { get; } = new();
        public string Description => "no paired computer";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new HerdrCoreUnavailableException(Description);
    }
}
