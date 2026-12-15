using System.Net;
using System.Net.Sockets;

namespace Fili.Peguwire.Companion.Brain.OpenAi;

/// <summary>Why an endpoint is refused before anything is sent (FR-29).</summary>
public enum EndpointRefusal
{
    None,

    /// <summary>Not an absolute <c>http</c> or <c>https</c> address.</summary>
    NotAnAddress,

    /// <summary>A key would go over plain HTTP: a key goes only over HTTPS.</summary>
    KeyNeedsHttps,

    /// <summary>The model's name is empty.</summary>
    NoModel,
}

/// <summary>
/// An OpenAI-compatible chat endpoint (BR2, BR3): its base address (up to and including <c>/v1</c>), the model's
/// name and, for BR2, the person's key (NFR-7: read from the secret store for the turn, never kept in settings).
/// </summary>
public sealed record ModelEndpoint(Uri Address, string Model, string? Key = null)
{
    /// <summary>Whether the endpoint may be used at all, before any connection.</summary>
    public EndpointRefusal Check()
    {
        if (!Address.IsAbsoluteUri || Address.Scheme is not ("http" or "https") || Address.Host.Length == 0 || Address.UserInfo.Length > 0)
            return EndpointRefusal.NotAnAddress;
        if (Model.Trim().Length == 0)
            return EndpointRefusal.NoModel;
        if (Key is { Length: > 0 } && Address.Scheme != "https")
            return EndpointRefusal.KeyNeedsHttps;
        return EndpointRefusal.None;
    }

    /// <summary>Plain HTTP (allowed only without a key): the view warns that the words travel unencrypted.</summary>
    public bool PlainHttp => Address.Scheme == "http";

    /// <summary>
    /// The address names this computer (a loopback literal or <c>localhost</c>): the path is declared on the device,
    /// and every connection must then reach a loopback address (<see cref="EndpointPlace"/>), else it is refused.
    /// Anything else, the person's LAN included, is a path that leaves the device (D20).
    /// </summary>
    public bool NamesThisComputer =>
        string.Equals(Address.Host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(Address.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));

    /// <summary>The chat completions address.</summary>
    public Uri ChatAddress => new(Address.AbsoluteUri.TrimEnd('/') + "/chat/completions");
}

/// <summary>Where a connection actually went: judged on the address connected, never on the name (05 § BR2 and BR3 transport).</summary>
public static class EndpointPlace
{
    public static bool IsThisComputer(IPAddress address) =>
        IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
}

/// <summary>A connection refused because the address it resolved to is not where the path's consent allows.</summary>
public sealed class EndpointMovedException(string host) : IOException($"The model server's name no longer resolves to this computer: {host}.")
{
    public string Host { get; } = host;
}

/// <summary>
/// The HTTP transport of a model endpoint: no redirect followed (a 307 would resend the words to another host),
/// every connection resolved here and judged on its address before it is opened, a cap on what a reply may hold.
/// </summary>
public static class ModelTransport
{
    /// <summary>The longest reply read, in bytes.</summary>
    public const int MaxReply = 4 << 20;

    /// <param name="endpoint">The endpoint the client is for.</param>
    /// <param name="resolve">Name resolution (tests give their own); every connection resolves again.</param>
    public static HttpClient Create(ModelEndpoint endpoint, Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
    {
        resolve ??= (host, cancel) => Dns.GetHostAddressesAsync(host, cancel);
        var local = endpoint.NamesThisComputer;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false, // a system proxy would carry the words elsewhere, unseen by the path's consent
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(1),
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ConnectCallback = async (context, cancel) =>
            {
                var host = context.DnsEndPoint.Host;
                var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal) ? [literal] : await resolve(host, cancel).ConfigureAwait(false);
                if (addresses.Length == 0)
                    throw new SocketException((int)SocketError.HostNotFound);
                // A name of this computer must resolve to nothing else at all, not merely first.
                if (local && !addresses.All(EndpointPlace.IsThisComputer))
                    throw new EndpointMovedException(host);
                // Each address in turn (localhost is often ::1 first, while a server listens on 127.0.0.1 only).
                SocketException? last = null;
                foreach (var address in addresses)
                {
                    var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try
                    {
                        await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancel).ConfigureAwait(false);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (SocketException e)
                    {
                        socket.Dispose();
                        last = e;
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                }
                throw last!;
            },
        };
        return new HttpClient(handler) { MaxResponseContentBufferSize = MaxReply, Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>The address a socket transport's requests name: the host is never resolved, only the socket is reached.</summary>
    public static readonly Uri SocketAddress = new("http://localhost/v1");

    /// <summary>
    /// The transport of an engine Peguwire runs itself (BR6, ADR-0032): every connection goes to the Unix socket
    /// at <paramref name="socketPath"/>, a file in a user-only folder, never to a port. No redirect, no proxy, no
    /// cookies, the same reply cap.
    /// </summary>
    public static HttpClient OverSocket(string socketPath)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(1),
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ConnectCallback = async (_, cancel) =>
            {
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancel).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        return new HttpClient(handler) { MaxResponseContentBufferSize = MaxReply, Timeout = Timeout.InfiniteTimeSpan };
    }
}
