using System.Net.Http;
using System.Net.Sockets;
using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport;

/// <summary>
/// A paired computer that could not be reached, said in words a person can act on: what happened
/// (<see cref="Exception.Message"/>) and what to check (<see cref="Hint"/>). Not "the core stopped": the
/// computer was never reached, so nothing is known about its core.
/// </summary>
public sealed class UnreachableException(string message, string hint, Exception inner) : HerdrConnectionException(message, inner)
{
    /// <summary>What to check, as a question or an instruction.</summary>
    public string Hint { get; } = hint;
}

/// <summary>Tells apart why a computer dialled directly did not take the connection.</summary>
public static class Unreachable
{
    /// <summary>
    /// What a person can do something about: no answer in time (something dropped the connection on the
    /// way, often a firewall), no way there at all (another network, or a router keeping its devices
    /// apart), nothing listening, an unknown name. <see cref="Other"/> is everything else.
    /// </summary>
    public enum Cause { NoAnswer, NoRoute, Refused, NoSuchName, Other }

    /// <summary>
    /// <paramref name="failure"/> in words, when its cause is known: <paramref name="name"/> did not answer
    /// at <paramref name="host"/>, could not be reached at all, nothing took the connection on
    /// <paramref name="port"/> (with <paramref name="refusedHint"/>, which says what should listen there),
    /// or the name is unknown. Null otherwise.
    /// </summary>
    public static UnreachableException? Explain(Exception failure, string name, string host, int port, string refusedHint) =>
        CauseOf(failure) switch
        {
            Cause.NoAnswer => new(Fmt(Tr.Pair_NoAnswer, name, host), Tr.Pair_NoAnswerHint, failure),
            Cause.NoRoute => new(Fmt(Tr.Pair_NoRoute, name, host), Tr.Pair_NoRouteHint, failure),
            Cause.Refused => new(Fmt(Tr.Pair_Refused, name, host, port), refusedHint, failure),
            Cause.NoSuchName => new(Fmt(Tr.Pair_NoSuchName, host), Tr.Pair_NoSuchNameHint, failure),
            _ => null,
        };

    /// <summary>
    /// As <see cref="Explain"/>, and a failure of no known cause is still an <see cref="UnreachableException"/>
    /// (never "the core stopped": nothing is known about a core that was never reached), naming it by
    /// <see cref="Code"/>.
    /// </summary>
    public static UnreachableException ExplainAny(Exception failure, string name, string host, int port, string refusedHint) =>
        Explain(failure, name, host, port, refusedHint) ?? new(Fmt(Tr.Pair_Failed, name, host, Code(failure)), Tr.Pair_FailedHint, failure);

    /// <summary>The cause found anywhere in the exception's chain, or null.</summary>
    public static Cause? CauseOf(Exception failure)
    {
        for (Exception? e = failure; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case SocketException { SocketErrorCode: SocketError.TimedOut }:
                    return Cause.NoAnswer;
                // Said at once, not after a wait: this device has no way to that address.
                case SocketException { SocketErrorCode: SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.HostDown or SocketError.NetworkDown }:
                    return Cause.NoRoute;
                case SocketException { SocketErrorCode: SocketError.ConnectionRefused }:
                    return Cause.Refused;
                case SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain }:
                case HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError }:
                    return Cause.NoSuchName;
                case TimeoutException:
                    return Cause.NoAnswer;
            }

            // SSH.NET's own timeout (SshOperationTimeoutException) is no TimeoutException.
            if (e.GetType().Name.Contains("Timeout", StringComparison.Ordinal))
                return Cause.NoAnswer;
        }

        return null;
    }

    /// <summary>
    /// The failure as a fixed English code for logs and details, the same in every language:
    /// its cause (<c>no-answer</c>, <c>no-route</c>, <c>refused</c>, <c>no-such-name</c>, <c>other</c>) and
    /// the exception chain by type, with a socket's error by name. Never an exception's message: those
    /// carry names, addresses and text the other side chose.
    /// </summary>
    public static string Code(Exception failure) =>
        (CauseOf(failure) ?? Cause.Other) switch
        {
            Cause.NoAnswer => "no-answer",
            Cause.NoRoute => "no-route",
            Cause.Refused => "refused",
            Cause.NoSuchName => "no-such-name",
            _ => "other",
        } + " [" + Chain(failure) + "]";

    /// <summary>The exception's chain by type, outermost first (<c>WebSocketException &gt; SocketException(TimedOut)</c>).</summary>
    public static string Chain(Exception failure)
    {
        var parts = new List<string>();
        for (Exception? e = failure; e is not null && parts.Count < 6; e = e.InnerException)
            parts.Add(e is SocketException socket ? $"{e.GetType().Name}({socket.SocketErrorCode})" : e.GetType().Name);
        return string.Join(" > ", parts);
    }
}
