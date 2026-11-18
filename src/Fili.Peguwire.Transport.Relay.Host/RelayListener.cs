using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Transport.Relay.Host;

/// <summary>
/// This computer waiting on its relay: one socket kept open to the relay's room (with the relay key);
/// for each session the relay names, a fresh socket to it, TLS as the server with this computer's
/// certificate, the device's token read and checked, and, when <paramref name="authorize"/> knows it,
/// the socket joined to a fresh <c>hc connect</c> (<paramref name="core"/>). Dials again with backoff
/// when the relay is gone. Logs outcomes and device ids, never the key, a token, the room or a byte.
/// </summary>
/// <param name="relay">The relay's address (<see cref="RelayAddress.Parse"/>).</param>
/// <param name="room">This computer's room.</param>
/// <param name="key">The relay key.</param>
/// <param name="certificate">This computer's certificate (<see cref="ComputerCertificate"/>).</param>
/// <param name="authorize">The device a token belongs to, or null.</param>
/// <param name="core">A fresh connection to this computer's core.</param>
public sealed class RelayListener(Uri relay, string room, string key, X509Certificate2 certificate, Func<string, string?> authorize,
    Func<IHerdrTransport> core, ILogger? logger = null) : IAsyncDisposable
{
    /// <summary>The longest token line read before giving up on a device.</summary>
    const int MaxTokenLength = 256;

    /// <summary>How long a device has for TLS and its token.</summary>
    internal static TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The longest pause between attempts to reach the relay.</summary>
    internal static TimeSpan MaxBackoff { get; set; } = TimeSpan.FromSeconds(60);

    readonly ILogger _logger = logger ?? NullLogger.Instance;
    readonly CancellationTokenSource _stop = new();
    readonly ConcurrentDictionary<CancellationTokenSource, string> _sockets = new();
    Task? _loop;
    volatile bool _waiting;
    volatile bool _keyRefused;

    /// <summary>Whether its socket to the relay is open now.</summary>
    public bool Waiting => _waiting;

    /// <summary>Whether the relay refused the key at the last attempt.</summary>
    public bool KeyRefused => _keyRefused;

    /// <summary>Devices joined to the core through the relay right now.</summary>
    public int Open => _sockets.Count;

    /// <summary>Starts waiting on the relay, in the background.</summary>
    public void Start() => _loop ??= Task.Run(() => LoopAsync(_stop.Token));

    /// <summary>Ends every socket of device <paramref name="id"/> (it was unpaired).</summary>
    public void End(string id)
    {
        foreach (var (stop, device) in _sockets)
        {
            if (device != id)
                continue;
            try
            {
                stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // That socket ended by itself just now.
            }
        }
    }

    async Task LoopAsync(CancellationToken stop)
    {
        var backoff = TimeSpan.FromSeconds(1);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (await WaitAsync(stop).ConfigureAwait(false))
                    backoff = TimeSpan.FromSeconds(1);
            }
            catch (Exception e) when (e is WebSocketException or HttpRequestException or IOException)
            {
                _logger.LogInformation("The relay could not be reached: {Kind}", e.GetType().Name);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                break;
            }
            finally
            {
                _waiting = false;
            }

            try
            {
                await Task.Delay(backoff, stop).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            backoff = TimeSpan.FromTicks(Math.Min(backoff.Ticks * 2, MaxBackoff.Ticks));
        }
    }

    /// <summary>One stay on the relay: true when it was reached (the socket then closed), false when the key was refused.</summary>
    async Task<bool> WaitAsync(CancellationToken stop)
    {
        using var socket = Socket();
        try
        {
            await socket.ConnectAsync(RelayAddress.WaitOn(relay, room), stop).ConfigureAwait(false);
        }
        catch (WebSocketException) when (socket.HttpStatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            if (!_keyRefused)
                _logger.LogWarning("The relay refused this computer's relay key");
            _keyRefused = true;
            return false;
        }

        _keyRefused = false;
        _waiting = true;
        _logger.LogInformation("Waiting on the relay {Relay}", relay.GetLeftPart(UriPartial.Authority));
        var buffer = new byte[128];
        while (socket.State == WebSocketState.Open)
        {
            var message = await socket.ReceiveAsync(buffer, stop).ConfigureAwait(false);
            if (message.MessageType == WebSocketMessageType.Close)
                break;
            if (message is { MessageType: WebSocketMessageType.Text, EndOfMessage: true })
            {
                var session = Encoding.ASCII.GetString(buffer, 0, message.Count);
                _ = Task.Run(() => ServeAsync(session, stop), stop);
            }
        }

        return true;
    }

    /// <summary>One device: the socket for its session, TLS, its token, then the core.</summary>
    async Task ServeAsync(string session, CancellationToken stop)
    {
        try
        {
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stop);
            handshake.CancelAfter(HandshakeTimeout);
            var socket = Socket();
            try
            {
                await socket.ConnectAsync(RelayAddress.AcceptFor(relay, session), handshake.Token).ConfigureAwait(false);
            }
            catch
            {
                socket.Dispose();
                throw;
            }

            await using var tls = new SslStream(WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true), leaveInnerStreamOpen: false);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, handshake.Token).ConfigureAwait(false);
            var device = await ReadTokenAsync(tls, handshake.Token).ConfigureAwait(false) is { } token ? authorize(token) : null;
            if (device is null)
            {
                _logger.LogWarning("A device with no known token was refused through the relay");
                await tls.WriteAsync(new[] { (byte)0 }, handshake.Token).ConfigureAwait(false);
                await tls.FlushAsync(handshake.Token).ConfigureAwait(false);
                // The device hangs up once it has read the answer: closing first could lose it on the way.
                await HangUpAfterAsync(tls, handshake.Token).ConfigureAwait(false);
                return;
            }

            Stream coreStream;
            try
            {
                coreStream = await core().OpenAsync(handshake.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The device sees the connection end before an answer: not there for now.
                _logger.LogWarning("The core could not be reached for {Device}: {Kind}", device, e.GetType().Name);
                return;
            }

            await using (coreStream.ConfigureAwait(false))
            {
                await tls.WriteAsync(new[] { (byte)1 }, handshake.Token).ConfigureAwait(false);
                await tls.FlushAsync(handshake.Token).ConfigureAwait(false);
                using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
                _sockets[end] = device;
                _logger.LogInformation("{Device} joined through the relay ({Open} open)", device, Open);
                try
                {
                    await StreamBridge.RunAsync(tls, coreStream, end.Token).ConfigureAwait(false);
                }
                finally
                {
                    _sockets.TryRemove(end, out _);
                }

                _logger.LogInformation("{Device} left ({Open} open)", device, Open);
            }
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException or IOException or OperationCanceledException
                                      or System.Security.Authentication.AuthenticationException or ObjectDisposedException)
        {
            if (!stop.IsCancellationRequested)
                _logger.LogInformation("A device's connection through the relay ended early: {Kind}", e.GetType().Name);
        }
    }

    /// <summary>Waits, a few seconds at most, for the other end to close.</summary>
    static async Task HangUpAfterAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var buffer = new byte[64];
            while (await stream.ReadAsync(buffer, wait.Token).ConfigureAwait(false) > 0)
            {
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or WebSocketException or ObjectDisposedException)
        {
        }
    }

    /// <summary>The token line a device sends first; null when it sends none, or too long a one.</summary>
    static async Task<string?> ReadTokenAsync(Stream stream, CancellationToken cancellationToken)
    {
        var line = new List<byte>();
        var one = new byte[1];
        while (line.Count <= MaxTokenLength)
        {
            if (await stream.ReadAsync(one, cancellationToken).ConfigureAwait(false) == 0)
                return null;
            if (one[0] == (byte)'\n')
                return Encoding.UTF8.GetString(line.ToArray());
            line.Add(one[0]);
        }

        return null;
    }

    ClientWebSocket Socket()
    {
        var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        socket.Options.SetRequestHeader("Authorization", "Bearer " + key);
        // Pings find a relay that went away without closing.
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
        return socket;
    }

    /// <summary>Stops waiting and ends every device's socket.</summary>
    public async ValueTask DisposeAsync()
    {
        // Every device's socket is linked to it: they end too. Cancelling each one here could meet one
        // that had just ended and disposed its source.
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_loop is not null)
            await _loop.ConfigureAwait(false);
        _stop.Dispose();
    }
}
