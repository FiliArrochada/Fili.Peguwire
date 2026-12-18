using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Fili.Peguwire.Site;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Relay.Browser;
using Fili.Peguwire.Transport.Relay.Host;
using Fili.Peguwire.Transport.Relay.Server;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Web;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>Devices reach a computer through a relay, TLS end to end, by a token of their own (ADR-0019, step 3). Loopback only.</summary>
public sealed class RelayTests : IAsyncDisposable
{
    [Fact]
    public async Task A_write_to_a_socket_the_other_side_closed_ends_the_bridge_quietly()
    {
        // A computer that unpairs closes its socket while the device's bytes may still be on their way to it.
        var device = new MemoryStream([1, 2, 3]);

        await RelayServer.BridgeAsync(device, new ClosedForWriting(), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>Reads nothing until cancelled; a write throws as a closed WebSocket's stream does.</summary>
    sealed class ClosedForWriting : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The WebSocket is closed.");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    const string Key = "a-relay-key-of-some-length", Good = "a-token-the-computer-knows-and-it-is-long-enough";
    const string Room = "room-for-this-computer-1";

    static readonly X509Certificate2 Certificate = ComputerCertificate.Create();

    readonly RelayServer _relay = new(Key);
    readonly WebGatewayTests.EchoCore _core = new();
    readonly List<IAsyncDisposable> _owned = [];

    static CancellationToken Token => TestContext.Current.CancellationToken;

    static string Fingerprint => ComputerCertificate.Fingerprint(Certificate);

    public RelayTests()
    {
        RelayListener.MaxBackoff = TimeSpan.FromMilliseconds(200);
    }

    async Task<Uri> StartAsync()
    {
        await _relay.StartAsync(IPAddress.Loopback, 0, Token);
        return RelayAddress.Parse(_relay.Address!.AbsoluteUri)!;
    }

    async Task<RelayListener> ListenAsync(Uri relay, string key = Key)
    {
        var listener = new RelayListener(relay, Room, key, Certificate, t => t == Good ? "dev" : null, () => _core);
        _owned.Add(listener);
        listener.Start();
        if (key == Key)
            await WebGatewayTests.WaitAsync(() => listener.Waiting);
        return listener;
    }

    // managed: the browser's TLS (BouncyCastle) in place of the platform's.
    static RelayCarrier Carrier(Uri relay, string token = Good, string? fingerprint = null, bool managed = false) =>
        new(RelayAddress.Join(relay, Room), fingerprint ?? Fingerprint, token, "desk", managed ? new ManagedRelayTls() : null);

    public async ValueTask DisposeAsync()
    {
        foreach (var owned in _owned)
            await owned.DisposeAsync();
        await _relay.DisposeAsync();
    }

    [Theory]
    [InlineData("https://relay.example.org", "wss://relay.example.org/")]
    [InlineData("relay.example.org", "wss://relay.example.org/")]
    [InlineData("wss://relay.example.org:8443/peguwire", "wss://relay.example.org:8443/peguwire/")]
    [InlineData("http://127.0.0.1:8080", "ws://127.0.0.1:8080/")]
    [InlineData("http://relay.example.org", null)]
    [InlineData("wss://relay.example.org/?room=x", null)]
    [InlineData("ftp://relay.example.org", null)]
    [InlineData("", null)]
    public void A_relay_address_is_read_as_typed_and_plain_only_to_this_machine(string typed, string? expected) =>
        Assert.Equal(expected, RelayAddress.Parse(typed)?.AbsoluteUri);

    [Fact]
    public void A_relay_code_reads_back_and_names_where_it_goes()
    {
        var code = new RelayCode("desk", "wss://relay.example.org/", "abcdefghijklmnopqrstuv", new string('A', 64), new string('t', 43), "r1");

        Assert.StartsWith("peguwire-pair:1:relay:", code.ToLink());
        Assert.Equal(code, RelayCode.Parse(code.ToLink()));
        Assert.Null(RelayCode.Parse((code with { Relay = "http://relay.example.org" }).ToLink()));
        Assert.Null(RelayCode.Parse((code with { Room = "short" }).ToLink()));
        Assert.Null(RelayCode.Parse((code with { Token = "short" }).ToLink()));
        var machine = code.ToMachine();
        Assert.Equal(("relay.example.org", 443, "wss://relay.example.org/join?room=abcdefghijklmnopqrstuv"), (machine.Host, machine.Port, machine.Address));
        Assert.Equal(Fmt(Tr.Pair_Via, "relay.example.org"), machine.Reach);
        IPairingTransport[] all = [new SshTransport(), new WebTransport(), new RelayTransport()];
        Assert.IsType<RelayCarrier>(PairingTransports.For(all, machine, "secret"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bytes_go_through_the_relay_both_ways_inside_tls(bool managed)
    {
        var relay = await StartAsync();
        var listener = await ListenAsync(relay);

        await using (var stream = await Carrier(relay, managed: managed).OpenAsync(Token))
        {
            await stream.WriteAsync("hello"u8.ToArray(), Token);
            await stream.FlushAsync(Token);
            var back = new byte[5];
            await stream.ReadExactlyAsync(back, Token);

            Assert.Equal("hello", Encoding.UTF8.GetString(back));
            Assert.Equal((1, 1, 1), (_core.Opened, listener.Open, _relay.Rooms));
        }

        await WebGatewayTests.WaitAsync(() => listener.Open == 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_unknown_token_is_refused_before_the_core_is_reached_and_remembered(bool managed)
    {
        var relay = await StartAsync();
        await ListenAsync(relay);
        var carrier = Carrier(relay, token: "not-the-token", managed: managed);

        var refused = await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Fmt(Tr.Pair_KeyRefused, "desk"), refused.Message);
        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));
        Assert.Equal(0, _core.Opened);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_computer_showing_another_certificate_is_refused_before_the_token_is_sent(bool managed)
    {
        var relay = await StartAsync();
        await ListenAsync(relay);
        var carrier = Carrier(relay, fingerprint: ComputerCertificate.Fingerprint(ComputerCertificate.Create()), managed: managed);

        var refused = await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Fmt(Tr.Pair_ServerKeyChanged, "desk"), refused.Message);
        Assert.Equal(0, _core.Opened);
    }

    [Fact]
    public async Task Nobody_waiting_on_the_room_is_a_computer_not_there()
    {
        var relay = await StartAsync();

        await Assert.ThrowsAsync<HerdrCoreUnavailableException>(async () => await Carrier(relay).OpenAsync(Token));
    }

    [Fact]
    public async Task A_computer_without_the_relay_key_cannot_wait_on_it()
    {
        var relay = await StartAsync();
        var listener = await ListenAsync(relay, key: "not-the-relay-key-at-all");

        await WebGatewayTests.WaitAsync(() => listener.KeyRefused);

        Assert.False(listener.Waiting);
        Assert.Equal(0, _relay.Rooms);
        await Assert.ThrowsAsync<HerdrCoreUnavailableException>(async () => await Carrier(relay).OpenAsync(Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ending_a_device_closes_its_connection(bool managed)
    {
        var relay = await StartAsync();
        var listener = await ListenAsync(relay);
        await using var stream = await Carrier(relay, managed: managed).OpenAsync(Token);
        await WebGatewayTests.WaitAsync(() => listener.Open == 1);

        listener.End("dev");

        await WebGatewayTests.WaitAsync(() => listener.Open == 0);
    }

    [Fact]
    public async Task The_relay_answers_only_websockets_and_the_keyed_paths_only_with_the_key()
    {
        var relay = await StartAsync();
        using var http = new HttpClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(RelayAddress.Join(relay, Room).AbsoluteUri.Replace("ws://", "http://"), Token)).StatusCode);
        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        await Assert.ThrowsAsync<WebSocketException>(async () => await socket.ConnectAsync(RelayAddress.WaitOn(relay, Room), Token));
        Assert.Equal(HttpStatusCode.Unauthorized, socket.HttpStatusCode);
    }

    [Fact]
    public async Task A_computer_lets_a_device_in_through_its_relay_and_out_again()
    {
        var relay = await StartAsync();
        var dir = Directory.CreateTempSubdirectory("peguwire-relay-").FullName;
        try
        {
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
            var secrets = new MemorySecrets();
            await using var method = new RelayPairingMethod(Options.Create(new HerdrOptions()), settings, NullLoggerFactory.Instance, secrets, () => _core);

            Assert.False(method.IsSetUp);
            Assert.Throws<InvalidOperationException>(() => method.Offer("Phone", "", 0));
            Assert.Equal(Tr.Pair_RelayBadAddress, method.SetUp("http://relay.example.org", Key));
            Assert.Equal(Fmt(Tr.Pair_RelayShortKey, RelayPairingMethod.MinKeyLength), method.SetUp(relay.AbsoluteUri, "short"));
            Assert.Null(method.SetUp(relay.AbsoluteUri, Key));
            Assert.Null(method.SetUp(relay.AbsoluteUri, "")); // keeps the saved key

            var offer = method.Offer("Phone", method.DefaultHost, method.DefaultPort);
            var joined = new RelayTransport().Read(PairingLink.Normalize(offer.Link))!;
            Assert.Equal(Fmt(Tr.Pair_RelayWarning, relay.Authority), offer.Warning);
            Assert.Equal([.. PairingOffer.ScanSteps, Fmt(Tr.Pair_RelayBrowser, $"http://{relay.Authority}/")], offer.Steps);
            var file = File.ReadAllText(Path.Combine(dir, "settings.json"));
            Assert.DoesNotContain(joined.Secret, file);
            Assert.DoesNotContain(Key, file);
            await WebGatewayTests.WaitAsync(() => _relay.Rooms == 1);

            await using (var stream = await new RelayTransport().Carrier(joined.Machine, joined.Secret).OpenAsync(Token))
            {
                await stream.WriteAsync("x"u8.ToArray(), Token);
                var back = new byte[1];
                await stream.ReadExactlyAsync(back, Token);
                Assert.Equal((byte)'x', back[0]);
            }

            // The same room for every device of this computer.
            var second = RelayCode.Parse(PairingLink.Normalize(method.Offer("Tablet", "", 0).Link))!;
            Assert.Equal(RelayCode.Parse(PairingLink.Normalize(offer.Link))!.Room, second.Room);

            method.Unpair(offer.Id);
            await Assert.ThrowsAsync<PairingRefusedException>(async () => await new RelayTransport().Carrier(joined.Machine, joined.Secret).OpenAsync(Token));
            method.Unpair(second.Id);

            // The last device gone: it no longer waits on the relay.
            Assert.False(method.Listening);
            await WebGatewayTests.WaitAsync(() => _relay.Rooms == 0);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task The_browser_tls_carries_large_writes_while_reading_at_once()
    {
        var relay = await StartAsync();
        await ListenAsync(relay);
        await using var stream = await Carrier(relay, managed: true).OpenAsync(Token);
        var sent = new byte[256 * 1024];
        Random.Shared.NextBytes(sent);
        var back = new byte[sent.Length];

        // The echo comes back while the rest is still being written: reads and writes cross in the TLS.
        var reading = stream.ReadExactlyAsync(back, Token).AsTask();
        for (var at = 0; at < sent.Length; at += 10_000)
            await stream.WriteAsync(sent.AsMemory(at, Math.Min(10_000, sent.Length - at)), Token);
        await reading;

        Assert.Equal(sent, back);
    }

    [Theory]
    [InlineData("wss://relay.example.org/", "https://relay.example.org/")]
    [InlineData("wss://relay.example.org:8443/peguwire/", "https://relay.example.org:8443/peguwire/")]
    [InlineData("ws://127.0.0.1:8080/", "http://127.0.0.1:8080/")]
    public void The_page_is_where_the_relay_is_over_https(string relay, string page) =>
        Assert.Equal(page, RelayAddress.Page(new Uri(relay)).AbsoluteUri);

    [Fact]
    public async Task The_relay_serves_the_browser_page_beside_it_and_its_own_paths_stay_sockets()
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-relay-site-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "index.html"), "<!DOCTYPE html><title>Peguwire</title>");
            await using var server = new RelayServer(Key, site: new SitePages(dir));
            await server.StartAsync(IPAddress.Loopback, 0, Token);
            var relay = RelayAddress.Parse(server.Address!.AbsoluteUri)!;
            using var http = new HttpClient();

            var page = await http.GetAsync(RelayAddress.Page(relay), Token);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains("<title>Peguwire</title>", await page.Content.ReadAsStringAsync(Token));
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(new Uri(RelayAddress.Page(relay), "missing.js"), Token)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(RelayAddress.Join(relay, Room).AbsoluteUri.Replace("ws://", "http://"), Token)).StatusCode);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task A_relay_without_the_page_serves_none()
    {
        var relay = await StartAsync();
        using var http = new HttpClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(RelayAddress.Page(relay), Token)).StatusCode);
    }

    [Fact]
    public void Without_a_secret_store_the_relay_is_not_offered()
    {
        var method = new RelayPairingMethod(Options.Create(new HerdrOptions()), new SettingsStore(Path.Combine(Path.GetTempPath(), $"peguwire-{Guid.NewGuid():N}.json")),
            NullLoggerFactory.Instance);

        Assert.Equal(Tr.Pair_RelayNoStore, method.Unavailable);
    }

    [Fact]
    public async Task A_relay_key_the_store_cannot_keep_says_so_and_changes_nothing()
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-relay-").FullName;
        try
        {
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
            var secrets = new MemorySecrets { Refuses = true };
            await using var method = new RelayPairingMethod(Options.Create(new HerdrOptions()), settings, NullLoggerFactory.Instance, secrets, () => _core);

            Assert.Equal(Fmt(Tr.Pair_RelayKeyNotKept, "the store is locked"), method.SetUp("https://relay.example.org", Key));
            Assert.Null(settings.Current.RelayAddress);
            Assert.False(method.IsSetUp);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _items = [];
        public bool Refuses { get; init; }
        public void Save(string id, string secret)
        {
            if (Refuses)
                throw new IOException("the store is locked");
            _items[id] = secret;
        }
        public string? Load(string id) => _items.GetValueOrDefault(id);
        public void Delete(string id) => _items.Remove(id);
    }
}
