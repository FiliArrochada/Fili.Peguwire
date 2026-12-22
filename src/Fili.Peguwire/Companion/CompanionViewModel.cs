using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Briefings;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>
/// One line of the conversation as shown: no links or pictures (16 § 3c). A brain's answer shows bold, italics, code and
/// lists (<see cref="AnswerMarkdown"/>, D97); the person's words and a state stay plain text.
/// </summary>
public sealed record CompanionLine(string Who, string Text, bool IsPerson, bool IsState, string? Usage)
{
    public bool HasUsage => Usage is not null;

    /// <summary>What a brain said, shown with the Markdown subset.</summary>
    public bool IsAnswer => !IsPerson && !IsState;
}

/// <summary>A brain the person can choose.</summary>
public sealed record BrainChoice(string Kind, string Name)
{
    public override string ToString() => Name;
}

/// <summary>A consent card on screen (FR-15): exactly the items the tool would return, and where they would go.</summary>
public sealed class ConsentCardViewModel(ConsentRequest request, string destination, Action<CardAnswer> answer)
{
    public string Title { get; } = Fmt(Tr.Companion_CardTitle, destination);

    public string Lead { get; } = Fmt(request.Class == DataClasses.Notes ? Tr.Companion_CardNotes : Tr.Companion_CardHistory, destination);

    /// <summary>The items byte for byte as the result will carry them.</summary>
    public IReadOnlyList<string> Items { get; } = request.Items;

    public bool FreshAfter { get; } = request.FreshAfter;

    public void Share() => answer(CardAnswer.Release);

    public void Refuse() => answer(CardAnswer.Refuse);
}

/// <summary>A note in the list.</summary>
public sealed record NoteRow(Note Note)
{
    public string Text => Note.Text;

    public bool FromConversation => Note.Source == NoteSource.Conversation;
}

/// <summary>
/// The companion panel (design 29, 16 § 3c): the conversation, BR5's questions, the briefing badge (FR-18), notes
/// (FR-21), the consent card (FR-15), each turn's reported usage (FR-11), the stop (FR-17) and the companion's
/// settings: the brain and its declaration (FR-10), the path's consent (D28), local only (FR-14) and the store.
/// It is the consent card's view too, so a brain's request is answered here.
/// </summary>
public sealed partial class CompanionViewModel : ObservableObject, IConsentCard
{
    readonly CompanionTurns _turns;
    readonly Br5Brain _br5;
    readonly Func<IBrain?> _claude;
    readonly CompanionStore _store;
    readonly PathConsent _paths;
    readonly SettingsStore _settings;
    readonly IUiDispatcher _ui;
    readonly ICompanionData _data;
    readonly TimeProvider _time;
    readonly Dictionary<string, string> _conversations = new(StringComparer.Ordinal);
    long _lastLooked;
    bool _windowActive = true;

    public CompanionViewModel(CompanionTurns turns, Br5Brain br5, Func<IBrain?> claude, CompanionStore store, PathConsent paths,
        SettingsStore settings, IUiDispatcher ui, ICompanionData data, TimeProvider? time = null)
    {
        (_turns, _br5, _claude, _store, _paths, _settings, _ui, _data) = (turns, br5, claude, store, paths, settings, ui, data);
        _time = time ?? TimeProvider.System;
        _lastLooked = Now;
        // The page's store has a budget: a conversation that needed room took it from the oldest, and says so.
        _store.Dropped += _ => _ui.Post(() => Message = Tr.Companion_StoreDropped);
        var current = settings.Current;
        _paths.LocalOnly = current.CompanionLocalOnly == true;
        foreach (var (kind, given) in current.CompanionPaths ?? [])
            _paths.TurnOn(new BrainPath(kind, given.Destination, true), (DataClasses)given.Classes);
        _localOnly = _paths.LocalOnly;
        RefreshBrains();
        LoadNotes();
    }

    long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>When the person last looked (the window last left the front): what the briefing counts from.</summary>
    public long LastLooked => _lastLooked;

    public ObservableCollection<CompanionLine> Lines { get; } = [];

    public IReadOnlyList<Br5Question> Questions => Br5Brain.Questions;

    public ObservableCollection<BrainChoice> Brains { get; } = [];

    public ObservableCollection<NoteRow> Notes { get; } = [];

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _input = "";
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private bool _hasNews;
    [ObservableProperty] private ConsentCardViewModel? _card;
    [ObservableProperty] private BrainChoice? _selectedBrain;
    [ObservableProperty] private string _noteDraft = "";
    [ObservableProperty] private bool _draftFromConversation;
    [ObservableProperty] private NoteRow? _editing;
    [ObservableProperty] private string _noteSearch = "";
    [ObservableProperty] private bool _localOnly;
    [ObservableProperty] private string _message = "";

    public string StoreText => Fmt(Tr.Companion_StoreAt, _store.Folder);

    // ---- the brain and its declaration (FR-10) ----

    /// <summary>
    /// BR5 always; Claude Code once the desktop head offers it (its self-test passed: owner decision 3). The head
    /// learns that in the background after the app starts, so the list is read again whenever the panel opens.
    /// </summary>
    public void RefreshBrains()
    {
        var offered = new List<BrainChoice> { new(Br5Brain.Kind, Tr.Companion_Br5Name) };
        if (Scripted is { } scripted)
            offered.Add(new BrainChoice(scripted.Capabilities.Kind, Tr.Companion_ScriptedName));
        if (_claude() is { } claude && BrainOffer.Offered(claude.Capabilities.Kind))
            offered.Add(new BrainChoice(claude.Capabilities.Kind, Tr.Companion_ClaudeName));
        if (_server is { } server && BrainOffer.Offered(server.Capabilities.Kind))
            offered.Add(new BrainChoice(server.Capabilities.Kind, NameOf(server)));
        if (_keyed is { } keyed && BrainOffer.Offered(keyed.Capabilities.Kind))
            offered.Add(new BrainChoice(keyed.Capabilities.Kind, NameOf(keyed)));
        if (_local?.Brain is { } local && BrainOffer.Offered(local.Capabilities.Kind))
            offered.Add(new BrainChoice(local.Capabilities.Kind, Tr.Companion_LocalName));
        if (Brains.Select(b => b.Kind).SequenceEqual(offered.Select(b => b.Kind)))
            return; // unchanged: the selection stays as it is
        _refreshing = true;
        try
        {
            Brains.Clear();
            foreach (var choice in offered)
                Brains.Add(choice);
            SelectedBrain = Brains.FirstOrDefault(b => b.Kind == _settings.Current.CompanionBrain) ?? Brains[0];
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>
    /// The list is being rebuilt: a selection made then is not the person's, and is not saved. A brain offered
    /// later (Claude after its background check, the server once made) must find its saved choice still there.
    /// </summary>
    bool _refreshing;

    /// <summary>Claude Code was found here.</summary>
    public Func<bool> ClaudeFound { get; init; } = () => false;

    /// <summary>Runs Claude Code's self-test (one real turn of fixed words, none of the person's data).</summary>
    public Func<CancellationToken, Task<bool>>? ClaudeSelfTest { get; init; }

    /// <summary>
    /// An agent or a provider can be a brain on this device: the line about what they keep elsewhere is true here.
    /// Where neither can (design 29's 19, 6d), it would name things the panel never offers.
    /// </summary>
    public bool OffersOthers => ClaudeSelfTest is not null || CanSetServer || CanSetKeyed;

    /// <summary>Claude Code is here but not offered yet: its self-test can be run.</summary>
    public bool CanTestClaude => ClaudeSelfTest is not null && ClaudeFound() && _claude() is null;

    [RelayCommand]
    public async Task TestClaudeAsync()
    {
        if (ClaudeSelfTest is not { } test || Busy)
            return;
        Busy = true;
        Message = Tr.Companion_TestingClaude;
        try
        {
            bool passed;
            try
            {
                passed = await test(CancellationToken.None).ConfigureAwait(true);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                passed = false; // a self-test that breaks has not passed: Claude is not offered
            }
            RefreshBrains();
            Message = passed ? Tr.Companion_TestPassed : Tr.Companion_TestFailed;
        }
        finally
        {
            Busy = false;
            OnPropertyChanged(nameof(CanTestClaude));
        }
    }

    IBrain Chosen => SelectedBrain?.Kind switch
    {
        ScriptedBrain.Kind when Scripted is { } scripted => scripted,
        { } kind when _server is { } server && server.Capabilities.Kind == kind && BrainOffer.Offered(kind) => server,
        { } kind when _keyed is { } keyed && keyed.Capabilities.Kind == kind && BrainOffer.Offered(kind) => keyed,
        { } kind when _local?.Brain is { } local && local.Capabilities.Kind == kind && BrainOffer.Offered(kind) => local,
        { } kind when kind != Br5Brain.Kind && _claude() is { } other && other.Capabilities.Kind == kind && BrainOffer.Offered(kind) => other,
        _ => _br5,
    };

    /// <summary>A scripted brain for acceptance runs (debug builds only); listed after BR5.</summary>
    public IBrain? Scripted
    {
        get => _scripted;
        init
        {
            _scripted = value;
            RefreshBrains();
        }
    }

    readonly IBrain? _scripted;

    // ---- BR3: a model server the person runs ----

    IBrain? _server;
    readonly Func<string, string, IBrain?>? _makeServer;

    /// <summary>
    /// Makes a model-server brain from an address and a model (the desktop head's, which references the model-brain
    /// project); null when the address is refused (FR-29). Null where the head offers none. The server kept in
    /// settings is made again at once.
    /// </summary>
    public Func<string, string, IBrain?>? MakeServer
    {
        get => _makeServer;
        init
        {
            _makeServer = value;
            // A file edited by hand may leave a field out (the reader then gives null): such a server is not made.
            if (value is not null && _settings.Current.CompanionServer is { Address: { } address, Model: { } model })
            {
                (ServerAddress, ServerModel) = (address, model);
                _server = value(address, model);
            }
            RefreshBrains();
        }
    }

    public bool CanSetServer => _makeServer is not null;

    [ObservableProperty] private string _serverAddress = "";
    [ObservableProperty] private string _serverModel = "";

    /// <summary>
    /// The person sets (or, with a blank address, removes) the model server. A new address is a new destination:
    /// its path's consent is asked again (D28). Refused while a turn runs, which still holds the old server.
    /// </summary>
    [RelayCommand]
    public void UseServer()
    {
        if (_makeServer is not { } make)
            return;
        if (Busy)
        {
            Message = Tr.Companion_Busy;
            return;
        }
        var (address, model) = ((ServerAddress ?? "").Trim(), (ServerModel ?? "").Trim());
        IBrain? made = null;
        if (address.Length > 0 && (made = make(address, model)) is null)
        {
            Message = Tr.Companion_ServerRefused;
            return;
        }
        (_server as IDisposable)?.Dispose();
        _server = made;
        _settings.Update(s => s with { CompanionServer = made is null ? null : new CompanionServer(address, model) });
        RefreshBrains();
        if (made is not null && Brains.FirstOrDefault(b => b.Kind == made.Capabilities.Kind) is { } choice)
            SelectedBrain = choice;
        NotifyDeclaration();
        Message = made is null ? Tr.Companion_ServerRemoved : Tr.Companion_ServerSet;
    }

    // ---- BR2: a provider reached with the person's own key ----

    /// <summary>The secret store's id for BR2's key (frozen once published: a key saved under it is read back by it).</summary>
    public const string KeyId = "companion-br2";

    IBrain? _keyed;
    readonly Func<string, string, string, IBrain?>? _makeKeyed;

    /// <summary>Where the key is kept (NFR-7); without one, BR2 is not offered.</summary>
    public ISecretStore? Secrets { get; init; }

    /// <summary>
    /// Makes a keyed brain from an address, a model and the key (the head's, which references the model-brain
    /// project); null when refused. Null where the head offers none. Set after <see cref="Secrets"/>: the provider
    /// kept in settings is made again at once with the key read back from the store.
    /// </summary>
    public Func<string, string, string, IBrain?>? MakeKeyed
    {
        get => _makeKeyed;
        init
        {
            _makeKeyed = Secrets is null ? null : value;
            if (_makeKeyed is { } make && _settings.Current.CompanionKeyed is { Address: { } address, Model: { } model })
            {
                (KeyedAddress, KeyedModel) = (address, model);
                if (ReadKey() is { } key)
                    _keyed = make(address, model, key);
                KeySaved = _keyed is not null;
            }
            RefreshBrains();
        }
    }

    public bool CanSetKeyed => _makeKeyed is not null;

    [ObservableProperty] private string _keyedAddress = "";
    [ObservableProperty] private string _keyedModel = "";

    /// <summary>The key as typed; emptied once used, and never filled from the store.</summary>
    [ObservableProperty] private string _keyedKey = "";

    /// <summary>A key is kept for the provider: a blank key field keeps it.</summary>
    [ObservableProperty] private bool _keySaved;

    string? ReadKey()
    {
        try
        {
            return Secrets?.Load(KeyId) is { Length: > 0 } key ? key : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null; // a store that cannot be read gave no key: the person enters it again
        }
    }

    /// <summary>
    /// The person sets (or, with a blank address, removes) their provider. The key goes only to the secret store,
    /// written once the brain was made (a refused address keeps nothing); a blank key keeps the one saved. Removing
    /// deletes the key. A new address is a new destination: its consent is asked again (D28).
    /// </summary>
    [RelayCommand]
    public void UseKeyed()
    {
        if (_makeKeyed is not { } make || Secrets is not { } secrets)
            return;
        if (Busy)
        {
            Message = Tr.Companion_Busy;
            return;
        }
        var (address, model, typed) = ((KeyedAddress ?? "").Trim(), (KeyedModel ?? "").Trim(), (KeyedKey ?? "").Trim());
        IBrain? made = null;
        if (address.Length > 0)
        {
            var key = typed.Length > 0 ? typed : ReadKey();
            if (key is null || model.Length == 0)
            {
                Message = Tr.Companion_KeyedIncomplete;
                return;
            }
            if ((made = make(address, model, key)) is null)
            {
                Message = Tr.Companion_KeyedRefused;
                return;
            }
            try
            {
                if (typed.Length > 0)
                    secrets.Save(KeyId, typed);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                (made as IDisposable)?.Dispose();
                Message = Tr.Companion_KeyNotKept;
                return;
            }
        }
        else
        {
            try
            {
                secrets.Delete(KeyId);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // nothing kept to delete, or a store that refuses: the settings below still forget the provider
            }
        }
        KeyedKey = "";
        (_keyed as IDisposable)?.Dispose();
        _keyed = made;
        KeySaved = made is not null;
        _settings.Update(s => s with { CompanionKeyed = made is null ? null : new CompanionServer(address, model) });
        RefreshBrains();
        if (made is not null && Brains.FirstOrDefault(b => b.Kind == made.Capabilities.Kind) is { } choice)
            SelectedBrain = choice;
        NotifyDeclaration();
        Message = made is null ? Tr.Companion_KeyedRemoved : Tr.Companion_KeyedSet;
    }

    // ---- BR6: a model on this device (ADR-0032) ----

    readonly ILocalBrainSetup? _local;

    /// <summary>BR6's setup, where the head can run it; null elsewhere. Offered once its model is downloaded and checked.</summary>
    public ILocalBrainSetup? Local
    {
        get => _local;
        init
        {
            _local = value;
            RefreshBrains();
        }
    }

    public bool CanSetLocal => _local is not null;

    static string Gb(long bytes) => (bytes / 1e9).ToString("0.0", CultureInfo.CurrentCulture);

    /// <summary>The model, its size, licence and source (D61–D63), shown before anything is downloaded.</summary>
    public string LocalAbout => _local is { Model: var m } ? Fmt(Tr.Companion_LocalAbout, m.Name, Gb(m.Bytes), m.Licence, m.Publisher) : "";

    public string LocalDownloadText => _local is { Model: var m } ? Fmt(Tr.Companion_LocalDownload, Gb(m.Bytes)) : "";

    /// <summary>Why this device cannot run BR6, or null when it can.</summary>
    public string? LocalUnavailableText => _local?.Why switch
    {
        LocalUnavailable.TooLittleMemory => Tr.Companion_LocalNoMemory,
        LocalUnavailable.NoEngine => Tr.Companion_LocalNoEngine,
        _ => null,
    };

    public bool LocalUnavailableShown => LocalUnavailableText is not null;

    public bool LocalCanDownload => _local is { Why: LocalUnavailable.None, Downloaded: false } && !LocalDownloading;

    public bool LocalDownloaded => _local is { Downloaded: true };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocalCanDownload), nameof(LocalProgressText))]
    private bool _localDownloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocalProgressText))]
    private double _localProgress;

    public string LocalProgressText => Fmt(Tr.Companion_LocalDownloading, (int)(LocalProgress * 100));

    CancellationTokenSource? _localCancel;

    /// <summary>The person downloads the model (D53: only on their button). Kept only if its SHA-256 matches (D61).</summary>
    [RelayCommand]
    public async Task DownloadLocalAsync()
    {
        if (_local is not { Why: LocalUnavailable.None } local || LocalDownloading)
            return;
        using var cancel = new CancellationTokenSource();
        _localCancel = cancel;
        LocalProgress = 0;
        LocalDownloading = true;
        try
        {
            var outcome = await local.DownloadAsync(new Progress<double>(p => LocalProgress = p), cancel.Token).ConfigureAwait(true);
            Message = outcome switch
            {
                LocalDownload.Done => Tr.Companion_LocalReady,
                LocalDownload.HashMismatch => Tr.Companion_LocalHashMismatch,
                LocalDownload.Cancelled => Tr.Companion_LocalCancelled,
                LocalDownload.NoRoom => Fmt(Tr.Companion_LocalNoRoom, Gb(local.Model.Bytes)),
                _ => Tr.Companion_LocalFailed,
            };
        }
        finally
        {
            _localCancel = null;
            LocalDownloading = false;
            NotifyLocal();
        }
    }

    [RelayCommand]
    public void CancelLocal() => _localCancel?.Cancel();

    /// <summary>The person removes the model (D53): the file is deleted and the engine ended. Refused while a turn runs.</summary>
    [RelayCommand]
    public void RemoveLocal()
    {
        if (_local is not { } local)
            return;
        if (Busy)
        {
            Message = Tr.Companion_Busy;
            return;
        }
        local.Remove();
        NotifyLocal();
        Message = Tr.Companion_LocalRemoved;
    }

    void NotifyLocal()
    {
        RefreshBrains();
        NotifyDeclaration();
        OnPropertyChanged(nameof(LocalCanDownload));
        OnPropertyChanged(nameof(LocalDownloaded));
    }

    /// <summary>A destination as the person reads it: a server on this computer may still forward the words elsewhere.</summary>
    static string Shown(BrainPath path) => path.Brain switch
    {
        BrainKinds.Claude => "Anthropic (Claude Code)",
        BrainKinds.Server when OnThisComputer(path.Destination) => Fmt(Tr.Companion_ServerHere, path.Destination),
        _ => path.Destination,
    };

    static bool OnThisComputer(string destination) => Uri.TryCreate(destination, UriKind.Absolute, out var uri) && uri.IsLoopback;

    static bool PlainHttp(string destination) => destination.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    public string Destination => Shown(Chosen.Capabilities.Path);

    public bool Leaves => Chosen.Capabilities.Path.LeavesDevice;

    /// <summary>The chosen brain's declaration, line by line (FR-10).</summary>
    public IReadOnlyList<string> Declaration
    {
        get
        {
            var c = Chosen.Capabilities;
            var lines = new List<string> { c.Path.LeavesDevice ? Fmt(Tr.Companion_SendsTo, Destination) : Tr.Companion_StaysHere };
            if (c.Path.LeavesDevice && c.Path.Brain != BrainKinds.Claude && PlainHttp(c.Path.Destination))
                lines.Add(Tr.Companion_PlainHttp);
            lines.Add(c.Cost switch { BrainCost.PersonsPlan => Tr.Companion_CostPlan, BrainCost.PersonsKey => Tr.Companion_CostKey, _ => Tr.Companion_CostNone });
            if (BrainOffer.MaySlow(c.Kind))
                lines.Add(Tr.Companion_MaySlow);
            if (c.UsesTools)
                lines.Add(Tr.Companion_UsesTools);
            if (c.Contained)
                lines.Add(Tr.Companion_ContainedNote);
            return lines;
        }
    }

    public string PathOnText => Fmt(Tr.Companion_PathOn, Destination);

    DataClasses PathClasses => _paths.Check(Chosen.Capabilities.Path) is (PathState.On, var classes) ? classes : DataClasses.None;

    public bool PathOn
    {
        get => PathClasses != DataClasses.None && !_paths.LocalOnly;
        set => SetPath(value ? DataClasses.AppState | (PathNotes ? DataClasses.Notes : 0) | (PathHistory ? DataClasses.History : 0) : DataClasses.None);
    }

    public bool PathNotes
    {
        get => (PathClasses & DataClasses.Notes) != 0;
        set => SetPath(value ? PathClasses | DataClasses.Notes | DataClasses.AppState : PathClasses & ~DataClasses.Notes);
    }

    public bool PathHistory
    {
        get => (PathClasses & DataClasses.History) != 0;
        set => SetPath(value ? PathClasses | DataClasses.History | DataClasses.AppState : PathClasses & ~DataClasses.History);
    }

    /// <summary>The person turns the chosen brain's path on or off, having seen its destination (D28); kept in settings.</summary>
    void SetPath(DataClasses classes)
    {
        var path = Chosen.Capabilities.Path;
        if (!path.LeavesDevice)
            return;
        if (classes == DataClasses.None)
            _paths.TurnOff(path.Brain);
        else
            _paths.TurnOn(path, classes);
        _settings.Update(s =>
        {
            var paths = new Dictionary<string, CompanionPathConsent>(s.CompanionPaths ?? []);
            if (classes == DataClasses.None)
                paths.Remove(path.Brain);
            else
                paths[path.Brain] = new CompanionPathConsent(path.Destination, (int)classes);
            return s with { CompanionPaths = paths };
        });
        NotifyDeclaration();
    }

    Voice.Speaker? _speaker;

    /// <summary>The app's voice (F5, the read-back): the stop silences it too. Null where the head has no speech.</summary>
    public Voice.Speaker? Speaker
    {
        get => _speaker;
        set
        {
            if (_speaker is { } old)
                old.SpeakingChanged -= WatchStop;
            _speaker = value;
            if (value is not null)
                value.SpeakingChanged += WatchStop;
        }
    }

    /// <summary>The microphone (F6, F9): push to talk, and the spoken stop. Null where the head has none.</summary>
    public Voice.Listener? Listener
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(VoiceModelDownloaded)); // the panel may be bound already
            OnPropertyChanged(nameof(VoiceDownloadText));
        }
    }

    /// <summary>A press is listening: the panel's indicator, said to a screen reader.</summary>
    [ObservableProperty] private bool _listening;

    /// <summary>
    /// Push to talk (the panel's microphone button and its chord): a BR5 question, yes, no or the stop, in the
    /// app's language, recognised on this device. Pressed again while listening, it stops listening.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)] // pressed again while listening, it stops: the button must stay enabled
    public async Task TalkAsync()
    {
        if (Listener is not { } listener)
            return;
        if (Listening)
        {
            listener.CancelPress();
            return;
        }
        var language = Tr.CultureName;
        if (listener.Unavailable(language) is { } why)
        {
            // Missing but the system can get it (Android 13+): offered, never done unasked (owner, 2026-12-09).
            if (VoiceDownloading)
                Say(listener.Model is null ? Tr.Voice_Downloading : Tr.Voice_ModelDownloading); // asked for already: still coming, not "unavailable"
            else if (listener.CanDownload(language))
            {
                _downloadLanguage = language;
                VoiceDownloadOffered = true;
                Say(listener.Model is { Info: var m } ? Fmt(Tr.Voice_ModelOffer, m.Name, Mb(m.Bytes), m.Licence, m.Publisher) : Tr.Voice_CanDownload);
            }
            else
                Say(why);
            return;
        }
        var questions = Questions.Select(Br5Brain.Label).ToList();
        Listening = true;
        string? heard;
        try
        {
            heard = await listener.PressAsync([.. questions, Tr.Speech_Yes, Tr.Speech_No, Tr.Speech_StopWord], language, CancellationToken.None);
        }
        finally
        {
            Listening = false;
        }
        await HeardAsync(heard, listener.Refused);
        WatchStop();
    }

    /// <summary>How long the microphone button is held before letting go ends the listen (hold to talk).</summary>
    public static readonly TimeSpan HoldToTalk = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The microphone button let go after being pressed for <paramref name="held"/> (owner, 2026-12-09: both on one
    /// button). A tap leaves the press listening until the person has spoken; a hold of <see cref="HoldToTalk"/> or
    /// more is hold to talk, and letting go ends the listen with what was said.
    /// </summary>
    public void LetGo(TimeSpan held)
    {
        if (held >= HoldToTalk && Listening)
            Listener?.FinishPress();
    }

    /// <summary>
    /// What a press heard, acted on. The stop stops. A question is asked of BR5, as its button does. "No"
    /// refuses an open consent card; "yes" approves nothing (D36): the card's button is asked for.
    /// </summary>
    internal async Task HeardAsync(string? heard, bool refused)
    {
        var questions = Questions.ToList();
        if (heard is null)
            Say(refused ? Tr.Voice_MicRefused : Tr.Voice_HeardNothing);
        else if (heard == Tr.Speech_StopWord)
            Stop();
        else if (heard == Tr.Speech_Yes)
            Say(Card is null ? Fmt(Tr.Voice_Heard, heard) : Tr.Voice_YesApprovesNothing);
        else if (heard == Tr.Speech_No)
        {
            if (Card is { } card)
                card.Refuse();
            Say(Fmt(Tr.Voice_Heard, heard));
        }
        // An index, not FirstOrDefault: a question is an enum, whose default would be the first question.
        else if (questions.FindIndex(q => Br5Brain.Label(q) == heard) is >= 0 and var at)
            await AskQuestionAsync(questions[at]);
    }

    /// <summary>The device's system can download the app's language for its recogniser: the panel offers it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VoiceDownloadText))]
    private bool _voiceDownloadOffered;

    static string Mb(long bytes) => (bytes / 1e6).ToString("0", CultureInfo.CurrentCulture);

    /// <summary>The offer's button: a model Peguwire itself downloads says its size.</summary>
    public string VoiceDownloadText => Listener?.Model is { Info: var m } ? Fmt(Tr.Voice_ModelDownload, Mb(m.Bytes)) : Tr.Voice_Download;

    /// <summary>Peguwire itself is downloading the speech model (D75): the panel shows how far, and can cancel.</summary>
    [ObservableProperty] private bool _voiceModelDownloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VoiceModelProgressText))]
    private double _voiceModelProgress;

    public string VoiceModelProgressText => Fmt(Tr.Companion_LocalDownloading, (int)(VoiceModelProgress * 100));

    /// <summary>The speech model is on this device: the companion's settings offer to remove it.</summary>
    public bool VoiceModelDownloaded => Listener?.Model is { Downloaded: true };

    CancellationTokenSource? _voiceModelCancel;

    [RelayCommand]
    public void CancelVoiceModel() => _voiceModelCancel?.Cancel();

    /// <summary>The person removes the speech model; a press listening with it ends first.</summary>
    [RelayCommand]
    public void RemoveVoiceModel()
    {
        if (Listener is not { Model: { Downloaded: true } model } listener)
            return;
        listener.CancelPress();
        model.Remove();
        OnPropertyChanged(nameof(VoiceModelDownloaded));
        Message = model.Downloaded ? Tr.Voice_ModelNotRemoved : Tr.Voice_ModelRemoved;
    }

    /// <summary>Peguwire's own download (D75): only on the person's button, kept only if its hash matches. Said as it ends.</summary>
    async Task DownloadVoiceModelAsync(Common.ISpeechModel model)
    {
        using var cancel = new CancellationTokenSource();
        _voiceModelCancel = cancel;
        VoiceDownloadOffered = false;
        VoiceModelProgress = 0;
        VoiceDownloading = VoiceModelDownloading = true;
        LocalDownload outcome;
        try
        {
            outcome = await model.DownloadAsync(new Progress<double>(p => VoiceModelProgress = p), cancel.Token).ConfigureAwait(true);
        }
        finally
        {
            _voiceModelCancel = null;
            VoiceDownloading = VoiceModelDownloading = false;
            OnPropertyChanged(nameof(VoiceModelDownloaded));
        }
        Say(outcome switch
        {
            LocalDownload.Done => Tr.Voice_Downloaded,
            LocalDownload.HashMismatch => Tr.Companion_LocalHashMismatch,
            LocalDownload.Cancelled => Tr.Companion_LocalCancelled,
            LocalDownload.NoRoom => Fmt(Tr.Companion_LocalNoRoom, Gb(model.Info.Bytes)),
            _ => Tr.Companion_LocalFailed,
        });
    }

    /// <summary>The system is downloading it now.</summary>
    [ObservableProperty] private bool _voiceDownloading;

    /// <summary>The language the offer was made in: the one downloaded, whatever the app's language is by then.</summary>
    string? _downloadLanguage;

    /// <summary>
    /// The person took the offer: Peguwire downloads its speech model where the head has one (D75), otherwise the
    /// system is asked to download the language for its own recogniser. Said when it is ready, put off or refused.
    /// </summary>
    [RelayCommand]
    public async Task DownloadVoiceAsync()
    {
        if (Listener is not { } listener || _downloadLanguage is not { } language || VoiceDownloading)
            return;
        if (listener.Model is { } model)
        {
            await DownloadVoiceModelAsync(model);
            return;
        }
        VoiceDownloadOffered = false;
        VoiceDownloading = true;
        Say(Tr.Voice_Downloading);
        SpeechDownload result;
        try
        {
            result = await listener.DownloadAsync(language, CancellationToken.None);
        }
        finally
        {
            VoiceDownloading = false;
        }
        Say(result switch
        {
            SpeechDownload.Done => Tr.Voice_Downloaded,
            SpeechDownload.Scheduled => Tr.Voice_DownloadScheduled,
            _ => Tr.Voice_DownloadFailed,
        });
    }

    void Say(string text) => Lines.Add(new CompanionLine(Tr.Companion_Title, text, false, true, null));

    partial void OnBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(Active));
        WatchStop();
    }

    partial void OnListeningChanged(bool value) => OnPropertyChanged(nameof(Active));

    /// <summary>The companion is listening or answering: its shepherd breathes (a look; the words say it).</summary>
    public bool Active => Busy || Listening;

    /// <summary>The spoken stop listens while a turn or the app's speech runs (F9), and not otherwise.</summary>
    void WatchStop() => Listener?.WatchStop(Busy || Speaker?.Speaking is not null, Tr.CultureName, () => _ui.Post(Stop));

    /// <summary>Alerts spoken while the window is not in front (F5): off until the person turns it on.</summary>
    public bool SpeakAlerts
    {
        get => _settings.Current.SpeakAlerts == true;
        set
        {
            if (value == SpeakAlerts)
                return;
            _settings.Update(s => s with { SpeakAlerts = value ? true : null });
            OnPropertyChanged();
        }
    }

    partial void OnLocalOnlyChanged(bool value)
    {
        _paths.LocalOnly = value;
        _settings.Update(s => s with { CompanionLocalOnly = value ? true : null });
        NotifyDeclaration();
    }

    partial void OnSelectedBrainChanged(BrainChoice? value)
    {
        if (!_refreshing && value is not null && value.Kind != (_settings.Current.CompanionBrain ?? Br5Brain.Kind))
            _settings.Update(s => s with { CompanionBrain = value.Kind == Br5Brain.Kind ? null : value.Kind });
        NotifyDeclaration();
    }

    void NotifyDeclaration()
    {
        foreach (var name in (string[])[nameof(Destination), nameof(Leaves), nameof(Declaration), nameof(PathOnText), nameof(PathOn), nameof(PathNotes), nameof(PathHistory), nameof(CanType)])
            OnPropertyChanged(name);
    }

    // ---- turns ----

    /// <summary>Opens the Settings window at the companion's page (set by the window's view model).</summary>
    public Action? SettingsAsked { get; set; }

    [RelayCommand]
    void OpenSettings() => SettingsAsked?.Invoke();

    [RelayCommand]
    public void Toggle()
    {
        IsOpen = !IsOpen;
        if (IsOpen)
        {
            HasNews = false;
            RefreshBrains();
        }
    }

    /// <summary>
    /// The chosen brain takes typed words: any but BR5, which is buttons only (D67). With BR5 the text box gives
    /// way to a line pointing at the buttons and at the brain choice.
    /// </summary>
    public bool CanType => Chosen.Capabilities.Kind != Br5Brain.Kind;

    [RelayCommand]
    public Task AskAsync() => CanType ? RunAsync(Chosen, Input, clearInput: true) : Task.CompletedTask;

    /// <summary>A BR5 question's button: always BR5, from code, whatever brain is chosen.</summary>
    [RelayCommand]
    public Task AskQuestionAsync(Br5Question question) => RunAsync(_br5, Br5Brain.Label(question), clearInput: false);

    async Task RunAsync(IBrain brain, string words, bool clearInput)
    {
        words = words.Trim();
        if (words.Length == 0)
            return;
        if (Busy)
        {
            Message = Tr.Companion_Busy;
            return;
        }
        if (clearInput)
            Input = "";
        Busy = true;
        Message = Tr.Companion_Thinking;
        Lines.Add(new CompanionLine(Tr.Companion_You, words, IsPerson: true, IsState: false, null));
        try
        {
            var kind = brain.Capabilities.Kind;
            if (await _turns.RunAsync(brain, words, _conversations.GetValueOrDefault(kind)).ConfigureAwait(true) is not { } outcome)
            {
                Message = Tr.Companion_Busy;
                return;
            }
            if (outcome.Conversation is { } kept)
                _conversations[kind] = kept;
            Show(brain, outcome, await TerminalsAsync().ConfigureAwait(true));
            Message = "";
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>The terminals as the mirror holds them, for the sidebar's names beside an answer's; none when unreadable.</summary>
    async Task<IReadOnlyList<TerminalSnapshot>> TerminalsAsync()
    {
        try
        {
            return await _data.TerminalsAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return [];
        }
    }

    void Show(IBrain brain, TurnOutcome outcome, IReadOnlyList<TerminalSnapshot> terminals)
    {
        var name = NameOf(brain);
        // "terminal 35" as the sidebar calls it too (D77): on screen only; the store keeps the answer as given.
        if (outcome.Answer.Answered)
            Lines.Add(new CompanionLine(name, SidebarNames.Shown(outcome.Answer.Text ?? "", terminals), false, false, UsageText(outcome.Answer.Usage, brain)));
        else
            Lines.Add(new CompanionLine(name, FailureText(outcome.Answer.Failure, name, Shown(brain.Capabilities.Path), outcome.Answer.ResetsAt, brain.Capabilities.Kind), false, true, UsageText(outcome.Answer.Usage, brain)));
        if (outcome.Fallback is { Answered: true } fallback)
            Lines.Add(new CompanionLine(Tr.Companion_Br5Name, Tr.Companion_Br5Instead + "\n" + fallback.Text, false, false, null));
    }

    static string NameOf(IBrain brain) => brain.Capabilities.Kind switch
    {
        Br5Brain.Kind => Tr.Companion_Br5Name,
        ScriptedBrain.Kind => Tr.Companion_ScriptedName,
        BrainKinds.Claude => Tr.Companion_ClaudeName,
        BrainKinds.Server => Tr.Companion_ServerName,
        BrainKinds.Keyed => Tr.Companion_KeyedName,
        BrainKinds.Local => Tr.Companion_LocalName,
        var kind => kind,
    };

    /// <summary>
    /// A failure in words (FR-24): the typed state, never a provider's message; a used-up quota with its reset when given (S2).
    /// A model server's time-out says to ask again once loaded: one started cold loads its model past the turn's limit (17 § BR3).
    /// </summary>
    public static string FailureText(BrainFailure failure, string brain, string destination, DateTimeOffset? resetsAt = null, string? kind = null) => failure switch
    {
        BrainFailure.TimedOut when kind == BrainKinds.Server => Fmt(Tr.Companion_FailTimedOutServer, brain),
        BrainFailure.QuotaUsed when resetsAt is { } at => Fmt(Tr.Companion_FailQuotaUntil, brain, ResetText(at)),
        BrainFailure.QuotaUsed => Fmt(Tr.Companion_FailQuota, brain),
        BrainFailure.Unchecked => Fmt(Tr.Companion_FailUnchecked, brain),
        BrainFailure.Missing => Fmt(Tr.Companion_FailMissing, brain),
        BrainFailure.NotSelfTested => Fmt(Tr.Companion_FailNotSelfTested, brain),
        BrainFailure.PathOff => Fmt(Tr.Companion_FailPathOff, destination),
        BrainFailure.Contained => Fmt(Tr.Companion_FailContained, brain),
        BrainFailure.StartFailed => Fmt(Tr.Companion_FailStart, brain),
        BrainFailure.TimedOut => Fmt(Tr.Companion_FailTimedOut, brain),
        BrainFailure.Stopped => Tr.Companion_FailStopped,
        _ => Fmt(Tr.Companion_FailError, brain),
    };

    /// <summary>A reset as the person reads it: the local time today, the date and time on another day.</summary>
    public static string ResetText(DateTimeOffset at, DateTimeOffset? now = null)
    {
        var local = at.ToLocalTime();
        var today = (now ?? DateTimeOffset.Now).ToLocalTime().Date;
        return local.ToString(local.Date == today ? "t" : "g", CultureInfo.CurrentCulture);
    }

    /// <summary>What the brain reported (FR-11): its own numbers, "not reported" where it gave none; BR5 costs nothing to say.</summary>
    public static string? UsageText(ReportedUsage? usage, IBrain brain)
    {
        if (brain.Capabilities.Cost == BrainCost.None)
            return null;
        if (usage is null)
            return Tr.Companion_UsageNone;
        string N(long? n) => n?.ToString("N0", CultureInfo.CurrentCulture) ?? Tr.Companion_Unknown;
        var cost = usage.CostUsd is { } c ? c.ToString("0.####", CultureInfo.InvariantCulture) + " USD" : Tr.Companion_Unknown;
        return Fmt(Tr.Companion_Usage, N(usage.InputTokens), N(usage.OutputTokens), cost);
    }

    /// <summary>The stop (FR-17): the chord and the button; works whether or not a turn runs.</summary>
    [RelayCommand]
    public void Stop()
    {
        _turns.Stop();
        Speaker?.Stop();
        Card?.Refuse();
        Lines.Add(new CompanionLine(Tr.Companion_Title, Tr.Companion_Stopped, false, true, null));
    }

    // ---- the consent card (FR-15) ----

    public async Task<CardAnswer> AskAsync(ConsentRequest request, CancellationToken cancel)
    {
        var answer = new TaskCompletionSource<CardAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);
        var destination = Shown(new BrainPath(Chosen.Capabilities.Path.Brain, request.Destination, true));
        _ui.Post(() => Card = new ConsentCardViewModel(request, destination, a => answer.TrySetResult(a)));
        await using var silent = cancel.Register(() => answer.TrySetResult(CardAnswer.Silent));
        try
        {
            return await answer.Task.ConfigureAwait(false);
        }
        finally
        {
            _ui.Post(() => Card = null);
        }
    }

    [RelayCommand]
    void ShareCard() => Card?.Share();

    [RelayCommand]
    void RefuseCard() => Card?.Refuse();

    // ---- the briefing badge (FR-18) ----

    /// <summary>
    /// The window came to the front or left it. Leaving marks when the person last looked; coming back shows the
    /// badge if something new happened since, unless the panel is open. Never spoken, never a pop-up.
    /// </summary>
    public async Task WindowActiveChangedAsync(bool active)
    {
        if (active == _windowActive)
            return;
        _windowActive = active;
        if (!active)
        {
            _lastLooked = Now;
            return;
        }
        var briefing = await BriefingBuilder.BuildAsync(_data, _lastLooked, CancellationToken.None).ConfigureAwait(true);
        if (briefing.NewCount > 0 && !IsOpen)
            HasNews = true;
    }

    // ---- notes (FR-21, FR-31) ----

    void LoadNotes()
    {
        Notes.Clear();
        try
        {
            var notes = NoteSearch.Trim().Length > 0 ? _store.FindNotes(NoteSearch) : _store.Notes().OrderByDescending(n => n.Made).ToList();
            foreach (var note in notes)
                Notes.Add(new NoteRow(note));
        }
        catch (IOException e)
        {
            Message = StoreMessage(e);
        }
    }

    /// <summary>A store that could not be used, in words: busy (another process holds it), or a file that cannot be read.</summary>
    public static string StoreMessage(IOException e) => e switch
    {
        StoreUnreadableException => Tr.Companion_StoreUnreadable,
        StoreFullException => Tr.Companion_StoreFull,
        _ => Tr.Companion_StoreBusy,
    };

    partial void OnNoteSearchChanged(string value) => LoadNotes();

    /// <summary>Adds the draft, or saves the note being edited; the person's own words only.</summary>
    [RelayCommand]
    public void SaveNote()
    {
        try
        {
            if (Editing is { } editing)
                _store.EditNote(editing.Note.Id, NoteDraft);
            else
                _store.AddNote(NoteDraft, DraftFromConversation ? NoteSource.Conversation : NoteSource.Person);
        }
        catch (IOException e)
        {
            Message = StoreMessage(e);
            return;
        }
        (NoteDraft, DraftFromConversation, Editing) = ("", false, null);
        LoadNotes();
    }

    [RelayCommand]
    public void EditNote(NoteRow row) => (Editing, NoteDraft, DraftFromConversation) = (row, row.Text, row.FromConversation);

    [RelayCommand]
    public void DeleteNote(NoteRow row)
    {
        try
        {
            _store.DeleteNote(row.Note.Id);
        }
        catch (IOException e)
        {
            Message = StoreMessage(e);
        }
        if (Editing == row)
            (Editing, NoteDraft) = (null, "");
        LoadNotes();
    }

    /// <summary>A line copied to a note: shown in the draft to edit first, and kept marked as from a conversation (FR-31).</summary>
    [RelayCommand]
    public void CopyToNote(CompanionLine line) => (Editing, NoteDraft, DraftFromConversation) = (null, line.Text, true);

    // ---- export and delete (F8) ----

    /// <summary>One readable file: the notes, then every conversation as the person saw it. Said to be a readable copy.</summary>
    public string ExportText()
    {
        var sb = new StringBuilder();
        sb.Append("# ").AppendLine(Tr.Companion_ExportTitle).AppendLine();
        sb.Append("## ").AppendLine(Tr.Companion_Notes).AppendLine();
        foreach (var note in _store.Notes().OrderBy(n => n.Made))
            sb.Append("- ").Append(Stamp(note.Made)).Append(note.Source == NoteSource.Conversation ? " (" + Tr.Companion_NoteFromConversation + ")" : "")
                .Append(": ").AppendLine(note.Text.Replace("\n", "\n  ", StringComparison.Ordinal));
        foreach (var conversation in _store.Conversations().OrderBy(c => c.Started))
        {
            sb.AppendLine().Append("## ").Append(Stamp(conversation.Started)).Append(" · ").AppendLine(conversation.Brain).AppendLine();
            foreach (var entry in conversation.Entries)
                sb.Append("- ").Append(Stamp(entry.At)).Append(' ').Append(entry.Kind.ToString().ToLowerInvariant())
                    .Append(entry.Tool is { } tool ? " " + tool : "").Append(entry.Outcome is { } outcome ? " (" + outcome + ")" : "")
                    .Append(entry.Plan is { } plan ? " plan " + plan : "")
                    .AppendLine(entry.Text is { } text ? ": " + text.Replace("\n", "\n  ", StringComparison.Ordinal) : "");
        }
        return sb.ToString();
    }

    static string Stamp(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Deletes every conversation and note on this device (after the view's confirmation).</summary>
    public void DeleteAll()
    {
        try
        {
            _store.DeleteAll();
        }
        catch (IOException e)
        {
            Message = StoreMessage(e);
            return;
        }
        Lines.Clear();
        _conversations.Clear();
        LoadNotes();
        Message = Tr.Companion_Deleted;
    }
}
