using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Updates;

/// <summary>
/// App updates: a check shortly after start (unless turned off in Settings) and on request; a newer
/// version downloads in the background, then a line in the sidebar offers <i>Restart to update</i>.
/// Nothing restarts until the person asks; a download left alone applies quietly after the window
/// closes. Closing for the update is the normal close: panes detach, programs keep running.
/// </summary>
public sealed partial class UpdatesViewModel : ObservableObject
{
    /// <summary>How long after start the first check waits, so it never competes with attaching.</summary>
    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(20);

    readonly IUpdateClient _client;
    readonly SettingsStore _settings;
    readonly IUiDispatcher _ui;
    bool _busy;

    public UpdatesViewModel(IUpdateClient client, SettingsStore settings, IUiDispatcher ui)
    {
        _client = client;
        _settings = settings;
        _ui = ui;
    }

    /// <summary>The version running, for the About text.</summary>
    public string Version => _client.CurrentVersion ?? typeof(UpdatesViewModel).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>One line about updates; empty when there is nothing to say.</summary>
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _hasMessage;
    /// <summary>A download is ready: <i>Restart to update</i> is offered.</summary>
    [ObservableProperty] private bool _isReady;

    /// <summary>Raised when the person chose to restart: the window closes as usual.</summary>
    public event Action? RestartRequested;

    /// <summary>Schedules the first check, when the settings allow it and this build can update.</summary>
    public void Start()
    {
        if (_client.Unavailable is null && _settings.Current.CheckForUpdates != false)
            _ui.PostAfter(FirstCheckDelay, () => _ = CheckAsync(manual: false));
    }

    /// <summary>Checks now; a manual check says what it found, an automatic one only speaks about a new version.</summary>
    [RelayCommand]
    private Task CheckNowAsync() => CheckAsync(manual: true);

    internal async Task CheckAsync(bool manual)
    {
        if (_busy || IsReady)
            return;
        if (_client.Unavailable is { } why)
        {
            if (manual)
                Say(Fmt(Tr.Updates_Why, why));
            return;
        }

        _busy = true;
        try
        {
            if (manual)
                Say(Tr.Updates_Checking);
            if (await _client.CheckAsync(CancellationToken.None) is not { } version)
            {
                Say(manual ? Fmt(Tr.Updates_Latest, Version) : "");
                return;
            }

            Say(Fmt(Tr.Updates_Downloading, version));
            // Progress arrives from the download's thread; a late one must not overwrite "ready".
            await _client.DownloadAsync(p => _ui.Post(() =>
            {
                if (!IsReady)
                    Say(Fmt(Tr.Updates_DownloadingPercent, version, p));
            }), CancellationToken.None);
            IsReady = true;
            Say(Fmt(Tr.Updates_Ready, version));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Offline or a feed problem: say so only when asked, try again next start.
            Say(manual ? Fmt(Tr.Updates_Failed, e.Message) : "");
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Applies the download: the updater waits for the window to close, then starts the new version.</summary>
    [RelayCommand]
    private void Restart()
    {
        if (!IsReady || _applying)
            return;
        // A process working in the install folder makes the update fail half-way: say which, and wait
        // for the person (it may be a terminal in use: never ended here). Restart to update stays offered.
        if (_client.FolderUsers() is { Count: > 0 } users)
        {
            Say(Fmt(Tr.Updates_FolderInUse, string.Join(", ", users)));
            return;
        }

        _applying = true;
        _client.ApplyAfterExit(restart: true);
        RestartRequested?.Invoke();
    }

    bool _applying;

    /// <summary>The window is closing: a download nobody restarted for applies quietly once the app has exited.</summary>
    public void Closing()
    {
        if (!IsReady || _applying)
            return;
        // Nobody would see it fail: the download waits for a start when the folder is free.
        if (_client.FolderUsers() is { Count: > 0 })
            return;
        _applying = true;
        _client.ApplyAfterExit(restart: false);
    }

    void Say(string text) => (Message, HasMessage) = (text, text.Length > 0);
}
