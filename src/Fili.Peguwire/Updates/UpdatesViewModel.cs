using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Updates;

/// <summary>
/// App updates: a check shortly after start and every hour after (unless turned off in Settings) and on request; a newer
/// version downloads in the background, then a line in the sidebar offers <i>Restart to update</i>.
/// Nothing restarts until the person asks; a download left alone applies quietly after the window
/// closes. Closing for the update is the normal close: panes detach, programs keep running.
/// </summary>
public sealed partial class UpdatesViewModel : ObservableObject, IDisposable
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
        // The button's words follow a language change, as {loc:Localize} does.
        _language = new LanguageListener(this);
    }

    readonly LanguageListener _language;

    /// <summary>Stops following the language.</summary>
    public void Dispose() => _language.Detach();

    /// <summary>
    /// Follows the process-wide localizer while holding its view model weakly: tests build one per main view model and
    /// never dispose it, and a strong handler would keep it alive, with every main view and window its events reach.
    /// Once the view model is gone, the next language change takes the listener out as well.
    /// </summary>
    sealed class LanguageListener
    {
        readonly WeakReference<UpdatesViewModel> _owner;

        public LanguageListener(UpdatesViewModel owner)
        {
            _owner = new WeakReference<UpdatesViewModel>(owner);
            Localization.Localizer.Instance.PropertyChanged += OnLanguage;
        }

        void OnLanguage(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_owner.TryGetTarget(out var owner))
                owner.OnPropertyChanged(nameof(ApplyLabel));
            else
                Detach();
        }

        public void Detach() => Localization.Localizer.Instance.PropertyChanged -= OnLanguage;
    }

    /// <summary>The version running, for the About text.</summary>
    public string Version => _client.CurrentVersion ?? typeof(UpdatesViewModel).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>One line about updates; empty when there is nothing to say.</summary>
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _hasMessage;
    /// <summary>A download is ready: <i>Restart to update</i> is offered.</summary>
    [ObservableProperty] private bool _isReady;

    /// <summary>The ready version's release notes, as Markdown; null when the feed carries none (<i>What's new</i> is then not offered).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    private string? _notes;

    /// <summary>A ready version has notes to show.</summary>
    public bool HasNotes => IsReady && Notes is { Length: > 0 };

    /// <summary>The version that is ready, for the notes' title.</summary>
    public string? ReadyVersion { get; private set; }

    /// <summary>Raised when the person chose to restart: the window closes as usual.</summary>
    public event Action? RestartRequested;

    /// <summary>Raised when the person asks to read the ready version's notes: the view shows them.</summary>
    public event Action<string, string>? NotesRequested;

    /// <summary>Shows the ready version's notes (<see cref="NotesRequested"/>, with its version and the Markdown).</summary>
    [RelayCommand]
    private void ShowNotes()
    {
        if (HasNotes)
            NotesRequested?.Invoke(ReadyVersion ?? "", Notes!);
    }

    /// <summary>How long after each automatic check the next one waits: an app left open for days still hears of a release.</summary>
    public static readonly TimeSpan RecheckInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// Schedules the automatic checks, when this build can update: the first after <see cref="FirstCheckDelay"/>,
    /// then one every <see cref="RecheckInterval"/> until an update is ready. Settings › Check for updates is read
    /// at each one, so turning it off or on needs no restart.
    /// </summary>
    public void Start()
    {
        if (_client.Unavailable is null)
            _ui.PostAfter(FirstCheckDelay, () => _ = AutomaticCheckAsync());
    }

    async Task AutomaticCheckAsync()
    {
        if (_settings.Current.CheckForUpdates != false)
            await CheckAsync(manual: false);
        // A ready update stays offered until the person restarts; the next start checks again.
        if (!IsReady)
            _ui.PostAfter(RecheckInterval, () => _ = AutomaticCheckAsync());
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

            // A page reloads its server's files and a store installs its own: nothing to download here.
            if (_client.Apply is UpdateApply.Restart or UpdateApply.Install)
            {
                Say(Fmt(Tr.Updates_Downloading, version));
                // Progress arrives from the download's thread; a late one must not overwrite "ready".
                await _client.DownloadAsync(p => _ui.Post(() =>
                {
                    if (!IsReady)
                        Say(Fmt(Tr.Updates_DownloadingPercent, version, p));
                }), CancellationToken.None);
            }

            ReadyVersion = version;
            IsReady = true;
            Notes = _client.Notes;
            OnPropertyChanged(nameof(HasNotes));
            Say(Fmt(_client.Apply == UpdateApply.Store ? Tr.Updates_Available : Tr.Updates_Ready, version));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Offline or a feed problem: say so only when asked, try again at the next check.
            Say(manual ? Fmt(Tr.Updates_Failed, e.Message) : "");
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>The words on the button that applies a ready update, by how this head applies one.</summary>
    public string ApplyLabel => _client.Apply switch
    {
        UpdateApply.Install => Tr.Main_InstallUpdate,
        UpdateApply.Reload => Tr.Main_ReloadToUpdate,
        UpdateApply.Store => Tr.Main_OpenStore,
        _ => Tr.Main_RestartToUpdate,
    };

    /// <summary>The glyph of the icon button that applies a ready update, beside <see cref="ApplyLabel"/> as its tooltip and name.</summary>
    public Material.Icons.MaterialIconKind ApplyIcon => _client.Apply switch
    {
        UpdateApply.Install => Material.Icons.MaterialIconKind.Download,
        UpdateApply.Reload => Material.Icons.MaterialIconKind.Refresh,
        UpdateApply.Store => Material.Icons.MaterialIconKind.StorefrontOutline,
        _ => Material.Icons.MaterialIconKind.Restart,
    };

    /// <summary>
    /// Applies the download, only ever at the person's request. On the desktop the updater waits for the window
    /// to close, then starts the new version; elsewhere the head puts it in place now (the system's installer,
    /// a reload, the store), and anything that stopped it short is said.
    /// </summary>
    [RelayCommand]
    private async Task RestartAsync()
    {
        if (!IsReady || _applying)
            return;
        if (_client.Apply != UpdateApply.Restart)
        {
            _applying = true;
            try
            {
                if (await _client.ApplyNowAsync(CancellationToken.None) is { Length: > 0 } said)
                    Say(said);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Say(Fmt(Tr.Updates_ApplyFailed, e.Message));
            }
            finally
            {
                // Still offered: a permission given or an install cancelled, the same button tries again.
                _applying = false;
            }

            return;
        }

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
        // Only the desktop's updater can apply after exit; anywhere else an update waits for the person.
        if (!IsReady || _applying || _client.Apply != UpdateApply.Restart)
            return;
        // Nobody would see it fail: the download waits for a start when the folder is free.
        if (_client.FolderUsers() is { Count: > 0 })
            return;
        _applying = true;
        _client.ApplyAfterExit(restart: false);
    }

    void Say(string text) => (Message, HasMessage) = (text, text.Length > 0);
}
