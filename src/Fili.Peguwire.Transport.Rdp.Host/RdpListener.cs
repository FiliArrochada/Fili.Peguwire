using System.Collections.Concurrent;
using System.Text;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Transport.Rdp.Host;

/// <summary>
/// This computer, in a Remote Desktop session, keeping one channel open to the client's mstsc: it
/// names this computer (<see cref="RdpWire.Hello"/>), and Peguwire's plug-in there offers it to one
/// device on a local pipe. When a device takes it (its first bytes arrive), the next channel is opened
/// at once for the one after, and this one gets the device's token, checked by <paramref name="authorize"/>,
/// and is joined to a fresh <c>hc connect</c> (<paramref name="core"/>). Until a client with the plug-in
/// is connected no channel opens, and it tries again every few seconds. Logs outcomes and device ids,
/// never a token or a byte.
/// </summary>
/// <param name="computerId">This computer's id (<see cref="RdpWire.IsComputerId"/>).</param>
/// <param name="open">A new channel, or null when none can be opened now (<see cref="RdpChannels.Open"/>).</param>
/// <param name="authorize">The device a token belongs to, or null.</param>
/// <param name="core">A fresh connection to this computer's core.</param>
public sealed class RdpListener(string computerId, Func<Stream?> open, Func<string, string?> authorize, Func<IHerdrTransport> core,
    ILogger? logger = null) : IAsyncDisposable
{
    /// <summary>The longest token line read before giving up on a device.</summary>
    const int MaxTokenLength = 256;

    /// <summary>How long between attempts to open a channel while none opens.</summary>
    internal static TimeSpan RetryEvery { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How long a device has for its token once it took a channel.</summary>
    internal static TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(30);

    readonly ILogger _logger = logger ?? NullLogger.Instance;
    readonly CancellationTokenSource _stop = new();
    readonly ConcurrentDictionary<CancellationTokenSource, string> _devices = new();
    Task? _loop;
    volatile bool _offering;

    /// <summary>Whether a channel is open and waiting for a device now.</summary>
    public bool Offering => _offering;

    /// <summary>Devices joined to the core through Remote Desktop right now.</summary>
    public int Open => _devices.Count;

    /// <summary>Starts keeping a channel open, in the background.</summary>
    public void Start() => _loop ??= Task.Run(() => LoopAsync(_stop.Token));

    /// <summary>Ends every connection of device <paramref name="id"/> (it was unpaired).</summary>
    public void End(string id)
    {
        foreach (var (stop, device) in _devices)
        {
            if (device != id)
                continue;
            try
            {
                stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // That connection ended by itself just now.
            }
        }
    }

    async Task LoopAsync(CancellationToken stop)
    {
        var reached = false;
        while (!stop.IsCancellationRequested)
        {
            Stream? channel = null;
            try
            {
                channel = open();
                if (channel is null)
                {
                    if (reached)
                        _logger.LogInformation("The Remote Desktop client went: no channel opens");
                    reached = false;
                    await Task.Delay(RetryEvery, stop).ConfigureAwait(false);
                    continue;
                }

                if (!reached)
                    _logger.LogInformation("A channel is open to the Remote Desktop client");
                reached = true;
                await channel.WriteAsync(RdpWire.Hello(computerId), stop).ConfigureAwait(false);
                await channel.FlushAsync(stop).ConfigureAwait(false);
                _offering = true;
                var first = new byte[MaxTokenLength + 1];
                var read = await channel.ReadAsync(first, stop).ConfigureAwait(false);
                _offering = false;
                if (read == 0)
                {
                    // The client closed it without a device (its window closed): open another, after a pause.
                    await channel.DisposeAsync().ConfigureAwait(false);
                    await Task.Delay(RetryEvery, stop).ConfigureAwait(false);
                    continue;
                }

                var taken = channel;
                channel = null;
                _ = Task.Run(() => ServeAsync(taken, first.AsMemory(0, read), stop), stop);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or UnauthorizedAccessException)
            {
                _offering = false;
                _logger.LogInformation("A channel to the Remote Desktop client ended early: {Kind}", e.GetType().Name);
                try
                {
                    await Task.Delay(RetryEvery, stop).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            finally
            {
                if (channel is not null)
                    await channel.DisposeAsync().ConfigureAwait(false);
            }
        }

        _offering = false;
    }

    /// <summary>One device: its token (starting in <paramref name="first"/>), then the core.</summary>
    async Task ServeAsync(Stream channel, ReadOnlyMemory<byte> first, CancellationToken stop)
    {
        await using var owned = channel.ConfigureAwait(false);
        try
        {
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stop);
            handshake.CancelAfter(HandshakeTimeout);
            var (token, rest) = await ReadTokenAsync(channel, first, handshake.Token).ConfigureAwait(false);
            var device = token is null ? null : authorize(token);
            if (device is null)
            {
                _logger.LogWarning("A device with no known token was refused through Remote Desktop");
                await channel.WriteAsync(new[] { RdpCarrier.Refused }, handshake.Token).ConfigureAwait(false);
                await channel.FlushAsync(handshake.Token).ConfigureAwait(false);
                // The device hangs up once it has read the answer: closing first could lose it on the way.
                await HangUpAfterAsync(channel, handshake.Token).ConfigureAwait(false);
                return;
            }

            Stream coreStream;
            try
            {
                coreStream = await core().OpenAsync(handshake.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogWarning("The core could not be reached for {Device}: {Kind}", device, e.GetType().Name);
                return;
            }

            await using (coreStream.ConfigureAwait(false))
            {
                await channel.WriteAsync(new[] { RdpCarrier.Accepted }, handshake.Token).ConfigureAwait(false);
                await channel.FlushAsync(handshake.Token).ConfigureAwait(false);
                // Bytes the device sent right behind its token belong to the protocol.
                if (rest.Length > 0)
                    await coreStream.WriteAsync(rest, handshake.Token).ConfigureAwait(false);
                using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
                _devices[end] = device;
                _logger.LogInformation("{Device} joined through Remote Desktop ({Open} open)", device, Open);
                try
                {
                    await StreamBridge.RunAsync(channel, coreStream, end.Token).ConfigureAwait(false);
                }
                finally
                {
                    _devices.TryRemove(end, out var _);
                }

                _logger.LogInformation("{Device} left ({Open} open)", device, Open);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
            if (!stop.IsCancellationRequested)
                _logger.LogInformation("A device's connection through Remote Desktop ended early: {Kind}", e.GetType().Name);
        }
    }

    /// <summary>
    /// The token line a device sends first, and whatever came after it in the same read; a null token
    /// when the line never ends or is too long.
    /// </summary>
    static async Task<(string? Token, byte[] After)> ReadTokenAsync(Stream stream, ReadOnlyMemory<byte> first, CancellationToken cancellationToken)
    {
        var line = new List<byte>(first.ToArray());
        var buffer = new byte[MaxTokenLength + 1];
        while (true)
        {
            var end = line.IndexOf((byte)'\n');
            if (end >= 0)
                return (end <= MaxTokenLength ? Encoding.UTF8.GetString(line.GetRange(0, end).ToArray()) : null, line.GetRange(end + 1, line.Count - end - 1).ToArray());
            if (line.Count > MaxTokenLength)
                return (null, []);
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return (null, []);
            line.AddRange(buffer.AsSpan(0, read));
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
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }

    /// <summary>Stops offering channels and ends every device's connection.</summary>
    public async ValueTask DisposeAsync()
    {
        // Every device's connection is linked to it: they end too.
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_loop is not null)
            await _loop.ConfigureAwait(false);
        _stop.Dispose();
    }
}
