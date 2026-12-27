using System.Buffers;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Devolutions.Terminal;
using Devolutions.Terminal.Connection;
using Devolutions.Terminal.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.TerminalPane;

/// <summary>
/// <see cref="ITerminalView"/> over Devolutions.Terminal.Control (ADR-0004). The control parses output
/// synchronously when its connection raises <c>OutputReceived</c>, so memory is bounded by the core's
/// credit already; but its redraw drain runs at Render priority for as long as output keeps arriving,
/// which starves the rest of the UI under a flood. So <see cref="FeedAsync"/> hands it at most
/// <see cref="FrameBudget"/> bytes, then waits for the UI thread to reach Background priority (input,
/// layout and render all done) before taking more. The backlog waits in the core.
/// </summary>
public sealed class DevolutionsTerminalView : ITerminalView
{
    /// <summary>Bytes fed between two yields to the UI thread.</summary>
    internal const int FrameBudget = 64 * 1024;

    readonly TermControl _control = new();
    readonly ProfileSettings _profile = new();
    readonly HerdrPaneConnection _connection;
    int _sinceYield;
    bool _closed; // UI thread only

    /// <param name="fontFace">Font family; null: the control's default.</param>
    /// <param name="fontSize">Size in points; null: <see cref="Common.PlatformDefaults.TerminalFontSize"/>.</param>
    public DevolutionsTerminalView(string? fontFace = null, double? fontSize = null)
    {
        // The control's own default (Cascadia Mono) exists only on Windows.
        _profile.FontFace = fontFace is { Length: > 0 } ? fontFace : Common.PlatformDefaults.TerminalFont;
        // Nor its 12 points (Windows Terminal's), a fifth bigger than the console beside it.
        _profile.FontSize = fontSize is > 0 ? fontSize.Value : Common.PlatformDefaults.TerminalFontSize;
        _settingsFontSize = _profile.FontSize;
        _connection = new HerdrPaneConnection(this);
        _control.ConnectionFactory = _ => _connection;
        // Right-click paste and PasteAsync both ask here before a multi-line or large paste.
        _control.ConfirmPasteAsync = request => ConfirmPaste?.Invoke(request.LineCount, request.CharacterCount) ?? Task.FromResult(false);
    }

    /// <inheritdoc />
    public Func<int, int, Task<bool>>? ConfirmPaste { get; set; }

    /// <inheritdoc />
    public string? ColorScheme
    {
        get => _profile.ColorScheme;
        set => _profile.ColorScheme = value is { Length: > 0 } ? value : TerminalSchemes.Default;
    }

    /// <summary>The size Settings gave (or the control's own): what a terminal without its own goes back to.</summary>
    readonly double _settingsFontSize;
    double? _fontSize;

    /// <inheritdoc />
    public double? FontSize
    {
        get => _fontSize;
        set
        {
            _fontSize = value is > 0 ? value : null;
            _profile.FontSize = _fontSize ?? _settingsFontSize;
        }
    }

    /// <inheritdoc />
    public async Task<bool> CopyAsync(bool oneLine = false)
    {
        if (_closed || !_control.HasSelection)
            return false;
        await _control.CopyAsync(singleLine: oneLine);
        _control.ClearSelection();
        return true;
    }

    /// <inheritdoc />
    public Task PasteAsync() => _closed ? Task.CompletedTask : _control.PasteAsync();

    /// <summary>The control to put on screen.</summary>
    public Control Control => _control;

    /// <inheritdoc />
    public object Visual => _control;

    /// <inheritdoc />
    public void SetAccessibleName(string name) => TerminalControl.SetAccessibleName(_control, name);

    /// <inheritdoc />
    public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol) => TerminalControl.PressKey(_control, key, modifiers, symbol);

    /// <inheritdoc />
    public event Action<ReadOnlyMemory<byte>>? Typed;

    /// <inheritdoc />
    public event Action<ReadOnlyMemory<byte>>? Replied;

    /// <inheritdoc />
    public event Action<bool>? FocusChanged;

    /// <inheritdoc />
    public event Action<ushort, ushort>? Resized;

    /// <inheritdoc />
    public async Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var size = await Dispatcher.UIThread.InvokeAsync(() => _control.Bounds.Size, DispatcherPriority.Background).GetTask().WaitAsync(cancellationToken);
            if (size.Width > 0 && size.Height > 0)
            {
                var cell = TermControl.MeasureCell(_profile);
                return ((ushort)Math.Clamp((int)(size.Width / cell.Width), 2, ushort.MaxValue),
                        (ushort)Math.Clamp((int)(size.Height / cell.Height), 1, ushort.MaxValue));
            }

            await Task.Delay(16, cancellationToken);
        }
    }

    /// <inheritdoc />
    public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken)
    {
        _connection.SetAttachedSize(cols, rows);
        // No focus here: with splits, the pane that gets focus is the layout's choice (Focus).
        return Dispatcher.UIThread.InvokeAsync(() => _closed ? Task.CompletedTask : _control.StartAsync(_profile, cols, rows)).WaitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Focus() => Dispatcher.UIThread.Post(() =>
    {
        if (!_closed)
            _control.Focus();
    });

    /// <inheritdoc />
    public async ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken)
    {
        foreach (var segment in output)
        {
            var rest = segment;
            while (!rest.IsEmpty)
            {
                var take = Math.Min(rest.Length, FrameBudget - _sinceYield);
                _connection.Emit(rest[..take]);
                rest = rest[take..];
                _sinceYield += take;
                if (_sinceYield >= FrameBudget)
                {
                    _sinceYield = 0;
                    await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background).GetTask().WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    /// <summary>
    /// Closes the control. Its cursor timer runs from the start until then, and a running timer keeps the
    /// control, its scrollback and its Skia caches in memory (about 15 MB a pane) after it leaves the
    /// screen. A start still queued when the pane closes must not run after this: it would start the timer again.
    /// </summary>
    public ValueTask DisposeAsync() => new(Dispatcher.UIThread.InvokeAsync(() =>
    {
        if (_closed)
            return Task.CompletedTask;
        _closed = true;
        return _control.CloseAsync();
    }));

    /// <summary>The control's connection: output comes from <see cref="FeedAsync"/>, everything it writes goes to the session.</summary>
    sealed class HerdrPaneConnection(DevolutionsTerminalView view) : IRestartableTerminalConnection
    {
        ushort _cols, _rows;

        public event EventHandler<ReadOnlyMemory<byte>>? OutputReceived;
#pragma warning disable CS0067 // never raised: the session shows how the stream ended in the pane itself
        public event EventHandler<int>? Exited;
        public event EventHandler<Exception>? Faulted;
        public event EventHandler<TerminalExitInfo>? SessionExited;
#pragma warning restore CS0067

        public bool IsRunning { get; private set; }
        public int Columns => _cols;
        public int Rows => _rows;
        public TerminalConnectionCapabilities Capabilities => TerminalConnectionCapabilities.Resize;
        public TerminalConnectionState State { get; private set; }
        public TerminalProcessMetadata? ProcessMetadata => null;
        public TerminalExitInfo? LastExitInfo => null;

        public void SetAttachedSize(ushort cols, ushort rows) => (_cols, _rows) = (cols, rows);

        public void Emit(ReadOnlyMemory<byte> bytes) => OutputReceived?.Invoke(this, bytes);

        public Task StartAsync(TerminalLaunchOptions options, CancellationToken cancellationToken = default) =>
            StartAsync("", null, options.Columns, options.Rows, cancellationToken);

        // The command line is ignored: the program already runs in the core; the pane only views it.
        public Task StartAsync(string commandLine, string? workingDirectory, int columns, int rows, CancellationToken cancellationToken = default)
        {
            (IsRunning, State) = (true, TerminalConnectionState.Connected);
            Resize(columns, rows);
            return Task.CompletedTask;
        }

        public void Write(ReadOnlySpan<byte> data) => view.Typed?.Invoke(data.ToArray());
        public void Write(string text) => view.Typed?.Invoke(Encoding.UTF8.GetBytes(text));

        public ValueTask WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            view.Typed?.Invoke(data.ToArray());
            return ValueTask.CompletedTask;
        }

        // The control tells its replies and focus apart from typing (ADR-0005; in the package since 2026.3.8).
        void ITerminalConnection.WriteResponse(ReadOnlySpan<byte> data) => view.Replied?.Invoke(data.ToArray());

        bool ITerminalConnection.ReportFocus(bool focused)
        {
            view.FocusChanged?.Invoke(focused);
            return true;
        }

        // Only real changes: the control reports its size when it starts, which is the size attached at.
        public void Resize(int columns, int rows)
        {
            if (columns <= 0 || rows <= 0 || (columns == _cols && rows == _rows))
                return;
            (_cols, _rows) = ((ushort)Math.Min(columns, ushort.MaxValue), (ushort)Math.Min(rows, ushort.MaxValue));
            view.Resized?.Invoke(_cols, _rows);
        }

        // A viewer never ends or restarts the program (ADR-0009): these only change what the pane shows.
        public Task RestartAsync(TerminalLaunchOptions? options = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
