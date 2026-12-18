using System.Threading.Channels;
using HerdrNet;
using HerdrNet.Model;
using Fili.Peguwire.Terminals;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.TerminalPane;

/// <summary>Where one pane is.</summary>
public enum TerminalSessionState
{
    /// <summary>Waiting for the view's first layout, to attach at its real size.</summary>
    Measuring,
    /// <summary>Attaching (or waiting for a connection to attach on).</summary>
    Attaching,
    /// <summary>Showing the program's output.</summary>
    Live,
    /// <summary>The connection was lost; the last screen stays while the supervisor reconnects.</summary>
    Reconnecting,
    /// <summary>A kept terminal lost its program (a core stop, a crash); the core gives it a fresh shell, then it reattaches.</summary>
    WaitingForShell,
    /// <summary>The program ended, or the terminal cannot be attached; the last screen stays.</summary>
    Ended,
    /// <summary>The pane closed: detached, the program keeps running.</summary>
    Detached,
}

/// <summary>
/// Binds one terminal to one <see cref="ITerminalView"/>: measures the view, attaches at that size
/// (ADR-0008), feeds output and returns credit only after the view took it, sends input in arrival
/// order by source (ADR-0005), and reattaches with <c>resumed</c> after a lost connection. Disposing
/// detaches; nothing here ever ends the program (ADR-0009).
/// </summary>
public sealed class TerminalSession : IAsyncDisposable
{
    readonly Func<CancellationToken, Task<HerdrConnection>> _connection;
    readonly ITerminalView _view;
    readonly ILogger _logger;
    readonly CancellationTokenSource _stop = new();
    readonly Channel<(byte[] Bytes, bool Automatic)> _input = Channel.CreateUnbounded<(byte[], bool)>(new() { SingleReader = true });
    volatile TerminalStream? _stream;
    ushort _cols, _rows;
    Task _run = Task.CompletedTask;
    readonly System.Diagnostics.Stopwatch _sinceStart = new();
    int _disposed;

    public TerminalSession(string address, ITerminalView view, Func<CancellationToken, Task<HerdrConnection>> connection, ILogger logger)
    {
        Address = address;
        _view = view;
        _connection = connection;
        _logger = logger;
        view.Typed += bytes => _input.Writer.TryWrite((bytes.ToArray(), false));
        view.Replied += bytes => _input.Writer.TryWrite((bytes.ToArray(), true));
        view.FocusChanged += focused =>
        {
            Fire(_stream?.FocusAsync(focused));
            if (focused)
                Fire(ReclaimSizeAsync(CancellationToken.None));
        };
        view.Resized += (cols, rows) =>
        {
            (_cols, _rows) = (cols, rows);
            Volatile.Write(ref _coreGrid, Grid(cols, rows));
            Fire(_stream?.ResizeAsync(cols, rows));
        };
    }

    /// <summary>
    /// The grid the core last said the terminal has (cols &lt;&lt; 16 | rows; -1: as this pane sized it).
    /// Another viewer (a phone, a window on another screen) resizes the terminal for everyone: the program
    /// then draws for that size, which overflows or leaves part of this pane empty. The pane takes its
    /// size back when the person types or comes into it, never on its own, so two viewers never resize
    /// each other back and forth.
    /// </summary>
    int _coreGrid = -1;

    static int Grid(ushort cols, ushort rows) => cols << 16 | rows;

    async ValueTask ReclaimSizeAsync(CancellationToken stop)
    {
        var grid = Volatile.Read(ref _coreGrid);
        if (grid == -1 || grid == Grid(_cols, _rows) || _stream is not { } stream || _cols == 0 || _rows == 0)
            return;
        _logger.LogDebug("Taking {Terminal} back to {Cols}x{Rows} from {CoreCols}x{CoreRows}, another viewer's", Address, _cols, _rows, grid >> 16, grid & 0xFFFF);
        Volatile.Write(ref _coreGrid, Grid(_cols, _rows));
        await stream.ResizeAsync(_cols, _rows, stop).ConfigureAwait(false);
    }

    /// <summary>The terminal shown.</summary>
    public string Address { get; }

    /// <summary>Where the pane is.</summary>
    public TerminalSessionState State { get; private set; } = TerminalSessionState.Measuring;

    /// <summary>Why it ended (program exit, kill, an error), when <see cref="State"/> is <see cref="TerminalSessionState.Ended"/>.</summary>
    public string? EndedReason { get; private set; }

    /// <summary>The core has no such terminal any more: it was removed while the layout still named it.</summary>
    public bool IsGone { get; private set; }

    /// <summary>The terminal had ended before this pane opened, and its last screen (as the core kept it) is shown.</summary>
    public bool ShowsLastScreen { get; private set; }

    async Task<bool> ShowLastScreenAsync(HerdrConnection core, CancellationToken stop)
    {
        try
        {
            var read = await core.Terminals.ReadAsync(Address, cancellationToken: stop).ConfigureAwait(false);
            var bytes = LastScreenBytes(read.Text);
            if (bytes.Length == 0)
                return false;
            // The control draws only once started. With no stream, anything typed into it is dropped (SendInputAsync).
            await _view.StartAsync(_cols, _rows, stop).ConfigureAwait(false);
            await _view.FeedAsync(new System.Buffers.ReadOnlySequence<byte>(bytes), stop).ConfigureAwait(false);
            // Ours, not the text's: hide the cursor (DECTCEM), so the screen does not invite typing.
            await _view.FeedAsync(new System.Buffers.ReadOnlySequence<byte>("\u001b[?25l"u8.ToArray()), stop).ConfigureAwait(false);
            _logger.LogInformation("{Terminal} had ended; showing its last screen ({Bytes} bytes)", Address, bytes.Length);
            return true;
        }
        catch (HerdrException e)
        {
            _logger.LogInformation("{Terminal} had ended; its last screen could not be read ({Kind})", Address, e.GetType().Name);
            return false;
        }
    }

    /// <summary>
    /// A finished terminal's text (<c>terminal.read</c>) as bytes to feed the emulator: lines end in
    /// CR LF, and every other control character but tab is dropped, so the text can only ever be
    /// drawn, never act as a terminal command (a stray ESC would start one).
    /// </summary>
    internal static byte[] LastScreenBytes(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length + 64);
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (builder.Length > 0)
                builder.Append("\r\n");
            foreach (var ch in line)
            {
                if (ch == '\t' || !char.IsControl(ch))
                    builder.Append(ch);
            }
        }
        return System.Text.Encoding.UTF8.GetBytes(builder.ToString().TrimEnd());
    }

    /// <summary>Raised on a background thread whenever <see cref="State"/> changes.</summary>
    public event Action<TerminalSessionState>? StateChanged;

    /// <summary>Time from the attach call to the first output fed to the view, for the last attach.</summary>
    public TimeSpan? LastAttachToFirstPaint { get; private set; }

    /// <summary>Starts the pane. Once.</summary>
    public void Start()
    {
        _sinceStart.Start();
        _run = Task.Run(() => RunAsync(_stop.Token));
        _ = Task.Run(() => SendInputAsync(_stop.Token));
    }

    async Task RunAsync(CancellationToken stop)
    {
        try
        {
            (_cols, _rows) = await _view.MeasureAsync(stop).ConfigureAwait(false);
            var started = false;
            var resumed = false;
            var waitingForShell = false;
            while (!stop.IsCancellationRequested)
            {
                Set(waitingForShell ? TerminalSessionState.WaitingForShell
                    : resumed ? TerminalSessionState.Reconnecting
                    : TerminalSessionState.Attaching);
                var core = await _connection(stop).ConfigureAwait(false);
                TerminalStream stream;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    stream = await core.Terminals.AttachAsync(Address, new TerminalAttachOptions
                    {
                        Cols = _cols,
                        Rows = _rows,
                        History = 500,
                        Resumed = resumed ? true : null,
                        ResizeNotifications = true,
                    }, stop).ConfigureAwait(false);
                }
                catch (HerdrConnectionException)
                {
                    resumed = true;
                    continue; // lost meanwhile: wait for the next connection
                }
                catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Unavailable)
                {
                    // Lost and waiting for its new shell, or a spawn still pending: the core says retry.
                    waitingForShell = true;
                    Set(TerminalSessionState.WaitingForShell);
                    await Task.Delay(TimeSpan.FromSeconds(1), stop).ConfigureAwait(false);
                    continue;
                }
                catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Finished)
                {
                    // Ended before this pane opened. The core keeps its last screen as text: show it
                    // rather than a blank pane. Read-only: an ended session sends nothing. Its row says how it ended.
                    ShowsLastScreen = await ShowLastScreenAsync(core, stop).ConfigureAwait(false);
                    End("");
                    return;
                }
                catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.NotFound)
                {
                    // Removed from the core (hc rm, another client) while the layout still named it.
                    IsGone = true;
                    End("");
                    return;
                }
                catch (HerdrRpcException e)
                {
                    End($"{e.RpcMessage}{(e.Hint is { Length: > 0 } hint ? $" ({hint})" : "")}");
                    return;
                }

                waitingForShell = false;
                var kept = stream.Attach.Terminal.Keep;

                _logger.LogInformation("Attached {Terminal} at {Cols}x{Rows} in {Ms:0.0} ms", Address, _cols, _rows, watch.Elapsed.TotalMilliseconds);
                await using (stream.ConfigureAwait(false))
                {
                    if (!started)
                    {
                        await _view.StartAsync(_cols, _rows, stop).ConfigureAwait(false);
                        started = true;
                    }

                    // Attached at this pane's size; from now on the core says when another viewer changes it.
                    Volatile.Write(ref _coreGrid, -1);
                    stream.Resized += (cols, rows) => Volatile.Write(ref _coreGrid, Grid(cols, rows));
                    _stream = stream;
                    Set(TerminalSessionState.Live);
                    try
                    {
                        await PumpAsync(stream, watch, stop).ConfigureAwait(false);
                    }
                    finally
                    {
                        _stream = null; // before the detach: UI events that race it go nowhere
                    }
                }

                var closed = await stream.Completion.ConfigureAwait(false);
                if (closed.Reason == TerminalCloseReasons.ConnectionLost)
                {
                    resumed = true;
                    continue;
                }

                if (stop.IsCancellationRequested || closed.Reason is TerminalCloseReasons.Detached or TerminalCloseReasons.ConnectionClosed)
                    break;

                // A kept terminal outlives its program, except an exit with a code or an explicit kill:
                // the core starts a fresh shell in place, and the stream must be opened again.
                if (kept && closed.Reason is not (TerminalCloseReasons.Exited or TerminalCloseReasons.Killed))
                {
                    _logger.LogInformation("{Terminal} lost its program ({Reason}); waiting for its new shell", Address, closed.Reason);
                    waitingForShell = true;
                    resumed = false; // a new program, not a dropped line
                    continue;
                }

                End(TerminalDisplayRules.EndedText(closed.Reason, closed.ExitCode));
                return;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Pane for {Terminal} failed", Address);
            End(e.Message);
            return;
        }

        _logger.LogInformation("Detached {Terminal}", Address);
        Set(TerminalSessionState.Detached);
    }

    async Task PumpAsync(TerminalStream stream, System.Diagnostics.Stopwatch sinceAttach, CancellationToken stop)
    {
        var first = true;
        while (true)
        {
            var read = await stream.Output.ReadAsync(stop).ConfigureAwait(false);
            if (!read.Buffer.IsEmpty)
            {
                await _view.FeedAsync(read.Buffer, stop).ConfigureAwait(false);
                if (first)
                {
                    LastAttachToFirstPaint = sinceAttach.Elapsed;
                    first = false;
                    _logger.LogDebug("First paint of {Terminal} fed {Ms:0.0} ms after the attach call, {Total:0.0} ms after the pane opened",
                        Address, sinceAttach.Elapsed.TotalMilliseconds, _sinceStart.Elapsed.TotalMilliseconds);
                }
            }

            stream.Output.AdvanceTo(read.Buffer.End); // credit for what the view took
            if (read.IsCompleted)
                return;
        }
    }

    async Task SendInputAsync(CancellationToken stop)
    {
        try
        {
            // One queue for typing and replies: the core serializes both in arrival order.
            await foreach (var (bytes, automatic) in _input.Reader.ReadAllAsync(stop).ConfigureAwait(false))
            {
                if (_stream is not { } stream)
                {
                    // No stream (attaching, reconnecting, ended): input goes nowhere.
                    _logger.LogDebug("Dropped {Count} bytes of input to {Terminal}: not attached", bytes.Length, Address);
                    continue;
                }
                try
                {
                    // The person typing here: the terminal is this pane's size again before the keys arrive.
                    if (!automatic)
                        await ReclaimSizeAsync(stop).ConfigureAwait(false);
                    if (automatic)
                        await stream.WriteAutomaticInputAsync(bytes, stop).ConfigureAwait(false);
                    else
                        await stream.WriteInputAsync(bytes, stop).ConfigureAwait(false);
                    _logger.LogDebug("Sent {Count} bytes of {Kind} to {Terminal}", bytes.Length, automatic ? "automatic input" : "input", Address);
                }
                catch (Exception e) when (e is HerdrException or InvalidOperationException)
                {
                    _logger.LogDebug("Input of {Count} bytes not sent to {Terminal}: {Message}", bytes.Length, Address, e.Message);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
    }

    void Fire(ValueTask? sending)
    {
        if (sending is not { } task)
            return;
        _ = task.AsTask().ContinueWith(
            t => _logger.LogDebug("Frame to {Terminal} not sent: {Message}", Address, t.Exception!.GetBaseException().Message),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    void End(string reason)
    {
        EndedReason = reason;
        Set(TerminalSessionState.Ended);
    }

    void Set(TerminalSessionState state)
    {
        if (State == state)
            return;
        State = state;
        StateChanged?.Invoke(state);
    }

    /// <summary>Detaches (CLOSE). The program keeps running.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _input.Writer.TryComplete();
        await _stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await _run.ConfigureAwait(false);
        }
        catch (Exception e)
        {
            _logger.LogDebug(e, "Pane for {Terminal} ended with an error while closing", Address);
        }

        _stop.Dispose();
    }
}
