using System.Text;
using System.Threading.Channels;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Rdp;
using Fili.Peguwire.Transport.Rdp.Host;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Web;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Devices reach a computer through an open Remote Desktop session (ADR-0019, step 4): the session's
/// listener, the plug-in's bridge and the device's carrier, with the channel between them played in
/// memory (one write a message, as mstsc delivers them) and the plug-in's local pipe for real.
/// </summary>
public sealed class RdpTests : IAsyncDisposable
{
    const string Good = "a-token-the-computer-knows-and-it-is-long-enough";

    // Each test its own computer, so its pipes never meet another test's.
    readonly string _computer = RdpWire.NewComputerId();
    readonly WebGatewayTests.EchoCore _core = new();
    readonly FakeClient _client = new();
    readonly List<IAsyncDisposable> _owned = [];

    static CancellationToken Token => TestContext.Current.CancellationToken;

    public RdpTests()
    {
        RdpListener.RetryEvery = TimeSpan.FromMilliseconds(100);
        RdpCarrier.PipeTimeout = TimeSpan.FromSeconds(5);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var owned in _owned)
            await owned.DisposeAsync();
        _client.Disconnect();
    }

    async Task<RdpListener> ListenAsync()
    {
        var listener = new RdpListener(_computer, _client.Open, t => t == Good ? "dev" : null, () => _core);
        _owned.Add(listener);
        listener.Start();
        await WebGatewayTests.WaitAsync(() => listener.Offering);
        return listener;
    }

    RdpCarrier Carrier(string token = Good) => new(_computer, token, "desk");

    [Fact]
    public void A_remote_desktop_code_reads_back_and_names_the_account_it_reaches()
    {
        var code = new RdpCode("desk", "ana", _computer, new string('t', 43), "d1");

        Assert.StartsWith("peguwire-pair:1:rdp:", code.ToLink());
        Assert.Equal(code, RdpCode.Parse(code.ToLink()));
        Assert.Null(RdpCode.Parse((code with { Computer = "NOT-HEX" }).ToLink()));
        Assert.Null(RdpCode.Parse((code with { Computer = "../pipe" }).ToLink()));
        Assert.Null(RdpCode.Parse((code with { Token = "short" }).ToLink()));
        var machine = code.ToMachine();
        Assert.Equal(("ana@desk", _computer, RdpCode.Kind), (machine.Reach, machine.HostKey, machine.Kind));
        IPairingTransport[] all = [new SshTransport(), new WebTransport(), new RelayTransport(), new RdpTransport()];
        Assert.Equal(code.Token, PairingTransports.Read(all, code.ToLink())!.Secret);
        Assert.IsType<RdpCarrier>(PairingTransports.For(all, machine, "secret"));
    }

    [Fact]
    public void Only_a_hello_naming_a_computer_opens_a_pipe()
    {
        Assert.Equal(_computer, RdpWire.ParseHello(RdpWire.Hello(_computer)));
        Assert.Null(RdpWire.ParseHello("peguwire-rdp:1:../x"u8));
        Assert.Null(RdpWire.ParseHello("hello"u8));
        Assert.Null(RdpWire.ParseHello(Encoding.ASCII.GetBytes("peguwire-rdp:1:" + new string('a', 33))));

        var closed = false;
        var bridge = new RdpPipeBridge(_ => { }, () => closed = true);
        bridge.Received("not a hello"u8);

        Assert.True(closed);
        Assert.Null(bridge.ComputerId);
    }

    [Fact]
    public async Task Bytes_go_through_the_session_both_ways()
    {
        var listener = await ListenAsync();

        await using (var stream = await Carrier().OpenAsync(Token))
        {
            await stream.WriteAsync("hello"u8.ToArray(), Token);
            await stream.FlushAsync(Token);
            var back = new byte[5];
            await stream.ReadExactlyAsync(back, Token);

            Assert.Equal("hello", Encoding.UTF8.GetString(back));
            Assert.Equal((1, 1), (_core.Opened, listener.Open));
            // The next channel is offered as soon as one is taken.
            await WebGatewayTests.WaitAsync(() => listener.Offering);
        }

        await WebGatewayTests.WaitAsync(() => listener.Open == 0);
    }

    [Fact]
    public async Task A_large_write_arrives_whole_and_in_order()
    {
        await ListenAsync();
        var sent = new byte[300_000];
        new Random(7).NextBytes(sent);

        await using var stream = await Carrier().OpenAsync(Token);
        var reading = Task.Run(async () =>
        {
            var back = new byte[sent.Length];
            await stream.ReadExactlyAsync(back, Token);
            return back;
        }, Token);
        await stream.WriteAsync(sent, Token);
        await stream.FlushAsync(Token);

        Assert.Equal(sent, await reading);
    }

    [Fact]
    public async Task Each_connection_takes_a_channel_and_a_core_connection_of_its_own()
    {
        var listener = await ListenAsync();
        var carrier = Carrier();

        await using var one = await carrier.OpenAsync(Token);
        await using var two = await carrier.OpenAsync(Token);
        await two.WriteAsync("2"u8.ToArray(), Token);
        await one.WriteAsync("1"u8.ToArray(), Token);
        var a = new byte[1];
        var b = new byte[1];
        await one.ReadExactlyAsync(a, Token);
        await two.ReadExactlyAsync(b, Token);

        Assert.Equal(("1", "2"), (Encoding.UTF8.GetString(a), Encoding.UTF8.GetString(b)));
        Assert.Equal((2, 2), (_core.Opened, listener.Open));
    }

    [Fact]
    public async Task An_unknown_token_is_refused_before_the_core_is_reached_and_remembered()
    {
        await ListenAsync();
        var carrier = Carrier("not-the-token");

        var refused = await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Fmt(Tr.Pair_KeyRefused, "desk"), refused.Message);
        await Assert.ThrowsAsync<PairingRefusedException>(async () => await carrier.OpenAsync(Token));
        Assert.Equal(0, _core.Opened);
    }

    [Fact]
    public async Task With_no_session_open_the_device_is_told_to_open_one()
    {
        RdpCarrier.PipeTimeout = TimeSpan.FromMilliseconds(300);
        _client.Disconnect();
        await using var listener = new RdpListener(_computer, _client.Open, _ => "dev", () => _core);
        listener.Start();

        var unavailable = await Assert.ThrowsAsync<HerdrConnectionException>(async () => await Carrier().OpenAsync(Token));

        Assert.Equal(Fmt(Tr.Pair_RdpNotOpen, "desk"), unavailable.Message);
        Assert.False(listener.Offering);
    }

    [Fact]
    public async Task A_window_open_from_before_the_plug_in_is_said_to_need_opening_again()
    {
        RdpCarrier.PipeTimeout = TimeSpan.FromMilliseconds(300);
        _client.Disconnect();
        var carrier = new RdpCarrier(_computer, Good, "desk", plugin: () => true, windowWithoutPlugin: () => true);

        var unavailable = await Assert.ThrowsAsync<HerdrConnectionException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Fmt(Tr.Pair_RdpReopen, "desk"), unavailable.Message);
    }

    [Fact]
    public async Task No_plug_in_in_this_copy_is_said_before_an_old_window()
    {
        RdpCarrier.PipeTimeout = TimeSpan.FromMilliseconds(300);
        _client.Disconnect();
        var carrier = new RdpCarrier(_computer, Good, "desk", plugin: () => false, windowWithoutPlugin: () => true);

        var unavailable = await Assert.ThrowsAsync<HerdrConnectionException>(async () => await carrier.OpenAsync(Token));

        Assert.Equal(Tr.Pair_RdpNoPlugin, unavailable.Message);
    }

    [Fact]
    public void A_window_counts_as_without_the_plug_in_only_when_its_modules_were_read()
    {
        Assert.False(RdpPlugin.AnyWithoutPlugin([]));
        Assert.False(RdpPlugin.AnyWithoutPlugin([["mstsc.exe", "peguwirerdp.DLL"]]));
        Assert.False(RdpPlugin.AnyWithoutPlugin([null]));
        Assert.True(RdpPlugin.AnyWithoutPlugin([["mstsc.exe", "ntdll.dll"]]));
        Assert.True(RdpPlugin.AnyWithoutPlugin([["mstsc.exe", RdpPlugin.FileName], ["mstsc.exe"], null]));
    }

    [Fact]
    public async Task The_carrier_sees_the_session_open_and_close_without_taking_its_channel()
    {
        var carrier = Carrier();
        Assert.False(carrier.Reachable);

        var listener = await ListenAsync();
        await WebGatewayTests.WaitAsync(() => carrier.Reachable);
        // Looking took nothing: the channel is still on offer, and a device still gets it.
        Assert.True(listener.Offering);
        await using (await carrier.OpenAsync(Token))
            Assert.Equal(1, _core.Opened);

        _client.Disconnect();
        await WebGatewayTests.WaitAsync(() => !carrier.Reachable);
    }

    [Fact]
    public async Task The_session_offers_again_once_the_client_comes_back()
    {
        _client.Disconnect();
        var listener = new RdpListener(_computer, _client.Open, t => t == Good ? "dev" : null, () => _core);
        _owned.Add(listener);
        listener.Start();
        await Task.Delay(250, Token);
        Assert.False(listener.Offering);

        _client.Connect();
        await WebGatewayTests.WaitAsync(() => listener.Offering);
        await using var stream = await Carrier().OpenAsync(Token);

        Assert.Equal(1, _core.Opened);
    }

    [Fact]
    public async Task A_device_let_in_this_way_reaches_the_core_until_it_is_unpaired()
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-rdp-").FullName;
        try
        {
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
            await using var method = new RdpPairingMethod(Options.Create(new HerdrOptions()), settings, NullLoggerFactory.Instance, () => _core,
                _client.Open, windows: true);
            Assert.Null(method.Unavailable);
            Assert.False(method.AsksAddress);

            var offer = method.Offer("Laptop", "", 0);
            var code = RdpCode.Parse(offer.Link)!;
            Assert.Equal(settings.Current.RdpComputer, code.Computer);
            Assert.Equal(Environment.UserName, code.User);
            Assert.DoesNotContain(code.Token, File.ReadAllText(Path.Combine(dir, "settings.json")));
            Assert.Equal("Laptop", Assert.Single(method.Devices()).Name);
            await WebGatewayTests.WaitAsync(() => method.Offering);

            var carrier = new RdpCarrier(code.Computer, code.Token, "desk");
            await using var stream = await carrier.OpenAsync(Token);
            await stream.WriteAsync("x"u8.ToArray(), Token);
            var back = new byte[1];
            await stream.ReadExactlyAsync(back, Token);

            // A second device keeps the same computer id.
            Assert.Equal(code.Computer, RdpCode.Parse(method.Offer("Other", "", 0).Link)!.Computer);
            method.Unpair(code.Id);
            Assert.Equal(0, await stream.ReadAsync(back, Token));
            method.Unpair(Assert.Single(method.Devices()).Id);
            Assert.False(method.Offering);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Remote_desktop_pairing_is_for_windows_only()
    {
        var method = new RdpPairingMethod(Options.Create(new HerdrOptions()), new SettingsStore(Path.Combine(Path.GetTempPath(), $"peguwire-{Guid.NewGuid():N}.json")),
            NullLoggerFactory.Instance, () => _core, () => null, windows: false);

        Assert.Equal(Tr.Pair_RdpWindowsOnly, method.Unavailable);
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void The_plugin_is_copied_out_by_its_hash_and_named_in_the_add_in_key()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "mstsc's add-in key is Windows'.");
        var dir = Directory.CreateTempSubdirectory("peguwire-rdp-").FullName;
        var key = $@"Software\Peguwire-test-{Guid.NewGuid():N}";
        try
        {
            var source = Path.Combine(dir, "source.dll");
            var root = Path.Combine(dir, "copies");
            File.WriteAllBytes(source, [1, 2, 3]);
            Assert.False(RdpPlugin.Register(Path.Combine(dir, "missing.dll"), root, key));

            Assert.True(RdpPlugin.Register(source, root, key));
            var first = (string)Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key)!.GetValue("Name")!;
            Assert.Equal([1, 2, 3], File.ReadAllBytes(first));
            Assert.Equal(RdpPlugin.FileName, Path.GetFileName(first));

            // A new build: a new copy, and the old one goes.
            File.WriteAllBytes(source, [4, 5]);
            Assert.True(RdpPlugin.Register(source, root, key));
            var second = (string)Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key)!.GetValue("Name")!;
            Assert.NotEqual(first, second);
            Assert.False(File.Exists(first));
            Assert.Single(Directory.GetDirectories(root));
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>
    /// mstsc with Peguwire's plug-in, connected or not: each channel the session opens goes to a real
    /// <see cref="RdpPipeBridge"/>, one write a message each way.
    /// </summary>
    sealed class FakeClient
    {
        readonly List<SessionEnd> _open = [];
        volatile bool _connected = true;

        public void Connect() => _connected = true;

        /// <summary>The connection ends: every channel closes, and none opens until <see cref="Connect"/>.</summary>
        public void Disconnect()
        {
            _connected = false;
            lock (_open)
            {
                foreach (var end in _open)
                    end.ClientGone();
                _open.Clear();
            }
        }

        public Stream? Open()
        {
            if (!_connected)
                return null;
            var end = new SessionEnd();
            lock (_open)
                _open.Add(end);
            return end;
        }
    }

    /// <summary>The session's end of one channel.</summary>
    sealed class SessionEnd : Stream
    {
        readonly Channel<byte[]> _fromClient = Channel.CreateUnbounded<byte[]>();
        readonly RdpPipeBridge _bridge;
        byte[] _pending = [];
        int _at;
        int _closed;

        public SessionEnd()
        {
            _bridge = new RdpPipeBridge(m => _fromClient.Writer.TryWrite(m.ToArray()), () => _fromClient.Writer.TryComplete());
        }

        public void ClientGone()
        {
            _fromClient.Writer.TryComplete();
            _bridge.Closed();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            while (_at == _pending.Length)
            {
                if (!await _fromClient.Reader.WaitToReadAsync(cancellationToken))
                    return 0;
                if (_fromClient.Reader.TryRead(out var next))
                    (_pending, _at) = (next, 0);
            }

            var count = Math.Min(buffer.Length, _pending.Length - _at);
            _pending.AsMemory(_at, count).CopyTo(buffer);
            _at += count;
            return count;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref _closed) == 1)
                throw new IOException("The channel is closed.");
            _bridge.Received(buffer.Span);
            return ValueTask.CompletedTask;
        }

        protected override void Dispose(bool disposing)
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0)
                _bridge.Closed();
            base.Dispose(disposing);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count).GetAwaiter().GetResult();

        public override void Write(byte[] buffer, int offset, int count) => WriteAsync(buffer, offset, count).GetAwaiter().GetResult();

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override void Flush()
        {
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
