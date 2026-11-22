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
    /// <summary>The three causes a person can do something about; anything else stays unexplained.</summary>
    public enum Cause { NoAnswer, Refused, NoSuchName }

    /// <summary>
    /// <paramref name="failure"/> in words, when its cause is known: <paramref name="name"/> did not answer
    /// at <paramref name="host"/>, nothing took the connection on <paramref name="port"/> (with
    /// <paramref name="refusedHint"/>, which says what should listen there), or the name is unknown. Null otherwise.
    /// </summary>
    public static UnreachableException? Explain(Exception failure, string name, string host, int port, string refusedHint) =>
        CauseOf(failure) switch
        {
            Cause.NoAnswer => new(Fmt(Tr.Pair_NoAnswer, name, host), Tr.Pair_NoAnswerHint, failure),
            Cause.Refused => new(Fmt(Tr.Pair_Refused, name, host, port), refusedHint, failure),
            Cause.NoSuchName => new(Fmt(Tr.Pair_NoSuchName, host), Tr.Pair_NoSuchNameHint, failure),
            _ => null,
        };

    /// <summary>The cause found anywhere in the exception's chain, or null.</summary>
    public static Cause? CauseOf(Exception failure)
    {
        for (Exception? e = failure; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case SocketException { SocketErrorCode: SocketError.TimedOut or SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.HostDown or SocketError.NetworkDown }:
                    return Cause.NoAnswer;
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
}
