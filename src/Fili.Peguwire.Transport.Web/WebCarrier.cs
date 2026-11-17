using System.Net;
using System.Net.WebSockets;
using Fili.Peguwire.Pairing;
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
/// <see cref="AllowAgain"/>.
/// </summary>
/// <param name="address">The gateway's <c>wss://…/connect</c>, the token in its query.</param>
/// <param name="fingerprint">The gateway certificate's SHA-256 (<see cref="WebCode.FingerprintOf"/>).</param>
/// <param name="name">The computer's name, for messages.</param>
public sealed class WebCarrier(Uri address, string fingerprint, string? name = null) : IHerdrTransport, IRefusingCarrier
{
    // Worded at each attempt: the first can come before the app has its language.
    volatile Func<string>? _refused;

    /// <summary>Where it connects, never with the token.</summary>
    public string Description => address.GetLeftPart(UriPartial.Path);

    string Name => name ?? Description;

    public void AllowAgain() => _refused = null;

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
                var same = certificate is not null && string.Equals(WebCode.FingerprintOf(certificate.GetRawCertData()), fingerprint, StringComparison.OrdinalIgnoreCase);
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
                throw new PairingRefusedException(_refused(), e);
            }

            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, Name);
                throw new PairingRefusedException(_refused(), e);
            }

            // Nothing listens, or it cannot reach its core: the computer is not there for now.
            throw new HerdrCoreUnavailableException(Description, e);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true);
    }
}
