using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using HerdrNet;
using HerdrNet.Transport;
using Xunit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>Pair tries the code once before keeping it, and a failure says which step it stopped at, in words and in details to copy.</summary>
public class PairingCheckTests
{
    const string Secret = "SECRET-TOKEN-never-shown";

    static readonly PairedMachine Desk = new("desk", "192.0.2.23", 22, "zoe", "ssh-ed25519 AAAA", "a1", "test");

    static readonly string Link = PairingLink.Write("test", "{}"u8.ToArray());

    static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    static Task<PairingCheckResult> Check(Func<IHerdrTransport> carrier) =>
        PairingCheck.RunAsync([new TestTransport(carrier)], Link, new RecordingLogger(), Token);

    static Func<IHerdrTransport> Throwing(Exception e) => () => new Throws(e);

    [Fact]
    public async Task A_core_that_says_hello_is_connected()
    {
        var result = await Check(() => new StreamTransport(new HelloCore()));

        Assert.True(result.Connected);
        Assert.Contains("Open: done", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_check_tells_the_computer_nothing_before_the_device_keeps_its_key()
    {
        // Seen live (Linux, keyring locked): the check announced the device, then keeping its key failed, so the
        // computer said "paired" while the device had nothing. The device's own connection announces, once kept.
        await using var core = new ScriptedCore();

        var result = await Check(() => core.Transport);

        Assert.True(result.Connected);
        Assert.Null(core.Document(DeviceArrival.DocumentName(Desk.Id)!));
        lock (core.Calls)
            Assert.DoesNotContain("doc.set", core.Calls);
    }

    [Fact]
    public async Task Text_that_is_no_code_tries_nothing()
    {
        var result = await PairingCheck.RunAsync([new TestTransport(() => throw new InvalidOperationException("dialled"))], "hello", new RecordingLogger(), Token);

        Assert.True(result.NotACode);
        Assert.Equal(Tr.Pair_NotACode, result.Message);
    }

    [Fact]
    public async Task An_unknown_name_stops_at_finding_the_computer()
    {
        var result = await Check(Throwing(Unreachable.ExplainAny(new SocketException((int)SocketError.HostNotFound), "desk", "desk.local", 22, Tr.Pair_RefusedSsh)));

        Assert.Equal(PairingStep.Find, result.FailedAt);
        Assert.Equal(Fmt(Tr.Pair_NoSuchName, "desk.local"), result.Message);
        Assert.Equal(Tr.Pair_NoSuchNameHint, result.Hint);
    }

    [Theory]
    [InlineData(SocketError.TimedOut)]
    [InlineData(SocketError.HostUnreachable)]
    [InlineData(SocketError.ConnectionRefused)]
    public async Task Not_reached_stops_at_reaching_it_with_the_carriers_own_words(SocketError error)
    {
        var unreached = Unreachable.ExplainAny(new SocketException((int)error), "desk", "192.0.2.23", 22, Tr.Pair_RefusedSsh);

        var result = await Check(Throwing(unreached));

        Assert.Equal(PairingStep.Reach, result.FailedAt);
        Assert.Equal(unreached.Message, result.Message);
        Assert.Equal(unreached.Hint, result.Hint);
        Assert.Contains("Find: done", result.Details, StringComparison.Ordinal);
        Assert.Contains("Reach: FAILED", result.Details, StringComparison.Ordinal);
        Assert.Contains("Open: not tried", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_server_key_stops_at_checking_it_is_the_right_computer()
    {
        var result = await Check(Throwing(new PairingRefusedException(Fmt(Tr.Pair_ServerKeyChanged, "desk")) { OtherComputer = true }));

        Assert.Equal(PairingStep.Check, result.FailedAt);
        Assert.Contains("other-computer", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_key_stops_at_being_let_in()
    {
        var result = await Check(Throwing(new PairingRefusedException(Fmt(Tr.Pair_KeyRefused, "desk"))));

        Assert.Equal(PairingStep.LetIn, result.FailedAt);
        Assert.Contains("key-refused", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reached_but_closed_before_hello_stops_at_opening_its_terminals()
    {
        var result = await Check(() => new StreamTransport(new MemoryStream()));

        Assert.Equal(PairingStep.Open, result.FailedAt);
        Assert.Equal(Fmt(Tr.Pair_OpenFailed, "desk"), result.Message);
    }

    [Fact]
    public async Task A_command_that_ends_there_says_why_and_its_details_carry_only_the_code()
    {
        const string said = "'C:\\Users\\zoe\\AppData\\Local\\PeguwireBridge\\Fili.Peguwire.HcConnect.exe' is not recognized as the name of a cmdlet";
        var failure = new HerdrCommandException("hc connect ended with exit code 1.", said, 1);

        var result = await Check(() => new StreamTransport(new ThrowsOnRead(failure)));

        Assert.Equal(PairingStep.Open, result.FailedAt);
        Assert.Equal(Connection.CommandFailure.Explain(failure, "desk", paired: true), result.Message);
        Assert.Contains("Result: no-helper, exit 1 [", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("zoe", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_details_hold_where_and_why_but_never_the_account_or_the_secret()
    {
        var result = await Check(Throwing(new SocketException((int)SocketError.TimedOut)));

        Assert.Contains("Computer: desk, test at 192.0.2.23:22", result.Details, StringComparison.Ordinal);
        Assert.Contains("no-answer [SocketException(TimedOut)]", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("zoe", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", result.Details, StringComparison.Ordinal);
    }

    /// <summary>Reads every link of kind <c>test</c> as <see cref="Desk"/> with <see cref="Secret"/>, carried by what the test gives.</summary>
    sealed class TestTransport(Func<IHerdrTransport> carrier) : IPairingTransport
    {
        public string Kind => "test";

        public JoinCode? Read(string link) => new(Desk, Secret);

        public IHerdrTransport Carrier(PairedMachine machine, string secret) =>
            secret == Secret ? carrier() : throw new InvalidOperationException("the code's own secret is used");
    }

    sealed class Throws(Exception e) : IHerdrTransport
    {
        public string Description => "test";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw e;
    }

    /// <summary>A command's output that ends with a failure before any byte, as <c>SshCarrier</c>'s does.</summary>
    sealed class ThrowsOnRead(Exception e) : Stream
    {
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw e;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromException<int>(e);
        public override void Write(byte[] buffer, int offset, int count) { }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    /// <summary>A core that answers hello (framed, generation 1) and then ends the connection.</summary>
    sealed class HelloCore : Stream
    {
        readonly MemoryStream _written = new();
        readonly TaskCompletionSource<byte[]> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool _sent;

        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _written.Write(buffer);
            var text = Encoding.UTF8.GetString(_written.ToArray());
            var end = text.IndexOf('\n');
            if (_reply.Task.IsCompleted || end < 0)
                return;
            using var request = JsonDocument.Parse(text[..end]);
            var id = request.RootElement.GetProperty("id").GetInt64();
            _reply.TrySetResult(Encoding.UTF8.GetBytes(
                $$$"""{"jsonrpc":"2.0","id":{{{id}}},"result":{"generation":1,"version":"0.1.22","core":{},"framed":true,"methods":[],"features":[]}}""" + "\n"));
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var reply = await _reply.Task.WaitAsync(cancellationToken);
            if (_sent)
                return 0;
            _sent = true;
            reply.CopyTo(buffer);
            return reply.Length;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
