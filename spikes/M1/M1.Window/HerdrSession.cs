using System.Buffers;
using System.Diagnostics;
using System.Threading.Channels;
using HerdrNet;

namespace M1.Window;

/// <summary>
/// One attach stream shared by whichever control is under test: input is queued and written in order,
/// output is either read by the control itself (as a Stream) or pushed to it by <see cref="PumpAsync"/>.
/// Closing it only detaches; the terminal keeps running in the core.
/// </summary>
sealed class HerdrSession(TerminalStream stream) : IAsyncDisposable
{
    // One queue for typed input and automatic replies: the core serializes both in arrival order.
    readonly Channel<(byte[] Bytes, bool Automatic)> _input = Channel.CreateUnbounded<(byte[], bool)>(new() { SingleReader = true });
    long _typed, _automatic, _focus;
    public string InputCounts => $"typed {Interlocked.Read(ref _typed)} B · automatic {Interlocked.Read(ref _automatic)} B · focus frames {Interlocked.Read(ref _focus)}";
    long _received;
    public TerminalStream Stream { get; private set; } = stream;
    public long BytesReceived => Interlocked.Read(ref _received);

    public static readonly string Log = Path.Combine(AppContext.BaseDirectory, "m1-window.log");
    public static void Note(string line) { lock (Log) File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}"); }

    public void StartInputPump() => _ = Task.Run(async () =>
    {
        Note("input pump started");
        try
        {
            await foreach (var (bytes, automatic) in _input.Reader.ReadAllAsync())
            {
                if (automatic) await Stream.WriteAutomaticInputAsync(bytes);
                else await Stream.WriteInputAsync(bytes);
                Interlocked.Add(ref automatic ? ref _automatic : ref _typed, bytes.Length);
                Note($"{(automatic ? "automatic" : "input")} {bytes.Length} bytes");   // sizes only: input can be a password
            }
        }
        catch (Exception ex) { Note("input pump failed: " + ex); }
    });

    public void Send(ReadOnlySpan<byte> bytes)
    {
        Note($"queued input {bytes.Length} bytes");
        _input.Writer.TryWrite((bytes.ToArray(), false));
    }

    /// <summary>Replies the viewer's engine produced on its own (AUTOMATIC_INPUT when the core accepts it).</summary>
    public void SendAutomatic(ReadOnlySpan<byte> bytes)
    {
        Note($"queued automatic {bytes.Length} bytes");
        _input.Writer.TryWrite((bytes.ToArray(), true));
    }

    // Set before detaching: UI events (lost focus while the window closes, a last resize) keep
    // arriving after that and must not reach a closed stream.
    volatile bool _detached;

    public (int Cols, int Rows) Size { get; private set; } = (120, 40);

    public void Resize(int cols, int rows)
    {
        if (!_detached && cols > 0 && rows > 0)
        {
            Size = (cols, rows);
            Fire(Stream.ResizeAsync((ushort)cols, (ushort)rows), "resize");
        }
    }

    public void Focus(bool focused)
    {
        if (_detached) return;
        Interlocked.Increment(ref _focus);
        Note($"focus {(focused ? "gained" : "lost")}");
        Fire(Stream.FocusAsync(focused), "focus");
    }

    static void Fire(ValueTask sending, string what) =>
        _ = sending.AsTask().ContinueWith(t => Note($"{what} not sent: {t.Exception!.GetBaseException().Message}"),
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);

    // Reattach (--reattach): the pump detaches the old stream itself, then continues on the next one.
    TaskCompletionSource<TerminalStream>? _next;
    TaskCompletionSource? _detachedForReattach, _firstFeed;

    /// <summary>
    /// Reads the output and hands each segment to <paramref name="sink"/> (any thread). The sink returns
    /// only once the control has taken the bytes, so credit follows what the control accepted.
    /// </summary>
    public Task PumpAsync(Action<ReadOnlyMemory<byte>> sink) => Task.Run(async () =>
    {
        var s = Stream;
        while (true)
        {
            var r = await s.Output.ReadAsync();
            foreach (var seg in r.Buffer) { sink(seg); Interlocked.Add(ref _received, seg.Length); }
            s.Output.AdvanceTo(r.Buffer.End);
            if (!r.Buffer.IsEmpty) _firstFeed?.TrySetResult();
            if (r.IsCanceled && Volatile.Read(ref _next) is { } next)
            {
                await s.DisposeAsync();
                _detachedForReattach!.TrySetResult();
                s = await next.Task;
                continue;
            }
            if (r.IsCompleted) return;
        }
    });

    /// <summary>Detaches and attaches again through <paramref name="attach"/>; returns attach and first-feed times in ms.</summary>
    public async Task<(double AttachMs, double FedMs)> ReattachAsync(Func<Task<TerminalStream>> attach)
    {
        var next = new TaskCompletionSource<TerminalStream>(TaskCreationOptions.RunContinuationsAsynchronously);
        _detachedForReattach = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _next, next);
        Stream.Output.CancelPendingRead();
        await _detachedForReattach.Task;
        _next = null;

        var watch = Stopwatch.StartNew();
        var fed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _firstFeed = fed;
        var stream = await attach();
        var attachMs = watch.Elapsed.TotalMilliseconds;
        Stream = stream;
        next.SetResult(stream);
        await fed.Task;
        return (attachMs, watch.Elapsed.TotalMilliseconds);
    }

    /// <summary>The output as a Stream for controls that read it themselves; counts bytes as they pass.</summary>
    public Stream OutputStream() => new CountingStream(Stream.Output.AsStream(), n => Interlocked.Add(ref _received, n));

    public async ValueTask DisposeAsync()
    {
        _detached = true;
        _input.Writer.TryComplete();
        await Stream.DisposeAsync();
    }

    sealed class CountingStream(Stream inner, Action<int> counted) : Stream
    {
        public override int Read(byte[] buffer, int offset, int count) { var n = inner.Read(buffer, offset, count); counted(n); return n; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) { var n = await inner.ReadAsync(buffer, cancellationToken); counted(n); return n; }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

/// <summary>A write-only stream that queues what the control types into the session.</summary>
sealed class InputStream(HerdrSession session) : Stream
{
    public override void Write(byte[] buffer, int offset, int count) => session.Send(buffer.AsSpan(offset, count));
    public override void Write(ReadOnlySpan<byte> buffer) => session.Send(buffer);
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) { Write(buffer, offset, count); return Task.CompletedTask; }
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) { session.Send(buffer.Span); return ValueTask.CompletedTask; }
    public override void Flush() { }
    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
