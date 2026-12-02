using System.Net;
using System.Net.WebSockets;
using HerdrNet;
using HerdrNet.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Web;

/// <summary>
/// The protocol through a computer's web gateway: one WebSocket per connection over TLS, its binary
/// messages read and written as one stream. The gateway runs <c>hc connect</c> on its side for each
/// socket. Only the certificate whose fingerprint the pairing carried is accepted (no certificate
/// authority, no name check): a gateway showing another one is refused, as SSH refuses another host
/// key. A refusal, of the certificate or of the token, is remembered: no attempt dials again until
/// <see cref="AllowAgain"/>. A socket the gateway closes because this device was unpaired raises
/// <see cref="Unpaired"/> (and counts as a refusal).
/// </summary>
/// <param name="address">The gateway's <c>wss://…/connect</c>, the token in its query.</param>
/// <param name="fingerprint">The gateway certificate's SHA-256 (<see cref="ComputerCertificate.Fingerprint"/>).</param>
/// <param name="name">The computer's name, for messages.</param>
public sealed class WebCarrier(Uri address, string fingerprint, string? name = null) : IHerdrTransport, IRefusingCarrier, IUnpairingCarrier
{
    // Worded at each attempt: the first can come before the app has its language.
    volatile Func<string>? _refused;

    /// <summary>The gateway closed a socket with <see cref="WebCode.UnpairedCloseStatus"/>: this device was unpaired there.</summary>
    public event Action? Unpaired;

    /// <summary>Where it connects, never with the token.</summary>
    public string Description => address.GetLeftPart(UriPartial.Path);

    string Name => name ?? Description;

    public void AllowAgain() => _refused = null;

    public bool Refusing => _refused is not null;

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (_refused is { } why)
            throw new PairingRefusedException(why());
        var socket = new ClientWebSocket();
        var otherCertificate = false;
        // A browser checks certificates itself and tells nothing: the page it runs in came from the gateway.
        if (!OperatingSystem.IsBrowser())
        {
            // The answer's status says why a socket was refused.
            socket.Options.CollectHttpResponseDetails = true;
            socket.Options.RemoteCertificateValidationCallback = (_, certificate, _, _) =>
            {
                var same = ComputerCertificate.Matches(certificate, fingerprint);
                otherCertificate = !same;
                return same;
            };
        }

        try
        {
            await socket.ConnectAsync(address, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException)
        {
            var status = socket.HttpStatusCode;
            socket.Dispose();
            if (otherCertificate)
            {
                _refused = () => Fmt(Tr.Pair_ServerKeyChanged, Name);
                throw new PairingRefusedException(_refused(), e) { OtherComputer = true };
            }

            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, Name);
                throw new PairingRefusedException(_refused(), e);
            }

            // The gateway answered, but not with a socket (it cannot reach its core): the computer is not
            // there for now. No answer at all: not reached, said with what to check.
            if (status != 0)
                throw new HerdrCoreUnavailableException($"{Description} ({(int)status})", e);
            throw Unreachable.ExplainAny(e, Name, address.Host, address.Port, Tr.Pair_RefusedWeb);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        // When the socket ends, how the gateway closed it says whether this device was unpaired (a browser can
        // read a close status too, unlike the refused handshake's HTTP status).
        return new EndWatchingStream(WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true), () =>
        {
            if ((int?)socket.CloseStatus != WebCode.UnpairedCloseStatus)
                return;
            _refused = () => Fmt(Tr.Pair_KeyRefused, Name);
            Unpaired?.Invoke();
        });
    }
}
