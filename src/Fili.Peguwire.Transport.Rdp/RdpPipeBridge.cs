using System.IO.Pipes;
using System.Threading.Channels;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// The plug-in's side of one channel from the session: its first message (<see cref="RdpWire.Hello"/>)
/// names the computer, and the channel is then offered to one client on that computer's local pipe,
/// for this Windows user only. Bytes pass both ways until either side closes, which closes the other.
/// Compiled into the mstsc plug-in, where mstsc calls <see cref="Received"/> and <see cref="Closed"/>
/// and <paramref name="send"/>/<paramref name="close"/> reach the channel; the tests drive it the same way.
/// Logs events and counts only (<paramref name="log"/>), never a byte.
/// </summary>
/// <param name="send">Writes one message to the session (from the bridge's own threads).</param>
/// <param name="close">Closes the channel.</param>
internal sealed class RdpPipeBridge(Action<ReadOnlyMemory<byte>> send, Action close, Action<string>? log = null)
{
    /// <summary>The largest message sent to the session at once.</summary>
    internal const int MaxMessage = 64 * 1024;

    readonly Channel<byte[]> _fromSession = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    readonly Lock _gate = new();
    NamedPipeServerStream? _pipe;
    bool _hello, _closed;

    /// <summary>The computer the channel came from, once its hello arrived.</summary>
    public string? ComputerId { get; private set; }

    /// <summary>A message from the session.</summary>
    public void Received(ReadOnlySpan<byte> message)
    {
        lock (_gate)
        {
            if (_closed)
                return;
            if (_hello)
            {
                _fromSession.Writer.TryWrite(message.ToArray());
                return;
            }

            _hello = true;
            ComputerId = RdpWire.ParseHello(message);
            if (ComputerId is null)
            {
                log?.Invoke("a channel without a hello was closed");
                _closed = true;
                _fromSession.Writer.TryComplete();
                close();
                return;
            }

            _pipe = new NamedPipeServerStream(RdpWire.PipeName(ComputerId), PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        }

        _ = Task.Run(RunAsync);
    }

    /// <summary>The session closed the channel (or the Remote Desktop connection ended).</summary>
    public void Closed()
    {
        NamedPipeServerStream? pipe;
        lock (_gate)
        {
            _closed = true;
            pipe = _pipe;
        }

        _fromSession.Writer.TryComplete();
        // Ends a wait for a client, or a read: RunAsync then ends.
        pipe?.Dispose();
    }

    async Task RunAsync()
    {
        var pipe = _pipe!;
        long up = 0, down = 0;
        try
        {
            await pipe.WaitForConnectionAsync().ConfigureAwait(false);
            log?.Invoke("a client took a channel");
            var toPipe = Task.Run(async () =>
            {
                try
                {
                    await foreach (var message in _fromSession.Reader.ReadAllAsync().ConfigureAwait(false))
                    {
                        await pipe.WriteAsync(message).ConfigureAwait(false);
                        await pipe.FlushAsync().ConfigureAwait(false);
                        down += message.Length;
                    }
                }
                catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
                {
                }
                finally
                {
                    // The session went: the client sees the pipe end.
                    pipe.Dispose();
                }
            });
            var buffer = new byte[MaxMessage];
            int read;
            while ((read = await pipe.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                send(buffer.AsMemory(0, read));
                up += read;
            }

            End();
            await toPipe.ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
        {
            End();
        }

        log?.Invoke($"a channel ended: {up} B to the session, {down} B from it");
    }

    /// <summary>The client went: close the channel once.</summary>
    void End()
    {
        lock (_gate)
        {
            if (_closed)
                return;
            _closed = true;
        }

        _fromSession.Writer.TryComplete();
        close();
    }
}
