using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QRCoder;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Rdp.Host;

/// <summary>
/// Lets devices in through Remote Desktop (ADR-0019, step 4): the device, on a Windows computer with a
/// Remote Desktop window (mstsc) open to this one, reaches this computer's core through that session,
/// with no port and no server of its own. Each device gets a token of its own, kept here only as a
/// hash, valid until it is unpaired. This computer offers its channel only while the app runs in the
/// session and a device is let in this way (<see cref="RdpListener"/>).
/// </summary>
public sealed class RdpPairingMethod : IPairingMethod, IHostedService, IAsyncDisposable
{
    readonly HerdrOptions _options;
    readonly SettingsStore _settings;
    readonly ILogger _logger;
    readonly ILogger _listenerLogger;
    readonly Func<IHerdrTransport>? _core;
    readonly Func<Stream?> _open;
    readonly bool _windows;
    readonly Lock _gate = new();
    RdpListener? _listener;

    public RdpPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers)
        : this(options, settings, loggers, core: null, open: RdpChannels.Open, windows: OperatingSystem.IsWindows()) { }

    /// <summary>With <paramref name="core"/> in place of <c>hc connect</c> and <paramref name="open"/> in place of the session's channels (tests).</summary>
    internal RdpPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILoggerFactory loggers, Func<IHerdrTransport>? core,
        Func<Stream?> open, bool windows)
    {
        _options = options.Value;
        _settings = settings;
        _logger = loggers.CreateLogger<RdpPairingMethod>();
        _listenerLogger = loggers.CreateLogger<RdpListener>();
        _core = core;
        _open = open;
        _windows = windows;
    }

    public string Kind => RdpCode.Kind;

    public string Name => Tr.Pair_MethodRdp;

    string? Hc => HcLocator.Find(_options.HcPath);

    string Session => _options.Session ?? Environment.GetEnvironmentVariable("HC_SESSION") ?? "default";

    public string? Unavailable =>
        !_windows ? Tr.Pair_RdpWindowsOnly
        : _core is null && Hc is null ? Tr.PairUnavail_NoHc
        : null;

    public string Explain => Tr.Pair_RdpExplain;

    public IReadOnlyList<string> Notes => [Tr.Pair_RdpNote];

    public bool AsksAddress => false;

    public string DefaultHost => "";

    public int DefaultPort => 0;

    /// <summary>Whether a channel is offered to the Remote Desktop client now.</summary>
    public bool Offering
    {
        get
        {
            lock (_gate)
                return _listener?.Offering == true;
        }
    }

    public PairingOffer Offer(string deviceName, string host, int port)
    {
        var name = deviceName.Trim() is { Length: > 0 } n ? n : "device";
        var computer = _settings.Current.RdpComputer is { } known && RdpWire.IsComputerId(known) ? known : RdpWire.NewComputerId();
        var id = Guid.NewGuid().ToString("N")[..10];
        var token = DeviceTokens.New();
        var code = new RdpCode(_settings.Current.ComputerName, Environment.UserName, computer, token, id);
        var link = code.ToLink();
        _settings.Update(s => s with
        {
            RdpComputer = computer,
            RdpDevices = [.. s.RdpDevices ?? [], new TokenDevice(id, name, DeviceTokens.Hash(token))],
        });
        Listen();
        _logger.LogInformation("Let in device {Id} through Remote Desktop", id);
        // No camera: the other computer pastes the code, then its Remote Desktop loads the plug-in.
        return new PairingOffer(id, link, Tr.Pair_RdpWarning, Modules(link), [Fmt(Tr.Pair_StepRdpPaste, Tr.Pair_DeviceTitle, Tr.Pair_Join), Tr.Pair_StepRdpReopen]);
    }

    public IReadOnlyList<PairedDevice> Devices() =>
        [.. (_settings.Current.RdpDevices ?? []).Select(d => new PairedDevice(d.Id, d.Name))];

    public void Unpair(string id)
    {
        _settings.Update(s => s with { RdpDevices = [.. (s.RdpDevices ?? []).Where(d => d.Id != id)] });
        RdpListener? listener;
        lock (_gate)
            listener = _listener;
        listener?.End(id);
        _logger.LogInformation("Unpaired Remote Desktop device {Id}", id);
        if (Devices().Count == 0)
            StopListening();
    }

    string? Authorize(string token) => DeviceTokens.Find(_settings.Current.RdpDevices, token);

    void Listen()
    {
        if (_settings.Current.RdpComputer is not { } computer)
            return;
        RdpListener listener;
        lock (_gate)
        {
            if (_listener is not null)
                return;
            listener = _listener = new RdpListener(computer, _open, Authorize,
                _core ?? (() => new HcConnectTransport(Hc ?? throw new InvalidOperationException(Tr.PairUnavail_NoHc), Session)), _listenerLogger);
        }

        listener.Start();
    }

    void StopListening()
    {
        RdpListener? listener;
        lock (_gate)
            (listener, _listener) = (_listener, null);
        if (listener is not null)
            Task.Run(() => listener.DisposeAsync().AsTask()).GetAwaiter().GetResult();
    }

    /// <summary>The app started: it offers its channel again when devices are let in this way.</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Devices().Count > 0 && Unavailable is null)
            Listen();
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
