using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;
using QRCoder;

namespace Fili.Peguwire.Transport.Relay.Host;

/// <summary>
/// Lets devices in through a relay the person set up (ADR-0019, step 3): its address in the settings,
/// its key in the secret store. Each device gets a token of its own, kept here only as a hash, valid
/// until it is unpaired. This computer waits on the relay only while the app runs and a device is let
/// in this way (<see cref="RelayListener"/>); devices reach it through the relay with TLS to this
/// computer's certificate, the one the web gateway shows too (<see cref="ComputerCertificate"/>).
/// </summary>
public sealed class RelayPairingMethod : IPairingMethod, IPairingSetup, IHostedService, IAsyncDisposable
{
    /// <summary>The relay key's id in the secret store.</summary>
    public const string KeySecretId = "relay-key";

    /// <summary>The shortest relay key accepted (the server asks the same).</summary>
    public const int MinKeyLength = 16;

    readonly HerdrOptions _options;
    readonly SettingsStore _settings;
    readonly ILogger _logger;
    readonly ILogger _listenerLogger;
    readonly ISecretStore? _secrets;
    readonly Func<IHerdrTransport>? _core;
    readonly object _gate = new();
    RelayListener? _listener;
    X509Certificate2? _certificate;

    /// <summary>Without <paramref name="secrets"/> (no keyring) the relay is not offered: its key and the certificate live there.</summary>
    public RelayPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers, ISecretStore? secrets = null)
        : this(options, settings, loggers, secrets, core: null) { }

    /// <summary>With <paramref name="core"/> in place of <c>hc connect</c> (tests).</summary>
    internal RelayPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers, ISecretStore? secrets,
        Func<IHerdrTransport>? core)
    {
        _options = options.Value;
        _settings = settings;
        _logger = loggers.CreateLogger<RelayPairingMethod>();
        _listenerLogger = loggers.CreateLogger<RelayListener>();
        _secrets = secrets;
        _core = core;
    }

    public string Kind => RelayCode.Kind;

    public string Name => Tr.Pair_MethodRelay;

    string? Hc => HcLocator.Find(_options.HcPath);

    string Session => _options.Session ?? Environment.GetEnvironmentVariable("HC_SESSION") ?? "default";

    public string? Unavailable =>
        _secrets is null ? Tr.Pair_RelayNoStore
        : _core is null && Hc is null ? Tr.PairUnavail_NoHc
        : null;

    public string Explain => Tr.Pair_RelayExplain;

    public IReadOnlyList<string> Notes => [Tr.Pair_RelayNote];

    // Not this computer's address: the relay's, from the setup.
    public string DefaultHost => Relay?.Host ?? "";

    public int DefaultPort => Relay?.Port ?? 443;

    Uri? Relay => RelayAddress.Parse(_settings.Current.RelayAddress);

    string? Key => _secrets?.Load(KeySecretId);

    public bool IsSetUp => Relay is not null && Key is not null;

    public string SetupExplain => Tr.Pair_RelaySetupExplain;

    public string AddressLabel => Tr.Pair_RelayAddress;

    public string Address => _settings.Current.RelayAddress ?? "";

    public string KeyLabel => Tr.Pair_RelayKey;

    public string Through => Relay?.Authority ?? "";

    public string? Problem
    {
        get
        {
            lock (_gate)
                return _listener?.KeyRefused == true ? Tr.Pair_RelayKeyRefused : null;
        }
    }

    /// <summary>Whether it waits on the relay now (its listener is running, reached or not).</summary>
    public bool Listening
    {
        get
        {
            lock (_gate)
                return _listener is not null;
        }
    }

    public string? SetUp(string address, string key)
    {
        if (_secrets is null)
            return Tr.Pair_RelayNoStore;
        var relay = RelayAddress.Parse(address);
        if (relay is null)
            return Tr.Pair_RelayBadAddress;
        key = key.Trim();
        if (key.Length == 0 && Key is null || key.Length is > 0 and < MinKeyLength)
            return Fmt(Tr.Pair_RelayShortKey, MinKeyLength);
        if (key.Length > 0)
        {
            // A locked keyring (secret-tool) or a store that cannot write says so here, and nothing
            // changes: the address is kept only with its key.
            try
            {
                _secrets.Save(KeySecretId, key);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or CryptographicException)
            {
                _logger.LogWarning("Relay key not kept: {Error}", e.GetType().Name);
                return Fmt(Tr.Pair_RelayKeyNotKept, e.Message);
            }
        }
        _settings.Update(s => s with { RelayAddress = address.Trim() });
        _logger.LogInformation("Relay set up: {Relay}", relay.Authority);
        // Devices already let in follow the computer to the new setup (their codes name the old relay
        // until paired again, if it moved).
        if (Devices().Count > 0)
            Listen(restart: true);
        return null;
    }

    public PairingOffer Offer(string deviceName, string host, int port)
    {
        if (Relay is not { } relay || Key is null)
            throw new InvalidOperationException(Tr.Pair_RelayNotSetUp);
        var name = deviceName.Trim() is { Length: > 0 } n ? n : "device";
        var room = _settings.Current.RelayRoom ?? RelayAddress.NewRoom();
        var id = Guid.NewGuid().ToString("N")[..10];
        var token = DeviceTokens.New();
        var code = new RelayCode(_settings.Current.ComputerName, relay.AbsoluteUri, room, ComputerCertificate.Fingerprint(Certificate()), token, id);
        var link = code.ToLink();
        _settings.Update(s => s with
        {
            RelayRoom = room,
            RelayDevices = [.. s.RelayDevices ?? [], new TokenDevice(id, name, DeviceTokens.Hash(token))],
        });
        Listen(restart: false);
        _logger.LogInformation("Let in device {Id} through the relay", id);
        // Every release's relay serves the browser page too (docs/relay.md).
        return new PairingOffer(id, link, Fmt(Tr.Pair_RelayWarning, relay.Authority), Modules(link),
            [.. PairingOffer.ScanSteps, Fmt(Tr.Pair_RelayBrowser, RelayAddress.Page(relay).AbsoluteUri)]);
    }

    public IReadOnlyList<PairedDevice> Devices() =>
        [.. (_settings.Current.RelayDevices ?? []).Select(d => new PairedDevice(d.Id, d.Name))];

    public void Unpair(string id)
    {
        _settings.Update(s => s with { RelayDevices = [.. (s.RelayDevices ?? []).Where(d => d.Id != id)] });
        RelayListener? listener;
        lock (_gate)
            listener = _listener;
        listener?.End(id);
        _logger.LogInformation("Unpaired relay device {Id}", id);
        if (Devices().Count == 0)
            StopListening();
    }

    string? Authorize(string token) => DeviceTokens.Find(_settings.Current.RelayDevices, token);

    /// <summary>Starts waiting on the relay (again, with the current setup, when <paramref name="restart"/>).</summary>
    void Listen(bool restart)
    {
        lock (_gate)
        {
            if (_listener is not null && !restart)
                return;
        }

        StopListening();
        if (Relay is not { } relay || Key is not { } key || _settings.Current.RelayRoom is not { } room)
            return;
        var listener = new RelayListener(relay, room, key, Certificate(), Authorize,
            _core ?? (() => new HcConnectTransport(Hc ?? throw new InvalidOperationException(Tr.PairUnavail_NoHc), Session)), _listenerLogger);
        lock (_gate)
            _listener = listener;
        listener.Start();
    }

    /// <summary>This computer's certificate, read from the secret store (made there the first time).</summary>
    X509Certificate2 Certificate()
    {
        lock (_gate)
        {
            if (_certificate is not null)
                return _certificate;
            var secrets = _secrets ?? throw new InvalidOperationException(Tr.Pair_RelayNoStore);
            try
            {
                return _certificate = ComputerCertificate.LoadOrCreate(secrets);
            }
            catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning("This computer's certificate could not be kept: {Kind}", e.GetType().Name);
                throw new InvalidOperationException(e.Message, e);
            }
        }
    }

    void StopListening()
    {
        RelayListener? listener;
        lock (_gate)
            (listener, _listener) = (_listener, null);
        if (listener is not null)
            Task.Run(() => listener.DisposeAsync().AsTask()).GetAwaiter().GetResult();
    }

    /// <summary>The app started: it waits on the relay again when devices are let in this way.</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Devices().Count > 0 && Unavailable is null && IsSetUp)
            Listen(restart: false);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        StopListening();
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        StopListening();
        X509Certificate2? certificate;
        lock (_gate)
            (certificate, _certificate) = (_certificate, null);
        certificate?.Dispose();
        return ValueTask.CompletedTask;
    }

    static bool[,] Modules(string text)
    {
        using var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.L);
        var rows = data.ModuleMatrix;
        var modules = new bool[rows.Count, rows.Count];
        for (var y = 0; y < rows.Count; y++)
            for (var x = 0; x < rows.Count; x++)
                modules[y, x] = rows[y][x];
        return modules;
    }
}
