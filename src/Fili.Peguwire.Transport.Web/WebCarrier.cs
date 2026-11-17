using System.Net;
using System.Net.WebSockets;
using Fili.Peguwire.Pairing;
using HerdrNet;
using HerdrNet.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Web;

/// <summary>
/// The protocol through a computer's web gateway: one WebSocket per connection, its binary messages
/// read and written as one stream. The gateway runs <c>hc connect</c> on its side for each socket.
/// A token the gateway refuses (the device was unpaired there) is remembered: no attempt dials again
/// until <see cref="AllowAgain"/>, as with SSH.
/// </summary>
/// <param name="address">The gateway's <c>/connect</c>, the token in its query.</param>
/// <param name="name">The computer's name, for messages.</param>
public sealed class WebCarrier(Uri address, string? name = null) : IHerdrTransport, IRefusingCarrier
{
    // Worded at each attempt: the first can come before the app has its language.
    volatile Func<string>? _refused;

    /// <summary>Where it connects, never with the token.</summary>
    public string Description => address.GetLeftPart(UriPartial.Path);

    public void AllowAgain() => _refused = null;

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (_refused is { } why)
            throw new PairingRefusedException(why());
        var socket = new ClientWebSocket();
        // The answer's status says why a socket was refused (the browser does not tell it).
        if (!OperatingSystem.IsBrowser())
            socket.Options.CollectHttpResponseDetails = true;
        try
        {
            await socket.ConnectAsync(address, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException)
        {
            var status = socket.HttpStatusCode;
            socket.Dispose();
            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, name ?? Description);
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
