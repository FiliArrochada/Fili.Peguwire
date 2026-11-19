namespace Fili.Peguwire.Transport;

/// <summary>
/// A carrier the computer can tell, over an open connection, that it unpaired this device: the device's
/// token will never be taken again, so the device forgets the computer rather than offer a Reconnect that
/// cannot work. Only said by the computer, over the connection the pairing pinned; a connection merely
/// lost (the computer asleep, the network gone) never raises it.
/// </summary>
public interface IUnpairingCarrier
{
    /// <summary>Raised once per connection the computer closed this way, on whichever thread read the close.</summary>
    event Action? Unpaired;
}

/// <summary>
/// A stream that calls <paramref name="ended"/> once, when a read finds it ended (or failed): the moment a
/// carrier can see how the other side closed it.
/// </summary>
public sealed class EndWatchingStream(Stream inner, Action ended) : Stream
{
    int _ended;

    void End()
    {
        if (Interlocked.Exchange(ref _ended, 1) == 0)
            ended();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0 && buffer.Length > 0)
                End();
            return read;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            End();
            throw;
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => inner.WriteAsync(buffer, cancellationToken);

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        inner.WriteAsync(buffer, offset, count, cancellationToken);

    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    public override void Flush() => inner.Flush();

    public override bool CanRead => inner.CanRead;
    public override bool CanWrite => inner.CanWrite;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            inner.Dispose();
        base.Dispose(disposing);
    }

    public override ValueTask DisposeAsync() => inner.DisposeAsync();
}
