using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Fili.Peguwire.Transport.Rdp.Host;

/// <summary>
/// Opens the dynamic virtual channel to the Remote Desktop client of this process's session
/// (wtsapi32). Opening fails until a client with Peguwire's plug-in is connected (outside a Remote
/// Desktop session, always): <see cref="Open"/> is then null and the caller tries again later.
/// </summary>
internal static partial class RdpChannels
{
    const uint CurrentSession = uint.MaxValue; // WTS_CURRENT_SESSION
    const uint Dynamic = 1; // WTS_CHANNEL_OPTION_DYNAMIC
    const int VirtualFileHandle = 1; // WTSVirtualFileHandle
    const uint SameAccess = 2; // DUPLICATE_SAME_ACCESS

    /// <summary>A new channel as a byte stream, or null when none can be opened now.</summary>
    public static Stream? Open()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var channel = WTSVirtualChannelOpenEx(CurrentSession, RdpWire.ChannelName, Dynamic);
        if (channel == 0)
            return null;
        try
        {
            if (!WTSVirtualChannelQuery(channel, VirtualFileHandle, out var buffer, out _))
                throw new IOException($"The channel's handle could not be read ({Marshal.GetLastPInvokeError()}).");
            nint file;
            try
            {
                file = Marshal.ReadIntPtr(buffer);
            }
            finally
            {
                WTSFreeMemory(buffer);
            }

            // The handle belongs to the channel: a copy of our own for the stream, the channel closed after it.
            var self = GetCurrentProcess();
            if (!DuplicateHandle(self, file, self, out var copy, 0, false, SameAccess))
                throw new IOException($"The channel's handle could not be kept ({Marshal.GetLastPInvokeError()}).");
            return new RdpChannelStream(new FileStream(new SafeFileHandle(copy, ownsHandle: true), FileAccess.ReadWrite, 0, isAsync: true),
                () => WTSVirtualChannelClose(channel));
        }
        catch
        {
            WTSVirtualChannelClose(channel);
            throw;
        }
    }

    [LibraryImport("wtsapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint WTSVirtualChannelOpenEx(uint session, string name, uint flags);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSVirtualChannelQuery(nint channel, int what, out nint buffer, out uint length);

    [LibraryImport("wtsapi32.dll")]
    private static partial void WTSFreeMemory(nint memory);

    [LibraryImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSVirtualChannelClose(nint channel);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateHandle(nint sourceProcess, nint source, nint targetProcess, out nint target,
        uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint options);
}

/// <summary>
/// A channel's handle as a byte stream. Each read of the handle returns one chunk, its
/// CHANNEL_PDU_HEADER (total length, flags: 8 bytes) first; only the bytes after it are the data.
/// Writes go out as messages of at most <see cref="RdpPipeBridge.MaxMessage"/> bytes.
/// </summary>
internal sealed class RdpChannelStream(FileStream handle, Action close) : Stream
{
    const int HeaderLength = 8;

    readonly byte[] _chunk = new byte[HeaderLength + RdpPipeBridge.MaxMessage];
    int _start, _end;
    int _closed;

    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (_start == _end)
        {
            var read = await handle.ReadAsync(_chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return 0;
            if (read < HeaderLength)
                throw new IOException("A channel chunk came without its header.");
            (_start, _end) = (HeaderLength, read);
        }

        var count = Math.Min(buffer.Length, _end - _start);
        _chunk.AsMemory(_start, count).CopyTo(buffer);
        _start += count;
        return count;
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        for (var at = 0; at < buffer.Length; at += RdpPipeBridge.MaxMessage)
            await handle.WriteAsync(buffer.Slice(at, Math.Min(RdpPipeBridge.MaxMessage, buffer.Length - at)), cancellationToken).ConfigureAwait(false);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count).GetAwaiter().GetResult();

    public override void Write(byte[] buffer, int offset, int count) => WriteAsync(buffer, offset, count).GetAwaiter().GetResult();

    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override void Flush()
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _closed, 1) == 0)
        {
            handle.Dispose();
            close();
        }

        base.Dispose(disposing);
    }

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
