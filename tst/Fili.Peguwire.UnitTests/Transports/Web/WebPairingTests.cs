using System.Net;
using System.Net.Sockets;
using Fili.Peguwire.Site;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Web;
using Fili.Peguwire.Transport.Web.Host;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>Letting a device in through the web gateway, and joining with the code it gives (ADR-0019, step 2).</summary>
public sealed class WebPairingTests : IAsyncDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-web-").FullName;
    readonly SettingsStore _settings;
    readonly WebGatewayTests.EchoCore _core = new();
    readonly MemorySecrets _secrets = new();
    readonly WebPairingMethod _web;

    public WebPairingTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _web = Method(_settings);
    }

    /// <summary>On loopback only: binding every interface would ask Windows for firewall permission.</summary>
    WebPairingMethod Method(SettingsStore settings, ISecretStore? secrets = null) =>
        new(Options.Create(new HerdrOptions()), settings, NullLoggerFactory.Instance, secrets ?? _secrets, () => _core, IPAddress.Loopback);

    static string Fingerprint => new string('A', 64);

    static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A port nothing listens on right now.</summary>
    static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    [Fact]
    public void A_web_code_reads_back_and_a_short_token_is_refused()
    {
        var code = new WebCode("desk", "192.168.1.20", 8822, Fingerprint, new string('t', 43), "w1");

        Assert.StartsWith("peguwire-pair:1:web:", code.ToLink());
        Assert.Equal(code, WebCode.Parse(code.ToLink()));
        Assert.Null(WebCode.Parse((code with { Token = "short" }).ToLink()));
        Assert.Null(WebCode.Parse((code with { Port = 0 }).ToLink()));
        Assert.Null(WebCode.Parse((code with { Fingerprint = "AB" }).ToLink()));
        Assert.Null(WebCode.Parse(new SshCode("desk", "h", 22, "me", "ssh-ed25519 AAAA", "-----BEGIN OPENSSH PRIVATE KEY-----", "s1").ToLink()));
    }

    [Fact]
    public void Each_kind_of_code_is_read_by_its_own_transport()
    {
        IPairingTransport[] both = [new SshTransport(), new WebTransport()];
        var web = new WebCode("desk", "10.0.0.5", 8822, Fingerprint, new string('t', 43), "w1").ToLink();

        var joined = PairingTransports.Read(both, $" {web[..20]}\n{web[20..]} ");

        Assert.Equal((WebCode.Kind, "10.0.0.5:8822", new string('t', 43)), (joined!.Machine.Kind, joined.Machine.Reach, joined.Secret));
        Assert.Null(PairingTransports.Read([new SshTransport()], web)); // a build without the web transport
        Assert.IsType<WebCarrier>(PairingTransports.For(both, joined.Machine, joined.Secret));
    }

    [Fact]
    public async Task A_device_let_in_joins_with_the_code_and_is_refused_once_unpaired()
    {
        var port = FreePort();
        var offer = _web.Offer("Tablet", "127.0.0.1", port);

        // The computer keeps a hash, never the token; the gateway listens on the port the code names.
        var joined = new WebTransport().Read(PairingLink.Normalize(offer.Link))!;
        Assert.DoesNotContain(joined.Secret, File.ReadAllText(Path.Combine(_dir, "settings.json")));
        Assert.Equal([new PairedDevice(offer.Id, "Tablet")], _web.Devices());
        Assert.Equal(port, _web.ListeningPort);

        var carrier = new WebTransport().Carrier(joined.Machine, joined.Secret);
        await using (var stream = await carrier.OpenAsync(Token))
        {
            await stream.WriteAsync("x"u8.ToArray(), Token);
            var back = new byte[1];
            await stream.ReadExactlyAsync(back, Token);
            Assert.Equal((byte)'x', back[0]);
        }

        _web.Unpair(offer.Id);

        // The last device gone: nothing listens any more.
        Assert.Empty(_web.Devices());
        Assert.Null(_web.ListeningPort);
        await Assert.ThrowsAsync<UnreachableException>(async () => await new WebTransport().Carrier(joined.Machine, joined.Secret).OpenAsync(Token));
    }

    [Fact]
    public async Task Unpairing_tells_the_open_connection_so_the_device_can_forget_the_computer()
    {
        var offer = _web.Offer("Tablet", "127.0.0.1", FreePort());
        var joined = new WebTransport().Read(PairingLink.Normalize(offer.Link))!;
        var carrier = new WebTransport().Carrier(joined.Machine, joined.Secret);
        var unpaired = new TaskCompletionSource();
        ((IUnpairingCarrier)carrier).Unpaired += () => unpaired.TrySetResult();
        await using var stream = await carrier.OpenAsync(Token);
        var reading = stream.ReadAsync(new byte[16], Token).AsTask();

        _web.Unpair(offer.Id);

        // The gateway closed it saying why (its last device gone, it stops listening right after).
        Assert.Equal(0, await reading.WaitAsync(TimeSpan.FromSeconds(10), Token));
        await unpaired.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Null(_web.ListeningPort);
        // And it is a refusal from now on, without dialling.
        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));
    }

    [Fact]
    public async Task A_connection_that_merely_ends_does_not_say_unpaired()
    {
        var offer = _web.Offer("Tablet", "127.0.0.1", FreePort());
        var joined = new WebTransport().Read(PairingLink.Normalize(offer.Link))!;
        var carrier = new WebTransport().Carrier(joined.Machine, joined.Secret);
        var said = false;
        ((IUnpairingCarrier)carrier).Unpaired += () => said = true;
        await using var stream = await carrier.OpenAsync(Token);
        var reading = stream.ReadAsync(new byte[16], Token).AsTask();

        // The computer going away (the app closing): the device must keep the computer.
        await _web.StopAsync(Token);

        try
        {
            await reading.WaitAsync(TimeSpan.FromSeconds(10), Token);
        }
        catch (Exception e) when (e is IOException or System.Net.WebSockets.WebSocketException)
        {
        }

        Assert.False(said);
        Assert.Equal([offer.Id], _web.Devices().Select(d => d.Id));
    }

    [Fact]
    public async Task An_unpaired_token_is_refused_while_other_devices_stay_in()
    {
        var port = FreePort();
        var kept = _web.Offer("Phone", "127.0.0.1", port);
        var gone = _web.Offer("Tablet", "127.0.0.1", port);
        var goneCode = new WebTransport().Read(PairingLink.Normalize(gone.Link))!;

        _web.Unpair(gone.Id);

        Assert.Equal(port, _web.ListeningPort);
        var refused = await Assert.ThrowsAsync<PairingRefusedException>(async () =>
            await new WebTransport().Carrier(goneCode.Machine, goneCode.Secret).OpenAsync(Token));
        Assert.Equal(Fmt(Tr.Pair_KeyRefused, goneCode.Machine.Name), refused.Message);
        Assert.Equal([kept.Id], _web.Devices().Select(d => d.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a host")]
    [InlineData("dev@10.0.2.15")]
    [InlineData("host/path")]
    [InlineData("10.0.2.15:22")]
    public void An_address_that_is_no_host_is_refused_before_anything_is_recorded(string host)
    {
        // It used to throw a UriFormatException building the page's address after the device was let in, ending the app.
        var e = Assert.Throws<InvalidOperationException>(() => _web.Offer("Phone", host, FreePort()));

        Assert.Equal(Tr.Pair_BadAddress, e.Message);
        Assert.Empty(_web.Devices());
        Assert.Null(_web.ListeningPort);
    }

    [Fact]
    public void Another_port_is_refused_while_devices_hold_codes_for_this_one()
    {
        var port = FreePort();
        _web.Offer("Phone", "127.0.0.1", port);

        var e = Assert.Throws<InvalidOperationException>(() => _web.Offer("Tablet", "127.0.0.1", FreePort()));

        Assert.Equal(Fmt(Tr.Pair_WebPortTaken, port), e.Message);
        Assert.Single(_web.Devices());
    }

    [Fact]
    public async Task The_gateway_listens_again_when_the_app_starts_with_devices_let_in()
    {
        var port = FreePort();
        _web.Offer("Phone", "127.0.0.1", port);
        await _web.StopAsync(Token);
        Assert.Null(_web.ListeningPort);

        await using var again = Method(new SettingsStore(Path.Combine(_dir, "settings.json")));
        await again.StartAsync(Token);

        Assert.Equal(port, again.ListeningPort);
    }

    [Fact]
    public async Task The_certificate_is_made_once_and_kept_in_the_secret_store_not_the_settings()
    {
        var first = new WebTransport().Read(PairingLink.Normalize(_web.Offer("Phone", "127.0.0.1", FreePort()).Link))!;
        await _web.StopAsync(Token);

        await using var again = Method(new SettingsStore(Path.Combine(_dir, "settings.json")));
        var second = new WebTransport().Read(PairingLink.Normalize(again.Offer("Tablet", "127.0.0.1", _settings.Current.WebGatewayPort!.Value).Link))!;

        Assert.Equal(first.Machine.HostKey, second.Machine.HostKey);
        Assert.NotNull(_secrets.Load(ComputerCertificate.SecretId));
        Assert.DoesNotContain(_secrets.Load(ComputerCertificate.SecretId)!, File.ReadAllText(Path.Combine(_dir, "settings.json")));
    }

    [Fact]
    public async Task A_build_carrying_the_browser_page_says_where_a_browser_opens_it()
    {
        var site = Directory.CreateDirectory(Path.Combine(_dir, "site")).FullName;
        File.WriteAllText(Path.Combine(site, "index.html"), "<html></html>");
        await using var withPage = new WebPairingMethod(Options.Create(new HerdrOptions()), new SettingsStore(Path.Combine(_dir, "page.json")),
            NullLoggerFactory.Instance, _secrets, () => _core, IPAddress.Loopback, new SitePages(site));
        var port = FreePort();

        var offer = withPage.Offer("Laptop", "127.0.0.1", port);

        // The browser is the other device's last step; without the page, there is no such step.
        Assert.Equal([.. PairingOffer.ScanSteps, Fmt(Tr.Pair_WebBrowser, $"https://127.0.0.1:{port}/")], offer.Steps);
        Assert.Equal(PairingOffer.ScanSteps, _web.Offer("Phone", "127.0.0.1", FreePort()).Steps);
        Assert.Equal("https://[fe80::1]:8822/", WebPairingMethod.PageAddress("fe80::1", 8822));
    }

    [Fact]
    public void Without_a_secret_store_the_web_way_is_not_offered()
    {
        var web = new WebPairingMethod(Options.Create(new HerdrOptions()), _settings, NullLoggerFactory.Instance);

        Assert.Equal(Tr.Pair_WebNoStore, web.Unavailable);
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _items = [];
        public void Save(string id, string secret) => _items[id] = secret;
        public string? Load(string id) => _items.GetValueOrDefault(id);
        public void Delete(string id) => _items.Remove(id);
    }

    [Fact]
    public async Task Nothing_listens_at_start_with_no_device_let_in()
    {
        await _web.StartAsync(Token);

        Assert.Null(_web.ListeningPort);
    }

    public async ValueTask DisposeAsync()
    {
        await _web.DisposeAsync();
        Directory.Delete(_dir, recursive: true);
    }
}
