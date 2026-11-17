using System.Net;
using System.Net.WebSockets;
using HerdrNet.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Transport.Web.Host;

/// <summary>
/// The web gateway: a WebSocket on <c>/connect</c> is joined to a fresh connection to this computer's
/// core (<c>hc connect</c>, through <paramref name="core"/>), bytes passed both ways until either side
/// ends. Nothing listens until <see cref="StartAsync"/>; disposing stops it and ends every socket.
/// Logs only addresses, counts and outcomes, never what passes through.
/// </summary>
public sealed class WebGateway(Func<IHerdrTransport> core, ILogger? logger = null) : IAsyncDisposable
{
    /// <summary>The path a carrier connects to.</summary>
    public const string ConnectPath = "/connect";

    readonly ILogger _logger = logger ?? NullLogger.Instance;
    WebApplication? _app;
    int _open;

    /// <summary>Where it listens once started (the port the system chose when asked for 0).</summary>
    public Uri? Address { get; private set; }

    /// <summary>Sockets joined to the core right now.</summary>
    public int Open => Volatile.Read(ref _open);

    /// <summary>Starts listening on <paramref name="address"/>:<paramref name="port"/> (0: any free port).</summary>
    public async Task StartAsync(IPAddress address, int port, CancellationToken cancellationToken = default)
    {
        if (_app is not null)
            throw new InvalidOperationException("The gateway is already started.");
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => k.Listen(address, port));
        var app = builder.Build();
        app.UseWebSockets();
        app.Map(ConnectPath, JoinAsync);
        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        _app = app;
        // The address actually bound (a port asked as 0 is chosen by the system at start).
        Address = new Uri(app.Urls.First());
        _logger.LogInformation("Web gateway listening on {Address}", Address);
    }

    async Task JoinAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var from = context.Connection.RemoteIpAddress;
        Stream coreStream;
        try
        {
            coreStream = await core().OpenAsync(context.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogWarning("Web gateway: the core could not be reached for {From}: {Kind}", from, e.GetType().Name);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        Interlocked.Increment(ref _open);
        _logger.LogInformation("Web gateway: {From} joined ({Open} open)", from, Open);
        await using (coreStream.ConfigureAwait(false))
        await using (var web = WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true))
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            var up = PumpAsync(web, coreStream, stop.Token);
            var down = PumpAsync(coreStream, web, stop.Token);
            // Either side ending ends the other: the core gone closes the socket, a closed socket ends hc connect.
            await Task.WhenAny(up, down).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(up, down).ConfigureAwait(false);
        }

        Interlocked.Decrement(ref _open);
        _logger.LogInformation("Web gateway: {From} left ({Open} open)", from, Open);
    }

    static async Task PumpAsync(Stream from, Stream to, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            int read;
            while ((read = await from.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                await to.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or WebSocketException)
        {
        }
    }

    /// <summary>Stops listening and ends every open socket.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _app, null) is { } app)
        {
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
            _logger.LogInformation("Web gateway stopped");
        }
    }
}
