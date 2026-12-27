using System.Buffers;
using Fili.Peguwire.Common;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The pane over one terminal: the note it shows for each state (at the top while it waits, at the foot once
/// ended, over the last screen), and focus, keys and paste reaching the terminal only while it is live.
/// </summary>
public sealed class TerminalPaneViewModelTests : IAsyncDisposable
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    readonly List<ScriptedCore> _cores = [];
    readonly List<TerminalPaneViewModel> _panes = [];

    sealed class CountingView : ITerminalView
    {
        public object Visual { get; } = new();
        public string? ColorScheme { get; set; }
        public double? FontSize { get; set; }
        public Func<int, int, Task<bool>>? ConfirmPaste { get; set; }
        public int Focused;
        public int Keys;
        public int Pastes;
        public string? Name;

        public void SetAccessibleName(string name) => Name = name;
        public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol) => Keys++;
        public Task<(ushort Cols, ushort Rows)> MeasureAsync(CancellationToken cancellationToken) => Task.FromResult<(ushort, ushort)>((80, 24));
        public Task StartAsync(ushort cols, ushort rows, CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask FeedAsync(ReadOnlySequence<byte> output, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public void Focus() => Focused++;
        public Task<bool> CopyAsync(bool oneLine = false) => Task.FromResult(oneLine);
        public Task PasteAsync() { Pastes++; return Task.CompletedTask; }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
#pragma warning disable CS0067 // the pane never raises them
        public event Action<ReadOnlyMemory<byte>>? Typed;
        public event Action<ReadOnlyMemory<byte>>? Replied;
        public event Action<bool>? FocusChanged;
        public event Action<ushort, ushort>? Resized;
#pragma warning restore CS0067
    }

    ScriptedCore Core(Func<System.Text.Json.JsonElement, ScriptedCore.Scripted>? attach = null)
    {
        var core = new ScriptedCore();
        if (attach is not null)
            core.Answers["terminal.attach"] = attach;
        _cores.Add(core);
        return core;
    }

    (TerminalPaneViewModel Pane, TerminalSession Session, CountingView View) Pane(Func<CancellationToken, Task<HerdrConnection>> connection)
    {
        var view = new CountingView();
        var session = new TerminalSession("t7", view, connection, new RecordingLogger());
        var pane = new TerminalPaneViewModel(session, view, new InlineDispatcher());
        _panes.Add(pane);
        return (pane, session, view);
    }

    (TerminalPaneViewModel Pane, TerminalSession Session, CountingView View) Pane(ScriptedCore core)
    {
        var connection = core.ConnectAsync();
        return Pane(_ => connection);
    }

    static Task Until(TerminalSession session, TerminalSessionState state) =>
        Eventually.WaitAsync(() => session.State == state);

    [Fact]
    public async Task A_pane_says_it_is_attaching_at_the_top_then_shows_the_live_terminal_bare()
    {
        var (pane, session, view) = Pane(Core());

        Assert.Equal("t7", pane.Address);
        Assert.Same(view.Visual, pane.View);
        Assert.Equal(Fmt(Tr.Pane_Attaching, "t7"), pane.Overlay);
        Assert.True(pane.HasOverlay);
        Assert.False(pane.OverlayAtFoot);

        pane.Start();
        await Until(session, TerminalSessionState.Live);

        Assert.Equal("", pane.Overlay);
        Assert.False(pane.HasOverlay);
        Assert.False(pane.OverlayAtFoot);
    }

    [Fact]
    public async Task Focus_asked_for_before_the_terminal_is_live_is_given_once_it_is()
    {
        var (pane, session, view) = Pane(Core());

        pane.RequestFocus();
        Assert.Equal(0, view.Focused);
        pane.Start();
        await Until(session, TerminalSessionState.Live);
        await Eventually.WaitAsync(() => view.Focused == 1);

        pane.RequestFocus();
        Assert.Equal(2, view.Focused);
    }

    [Fact]
    public async Task Focus_not_asked_for_is_never_taken()
    {
        var (pane, session, view) = Pane(Core());

        pane.Start();
        await Until(session, TerminalSessionState.Live);
        pane.RefreshLanguage();

        Assert.Equal(0, view.Focused);
    }

    [Fact]
    public async Task Keys_and_paste_reach_the_terminal_only_while_it_is_live()
    {
        var (pane, session, view) = Pane(Core());

        pane.PressKey(ChordKey.Up, ChordModifiers.None, null);
        await pane.PasteAsync();
        Assert.Equal((0, 0), (view.Keys, view.Pastes));

        pane.Start();
        await Until(session, TerminalSessionState.Live);
        pane.PressKey(ChordKey.Up, ChordModifiers.None, null);
        await pane.PasteAsync();

        Assert.Equal((1, 1), (view.Keys, view.Pastes));
        Assert.True(await pane.CopyAsync(oneLine: true));
        pane.SetAccessibleName("Terminal t7, left pane");
        Assert.Equal("Terminal t7, left pane", view.Name);
    }

    [Fact]
    public async Task A_terminal_removed_from_the_core_says_so_at_the_foot()
    {
        var (pane, session, _) = Pane(Core(_ => ScriptedCore.Scripted.Fails(HerdrErrorKinds.NotFound)));

        pane.Start();
        await Until(session, TerminalSessionState.Ended);

        Assert.Equal(Fmt(Tr.Pane_Gone, "t7"), pane.Overlay);
        Assert.True(pane.HasOverlay);
        Assert.True(pane.OverlayAtFoot);
    }

    [Fact]
    public async Task A_terminal_ended_before_the_pane_opened_shows_its_last_screen_or_says_it_had_ended()
    {
        var shown = Core(_ => ScriptedCore.Scripted.Fails(HerdrErrorKinds.Finished));
        shown.Answers["terminal.read"] = _ => new("""{"text":"$ make\nok","complete":true,"how":"screen"}""");
        var (withScreen, first, _) = Pane(shown);
        var blank = Core(_ => ScriptedCore.Scripted.Fails(HerdrErrorKinds.Finished));
        blank.Answers["terminal.read"] = _ => ScriptedCore.Scripted.Fails("internal");
        var (without, second, _) = Pane(blank);

        withScreen.Start();
        without.Start();
        await Until(first, TerminalSessionState.Ended);
        await Until(second, TerminalSessionState.Ended);

        Assert.Equal(Fmt(Tr.Pane_LastScreen, "t7"), withScreen.Overlay);
        Assert.Equal(Fmt(Tr.Pane_AlreadyEnded, "t7"), without.Overlay);
        Assert.True(withScreen.OverlayAtFoot && without.OverlayAtFoot);
    }

    [Fact]
    public async Task A_terminal_that_cannot_be_attached_says_why()
    {
        var (pane, session, _) = Pane(Core(_ => ScriptedCore.Scripted.Fails("denied", "ask first")));

        pane.Start();
        await Until(session, TerminalSessionState.Ended);

        Assert.Equal(Fmt(Tr.Pane_EndedHow, "t7", "denied (ask first)"), pane.Overlay);
        Assert.True(pane.OverlayAtFoot);
    }

    [Fact]
    public async Task A_terminal_waiting_for_its_new_shell_says_so_at_the_top()
    {
        var (pane, session, _) = Pane(Core(_ => ScriptedCore.Scripted.Fails(HerdrErrorKinds.Unavailable)));

        pane.Start();
        await Until(session, TerminalSessionState.WaitingForShell);

        Assert.Equal(Fmt(Tr.Pane_WaitingForShell, "t7"), pane.Overlay);
        Assert.True(pane.HasOverlay);
        Assert.False(pane.OverlayAtFoot);
    }

    [Fact]
    public async Task A_line_lost_before_the_attach_waits_for_the_next_connection_saying_so()
    {
        var lost = Core();
        var first = await lost.ConnectAsync();
        await lost.DisposeAsync();
        _cores.Remove(lost);
        var calls = 0;
        var (pane, session, _) = Pane(async stop =>
        {
            if (Interlocked.Increment(ref calls) == 1)
                return first;
            await Task.Delay(Timeout * 10, stop);
            throw new TimeoutException();
        });

        pane.Start();
        await Until(session, TerminalSessionState.Reconnecting);

        Assert.Equal(Tr.Pane_Reconnecting, pane.Overlay);
        Assert.True(pane.HasOverlay);
        Assert.False(pane.OverlayAtFoot);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var pane in _panes)
            await pane.DisposeAsync().AsTask().WaitAsync(Timeout);
        foreach (var core in _cores)
            await core.DisposeAsync();
    }
}
