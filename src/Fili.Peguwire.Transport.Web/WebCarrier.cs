using System.Net.WebSockets;
using HerdrNet;
using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Web;

/// <summary>
/// The protocol through a computer's web gateway: one WebSocket per connection, its binary messages
/// read and written as one stream. The gateway runs <c>hc connect</c> on its side for each socket.
/// </summary>
public sealed class WebCarrier(Uri address) : IHerdrTransport
{
    /// <summary>Where it connects, never with anything secret in it.</summary>
    public string Description => address.GetLeftPart(UriPartial.Path);

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        var socket = new ClientWebSocket();
        try
        {
            await socket.ConnectAsync(address, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException)
        {
            socket.Dispose();
            throw new HerdrConnectionException($"{Description}: {e.Message}", e);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true);
    }
}
