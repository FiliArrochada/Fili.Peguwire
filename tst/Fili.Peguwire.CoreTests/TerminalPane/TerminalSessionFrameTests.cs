using System.Buffers;
using System.Buffers.Binary;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Kind = Fili.Peguwire.UnitTests.ScriptedCore.Kind;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// What a pane sends its core, frame by frame: input routed by source (ADR-0005: typed as DATA, the
/// emulator's replies as AUTOMATIC_INPUT, focus as FOCUS, size as RESIZE) and credit only once the view
/// has taken the bytes (ADR-0004), so a core never outruns the screen.
/// </summary>
public class TerminalSessionFrameTests
{
    static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300);

    /// <summary>A view the test drives: it raises the control's events, and holds each feed until let go.</summary>
    sealed class HeldView : ITerminalView
    {
        public object Visual { get; } = new();
        public void SetAccessibleName(string name) { }
        public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol) { }
        public string? ColorScheme { get; set; }
        public double? FontSize { get; set; }
        public Func<int, int, Task<bool>>? ConfirmPaste { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<byte[]> Fed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken) => Task.FromResult<(ushort, ushort)>((100, 30));

        public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            return Task.CompletedTask;
        }

        public async ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken)
        {
            Fed.TrySetResult(output.ToArray());
            await Release.Task.WaitAsync(cancellationToken);
        }

        public void Focus() { }
        public Task<bool> CopyAsync(bool oneLine = false) => Task.FromResult(false);
        public Task PasteAsync() => Task.CompletedTask;

        /// <summary>How often it was disposed, and whether its session had detached by then.</summary>
        public int Disposals { get; private set; }
        public Func<TerminalSessionState>? SessionState { get; set; }
        public TerminalSessionState? StateWhenDisposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposals++;
            StateWhenDisposed = SessionState?.Invoke();
            return ValueTask.CompletedTask;
        }

        public event Action<ReadOnlyMemory<byte>>? Typed;
        public event Action<ReadOnlyMemory<byte>>? Replied;
        public event Action<bool>? FocusChanged;
        public event Action<ushort, ushort>? Resized;

        public void Type(string text) => Typed?.Invoke(System.Text.Encoding.UTF8.GetBytes(text));
        public void Reply(string text) => Replied?.Invoke(System.Text.Encoding.UTF8.GetBytes(text));
        public void SetFocus(bool focused) => FocusChanged?.Invoke(focused);
        public void Resize(ushort cols, ushort rows) => Resized?.Invoke(cols, rows);
    }

    static async Task<(TerminalSession Session, HeldView View)> AttachedAsync(ScriptedCore core)
    {
        var connection = await core.ConnectAsync();
        var view = new HeldView();
        var session = new TerminalSession("t7", view, _ => Task.FromResult(connection), new RecordingLogger());
        session.Start();
        await view.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await Eventually.WaitAsync(() => session.State == TerminalSessionState.Live);
        return (session, view);
    }

    [Fact]
    public async Task Each_kind_of_input_goes_in_its_own_frame()
    {
        await using var core = new ScriptedCore();
        var (session, view) = await AttachedAsync(core);
        await using var _ = session;

        view.Type("ls\r");
        Assert.Equal("ls\r"u8.ToArray(), await core.NextAsync(Kind.Data));
        view.Reply("\u001b[1;1R");
        Assert.Equal("\u001b[1;1R"u8.ToArray(), await core.NextAsync(Kind.AutomaticInput)); // not as if the person typed it
        view.SetFocus(false);
        Assert.Equal(new byte[] { 0 }, await core.NextAsync(Kind.Focus));
        view.Resize(132, 50);
        var size = await core.NextAsync(Kind.Resize);
        Assert.Equal((132, 50), (BinaryPrimitives.ReadUInt16LittleEndian(size), BinaryPrimitives.ReadUInt16LittleEndian(size.AsSpan(2))));
    }

    [Fact]
    public async Task Closing_a_pane_detaches_then_frees_its_view_and_ends_nothing()
    {
        await using var core = new ScriptedCore();
        var (session, view) = await AttachedAsync(core);
        view.SessionState = () => session.State;
        var pane = new TerminalPaneViewModel(session, view, new InlineDispatcher());

        await pane.DisposeAsync();

        Assert.Equal(1, view.Disposals); // or every terminal ever shown stays in memory
        Assert.Equal(TerminalSessionState.Detached, view.StateWhenDisposed); // nothing feeds a freed emulator
        Assert.DoesNotContain(core.Requests, r => r.Method is "terminal.kill" or "terminal.rm");
    }

    [Fact]
    public async Task Credit_goes_back_only_once_the_view_has_taken_the_bytes()
    {
        await using var core = new ScriptedCore();
        var (session, view) = await AttachedAsync(core);
        await using var _ = session;
        var output = new byte[1000];
        Array.Fill(output, (byte)'x');

        await core.SendAsync(ScriptedCore.StreamChannel, Kind.Data, output);
        Assert.Equal(output.Length, (await view.Fed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Length);

        // The view still holds them: no credit, however long it takes.
        Assert.Null(await core.NextOrNoneAsync(Quiet));

        view.Release.SetResult();
        Assert.Equal((uint)output.Length, BinaryPrimitives.ReadUInt32LittleEndian(await core.NextAsync(Kind.Credit)));
    }
}
