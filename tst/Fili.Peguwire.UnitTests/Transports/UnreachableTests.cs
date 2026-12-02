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
    [InlineData(SocketError.HostUnreachable, Unreachable.Cause.NoRoute)]
    [InlineData(SocketError.NetworkUnreachable, Unreachable.Cause.NoRoute)]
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

    [Fact]
    public void No_route_says_this_device_has_no_way_there_and_what_to_check()
    {
        var noRoute = Unreachable.Explain(new SocketException((int)SocketError.HostUnreachable), "desk", "192.168.1.23", 22, Tr.Pair_RefusedSsh)!;

        Assert.Equal(Fmt(Tr.Pair_NoRoute, "desk", "192.168.1.23"), noRoute.Message);
        Assert.Equal(Tr.Pair_NoRouteHint, noRoute.Hint);
    }

    [Fact]
    public void Any_other_failure_is_still_not_reached_named_by_its_code()
    {
        var other = Unreachable.ExplainAny(new IOException("pipe broken at /home/zoe"), "desk", "10.0.0.5", 22, Tr.Pair_RefusedSsh);

        Assert.Equal(Fmt(Tr.Pair_Failed, "desk", "10.0.0.5", "other [IOException]"), other.Message);
        Assert.Equal(Tr.Pair_FailedHint, other.Hint);
        Assert.DoesNotContain("zoe", other.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_code_names_the_cause_and_the_chain_by_type_never_by_message()
    {
        var wrapped = new WebSocketException("Unable to connect to zoe@desk", new HttpRequestException("connect failed", new SocketException((int)SocketError.TimedOut)));

        Assert.Equal("no-answer [WebSocketException > HttpRequestException > SocketException(TimedOut)]", Unreachable.Code(wrapped));
        Assert.Equal("no-route [SocketException(NetworkUnreachable)]", Unreachable.Code(new SocketException((int)SocketError.NetworkUnreachable)));
        Assert.Equal("refused [SocketException(ConnectionRefused)]", Unreachable.Code(new SocketException((int)SocketError.ConnectionRefused)));
        Assert.Equal("no-such-name [SocketException(HostNotFound)]", Unreachable.Code(new SocketException((int)SocketError.HostNotFound)));
    }

    sealed class SshLikeOperationTimeoutException : Exception;
}
