using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using Fili.Peguwire.Transport;
using Xunit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Transports;

public class UnreachableTests
{
    [Theory]
    [InlineData(SocketError.TimedOut, Unreachable.Cause.NoAnswer)]
    [InlineData(SocketError.HostUnreachable, Unreachable.Cause.NoAnswer)]
    [InlineData(SocketError.NetworkUnreachable, Unreachable.Cause.NoAnswer)]
    [InlineData(SocketError.ConnectionRefused, Unreachable.Cause.Refused)]
    [InlineData(SocketError.HostNotFound, Unreachable.Cause.NoSuchName)]
    public void A_socket_failure_is_told_apart_however_deep_it_is_wrapped(SocketError error, Unreachable.Cause cause)
    {
        // As ClientWebSocket reports it: a WebSocketException around an HttpRequestException around the socket's.
        var wrapped = new WebSocketException("Unable to connect", new HttpRequestException("connect failed", new SocketException((int)error)));

        Assert.Equal(cause, Unreachable.CauseOf(new SocketException((int)error)));
        Assert.Equal(cause, Unreachable.CauseOf(wrapped));
    }

    [Fact]
    public void A_timeout_is_no_answer_even_from_a_library_with_its_own_timeout_type()
    {
        Assert.Equal(Unreachable.Cause.NoAnswer, Unreachable.CauseOf(new TimeoutException()));
        Assert.Equal(Unreachable.Cause.NoAnswer, Unreachable.CauseOf(new SshLikeOperationTimeoutException()));
    }

    [Fact]
    public void An_unknown_name_from_the_http_stack_is_no_such_name()
    {
        var failure = new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known.");

        Assert.Equal(Unreachable.Cause.NoSuchName, Unreachable.CauseOf(failure));
    }

    [Fact]
    public void Anything_else_stays_unexplained()
    {
        Assert.Null(Unreachable.CauseOf(new IOException("pipe broken")));
        Assert.Null(Unreachable.Explain(new IOException("pipe broken"), "desk", "10.0.0.5", 22, Tr.Pair_RefusedSsh));
    }

    [Fact]
    public void The_words_name_the_computer_its_address_and_what_to_check()
    {
        var silent = Unreachable.Explain(new SocketException((int)SocketError.TimedOut), "desk", "10.147.17.63", 22, Tr.Pair_RefusedSsh)!;
        var refused = Unreachable.Explain(new SocketException((int)SocketError.ConnectionRefused), "desk", "10.147.17.63", 22, Tr.Pair_RefusedSsh)!;
        var unknown = Unreachable.Explain(new SocketException((int)SocketError.HostNotFound), "desk", "desk.local", 22, Tr.Pair_RefusedSsh)!;

        Assert.Equal(Fmt(Tr.Pair_NoAnswer, "desk", "10.147.17.63"), silent.Message);
        Assert.Equal(Tr.Pair_NoAnswerHint, silent.Hint);
        Assert.Equal(Fmt(Tr.Pair_Refused, "desk", "10.147.17.63", 22), refused.Message);
        Assert.Equal(Tr.Pair_RefusedSsh, refused.Hint);
        Assert.Equal(Fmt(Tr.Pair_NoSuchName, "desk.local"), unknown.Message);
        Assert.Equal(Tr.Pair_NoSuchNameHint, unknown.Hint);
    }

    sealed class SshLikeOperationTimeoutException : Exception;
}
