using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;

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

    /// <summary>Copies the selection; false when there is none.</summary>
    public Task<bool> CopyAsync() => _view.CopyAsync();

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
            TerminalSessionState.Measuring or TerminalSessionState.Attaching => $"Attaching {Address}…",
            // Waiting, not necessarily reconnecting: a dropped remote line waits for the person (the banner says why).
            TerminalSessionState.Reconnecting => "Waiting for the connection… (the last screen stays until then)",
            TerminalSessionState.WaitingForShell => $"{Address} lost its program; waiting for its new shell…",
            TerminalSessionState.Ended => $"{Address}: {_session.EndedReason}",
            _ => "",
        };
        HasOverlay = Overlay.Length > 0;
    }

    /// <summary>Detaches. The program keeps running.</summary>
    public ValueTask DisposeAsync() => _session.DisposeAsync();
}
