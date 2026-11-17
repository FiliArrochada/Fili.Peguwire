using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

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
    bool _started;

    public ComputerPairing(SettingsStore settings, ISecretStore secrets, IOptions<HerdrOptions> options, ConnectionSupervisor supervisor,
        IEnumerable<IPairingTransport> transports, ILogger<ComputerPairing> logger)
    {
        (_settings, _secrets, _options, _supervisor, _logger) = (settings, secrets, options.Value, supervisor, logger);
        _transports = [.. transports];
        // A build before the list kept one computer: it becomes the list's first, in use.
        if (settings.Current is { Paired: { } single, Computers: null or [] })
            settings.Update(s => s with { Computers = [single], ActiveComputer = single.Id, Paired = null });
        // Until there is a computer nothing can be reached; a phone has no core of its own to try.
        UseCarrier();
    }

    public IReadOnlyList<PairedMachine> Machines => _settings.Current.Computers ?? [];

    public PairedMachine? Machine => _options.Carrier is NotPaired ? null : Active;

    PairedMachine? Active => Machines.FirstOrDefault(m => m.Id == _settings.Current.ActiveComputer);

    public event Action? Changed;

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
        if (PairingCode.Parse(link) is not { } code || !PairingTransports.Carries(_transports, code.Kind))
            return Tr.Pair_NotACode;
        var machine = code.ToMachine();
        // The same computer and account paired again: the new key replaces the old one.
        var replaced = Machines.Where(m => m.Id != machine.Id && SamePlace(m, machine)).ToList();
        foreach (var old in replaced)
            _secrets.Delete(old.Id);
        _secrets.Save(code.Id, code.Key);
        _settings.Update(s => s with
        {
            Computers = [.. (s.Computers ?? []).Where(m => m.Id != machine.Id && !replaced.Any(r => r.Id == m.Id)), machine],
            ActiveComputer = machine.Id,
        });
        _logger.LogInformation("Paired with a computer ({Id})", code.Id);
        Connect();
        return null;
    }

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

    void UseCarrier() =>
        _options.Carrier = Active is { } machine && _secrets.Load(machine.Id) is { } key
            ? PairingTransports.For(_transports, machine, key)
            : NotPaired.Instance;

    static bool SamePlace(PairedMachine a, PairedMachine b) =>
        a.Kind == b.Kind && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port && a.User == b.User;

    /// <summary>The carrier while there is no computer: nothing answers.</summary>
    sealed class NotPaired : IHerdrTransport
    {
        public static NotPaired Instance { get; } = new();
        public string Description => "no paired computer";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new HerdrCoreUnavailableException(Description);
    }
}
