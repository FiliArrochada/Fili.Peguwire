using System.Net.WebSockets;

namespace Fili.Peguwire.Transport;

/// <summary>Passes bytes both ways between two streams until either ends, which ends the other.</summary>
public static class StreamBridge
{
    /// <summary>Runs until either side ends, fails or <paramref name="cancellationToken"/> fires; never throws for those.</summary>
    public static async Task RunAsync(Stream a, Stream b, CancellationToken cancellationToken)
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
        // InvalidOperationException: a write to a socket that was closed (the gateway closes a socket to say its
        // device was unpaired while the other pump may still write).
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or WebSocketException
                                      or InvalidOperationException or System.Security.Authentication.AuthenticationException)
        {
        }
    }
}
