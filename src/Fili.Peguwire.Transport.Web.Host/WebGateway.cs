using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using Fili.Peguwire.Site;
using Fili.Peguwire.Transport.Web;
using HerdrNet.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Transport.Web.Host;

/// <summary>
/// The web gateway: a WebSocket on <c>/connect</c> whose token <paramref name="authorize"/> accepts is
/// joined to a fresh connection to this computer's core (<c>hc connect</c>, through <paramref name="core"/>),
/// bytes passed both ways until either side ends. No token, or one it does not know, is refused before
/// anything runs. Nothing listens until <see cref="StartAsync"/>; disposing stops it and ends every
/// socket. Logs only addresses, device ids, counts and outcomes, never a token or what passes through.
/// With <paramref name="site"/> it also serves the browser head on every other path, so a page and the
/// socket it opens come from the same address and the same certificate.
/// </summary>
/// <param name="core">A fresh connection to this computer's core.</param>
/// <param name="authorize">The device a token belongs to, or null when it belongs to none.</param>
/// <param name="site">The browser head's files; null serves no page.</param>
public sealed class WebGateway(Func<IHerdrTransport> core, Func<string, string?> authorize, ILogger? logger = null, SitePages? site = null) : IAsyncDisposable
{
    /// <summary>The path a carrier connects to.</summary>
    public const string ConnectPath = WebCode.ConnectPath;

    readonly ILogger _logger = logger ?? NullLogger.Instance;
    readonly ConcurrentDictionary<CancellationTokenSource, Joined> _sockets = new();

    /// <summary>An open socket: its device, and the socket, to close it saying why.</summary>
    sealed record Joined(string Device, WebSocket Socket);

    /// <summary>How long unpairing waits for a device's sockets to take the close before ending them anyway.</summary>
    static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(2);
    WebApplication? _app;

    /// <summary>Where it listens once started (the port the system chose when asked for 0); null when stopped.</summary>
    public Uri? Address { get; private set; }

    /// <summary>The port it listens on; null when stopped.</summary>
    public int? Port => Address?.Port;

    /// <summary>Sockets joined to the core right now.</summary>
    public int Open => _sockets.Count;

    /// <summary>
    /// Starts listening on <paramref name="address"/>:<paramref name="port"/> (0: any free port), TLS only,
    /// with <paramref name="certificate"/>: there is no plain listener.
    /// </summary>
    public async Task StartAsync(IPAddress address, int port, X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        if (_app is not null)
            throw new InvalidOperationException("The gateway is already started.");
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelHttpsConfiguration();
        builder.WebHost.ConfigureKestrel(k => k.Listen(address, port, listen => listen.UseHttps(certificate)));
        var app = builder.Build();
        app.UseWebSockets();
        app.Map(ConnectPath, JoinAsync);
        if (site is not null)
            app.MapGet("/{**path}", (HttpContext context, string? path) => site.ServeAsync(context, path));
        try
        {
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        _app = app;
        // The address actually bound (a port asked as 0 is chosen by the system at start).
        Address = new Uri(app.Urls.First());
        _logger.LogInformation("Web gateway listening on {Address}", Address);
    }

    /// <summary>
    /// Ends every socket of device <paramref name="id"/> (it was unpaired), closing each with
    /// <see cref="WebCode.UnpairedCloseStatus"/> first so the device forgets this computer instead of offering a
    /// Reconnect that cannot work. Waits briefly for that (it runs on the dialog's thread, and the gateway may stop
    /// right after, which would end the sockets without saying why); whatever has not closed by then is ended.
    /// </summary>
    public void End(string id)
    {
        var ending = _sockets.Where(s => s.Value.Device == id).ToList();
        if (ending.Count == 0)
            return;
        try
        {
            Task.Run(async () =>
            {
                await Task.WhenAll(ending.Select(s => SayUnpairedAsync(s.Value.Socket))).ConfigureAwait(false);
                // The device answers the close and its bridge ends by itself; give it the moment that takes.
                var until = DateTime.UtcNow + CloseWait;
                while (ending.Any(s => _sockets.ContainsKey(s.Key)) && DateTime.UtcNow < until)
                    await Task.Delay(50).ConfigureAwait(false);
            }).Wait(CloseWait * 2);
        }
        catch (AggregateException)
        {
        }

        foreach (var (stop, _) in ending)
            Cancel(stop);
    }

    static async Task SayUnpairedAsync(WebSocket socket)
    {
        using var timeout = new CancellationTokenSource(CloseWait);
        try
        {
            // The socket's sends are serialised, so this waits behind a write the bridge has in flight; nothing is
            // written after it.
            await socket.CloseOutputAsync((WebSocketCloseStatus)WebCode.UnpairedCloseStatus, WebCode.UnpairedCloseReason, timeout.Token)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // Already closing or gone: ending it is all that is left.
        }
    }

    /// <summary>Ends one socket; one that ended by itself just now has disposed its source already.</summary>
    static void Cancel(CancellationTokenSource stop)
    {
        try
        {
            stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    async Task JoinAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var from = context.Connection.RemoteIpAddress;
        if (context.Request.Query[WebCode.TokenParameter].ToString() is not { Length: > 0 } token || authorize(token) is not { } device)
        {
            _logger.LogWarning("Web gateway: a socket from {From} with no known token was refused", from);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        Stream coreStream;
        try
        {
            coreStream = await core().OpenAsync(context.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogWarning("Web gateway: the core could not be reached for {Device}: {Kind}", device, e.GetType().Name);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        _sockets[stop] = new Joined(device, socket);
        _logger.LogInformation("Web gateway: {Device} joined from {From} ({Open} open)", device, from, Open);
        try
        {
            await using (coreStream.ConfigureAwait(false))
            await using (var web = WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true))
                // Either side ending ends the other: the core gone closes the socket, a closed socket ends hc connect.
                await StreamBridge.RunAsync(web, coreStream, stop.Token).ConfigureAwait(false);
        }
        finally
        {
            _sockets.TryRemove(stop, out _);
        }

        _logger.LogInformation("Web gateway: {Device} left ({Open} open)", device, Open);
    }

    /// <summary>Stops listening and ends every open socket.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _app, null) is { } app)
        {
            foreach (var stop in _sockets.Keys)
                Cancel(stop);
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
            Address = null;
            _logger.LogInformation("Web gateway stopped");
        }
    }
}
