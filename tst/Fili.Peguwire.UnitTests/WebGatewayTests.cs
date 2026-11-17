using System.IO.Pipelines;
using System.Net;
using System.Text;
using Fili.Peguwire.Transport.Web;
using Fili.Peguwire.Transport.Web.Host;
using HerdrNet;
using HerdrNet.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>The web gateway joins a WebSocket to the core, and the carrier reads it as a stream (ADR-0019, step 2).</summary>
public sealed class WebGatewayTests
{
    static CancellationToken Token => TestContext.Current.CancellationToken;

    static Uri ConnectUri(WebGateway gateway) =>
        new UriBuilder(gateway.Address!) { Scheme = "ws", Path = WebGateway.ConnectPath }.Uri;

    [Fact]
    public async Task Bytes_go_through_the_gateway_both_ways()
    {
        var core = new EchoCore();
        await using var gateway = new WebGateway(() => core);
        await gateway.StartAsync(IPAddress.Loopback, 0, Token);

        await using (var stream = await new WebCarrier(ConnectUri(gateway)).OpenAsync(Token))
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
        await using var gateway = new WebGateway(() => core);
        await gateway.StartAsync(IPAddress.Loopback, 0, Token);
        var carrier = new WebCarrier(ConnectUri(gateway));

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

    [Fact]
    public async Task A_core_that_cannot_be_reached_refuses_the_socket_in_words()
    {
        await using var gateway = new WebGateway(() => new NoCore());
        await gateway.StartAsync(IPAddress.Loopback, 0, Token);

        await Assert.ThrowsAsync<HerdrConnectionException>(async () => await new WebCarrier(ConnectUri(gateway)).OpenAsync(Token));
        Assert.Equal(0, gateway.Open);
    }

    [Fact]
    public async Task Nothing_listens_before_start_or_after_stop()
    {
        var gateway = new WebGateway(() => new EchoCore());
        Assert.Null(gateway.Address);

        await gateway.StartAsync(IPAddress.Loopback, 0, Token);
        var uri = ConnectUri(gateway);
        await gateway.DisposeAsync();

        await Assert.ThrowsAsync<HerdrConnectionException>(async () => await new WebCarrier(uri).OpenAsync(Token));
    }

    [Fact]
    public async Task A_plain_request_is_not_a_connection()
    {
        await using var gateway = new WebGateway(() => new EchoCore());
        await gateway.StartAsync(IPAddress.Loopback, 0, Token);
        using var http = new HttpClient();

        var answer = await http.GetAsync(new Uri(gateway.Address!, WebGateway.ConnectPath), Token);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    [Fact]
    public void The_carrier_describes_where_it_goes_without_the_query()
    {
        Assert.Equal("ws://desk:8443/connect", new WebCarrier(new Uri("ws://desk:8443/connect?token=secret")).Description);
    }

    static async Task WaitAsync(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
            await Task.Delay(50, Token);
        Assert.True(done());
    }

    /// <summary>A core that answers every byte with itself, one connection per open.</summary>
    sealed class EchoCore : IHerdrTransport
    {
        int _opened;
        public int Opened => Volatile.Read(ref _opened);
        public string Description => "echo";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _opened);
            var pipe = new Pipe();
            return ValueTask.FromResult<Stream>(new Echo(pipe));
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
