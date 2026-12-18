using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.TerminalPane;

/// <summary>The pane on the right: one terminal's view, and a line over it while it is not live.</summary>
public sealed partial class TerminalPaneViewModel : ObservableObject, IAsyncDisposable
{
    readonly TerminalSession _session;
    readonly ITerminalView _view;
    bool _wantsFocus;

    public TerminalPaneViewModel(TerminalSession session, ITerminalView view, IUiDispatcher ui)
    {
        _session = session;
        _view = view;
        View = view.Control;
        session.StateChanged += state => ui.Post(() => Show(state));
        Show(session.State);
    }

    /// <summary>The terminal shown.</summary>
    public string Address => _session.Address;

    /// <summary>The emulator control.</summary>
    public Control View { get; }

    [ObservableProperty] private string _overlay = "";
    [ObservableProperty] private bool _hasOverlay;

    /// <summary>
    /// The note sits at the pane's foot: once ended the screen is what is left to read, and a note at
    /// the top would cover its first lines. While attaching or waiting it stays at the top, seen first.
    /// </summary>
    [ObservableProperty] private bool _overlayAtFoot;

    /// <summary>
    /// What a screen reader says when focus is in this terminal: which terminal, and where the pane is.
    /// Set on the control itself, where keyboard focus lands (the control calls itself just "Terminal").
    /// </summary>
    public void SetAccessibleName(string name)
    {
        if (Avalonia.Automation.AutomationProperties.GetName(View) != name)
            Avalonia.Automation.AutomationProperties.SetName(View, name);
    }

    /// <summary>Starts measuring and attaching.</summary>
    public void Start() => _session.Start();

    /// <summary>Gives the terminal keyboard focus now, or as soon as it is live (UI thread).</summary>
    public void RequestFocus()
    {
        if (_session.State == TerminalSessionState.Live)
            _view.Focus();
        else
            _wantsFocus = true;
    }

    /// <summary>Copies the selection, its lines joined when <paramref name="oneLine"/>; false when there is none.</summary>
    public Task<bool> CopyAsync(bool oneLine = false) => _view.CopyAsync(oneLine);

    /// <summary>
    /// A key pressed and let go on the terminal, as if typed (a touch key row has no real keys), only while
    /// live. The control encodes it for the program's input mode, so arrows follow cursor-key mode and
    /// win32-input-mode gets its press and release. Goes as DATA, in the same queue as typing (ADR-0005).
    /// </summary>
    public void PressKey(ChordKey key, ChordModifiers modifiers, string? symbol)
    {
        if (_session.State != TerminalSessionState.Live)
            return;
        View.RaiseEvent(new Avalonia.Input.KeyEventArgs
        {
            RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = key.ToAvalonia(), KeyModifiers = modifiers.ToAvalonia(), KeySymbol = symbol, Source = View,
        });
        View.RaiseEvent(new Avalonia.Input.KeyEventArgs
        {
            RoutedEvent = Avalonia.Input.InputElement.KeyUpEvent, Key = key.ToAvalonia(), KeyModifiers = modifiers.ToAvalonia(), KeySymbol = symbol, Source = View,
        });
    }

    /// <summary>Pastes the clipboard as typed input, only while live.</summary>
    public Task PasteAsync() => _session.State == TerminalSessionState.Live ? _view.PasteAsync() : Task.CompletedTask;

    void Show(TerminalSessionState state)
    {
        if (state == TerminalSessionState.Live && _wantsFocus)
        {
            _wantsFocus = false;
            _view.Focus();
        }

        Overlay = state switch
        {
            TerminalSessionState.Measuring or TerminalSessionState.Attaching => Fmt(Tr.Pane_Attaching, Address),
            // Waiting, not necessarily reconnecting: a dropped remote line waits for the person (the banner says why).
            TerminalSessionState.Reconnecting => Tr.Pane_Reconnecting,
            TerminalSessionState.WaitingForShell => Fmt(Tr.Pane_WaitingForShell, Address),
            TerminalSessionState.Ended => _session.EndedReason is { Length: > 0 } how ? Fmt(Tr.Pane_EndedHow, Address, how)
                : _session.IsGone ? Fmt(Tr.Pane_Gone, Address)
                : _session.ShowsLastScreen ? Fmt(Tr.Pane_LastScreen, Address)
                : Fmt(Tr.Pane_AlreadyEnded, Address),
            _ => "",
        };
        HasOverlay = Overlay.Length > 0;
        OverlayAtFoot = state == TerminalSessionState.Ended;
    }

    /// <summary>Says the pane's note again in the language now in use (it is set once per state change).</summary>
    public void RefreshLanguage() => Show(_session.State);

    /// <summary>Detaches. The program keeps running.</summary>
    public ValueTask DisposeAsync() => _session.DisposeAsync();
}
