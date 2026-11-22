using System.IO.Pipelines;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Web;
using Fili.Peguwire.Transport.Web.Host;
using HerdrNet;
using HerdrNet.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>The web gateway joins a WebSocket with a known token to the core, and the carrier reads it as a stream (ADR-0019, step 2).</summary>
public sealed class WebGatewayTests
{
    const string Good = "a-token-the-gateway-knows";

    /// <summary>One certificate for the class: making one costs a key pair.</summary>
    static readonly X509Certificate2 Certificate = ComputerCertificate.Create();

    static string Fingerprint => ComputerCertificate.Fingerprint(Certificate);

    static CancellationToken Token => TestContext.Current.CancellationToken;

    static WebGateway Gateway(IHerdrTransport core) => new(() => core, t => t == Good ? "dev" : null);

    /// <summary>Starts on loopback only (no firewall prompt), on a free port, with the class's certificate.</summary>
    static Task StartAsync(WebGateway gateway) => gateway.StartAsync(IPAddress.Loopback, 0, Certificate, Token);

    static Uri ConnectUri(WebGateway gateway, string token = Good) =>
        new UriBuilder(gateway.Address!) { Scheme = "wss", Path = WebGateway.ConnectPath, Query = $"{WebCode.TokenParameter}={token}" }.Uri;

    static WebCarrier Carrier(WebGateway gateway, string token = Good, string? fingerprint = null) =>
        new(ConnectUri(gateway, token), fingerprint ?? Fingerprint, "desk");

    [Fact]
    public async Task Bytes_go_through_the_gateway_both_ways()
    {
        var core = new EchoCore();
        await using var gateway = Gateway(core);
        await StartAsync(gateway);

        await using (var stream = await Carrier(gateway).OpenAsync(Token))
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes("hello"), Token);
            await stream.FlushAsync(Token);
            var back = new byte[5];
            await stream.ReadExactlyAsync(back, Token);

            Assert.Equal("hello", Encoding.UTF8.GetString(back));
            Assert.Equal(1, core.Opened);
            Assert.Equal(1, gateway.Open);
        }

        // The socket closed: the gateway lets go of its side too.
        await WaitAsync(() => gateway.Open == 0);
    }

    [Fact]
    public async Task Each_socket_gets_a_core_connection_of_its_own()
    {
        var core = new EchoCore();
        await using var gateway = Gateway(core);
        await StartAsync(gateway);
        var carrier = Carrier(gateway);

        await using var one = await carrier.OpenAsync(Token);
        await using var two = await carrier.OpenAsync(Token);
        await two.WriteAsync("2"u8.ToArray(), Token);
        await one.WriteAsync("1"u8.ToArray(), Token);
        var a = new byte[1];
        var b = new byte[1];
        await one.ReadExactlyAsync(a, Token);
        await two.ReadExactlyAsync(b, Token);

        Assert.Equal(("1", "2"), (Encoding.UTF8.GetString(a), Encoding.UTF8.GetString(b)));
        Assert.Equal(2, core.Opened);
    }

    [Theory]
    [InlineData("not-the-token")]
    [InlineData("")]
    public async Task A_socket_without_a_known_token_is_refused_before_the_core_is_reached(string token)
    {
        var core = new EchoCore();
        await using var gateway = Gateway(core);
        await StartAsync(gateway);
        var carrier = Carrier(gateway, token);

        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));
        // Remembered: the next attempt fails without dialling, until the person asks again.
        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));
        Assert.Equal(0, core.Opened);
    }

    [Fact]
    public async Task A_gateway_showing_another_certificate_is_refused_before_any_token_is_sent()
    {
        var core = new EchoCore();
        await using var gateway = Gateway(core);
        await StartAsync(gateway);
        var other = ComputerCertificate.Fingerprint(ComputerCertificate.Create());
        var carrier = Carrier(gateway, fingerprint: other);

        var refused = await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_ServerKeyChanged, "desk"), refused.Message);
        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token)); // remembered
        Assert.Equal(0, core.Opened);
    }

    [Fact]
    public async Task Ending_a_device_closes_its_sockets()
    {
        await using var gateway = Gateway(new EchoCore());
        await StartAsync(gateway);
        await using var stream = await Carrier(gateway).OpenAsync(Token);
        await WaitAsync(() => gateway.Open == 1);

        gateway.End("dev");

        await WaitAsync(() => gateway.Open == 0);
        var read = await ReadOrEndAsync(stream);
        Assert.Equal(0, read);
    }

    [Fact]
    public async Task A_core_that_cannot_be_reached_refuses_the_socket_in_words()
    {
        await using var gateway = Gateway(new NoCore());
        await StartAsync(gateway);

        await Assert.ThrowsAsync<HerdrCoreUnavailableException>(async () => await Carrier(gateway).OpenAsync(Token));
        Assert.Equal(0, gateway.Open);
    }

    [Fact]
    public async Task Nothing_listens_before_start_or_after_stop()
    {
        var gateway = Gateway(new EchoCore());
        Assert.Null(gateway.Address);

        await StartAsync(gateway);
        var carrier = Carrier(gateway);
        await gateway.DisposeAsync();

        Assert.Null(gateway.Port);
        // Said with what to check: Peguwire open on the computer.
        var refused = await Assert.ThrowsAsync<UnreachableException>(async () => await carrier.OpenAsync(Token));
        Assert.Equal(Unreachable.Cause.Refused, Unreachable.CauseOf(refused.InnerException!));
        Assert.Equal(Localization.Texts.Tr.Pair_RefusedWeb, refused.Hint);
    }

    [Fact]
    public async Task A_plain_request_is_not_a_connection()
    {
        await using var gateway = Gateway(new EchoCore());
        await StartAsync(gateway);
        using var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, c, _, _) => c?.Thumbprint == Certificate.Thumbprint };
        using var http = new HttpClient(handler);

        var answer = await http.GetAsync(new Uri(gateway.Address!, WebGateway.ConnectPath), Token);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    [Fact]
    public void The_carrier_describes_where_it_goes_without_the_token()
    {
        Assert.Equal("wss://desk:8443/connect", new WebCarrier(new Uri("wss://desk:8443/connect?token=secret"), Fingerprint).Description);
    }

    /// <summary>Bytes read, or 0 when the stream ended (closed or failed).</summary>
    static async Task<int> ReadOrEndAsync(Stream stream)
    {
        try
        {
            return await stream.ReadAsync(new byte[1], Token);
        }
        catch (Exception e) when (e is IOException or System.Net.WebSockets.WebSocketException)
        {
            return 0;
        }
    }

    internal static async Task WaitAsync(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
            await Task.Delay(50, Token);
        Assert.True(done());
    }

    /// <summary>A core that answers every byte with itself, one connection per open.</summary>
    internal sealed class EchoCore : IHerdrTransport
    {
        int _opened;
        public int Opened => Volatile.Read(ref _opened);
        public string Description => "echo";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _opened);
            return ValueTask.FromResult<Stream>(new Echo(new Pipe()));
        }

        sealed class Echo(Pipe pipe) : Stream
        {
            readonly Stream _in = pipe.Reader.AsStream();
            readonly Stream _out = pipe.Writer.AsStream();
            public override bool CanRead => true;
            public override bool CanWrite => true;
            public override bool CanSeek => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() => _out.Flush();
            public override Task FlushAsync(CancellationToken cancellationToken) => _out.FlushAsync(cancellationToken);
            public override int Read(byte[] buffer, int offset, int count) => _in.Read(buffer, offset, count);
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _in.ReadAsync(buffer, cancellationToken);
            public override void Write(byte[] buffer, int offset, int count) => _out.Write(buffer, offset, count);
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => _out.WriteAsync(buffer, cancellationToken);
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _out.Dispose();
                    _in.Dispose();
                }

                base.Dispose(disposing);
            }
        }
    }

    sealed class NoCore : IHerdrTransport
    {
        public string Description => "none";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new HerdrCoreUnavailableException("none");
    }
}
