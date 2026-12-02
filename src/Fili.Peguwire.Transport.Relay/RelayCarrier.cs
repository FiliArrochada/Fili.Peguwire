using System.Net;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;
using HerdrNet;
using HerdrNet.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Relay;

/// <summary>
/// The protocol through a relay: a WebSocket to the relay asking for the computer's room, the relay
/// joining it to a socket the computer opens, and TLS to the computer inside it, accepting only the
/// certificate whose fingerprint the pairing carried (the relay sees only ciphertext). The device then
/// sends its token; the computer answers one byte, yes or no, and the protocol follows. A refusal, of
/// the certificate or of the token, is remembered: no attempt dials again until <see cref="AllowAgain"/>.
/// </summary>
/// <param name="join">The relay's address for the computer's room (<see cref="RelayAddress.Join"/>).</param>
/// <param name="fingerprint">The computer certificate's SHA-256.</param>
/// <param name="token">The device's token.</param>
/// <param name="name">The computer's name, for messages.</param>
/// <param name="tls">TLS to the computer: the platform's (<see cref="SslRelayTls"/>) unless a head brings its own.</param>
public sealed class RelayCarrier(Uri join, string fingerprint, string token, string? name = null, IRelayTls? tls = null) : IHerdrTransport, IRefusingCarrier
{
    readonly IRelayTls _tls = tls ?? new SslRelayTls();

    /// <summary>The computer's answer to a token.</summary>
    internal const byte Accepted = 1, Refused = 0;

    /// <summary>How long the relay, TLS and the token's answer may take together.</summary>
    internal static TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(30);

    // Worded at each attempt: the first can come before the app has its language.
    volatile Func<string>? _refused;

    /// <summary>The relay, never the room or the token.</summary>
    public string Description => join.GetLeftPart(UriPartial.Authority);

    string Name => name ?? Description;

    public void AllowAgain() => _refused = null;

    public bool Refusing => _refused is not null;

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (_refused is { } why)
            throw new PairingRefusedException(why());
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        handshake.CancelAfter(HandshakeTimeout);
        var socket = new ClientWebSocket();
        // A page's socket reports no status (the browser keeps it): an empty room reads as unavailable there.
        if (!OperatingSystem.IsBrowser())
            socket.Options.CollectHttpResponseDetails = true;
        try
        {
            await socket.ConnectAsync(join, handshake.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            var status = socket.HttpStatusCode;
            socket.Dispose();
            // The relay itself not reached (no answer, refused, unknown name): said with what to check.
            if (status == 0 && Unreachable.Explain(e, Name, join.Host, join.Port, Tr.Pair_FailedHint) is { } unreached)
                throw unreached;
            // 404: nobody waits on the room (the computer is off, or Peguwire is closed there).
            throw new HerdrCoreUnavailableException(status == HttpStatusCode.NotFound ? $"{Description}: {Name} is not waiting on the relay" : Description, e);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        var joined = WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true);
        Stream tls = joined;
        try
        {
            tls = await _tls.ConnectAsync(joined, fingerprint, handshake.Token).ConfigureAwait(false);
            await tls.WriteAsync(Encoding.UTF8.GetBytes(token + "\n"), handshake.Token).ConfigureAwait(false);
            await tls.FlushAsync(handshake.Token).ConfigureAwait(false);
            var answer = new byte[1];
            if (await tls.ReadAsync(answer, handshake.Token).ConfigureAwait(false) == 0)
                throw new IOException("The computer closed the connection before answering.");
            if (answer[0] != Accepted)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, Name);
                throw new PairingRefusedException(_refused());
            }

            return tls;
        }
        catch (PairingRefusedException)
        {
            await CloseAsync(tls, joined).ConfigureAwait(false);
            throw;
        }
        catch (OtherCertificateException e)
        {
            await CloseAsync(tls, joined).ConfigureAwait(false);
            _refused = () => Fmt(Tr.Pair_ServerKeyChanged, Name);
            throw new PairingRefusedException(_refused(), e) { OtherComputer = true };
        }
        catch (Exception e) when (e is AuthenticationException or IOException or WebSocketException or OperationCanceledException
                                      && !cancellationToken.IsCancellationRequested)
        {
            await CloseAsync(tls, joined).ConfigureAwait(false);
            // The relay or the computer went away mid-way: not there for now.
            throw new HerdrCoreUnavailableException(Description, e);
        }
        catch
        {
            await CloseAsync(tls, joined).ConfigureAwait(false);
            throw;
        }
    }

    // Asynchronously: a page cannot block on a socket's close.
    static async ValueTask CloseAsync(Stream tls, Stream joined)
    {
        await tls.DisposeAsync().ConfigureAwait(false);
        if (!ReferenceEquals(tls, joined))
            await joined.DisposeAsync().ConfigureAwait(false);
    }
}
