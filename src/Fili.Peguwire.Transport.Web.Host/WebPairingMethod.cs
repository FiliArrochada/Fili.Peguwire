using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QRCoder;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Web.Host;

/// <summary>
/// Lets devices in through Peguwire's own web gateway (ADR-0019): each device gets a fresh random
/// token, which only the pairing link carries; this computer keeps its SHA-256 in the settings to
/// check it, and the token stays valid until the device is unpaired. The gateway listens only while
/// the app runs and at least one device is let in this way: offering the first starts it, unpairing
/// the last stops it. It speaks TLS only, with a certificate made once and kept in the platform's
/// secret store (<see cref="GatewayCertificate"/>); the code carries its fingerprint. Where there is no
/// such store it is not offered. When this build carries the browser head (<see cref="SitePages"/>), the
/// gateway serves it too, and the offer says where a browser opens it.
/// </summary>
public sealed class WebPairingMethod : IPairingMethod, IHostedService, IAsyncDisposable
{
    /// <summary>The port offered when none was chosen before.</summary>
    public const int StandardPort = 8822;

    readonly HerdrOptions _options;
    readonly SettingsStore _settings;
    readonly ILogger _logger;
    readonly ILogger _gatewayLogger;
    readonly Func<IHerdrTransport>? _core;
    readonly IPAddress _listen;
    readonly ISecretStore? _secrets;
    readonly SitePages? _site;
    readonly object _gate = new();
    WebGateway? _gateway;
    X509Certificate2? _certificate;

    /// <summary>
    /// Listens on every interface: other devices reach this machine over its network. Its certificate is
    /// kept in <paramref name="secrets"/>; without one (no keyring) the web way is not offered.
    /// </summary>
    public WebPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers, ISecretStore? secrets = null)
        : this(options, settings, loggers, secrets, core: null, listen: IPAddress.Any, SitePages.Beside(AppContext.BaseDirectory)) { }

    /// <summary>
    /// With <paramref name="core"/> in place of <c>hc connect</c>, listening on <paramref name="listen"/>
    /// (tests: loopback, which needs no firewall permission) and serving <paramref name="site"/>.
    /// </summary>
    internal WebPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers, ISecretStore? secrets,
        Func<IHerdrTransport>? core, IPAddress listen, SitePages? site = null)
    {
        _site = site;
        _secrets = secrets;
        _options = options.Value;
        _settings = settings;
        _logger = loggers.CreateLogger<WebPairingMethod>();
        _gatewayLogger = loggers.CreateLogger<WebGateway>();
        _core = core;
        _listen = listen;
    }

    public string Kind => PairingKinds.Web;

    public string Name => Tr.Pair_MethodWeb;

    string? Hc => HcLocator.Find(_options.HcPath);

    string Session => _options.Session ?? Environment.GetEnvironmentVariable("HC_SESSION") ?? "default";

    public string? Unavailable =>
        _secrets is null ? Tr.Pair_WebNoStore
        : _core is null && Hc is null ? Tr.PairUnavail_NoHc
        : null;

    public string Explain => Tr.Pair_WebExplain;

    public IReadOnlyList<string> Notes => [Tr.Pair_WebNote];

    public string DefaultHost => LocalNetwork.Address();

    public int DefaultPort => _settings.Current.WebGatewayPort ?? StandardPort;

    /// <summary>The gateway's port while it listens; null when it does not.</summary>
    public int? ListeningPort
    {
        get
        {
            lock (_gate)
                return _gateway?.Port;
        }
    }

    public PairingOffer Offer(string deviceName, string host, int port)
    {
        var name = deviceName.Trim() is { Length: > 0 } n ? n : "device";
        // One gateway, one port: devices already let in hold codes for the port it listens on.
        if (ListeningPort is { } listening && listening != port && Devices().Count > 0)
            throw new InvalidOperationException(Fmt(Tr.Pair_WebPortTaken, listening));
        var id = Guid.NewGuid().ToString("N")[..10];
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var fingerprint = GatewayCertificate.Fingerprint(Certificate());
        var code = new WebCode(Environment.MachineName.ToLowerInvariant(), host, port, fingerprint, token, id);
        var link = code.ToLink();
        // Listening comes first: the device is recorded only once the gateway can take it.
        EnsureListening(port);
        _settings.Update(s => s with
        {
            WebDevices = [.. s.WebDevices ?? [], new TokenDevice(id, name, Hash(token))],
            WebGatewayPort = port,
        });
        _logger.LogInformation("Let in device {Id} through the web gateway", id);
        var warning = Fmt(Tr.Pair_WebWarning, host, port);
        if (_site is not null)
            warning += " " + Fmt(Tr.Pair_WebBrowser, PageAddress(host, port));
        return new PairingOffer(id, link, warning, Modules(link));
    }

    public IReadOnlyList<PairedDevice> Devices() =>
        [.. (_settings.Current.WebDevices ?? []).Select(d => new PairedDevice(d.Id, d.Name))];

    public void Unpair(string id)
    {
        _settings.Update(s => s with { WebDevices = [.. (s.WebDevices ?? []).Where(d => d.Id != id)] });
        WebGateway? gateway;
        lock (_gate)
            gateway = _gateway;
        gateway?.End(id);
        _logger.LogInformation("Unpaired web device {Id}", id);
        if (Devices().Count == 0)
            StopListening();
    }

    /// <summary>The device a token belongs to; null when none. Compared by hash in constant time.</summary>
    string? Authorize(string token)
    {
        var hash = Encoding.ASCII.GetBytes(Hash(token));
        return (_settings.Current.WebDevices ?? [])
            .FirstOrDefault(d => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(d.TokenHash), hash))?.Id;
    }

    void EnsureListening(int port)
    {
        lock (_gate)
        {
            if (_gateway?.Port == port)
                return;
        }

        StopListening();
        var gateway = new WebGateway(_core ?? (() => new HcConnectTransport(Hc ?? throw new InvalidOperationException(Tr.PairUnavail_NoHc), Session)),
            Authorize, _gatewayLogger, _site);
        try
        {
            // Off the caller's thread (the dialog's): Kestrel's start must not wait on the UI.
            var certificate = Certificate();
            Task.Run(() => gateway.StartAsync(_listen, port, certificate)).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.Sockets.SocketException or UnauthorizedAccessException)
        {
            _logger.LogWarning("The web gateway could not listen on port {Port}: {Kind}", port, e.GetType().Name);
            throw new InvalidOperationException(Fmt(Tr.Pair_WebCouldNotListen, port, e.Message), e);
        }

        lock (_gate)
            _gateway = gateway;
    }

    /// <summary>The gateway's certificate, read from the secret store (made there the first time).</summary>
    X509Certificate2 Certificate()
    {
        lock (_gate)
        {
            if (_certificate is not null)
                return _certificate;
            var secrets = _secrets ?? throw new InvalidOperationException(Tr.Pair_WebNoStore);
            try
            {
                return _certificate = GatewayCertificate.LoadOrCreate(secrets);
            }
            catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning("The web gateway's certificate could not be kept: {Kind}", e.GetType().Name);
                throw new InvalidOperationException(e.Message, e);
            }
        }
    }

    void StopListening()
    {
        WebGateway? gateway;
        lock (_gate)
            (gateway, _gateway) = (_gateway, null);
        if (gateway is not null)
            Task.Run(() => gateway.DisposeAsync().AsTask()).GetAwaiter().GetResult();
    }

    /// <summary>The app started: the gateway listens again when devices are let in this way.</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Devices().Count == 0 || Unavailable is not null)
            return Task.CompletedTask;
        try
        {
            EnsureListening(DefaultPort);
        }
        catch (InvalidOperationException)
        {
            // Logged; the dialog says why when the person offers again. The app starts regardless.
        }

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

    /// <summary>Where a browser opens the gateway's page (an IPv6 host in brackets).</summary>
    internal static string PageAddress(string host, int port) => new UriBuilder("https", host, port).Uri.GetLeftPart(UriPartial.Authority) + "/";

    static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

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
