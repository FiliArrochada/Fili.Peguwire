using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Fili.Peguwire.Site;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Transport.Relay.Server;

/// <summary>
/// The relay: a computer holding the relay key waits on a room (<c>/wait</c>, one WebSocket it keeps);
/// a device asks for that room (<c>/join</c>); the relay tells the waiting computer a fresh session id,
/// the computer opens a socket for it (<c>/accept</c>, with the key), and the relay passes bytes between
/// that socket and the device's until either ends. It never reads them: the two ends speak TLS to each
/// other through it. Without the key nobody can wait or accept, so a stranger who finds the relay can
/// only ask for a room nobody waits on. Logs counts and outcomes, never a key, a room or a byte.
/// With <paramref name="site"/> it also serves the browser head on every other path, so a page joins
/// through the relay it came from, under the certificate the person's proxy gives that address.
/// </summary>
/// <param name="key">The relay key, set by whoever deployed it.</param>
/// <param name="site">The browser head's files; null serves no page.</param>
public sealed class RelayServer(string key, ILogger? logger = null, SitePages? site = null) : IAsyncDisposable
{
    /// <summary>How long a device waits for its computer to answer before the relay gives up.</summary>
    internal static TimeSpan AcceptTimeout { get; set; } = TimeSpan.FromSeconds(15);

    const int MaxRooms = 1024, MaxPendingPerRoom = 16;

    readonly ILogger _logger = logger ?? NullLogger.Instance;
    readonly byte[] _keyHash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
    readonly ConcurrentDictionary<string, Waiter> _rooms = new();
    readonly ConcurrentDictionary<string, Pending> _pending = new();
    WebApplication? _app;

    /// <summary>Where it listens once started; null when stopped.</summary>
    public Uri? Address { get; private set; }

    /// <summary>Rooms a computer waits on right now.</summary>
    public int Rooms => _rooms.Count;

    /// <summary>Starts listening, plain HTTP (a reverse proxy in front gives it TLS), on <paramref name="address"/>:<paramref name="port"/> (0: any free port).</summary>
    public async Task StartAsync(IPAddress address, int port, CancellationToken cancellationToken = default)
    {
        if (_app is not null)
            throw new InvalidOperationException("The relay is already started.");
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => k.Listen(address, port));
        var app = builder.Build();
        // Pings keep idle sockets open through proxies and find dead ones.
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
        app.Map(RelayProtocol.Wait, WaitAsync);
        app.Map(RelayProtocol.Join, JoinAsync);
        app.Map(RelayProtocol.Accept, AcceptAsync);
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
        Address = new Uri(app.Urls.First());
        _logger.LogInformation("Relay listening on {Address}", Address);
    }

    /// <summary>A computer waits on its room: one socket it keeps, told each new session's id.</summary>
    async Task WaitAsync(HttpContext context)
    {
        if (!Ready(context, needsKey: true) || Room(context) is not { } room)
            return;
        if (!_rooms.ContainsKey(room) && _rooms.Count >= MaxRooms)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        var waiter = new Waiter(socket);
        // The same computer coming back (a restart, a lost network): the new socket takes the room.
        if (_rooms.TryGetValue(room, out var old))
            old.Socket.Abort();
        _rooms[room] = waiter;
        _logger.LogInformation("A computer waits ({Rooms} rooms)", Rooms);
        try
        {
            // It says nothing: reading only notices it leave.
            var buffer = new byte[256];
            while (socket.State == WebSocketState.Open)
            {
                var message = await socket.ReceiveAsync(buffer, context.RequestAborted).ConfigureAwait(false);
                if (message.MessageType == WebSocketMessageType.Close)
                    break;
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException)
        {
        }
        finally
        {
            _rooms.TryRemove(new KeyValuePair<string, Waiter>(room, waiter));
            _logger.LogInformation("A computer left ({Rooms} rooms)", Rooms);
        }
    }

    /// <summary>A device asks for a room: joined to the socket its computer opens for it, or refused.</summary>
    async Task JoinAsync(HttpContext context)
    {
        if (!Ready(context, needsKey: false) || Room(context) is not { } room)
            return;
        if (!_rooms.TryGetValue(room, out var waiter))
        {
            // Nobody waits there: the computer is off, or no such room.
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (_pending.Values.Count(p => p.Room == room) >= MaxPendingPerRoom)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var session = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var pending = new Pending(room);
        _pending[session] = pending;
        try
        {
            if (!await waiter.TellAsync(session, context.RequestAborted).ConfigureAwait(false))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            WebSocket computer;
            try
            {
                computer = await pending.Accepted.Task.WaitAsync(AcceptTimeout, context.RequestAborted).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _logger.LogWarning("A computer did not answer a device in time");
                context.Response.StatusCode = StatusCodes.Status504GatewayTimeout;
                return;
            }

            var device = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
            _logger.LogInformation("A device joined its computer");
            await using (var a = WebSocketStream.Create(device, WebSocketMessageType.Binary, ownsWebSocket: true))
            await using (var b = WebSocketStream.Create(computer, WebSocketMessageType.Binary, ownsWebSocket: true))
                await BridgeAsync(a, b, context.RequestAborted).ConfigureAwait(false);
            _logger.LogInformation("A device left its computer");
        }
        finally
        {
            _pending.TryRemove(session, out _);
            pending.Done.TrySetResult();
        }
    }

    /// <summary>The computer's socket for one session: handed to the device waiting on it, held until they are done.</summary>
    async Task AcceptAsync(HttpContext context)
    {
        if (!Ready(context, needsKey: true))
            return;
        if (context.Request.Query[RelayProtocol.SessionParameter].ToString() is not { Length: 32 } session
            || !_pending.TryGetValue(session, out var pending) || pending.Accepted.Task.IsCompleted)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        if (!pending.Accepted.TrySetResult(socket))
        {
            socket.Abort();
            return;
        }

        // The socket lives while the device's handler passes bytes through it.
        await pending.Done.Task.WaitAsync(context.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>A WebSocket request, with the key where it needs one; answers and returns false otherwise.</summary>
    bool Ready(HttpContext context, bool needsKey)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return false;
        }

        if (needsKey && !KeyMatches(context.Request.Headers.Authorization.ToString()))
        {
            _logger.LogWarning("A request from {From} without the relay key was refused", context.Connection.RemoteIpAddress);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return false;
        }

        return true;
    }

    bool KeyMatches(string authorization) =>
        authorization.StartsWith(RelayProtocol.BearerPrefix, StringComparison.Ordinal)
        && CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(authorization[RelayProtocol.BearerPrefix.Length..])), _keyHash);

    /// <summary>The room asked for, when it has a room's shape; answers 400 otherwise.</summary>
    static string? Room(HttpContext context)
    {
        var room = context.Request.Query[RelayProtocol.RoomParameter].ToString();
        if (RelayProtocol.IsRoom(room))
            return room;
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return null;
    }

    /// <summary>Passes bytes both ways until either side ends, fails or is cancelled; never throws for those.</summary>
    internal static async Task BridgeAsync(Stream a, Stream b, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var up = PumpAsync(a, b, stop.Token);
        var down = PumpAsync(b, a, stop.Token);
        await Task.WhenAny(up, down).ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(up, down).ConfigureAwait(false);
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
        // InvalidOperationException: a write to a socket the other side closed (a computer that unpairs closes
        // its socket while the device's bytes may still be on their way).
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or WebSocketException
                                      or InvalidOperationException)
        {
        }
    }

    /// <summary>Stops listening and ends every socket.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _app, null) is { } app)
        {
            foreach (var waiter in _rooms.Values)
            {
                // A waiter whose request has just ended may not have left the rooms yet: its socket's
                // context is gone, and aborting it throws.
                try
                {
                    waiter.Socket.Abort();
                }
                catch (ObjectDisposedException)
                {
                }
            }
            foreach (var pending in _pending.Values)
                pending.Done.TrySetResult();
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
            Address = null;
        }
    }

    /// <summary>A computer's waiting socket; one message at a time goes down it.</summary>
    sealed class Waiter(WebSocket socket)
    {
        readonly SemaphoreSlim _send = new(1, 1);

        public WebSocket Socket => socket;

        /// <summary>Tells the computer a session's id; false when its socket is gone.</summary>
        public async Task<bool> TellAsync(string session, CancellationToken cancellationToken)
        {
            await _send.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await socket.SendAsync(Encoding.ASCII.GetBytes(session), WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (Exception e) when (e is WebSocketException or ObjectDisposedException or IOException)
            {
                return false;
            }
            finally
            {
                _send.Release();
            }
        }
    }

    /// <summary>A device waiting for its computer's socket.</summary>
    sealed class Pending(string room)
    {
        public string Room => room;
        public TaskCompletionSource<WebSocket> Accepted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
