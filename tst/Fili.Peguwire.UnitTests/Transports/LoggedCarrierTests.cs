using System.Net.Sockets;
using Fili.Peguwire.Transport;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Xunit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Transports;

/// <summary>Each attempt to reach a paired computer leaves one line a helper can read; repeats stay few; nothing personal goes in.</summary>
public class LoggedCarrierTests
{
    static readonly PairedMachine Desk = new("desk", "192.0.2.23", 2222, "zoe", "ssh-ed25519 AAAA", "a1", "ssh");

    static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_failure_names_the_way_the_address_the_port_and_the_cause_code_and_nothing_personal()
    {
        var log = new RecordingLogger();
        var carrier = new LoggedCarrier(new Failing(() => Unreachable.ExplainAny(new SocketException((int)SocketError.TimedOut), "desk", "192.0.2.23", 2222, Tr.Pair_RefusedSsh)), Desk, log);

        await Assert.ThrowsAsync<UnreachableException>(() => carrier.OpenAsync(Token).AsTask());

        var (level, text) = Assert.Single(log.Lines);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains("ssh 192.0.2.23:2222", text, StringComparison.Ordinal);
        Assert.Contains("no-answer [UnreachableException > SocketException(TimedOut)]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("zoe", text, StringComparison.Ordinal);
        Assert.DoesNotContain("did not answer", text, StringComparison.Ordinal); // the message, in the person's language, stays out
    }

    [Fact]
    public async Task The_same_failure_again_and_again_is_written_once_then_at_the_tenth_with_its_count()
    {
        var log = new RecordingLogger();
        var carrier = new LoggedCarrier(new Failing(() => new SocketException((int)SocketError.ConnectionRefused)), Desk, log);

        for (var i = 0; i < 12; i++)
            await Assert.ThrowsAsync<SocketException>(() => carrier.OpenAsync(Token).AsTask());

        Assert.Equal(2, log.Lines.Count);
        Assert.Contains("(the same 10 times in a row)", log.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_success_after_failures_is_written_and_a_new_failure_is_written_again()
    {
        var log = new RecordingLogger();
        var fail = true;
        var carrier = new LoggedCarrier(new Failing(() => fail ? new SocketException((int)SocketError.ConnectionRefused) : null), Desk, log);

        await Assert.ThrowsAsync<SocketException>(() => carrier.OpenAsync(Token).AsTask());
        fail = false;
        await carrier.OpenAsync(Token);
        fail = true;
        await Assert.ThrowsAsync<SocketException>(() => carrier.OpenAsync(Token).AsTask());

        Assert.Equal(3, log.Lines.Count);
        Assert.Contains("connected in", log.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_carrier_refused_before_is_not_dialled_and_its_line_says_so()
    {
        var log = new RecordingLogger();
        var inner = new Failing(() => new PairingRefusedException("refused")) { Refusing = true };
        var carrier = new LoggedCarrier(inner, Desk, log);

        await Assert.ThrowsAsync<PairingRefusedException>(() => carrier.OpenAsync(Token).AsTask());

        Assert.Contains("not dialled", Assert.Single(log.Lines).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void What_the_carrier_can_do_is_found_through_the_wrapping()
    {
        var inner = new Failing(() => null);
        var carrier = new LoggedCarrier(inner, Desk, new RecordingLogger());

        Assert.Same(inner, Carriers.Find<IRefusingCarrier>(carrier));
        Assert.Null(Carriers.Find<IReachableCarrier>(carrier));
        Carriers.Find<IRefusingCarrier>(carrier)!.AllowAgain();
        Assert.True(inner.Allowed);
    }

    [Fact]
    public async Task The_servers_banner_is_noted_on_one_line()
    {
        var log = new RecordingLogger();
        var inner = new Failing(() => new SocketException((int)SocketError.ConnectionReset)) { LastNote = "SSH-2.0-OpenSSH_10.0\r\nWARN forged" };

        await Assert.ThrowsAsync<SocketException>(() => new LoggedCarrier(inner, Desk, log).OpenAsync(Token).AsTask());

        var text = Assert.Single(log.Lines).Text;
        Assert.Contains("server SSH-2.0-OpenSSH_10.0??WARN forged", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', text);
    }

    /// <summary>A carrier that throws what it is given, or opens a stream when given nothing.</summary>
    sealed class Failing(Func<Exception?> failure) : IHerdrTransport, IRefusingCarrier, IDialNotes
    {
        public bool Allowed { get; private set; }
        public bool Refusing { get; init; }
        public string? LastNote { get; init; }
        public string Description => "test";
        public void AllowAgain() => Allowed = true;

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) =>
            failure() is { } e ? throw e : ValueTask.FromResult<Stream>(new MemoryStream());
    }
}
