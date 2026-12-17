using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Templates;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Updates;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The window: the workspace tree, the current workspace's tabs, and the visible tab's panes. The layout
/// comes from the core's document (<see cref="WorkspaceStore"/>); every change is a document edit, and
/// the screen follows the document, so another viewer's edit shows here too. Only the visible tab's
/// panes are attached (ADR-0008); switching tabs detaches the others. Nothing here ends a program.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    /// <summary>
    /// The computer whose workspace the window shows (docs/design/16): its tabs and panes, its layout
    /// edits, its new terminals. The sidebar and the agents show every computer.
    /// </summary>
    Machine _current;
    ConnectionSupervisor _supervisor => _current.Supervisor;
    WorkspaceStore _store => _current.Store;
    ITerminalActions _actions => _current.Actions;
    ActiveConnection _active => _current.Active;
    readonly HashSet<Machine> _followed = [];
    readonly Dictionary<Machine, ComputerNodeViewModel> _nodes = [];
    readonly SettingsStore _settings;
    readonly IUiDispatcher _ui;
    readonly Func<ITerminalView> _views;
    readonly ILoggerFactory _loggers;
    readonly ILogger _logger;
    readonly SeenTracker _seen;
    readonly List<Task> _detaching = [];
    IDisposable? _noticeTimer;
    string? _workspaceId;
    string? _tabId;
    string? _slotsTabId;
    string? _slotsScheme;
    int _focusedPane;
    /// <summary>The core whose last view was restored; another core (a phone switching computers) restores its own.</summary>
    string? _restoredCore;
    bool _refreshing;
    bool _closing;

    readonly IWindowLauncher _windows;
    readonly ILocalProcesses? _processes;
    readonly CoreAccess _access;

    /// <summary>
    /// Over the window's computers (<see cref="MachineRegistry"/>). Rows, panes and the agents list
    /// span them all (docs/design/16); a pane may show another computer's terminal (<see cref="PaneRef"/>).
    /// </summary>
    public MainViewModel(MachineRegistry computers, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        IEnumerable<Transport.IPairingMethod>? pairingMethods = null, Pairing.IComputerPairing? computer = null, CoreAccess? access = null,
        Pairing.IComputerJoining? joins = null, SshQuestions? questions = null, ILocalProcesses? processes = null)
        : this(computers, computers.Primary, settings, ui, views, loggers, updates, windows, pairingMethods, computer, access, joins, questions, processes)
    {
    }

    MainViewModel(MachineRegistry computers, Machine primary, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        IEnumerable<Transport.IPairingMethod>? pairingMethods, Pairing.IComputerPairing? computer, CoreAccess? access, Pairing.IComputerJoining? joins,
        SshQuestions? questions, ILocalProcesses? processes)
    {
        Computers = computers;
        _processes = processes;
        Questions = questions;
        var (connection, terminals, store, active, machines) =
            (primary.Connection, primary.Terminals, primary.Store, primary.Active, primary.Joined);
        _current = primary; // until the saved connections are made (below)
        _access = access ?? CoreAccess.Available;
        PairingMethods = [.. pairingMethods ?? []];
        Computer = computer;
        Joins = joins;
        // A computer joined or forgotten (docs/design/17): it comes or goes now, as a saved connection would.
        if (joins is not null)
            joins.Changed += () => ApplySettings(fontChanged: false);
        ComputerList = new Pairing.ComputerListViewModel(computer, () => RequestPair());
        _windows = windows;
        Updates = updates;
        Machines = machines;
        _baseTitle = active.Profile is { } p ? $"Peguwire · {p.Name}" : "Peguwire";
        _windowTitle = _baseTitle;
        _settings = settings;
        Agents.Pace = new UsagePace(settings); // a long window's forecast from the last day's use (design 34)
        _showsPasture = settings.Current.PastureAtStart == true; // Settings: open on the Pasture
        _ui = ui;
        _views = views;
        _loggers = loggers;
        _logger = loggers.CreateLogger<MainViewModel>();
        Connection = connection;
        Terminals = terminals;
        // What counts as read follows the panes, which show the current computer's terminals.
        // Keyed by pane value: a pane may show another computer's terminal (phase D).
        _seen = new SeenTracker(ui.PostAfter, p => ItemOf(p)?.IsUnread == true, p =>
        {
            if (ItemOf(p) is { } item)
                _ = MarkReadAsync(item);
        });
        Chords = new ChordMap(settings.Current.Chords);
        // Step 4 only where this device lets others in (a computer); it ticks once any way in lists a device.
        GetStarted = new GetStartedViewModel(settings, () => NewTerminalCommand.ExecuteAsync(null), () => StatesRequested?.Invoke(),
            PairingMethods.Count > 0 ? () => RequestPair() : null);
        CheckPaired();
        // The + beside Computers pairs a device (docs/design/17); where nothing pairs, it opens the connections.
        ComputerRows = new ComputersViewModel(computers, () => { if (CanPair) RequestPair(); else OpenSettingsCommand.Execute(null); });
        // Other computers start connecting now, on the UI thread: their state is posted to it, and
        // Avalonia must be up before anything posts (CLAUDE.md). Made before this window listens and
        // picks the computer to show: the one shown last may be a saved connection, and this
        // computer's panes must not attach first only to detach at once.
        computers.Reconcile();
        _current = computers.Find(settings.Current.LastComputer ?? "") ?? primary;
        // Saved templates (design 33 §4.5): a copy on each computer's core, kept in step, shown merged.
        SavedTemplates = new SavedTemplatesSync(() => _templateStores.Values.ToList());
        foreach (var m in computers.All)
            Follow(m);
        computers.Changed += OnComputersChanged;
        ApplyBadges();
        Refresh();

        // A phone that switches computers, or forgets the one in use, shows nothing of the old core:
        // a loss keeps the last view (greyed), but this core is not coming back here.
        if (computer is not null)
        {
            // The computer unpaired this device and it was forgotten: say so once, the screen is "not paired" again.
            computer.Removed += machine => ShowNotice(Fmt(Tr.Pair_Removed, machine.Name));
            var inUse = computer.Machine?.Id;
            computer.Changed += () =>
            {
                if (computer.Machine?.Id == inUse)
                    return;
                inUse = computer.Machine?.Id;
                (_workspaceId, _tabId) = (null, null);
                terminals.Clear();
                store.Clear();
            };
        }
    }

    // ---- Computers (docs/design/16) -----------------------------------------------------------

    /// <summary>Refreshes on any computer's terminals, layout or connection.</summary>
    void Follow(Machine machine)
    {
        if (!_followed.Add(machine))
            return;
        machine.Terminals.Synced += Refresh;
        machine.Terminals.Synced += _seen.TerminalsChanged;
        machine.Terminals.Synced += () => RememberPrograms(machine);
        machine.Terminals.Gone += gone => SayGone(machine, gone, DateTimeOffset.UtcNow);
        machine.Store.Changed += Refresh;
        _templateStores[machine] = new SavedTemplatesStore(machine.Supervisor, _ui, _loggers.CreateLogger<SavedTemplatesStore>());
        // Agents asking the person to look (peguwire flag, design 21 §5): shown with the terminal's name, so
        // again as the terminals list.
        var asks = new AsksStore(machine.Supervisor, _ui, _loggers.CreateLogger<AsksStore>());
        _askStores[machine] = asks;
        asks.Changed += RefreshAsks;
        machine.Terminals.Synced += RefreshAsks;
        SavedTemplates.Watch();
        // Its flock names the sheep in the Pasture (design 23 §D).
        if (machine.Flock is { } flock)
            flock.Changed += Refresh;
        // A machine of its core may be a computer shown here too: its terminals are then listed once (ShownItems).
        machine.Joined.CoresChanged += Refresh;
        machine.KnownCoreId ??= _settings.Current.CoreIds.GetValueOrDefault(machine.Key);
        RememberCore(machine);   // this computer's core may be connected already
        // A terminal is started by the core: with the current one not connected, New terminal has nothing to ask.
        machine.Connection.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ConnectionViewModel.IsConnected))
                return;
            RememberCore(machine);
            NewTerminalCommand.NotifyCanExecuteChanged();
            if (machine == Computers.Primary)
                ComputerList.SetConnected(machine.Connection.IsConnected);
            // Its node greys or lights up; in one list its workspaces come or go; a core's machine that is
            // this computer lists its terminals again, or no longer (ShownItems); its farm in the Pasture says so.
            if (!_refreshing)
                Refresh();
            if (machine == Computers.Primary)
                OnPropertyChanged(nameof(TreeConnected));
        };
    }

    void OnComputersChanged()
    {
        foreach (var m in Computers.All)
            Follow(m);
        foreach (var gone in _nodes.Keys.Where(m => !Computers.All.Contains(m)).ToList())
            _nodes.Remove(gone);
        // A computer that left no longer counts among the saved templates' copies.
        foreach (var gone in _templateStores.Keys.Where(m => !Computers.All.Contains(m)).ToList())
            _templateStores.Remove(gone);
        foreach (var gone in _askStores.Keys.Where(m => !Computers.All.Contains(m)).ToList())
            _askStores.Remove(gone);
        RefreshAsks();
        if (!Computers.All.Contains(_current))
            SetCurrent(Computers.Primary);
        ApplyBadges();
        Refresh();
    }

    /// <summary>
    /// Shows <paramref name="machine"/>'s workspace from now on: the panes of the previous computer
    /// detach (they keep running), and its own last view comes back.
    /// </summary>
    void SetCurrent(Machine machine)
    {
        if (machine == _current)
            return;
        foreach (var slot in Slots)
            Detach(slot);
        Slots.Clear();
        Dividers.Clear();
        (_slotsTabId, _slotsScheme, _workspaceId, _tabId, _focusedPane, _restoredCore) = (null, null, null, null, 0, null);
        (_loose, _beforeLoose) = (null, null);
        _seen.Focused(null);
        _current = machine;
        NewTerminalCommand.NotifyCanExecuteChanged();
        if (_settings.Current.LastComputer != machine.Key)
            _settings.Update(s => s with { LastComputer = machine.Key });
    }

    /// <summary>Every computer's terminals, the primary's first, each once (<see cref="ShownItems"/>).</summary>
    IEnumerable<TerminalItemViewModel> AllItems => Computers.All.SelectMany(ShownItems);

    /// <summary>
    /// A computer's terminals as the window lists them: all of them but those of its core's machines
    /// (<c>hc machine add</c>, addresses <c>machine/tN</c>) that are themselves a computer connected in
    /// this window, such as one reached through Peguwire's bridge: those are listed there, under their own
    /// computer, not twice. Should that computer drop, they come back here, still reachable this way.
    /// </summary>
    internal IEnumerable<TerminalItemViewModel> ShownItems(Machine machine) =>
        machine.Terminals.Items.Where(item => !ShownDirectly(machine, item));

    bool ShownDirectly(Machine owner, TerminalItemViewModel item)
    {
        var slash = item.Address.IndexOf('/');
        if (slash <= 0)
            return false;
        var name = item.Address[..slash];
        return owner.Joined.Items.FirstOrDefault(m => m.Name == name)?.CoreId is { Length: > 0 } core
            && Computers.All.Any(other => other != owner && other.Connection.IsConnected && other.KnownCoreId == core);
    }

    /// <summary>The actions of the computer <paramref name="item"/> is on.</summary>
    ITerminalActions ActionsOf(TerminalItemViewModel item) => item.Owner?.Actions ?? _actions;

    /// <summary>The layout of the computer <paramref name="item"/> is on (its names, its workspaces).</summary>
    WorkspaceStore StoreOf(TerminalItemViewModel item) => item.Owner?.Store ?? _store;

    /// <summary>The computer <paramref name="item"/> is on.</summary>
    Machine OwnerOf(TerminalItemViewModel item) => item.Owner ?? _current;

    /// <summary>Keeps a computer's core id once it connects, so its panes find it while it is away.</summary>
    void RememberCore(Machine machine)
    {
        if (machine.CoreId is not { Length: > 0 } core || _settings.Current.CoreIds.GetValueOrDefault(machine.Key) == core)
            return;
        machine.KnownCoreId = core;
        _settings.Update(s => s with { CoreIds = new(s.CoreIds) { [machine.Key] = core } });
    }

    /// <summary>
    /// What a pane of the shown computer's layout holds for <paramref name="item"/>
    /// (<see cref="PaneRef"/>); null for a terminal on a computer whose core was never reached.
    /// </summary>
    public string? PaneRefOf(TerminalItemViewModel item)
    {
        var owner = OwnerOf(item);
        if (owner == _current)
            return item.Address;
        return owner.KnownCoreId is { } core ? PaneRef.Of(item.Address, core, _current.KnownCoreId) : null;
    }

    /// <summary>The computer and address a pane value of the shown computer's layout names; no computer when this window lacks it.</summary>
    (Machine? Machine, string Address) Resolve(string pane)
    {
        var (core, address) = PaneRef.Parse(pane);
        return (core is null ? _current : Computers.FindByCore(core), address);
    }

    /// <summary>The row of the terminal a pane value names, when its computer lists it.</summary>
    internal TerminalItemViewModel? ItemOf(string? pane) =>
        pane is not null && Resolve(pane) is ({ } machine, var address) ? machine.Terminals.Find(address) : null;

    /// <summary>
    /// The sidebar tree's top level: with one computer, its workspace groups; with several, one node per
    /// computer, its workspaces under it.
    /// </summary>
    public ObservableCollection<object> TreeRoots { get; } = [];

    /// <summary>
    /// The tree is greyed while its one computer is away; with every computer each node greys itself, so
    /// one computer away does not grey the others.
    /// </summary>
    public bool TreeConnected => Computers.ShowsComputers || Connection.IsConnected;

    /// <summary>A new workspace on <paramref name="node"/>'s computer (its own + in the tree).</summary>
    [RelayCommand]
    async Task NewWorkspaceOnAsync(ComputerNodeViewModel node)
    {
        SetCurrent(node.Machine);
        var w = WorkspaceDocument.NewId("w-");
        var t = WorkspaceDocument.NewId("t-");
        if (await _store.UpdateAsync(d => d.AddWorkspace(w, LayoutPlanner.NextWorkspaceName(d, Tr.Workspaces_Default), t)))
            Show(w, t, 0);
    }

    /// <summary>The command palette.</summary>
    public CommandPaletteViewModel Palette { get; } = new();

    /// <summary>
    /// A short message about the last action (UX-008): an error (from the core, mostly) stays until
    /// dismissed; anything else clears itself. Each is kept in <see cref="RecentNotices"/>.
    /// </summary>
    [ObservableProperty] private string _notice = "";
    [ObservableProperty] private bool _hasNotice;

    /// <summary>The notice shown is an error: it waits for <see cref="DismissNoticeCommand"/>.</summary>
    [ObservableProperty] private bool _noticeIsError;

    /// <summary>How many notices <see cref="RecentNotices"/> keeps.</summary>
    public const int RecentNoticeCount = 10;

    /// <summary>The last notices, newest first, to read again after they went (palette, status bar).</summary>
    public ObservableCollection<NoticeEntry> RecentNotices { get; } = [];

    /// <summary>There is something to read again: the status bar offers it.</summary>
    [ObservableProperty] private bool _hasRecentNotices;

    /// <summary>The view shows <see cref="RecentNotices"/>.</summary>
    public event Action? RecentNoticesRequested;

    [RelayCommand]
    private void DismissNotice()
    {
        _noticeTimer?.Dispose();
        _noticeTimer = null;
        HasNotice = false;
    }

    [RelayCommand]
    private void ShowRecentNotices() => RecentNoticesRequested?.Invoke();

    /// <summary>A dialog could not open: say so, and log what happened (type and message, no content).</summary>
    public void ReportDialogFailure(Exception e)
    {
        _logger.LogError(e, "A dialog failed to open");
        ShowError(Fmt(Tr.Main_DialogFailed, e.Message));
    }

    /// <summary>Something did not work: shown until dismissed, and kept.</summary>
    internal void ShowError(string text) => ShowNotice(text, error: true);

    void ShowNotice(string text, TimeSpan? showFor = null, bool error = false)
    {
        _noticeTimer?.Dispose();
        _noticeTimer = null;
        (Notice, NoticeIsError, HasNotice) = (text, error, true);
        RecentNotices.Insert(0, new NoticeEntry(text, DateTimeOffset.Now, error));
        while (RecentNotices.Count > RecentNoticeCount)
            RecentNotices.RemoveAt(RecentNotices.Count - 1);
        HasRecentNotices = true;
        if (!error)
            _noticeTimer = _ui.PostAfter(showFor ?? TimeSpan.FromSeconds(6), () => HasNotice = false);
    }

    /// <summary>
    /// Once the window is up (the UI thread is running): what went wrong before it, such as a settings
    /// file that could not be read. Long enough to read a path. From then on, settings that stop being
    /// saved say so too (a change may come from any thread).
    /// </summary>
    public void ShowStartupProblems()
    {
        if (_settings.Problem is { } problem)
            ShowError(problem);
        _settings.ProblemChanged += () => _ui.Post(() =>
        {
            if (_settings.Problem is { } now)
                ShowError(now);
        });
    }

    public ConnectionViewModel Connection { get; }

    /// <summary>The computers this window shows (docs/design/16).</summary>
    public MachineRegistry Computers { get; }

    /// <summary>The sidebar's computers on a desktop showing every computer: each with its state and Reconnect.</summary>
    public ComputersViewModel ComputerRows { get; }

    /// <summary>The core's other machines (sidebar).</summary>
    public MachinesViewModel Machines { get; }

    readonly string _baseTitle;

    /// <summary>Peguwire's own updates (never the core's).</summary>
    public UpdatesViewModel Updates { get; }

    /// <summary>Raised to show the About window (version, licence, third-party notices).</summary>
    public event Action? AboutRequested;

    /// <summary>The *Get started* card (design 19 §4 A), in the empty pane area and from the palette.</summary>
    public GetStartedViewModel GetStarted { get; }

    /// <summary>The palette asked for *Get started*: the view opens it as a dialog.</summary>
    public event Action? GetStartedRequested;

    /// <summary>*Show me* on *Get started*: the view shows how each state looks.</summary>
    public event Action? StatesRequested;

    /// <summary>
    /// Ticks *Get started*'s step 4 once a way in lists a device: off the UI thread, as listing reads files (the
    /// SSH keys file). Called at start and when the pairing dialog closes.
    /// </summary>
    public void CheckPaired()
    {
        if (PairingMethods.Count == 0 || GetStarted.Steps.All(s => s.Word != GetStartedViewModel.Phone || s.Done))
            return;
        var methods = PairingMethods;
        _ = Task.Run(() =>
        {
            var paired = methods.Any(m =>
            {
                try
                {
                    return m.Devices().Count > 0;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    return false;
                }
            });
            if (paired)
                _ui.Post(GetStarted.Paired);
        });
    }

    /// <summary>The version running, as the status bar shows it ("v0.1.2"); clicking it opens About.</summary>
    public string VersionText => "v" + Updates.Version;

    /// <summary>Opens About (the status bar's version).</summary>
    [RelayCommand]
    void ShowAbout() => AboutRequested?.Invoke();

    /// <summary>
    /// The window shows the Pasture in place of the panes (docs/design/20, owner 2026-12-01: one or the
    /// other, never both, the same on every head). The app bar's button, the palette and
    /// <see cref="ChordMap.Pasture"/> switch; opening a terminal or a workspace switches back to the panes.
    /// </summary>
    [ObservableProperty] private bool _showsPasture;

    // The panes are out of sight behind the Pasture: nothing there is being read.
    partial void OnShowsPastureChanged(bool value)
    {
        if (value)
            _seen.Focused(null);
    }

    /// <summary>Switches between the panes and the Pasture (the app bar's button, the palette, the shortcut).</summary>
    [RelayCommand]
    void SwitchPasture() => ShowsPasture = !ShowsPasture;

    /// <summary>The window opens on the Pasture rather than the panes.</summary>
    public bool PastureAtStart => _settings.Current.PastureAtStart == true;

    /// <summary>The ways other devices can be let in to this machine's core (desktop); empty where none is offered.</summary>
    public IReadOnlyList<Transport.IPairingMethod> PairingMethods { get; }

    /// <summary>Joins this device to computers by a pairing code (Android, iOS); null elsewhere.</summary>
    public Pairing.IComputerPairing? Computer { get; }

    /// <summary>Joins this desktop to other computers by a pairing code, each one more computer in the window; null elsewhere.</summary>
    public Pairing.IComputerJoining? Joins { get; }

    /// <summary>What ssh asks while connecting a saved connection (ADR-0016): the view shows each one.</summary>
    public SshQuestions? Questions { get; }

    /// <summary>
    /// Where Give access watches a device arrive: this machine's own core, the one the ways in let devices
    /// into. Null where nothing is let in (a phone, a page).
    /// </summary>
    public Pairing.IDeviceArrivals? DeviceArrivals => PairingMethods.Count > 0 ? _arrivals ??= new Pairing.CoreDeviceArrivals(Computers.Primary.Supervisor) : null;

    Pairing.IDeviceArrivals? _arrivals;

    /// <summary>Linking a joined computer to this computer's core (design 21 §9.1); null where there is no core or bridge (a phone, a page).</summary>
    public Pairing.ComputerLinks? Links { get; set; }

    /// <summary>The joining side of Pair: a desktop's, else a phone's.</summary>
    public Pairing.IComputerPairing? JoinSide => (Pairing.IComputerPairing?)Joins ?? Computer;

    /// <summary>Whether this head pairs at all (either side of docs/design/17).</summary>
    public bool CanPair => PairingMethods.Count > 0 || JoinSide is not null;

    /// <summary>A phone's paired computers, for the sidebar.</summary>
    public Pairing.ComputerListViewModel ComputerList { get; }

    /// <summary>The view opens the Pair dialog, with a scanned link filled in when there is one.</summary>
    public event Action<string?>? PairRequested;

    /// <summary>
    /// Opens the Pair dialog: the + beside Computers, the palette, the banner's button, or a
    /// scanned link (which only fills in the code: joining still waits for Pair).
    /// </summary>
    public void RequestPair(string? link = null)
    {
        if (CanPair)
            PairRequested?.Invoke(link);
    }

    public TerminalListViewModel Terminals { get; }

    /// <summary>The sidebar's agents section: terminals that reported a status, by state.</summary>
    public AgentsViewModel Agents { get; } = new();

    /// <summary>The Pasture: every computer's agents as a flock (docs/design/20), synced with the tree.</summary>
    public Pasture.PastureViewModel Pasture { get; } = new();

    /// <summary>
    /// What the Pasture shows: one farm per computer, cut open (docs/design/31), on every head. The demo replaces it
    /// with one that also shows its sample session (<see cref="EnableValley"/>).
    /// </summary>
    internal Pasture.ValleyState Valley { get; private set; } = new(Fili.Peguwire.Pasture.ValleyFarm.HasLiveSnapshot);

    internal void EnableValley(Pasture.ValleyState valley)
    {
        Valley = valley;
        Refresh();
    }

    internal event Action<bool>? ValleyResearchNavigation;

    void OpenValleyResearch(bool inbox)
    {
        ShowsPasture = true;
        ValleyResearchNavigation?.Invoke(inbox);
    }

    internal void LogValleyStudy(string action, bool? focused = null, double? milliseconds = null) =>
        _logger.LogDebug("Pasture: {Action}; pane focused {Focused}; action elapsed ms {Elapsed}",
            action, focused, milliseconds);

    internal async Task<bool> TryOpenValleyTerminalAsync(TerminalItemViewModel item)
    {
        if (item.Owner is not { } owner)
            return false;
        var key = Fili.Peguwire.Pasture.ValleySessionKey.Of(owner, item);
        bool Current() => Valley.CanOpen(owner) && item.Terminal.IsLive &&
            Fili.Peguwire.Pasture.ValleySessionKey.Of(owner, item) == key && ReferenceEquals(owner.Terminals.Find(item.Address), item);
        if (!Current())
            return false;
        await OpenAsync(item, Current);
        return Current() && !ShowsPasture && ReferenceEquals(FocusedTerminal, item);
    }

    /// <summary>Opens an agent's terminal from the agents section, as a sidebar row would.</summary>
    [RelayCommand]
    private Task OpenAgentAsync(TerminalItemViewModel? item) => item is null ? Task.CompletedTask : OpenAsync(item);

    /// <summary>The sidebar: workspaces, then the terminals in none, at the same level.</summary>
    public WorkspaceTreeViewModel Tree => Computers.Primary.Tree;

    /// <summary>The visible tab's panes; each is placed by its <see cref="PaneSlotViewModel.Rect"/>, not its position here.</summary>
    public ObservableCollection<PaneSlotViewModel> Slots { get; } = [];

    /// <summary>The visible tab's dividers, for dragging.</summary>
    public ObservableCollection<DividerViewModel> Dividers { get; } = [];

    /// <summary>The layout presets offered for the visible tab.</summary>
    public IReadOnlyList<string> Presets => LayoutPresets.All;

    [ObservableProperty] private object? _selectedNode;
    [ObservableProperty] private string _workspaceName = "";
    [ObservableProperty] private bool _hasWorkspace;

    /// <summary>A tab is shown: the split and layout tools act on it, and hide without one.</summary>
    [ObservableProperty] private bool _hasTab;
    [ObservableProperty] private string _windowTitle = "Peguwire";

    /// <summary>The status bar's counts: "4 terminals · 1 working" (live terminals only).</summary>
    [ObservableProperty] private string _summary = "";

    /// <summary>"1 needs you" when any terminal does; empty otherwise.</summary>
    [ObservableProperty] private string _needsYouText = "";
    [ObservableProperty] private bool _hasNeedsYou;

    /// <summary>The status bar's reminder of the palette chord: "Ctrl+Shift+P  commands".</summary>
    [ObservableProperty] private string _paletteHint = "";

    /// <summary>The status bar's numbers beside its pictures: live terminals, working ones, ones that need you.
    /// <see cref="Summary"/> and <see cref="NeedsYouText"/> say the same in words (tooltips, accessible names).</summary>
    [ObservableProperty] private int _liveCount;
    [ObservableProperty] private int _workingCount;
    [ObservableProperty] private int _needsYouCount;

    /// <summary>Live terminals whose turn ended unseen: with <see cref="NeedsYouCount"/>, the app icon's badge.</summary>
    [ObservableProperty] private int _doneCount;

    /// <summary>The palette's chord alone ("Ctrl+Shift+P"), shown beside a keyboard; empty when none is bound.</summary>
    [ObservableProperty] private string _paletteGesture = "";

    internal static (int Live, int Working, int NeedsYou) StatusCounts(IEnumerable<TerminalItemViewModel> items)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        return (live.Count, live.Count(i => i.State == TerminalDisplayState.Working), live.Count(i => i.State == TerminalDisplayState.NeedsYou));
    }

    /// <summary>The status bar's counts for <paramref name="items"/>: live terminals and working ones, then who needs you.</summary>
    internal static (string Summary, string NeedsYou) StatusSummary(IEnumerable<TerminalItemViewModel> items)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        var working = live.Count(i => i.State == TerminalDisplayState.Working);
        var needYou = live.Count(i => i.State == TerminalDisplayState.NeedsYou);
        var summary = Count(live.Count, Tr.Summary_TerminalsOne, Tr.Summary_TerminalsMany) + (working > 0 ? " · " + Fmt(Tr.Summary_Working, working) : "");
        return (summary, needYou > 0 ? Count(needYou, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany) : "");
    }

    partial void OnSelectedNodeChanged(object? value)
    {
        if (_refreshing || _closing)
            return;
        switch (value)
        {
            case TerminalItemViewModel item:
                _ = OpenAsync(item);
                break;
            case WorkspaceGroupViewModel { WorkspaceId: { } id } group:
                if (group.Owner is { } owner)
                    SetCurrent(owner);
                Show(id, null, 0);
                break;
            case ComputerNodeViewModel node:
                SetCurrent(node.Machine);
                Show(null, null, 0);
                break;
        }
    }

    /// <summary>Shows a workspace and tab (null: the first) with a pane focused.</summary>
    void Show(string? workspace, string? tab, int pane)
    {
        ShowsPasture = false; // a workspace or terminal opened: the panes, in place of the Pasture
        (_loose, _beforeLoose) = (null, null);
        (_workspaceId, _tabId, _focusedPane) = (workspace, tab, pane);
        Refresh();
        FocusPane(pane);
    }

    // ---- A terminal in no workspace, shown on its own ------------------------------------------

    /// <summary>The terminal in no workspace shown on its own (a pane value of the shown computer), or null.</summary>
    string? _loose;

    /// <summary>The workspace shown before, which comes back when the lone terminal leaves the screen.</summary>
    string? _beforeLoose;

    /// <summary>The id of the one-pane layout a lone terminal is shown in: never stored, never a workspace's.</summary>
    const string LooseTabId = "peguwire-loose";

    /// <summary>A terminal in no workspace is on screen alone, outside every workspace (no layout to change).</summary>
    [ObservableProperty] private bool _isLoose;

    /// <summary>
    /// Opening a terminal in no workspace, and in no pane, shows it on its own (owner, 2026-11-20): it does
    /// not join the workspace on screen, whose layout is left as it is. Nothing is stored; opening a
    /// workspace, or the terminal joining one, ends it.
    /// </summary>
    void ShowLoose(TerminalItemViewModel item) => ShowLoose(OwnerOf(item), item.Address);

    /// <summary>Shows <paramref name="address"/> on its own; <paramref name="started"/> when the list may not have it yet.</summary>
    void ShowLoose(Machine owner, string address, bool started = false)
    {
        // Another computer's shows here, beside this one's workspace, as its pane value here; one whose core
        // was never reached has none, so its own computer shows it.
        ShowsPasture = false;
        var pane = LoosePane(owner, address);
        if (pane is null)
        {
            SetCurrent(owner);
            pane = address;
        }

        if (_loose is null)
            _beforeLoose = _workspaceId;
        _loose = pane;
        _loosePending = started ? pane : null;
        (_workspaceId, _tabId, _focusedPane) = (null, null, 0);
        Refresh();
        FocusPane(0);
    }

    /// <summary>In no workspace on its own computer and in none of its layout's panes.</summary>
    static bool IsLooseOnItsOwn(TerminalItemViewModel item, Machine owner) =>
        WorkspaceTreeViewModel.MembershipOf(item, owner.Store.Document) is null && !owner.Store.Document.Locate(item.Address).Any();

    /// <summary><paramref name="address"/> on <paramref name="owner"/> as a pane value of the shown computer, or null (a core never reached).</summary>
    string? LoosePane(Machine owner, string address) =>
        owner == _current ? address : owner.KnownCoreId is { } core ? PaneRef.Of(address, core, _current.KnownCoreId) : null;

    /// <summary>The lone terminal still shown, or null once it has gone or joined a workspace (the one before comes back).</summary>
    string? LooseShown()
    {
        if (_loose is null)
            return null;
        if (Resolve(_loose) is ({ } machine, var address) && machine.Terminals.Find(address) is { } item)
        {
            _loosePending = null;
            // Another computer's is loose while it is in no workspace there and in no pane here either.
            if (IsLooseOnItsOwn(item, machine) && (machine == _current || !_store.Document.Locate(_loose).Any()))
                return _loose;
        }
        else if (_loosePending == _loose)
        {
            return _loose; // started again a moment ago: the list has not got it yet
        }

        (_loose, _loosePending, _workspaceId) = (null, null, _workspaceId ?? _beforeLoose);
        _beforeLoose = null;
        return null;
    }

    /// <summary>A lone terminal's replacement, started again and not yet in the list.</summary>
    string? _loosePending;

    /// <summary>Opens a terminal from the sidebar (<see cref="LayoutPlanner.Place"/>), storing the layout change first.</summary>
    async Task OpenAsync(TerminalItemViewModel item, Func<bool>? stillCurrent = null)
    {
        // A terminal in no workspace and no pane, on any computer: on its own, and the workspace stays as it
        // is (owner, 2026-11-20). Another computer's in a pane here already shows there.
        if (IsLooseOnItsOwn(item, OwnerOf(item))
            && (OwnerOf(item) == _current || PaneRefOf(item) is not { } shownHere || !_store.Document.Locate(shownHere).Any()))
        {
            ShowLoose(item);
            return;
        }

        // A terminal on another computer (docs/design/16, phase D): already in a pane here, it is shown
        // there; in a workspace or pane of its own computer, that computer's workspace shows; otherwise
        // it opens here, beside this computer's terminals.
        var owner = OwnerOf(item);
        if (owner != _current)
        {
            var here = PaneRefOf(item);
            var own = owner.Store.Document;
            if (here is null || (!_store.Document.Locate(here).Any()
                    && (WorkspaceTreeViewModel.MembershipOf(item, own) is not null || own.Locate(item.Address).Any())))
                SetCurrent(owner);
        }

        var document = _store.Document;
        var pane = PaneRefOf(item)!;
        // Membership is a label on the terminal's own core, naming that core's workspace.
        var membership = owner == _current ? WorkspaceTreeViewModel.MembershipOf(item, document) : null;
        var placement = LayoutPlanner.Place(document, pane, membership, _workspaceId, _focusedPane, areaAspect: PaneAreaAspect,
            workspaceName: Tr.Workspaces_Default);
        if (placement.Change is { } change && !await _store.UpdateAsync(change))
            return;
        if (stillCurrent?.Invoke() == false)
            return;
        Show(placement.Workspace, placement.Tab, placement.Pane);
        await JoinIfLooseAsync(item, placement.Workspace);
    }

    /// <summary>A row's <i>Open as tab</i> (ADR-0020): the terminal joins the focused pane's tabs and shows.</summary>
    [RelayCommand]
    private async Task OpenAsTabAsync(TerminalItemViewModel item)
    {
        if (PaneRefOf(item) is not { } pane)
            return;
        var document = _store.Document;
        var membership = OwnerOf(item) == _current ? WorkspaceTreeViewModel.MembershipOf(item, document) : null;
        var placement = LayoutPlanner.PlaceAsTab(document, pane, membership, _workspaceId, _focusedPane);
        if (placement.Change is { } change && !await _store.UpdateAsync(change))
            return;
        Show(placement.Workspace, placement.Tab, placement.Pane);
        await JoinIfLooseAsync(item, placement.Workspace);
    }

    /// <summary>
    /// The pane area's width over its height, set by the view: a full split opens a terminal by splitting
    /// the focused pane along its longer side on screen (<see cref="LayoutPlanner.Place"/>).
    /// </summary>
    public double PaneAreaAspect { get; set; } = 16.0 / 9;

    /// <summary>
    /// A workspace's split holds only its own terminals (owner, 2026-11-17): a terminal in no workspace
    /// put into one's panes (opened from the sidebar, dropped on a pane) joins it, so the sidebar lists
    /// it where it is shown. Only this computer's: another core's label would name a workspace it lacks.
    /// </summary>
    async Task JoinIfLooseAsync(TerminalItemViewModel? item, string workspaceId)
    {
        if (item is null || OwnerOf(item) != _current || _store.Document.Find(workspaceId) is null
            || WorkspaceTreeViewModel.MembershipOf(item, _store.Document) is not null)
            return;
        await Report(ActionsOf(item).LabelAsync(item.Address, new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspaceId }));
    }

    /// <summary>Makes the visible state match the document: tree, tabs, panes. UI thread.</summary>
    void Refresh()
    {
        if (_closing)
            return;
        _refreshing = true;
        try
        {
            var document = _store.Document;
            RestoreOnce();
            var loose = LooseShown();
            IsLoose = loose is not null;
            var workspace = loose is not null ? null : document.Find(_workspaceId) ?? document.Workspaces.FirstOrDefault();
            // A workspace is one layout: its first stored tab (extra ones from older builds are ignored).
            // A lone terminal has a one-pane layout of its own, made here and never stored.
            var tab = loose is not null ? WorkspaceTab.Create(LooseTabId).WithPane(0, loose) : workspace?.Tabs.FirstOrDefault();
            if (_store.IsLoaded && loose is null)
                (_workspaceId, _tabId) = (workspace?.Id, tab?.Id);

            SyncTree(workspace?.Id);
            HasWorkspace = workspace is not null;
            HasTab = tab is not null;
            WorkspaceName = loose is not null ? Tr.Workspaces_None : workspace?.Name ?? "";
            SyncSlots(tab);

            var all = AllItems.ToList();
            var needYou = all.Count(i => i.State == TerminalDisplayState.NeedsYou);
            WindowTitle = needYou > 0 ? $"{_baseTitle} — {Count(needYou, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}" : _baseTitle;
            Agents.Sync(all);
            GetStarted.Seen(all.Select(i => (Fili.Peguwire.Pasture.FlockDocument.NewId(i.Terminal), !i.IsEnded,
                i.State is TerminalDisplayState.Working or TerminalDisplayState.NeedsYou or TerminalDisplayState.Done or TerminalDisplayState.Idle)));
            // The first state a sidebar row shows is the moment to say what it is; before that, the palette.
            if (all.Any(i => i.State is TerminalDisplayState.Working or TerminalDisplayState.NeedsYou or TerminalDisplayState.Done))
                Reached(Tips.States);
            else if (all.Count > 0)
                Reached(Tips.Palette);
            Pasture.Sync(Computers.All.Select(m => ((Connection.Machine?)m, m.Tree)), includeAgentsWithoutStatus: true);
            Valley.Sync(Computers.All.Where(m => Computers.DuplicateOf(m) is null), all, Pasture.Paddocks, DateTimeOffset.UtcNow);
            SyncTreeSelection();
            (Summary, NeedsYouText) = StatusSummary(all);
            (LiveCount, WorkingCount, NeedsYouCount) = StatusCounts(all);
            DoneCount = all.Count(i => !i.IsEnded && i.State == TerminalDisplayState.Done);
            HasNeedsYou = NeedsYouText.Length > 0;
            CheckAlerts(all);
            SaveView();
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>
    /// Several computers in the tree: a line above each but the first, and none above a computer's loose
    /// terminals (below them comes the next computer, so that line made them look like its own). One
    /// computer keeps the line between its workspaces and its loose terminals.
    /// </summary>
    internal static void MarkComputerLines(IReadOnlyList<ComputerNodeViewModel> nodes)
    {
        var several = nodes.Count > 1;
        for (var i = 0; i < nodes.Count; i++)
        {
            nodes[i].StartsAfterAnother = several && i > 0;
            if (several)
                WorkspaceTreeViewModel.MarkLoose(nodes[i].Machine.Tree.Loose, [], afterGroups: false);
        }
    }

    /// <summary>
    /// Each computer's names and groups from its own layout; the top level is its groups (one computer)
    /// or one node per computer (several).
    /// </summary>
    void SyncTree(string? currentWorkspace)
    {
        foreach (var machine in Computers.All)
        {
            var document = machine.Store.Document;
            foreach (var item in machine.Terminals.Items)
                item.SetDisplayName(document.Names.GetValueOrDefault(item.Address));
            machine.Tree.Sync(document, [.. ShownItems(machine)], machine == _current ? currentWorkspace : null);
        }

        // A phone or a one-computer run: no computer level. A window showing every computer always has
        // it (its + adds a computer, each node's + a workspace there), unless the person chose one list.
        ShowsComputerNodes = Computers.ShowsComputers && !IsOneList;
        if (!Computers.ShowsComputers && Computers.All.Count == 1)
        {
            TreeRoots.SyncTo([.. Computers.Primary.Tree.Nodes]);
            return;
        }

        var roots = new List<object>();
        var loose = new List<TerminalItemViewModel>();
        var away = new List<ComputerRowViewModel>();
        foreach (var machine in Computers.All)
        {
            if (!_nodes.TryGetValue(machine, out var node))
                _nodes[machine] = node = new ComputerNodeViewModel(machine, Computers);
            node.IsCurrent = machine == _current;
            // One list: every connected computer's workspaces side by side, each with its badge, then all
            // their loose terminals. One that is away leaves the list for the computers below the tree,
            // where its Reconnect is: never a computer's row among the workspaces.
            if (IsOneList)
            {
                if (machine.Connection.IsConnected)
                {
                    roots.AddRange(machine.Tree.Groups);
                    loose.AddRange(machine.Tree.Loose);
                }
                else
                {
                    away.Add(node.Row);
                }
            }
            else
            {
                roots.Add(node);
            }
        }

        if (IsOneList)
            WorkspaceTreeViewModel.MarkLoose(loose, loose, afterGroups: roots.Count > 0);
        MarkComputerLines(roots.OfType<ComputerNodeViewModel>().ToList());
        TreeRoots.SyncTo([.. roots, .. loose]);
        AwayComputers.SyncTo(away);
        HasAwayComputers = away.Count > 0;
    }

    /// <summary>
    /// In one list, the computers that are away (<see cref="SyncTree"/>): listed below the tree with their
    /// state and Reconnect, not among the workspaces. Empty with a node per computer.
    /// </summary>
    public ObservableCollection<ComputerRowViewModel> AwayComputers { get; } = [];

    [ObservableProperty] private bool _hasAwayComputers;

    /// <summary>The person chose one list of workspaces over a node per computer (Settings, docs/design/16).</summary>
    public bool IsOneList => Computers.ShowsComputers && _settings.Current.Sidebar == SidebarLooks.OneList;

    /// <summary>The sidebar's top level is the computers (its header says so, + adds one).</summary>
    [ObservableProperty] private bool _showsComputerNodes;

    /// <summary>
    /// Each computer's badge as the person set it in Settings (this computer's, or its connection's);
    /// their initials and own colour otherwise.
    /// </summary>
    void ApplyBadges()
    {
        var settings = _settings.Current;
        foreach (var machine in Computers.All)
        {
            if (machine.Key == Machine.LocalKey)
            {
                machine.SetBadge(settings.LocalBadge, settings.LocalAccent);
                // Its name as the person set it, in its status line.
                machine.Connection.RefreshText();
            }
            else if (settings.Connections.FirstOrDefault(c => Machine.ProfileKey(c.Name) == machine.Key) is { } profile)
                machine.SetBadge(profile.Badge, profile.Accent);
        }
    }

    void RestoreOnce()
    {
        if (!_store.IsLoaded || _supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core || _restoredCore == core)
            return;
        // Ids mean something only on their core: another core starts from its own last view.
        if (_restoredCore is not null)
            (_workspaceId, _tabId) = (null, null);
        _restoredCore = core;
        if (_workspaceId is null && _settings.Current.LastViewByCore.TryGetValue(core, out var last))
            (_workspaceId, _tabId) = (last.Workspace, last.Tab);
    }

    void SaveView()
    {
        // A lone terminal is a glance, not a place: the next start shows the workspace from before.
        if (_supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core || _restoredCore != core || _loose is not null)
            return;
        var view = new LastView(_workspaceId, _tabId);
        if (_settings.Current.LastViewByCore.GetValueOrDefault(core) != view)
            _settings.Update(s => s with { LastViewByCore = new(s.LastViewByCore) { [core] = view } });
    }

    /// <summary>A pane's tabs from its stack (ADR-0020): rebuilt when the stack changes, refreshed every time.</summary>
    void SyncTabs(PaneSlotViewModel slot, IReadOnlyList<string> stack, string? shown)
    {
        if (!slot.Tabs.Select(t => t.Ref).SequenceEqual(stack))
        {
            slot.Tabs.Clear();
            foreach (var reference in stack)
                slot.Tabs.Add(new PaneTabViewModel(slot, reference));
        }

        for (var n = 0; n < slot.Tabs.Count; n++)
        {
            var tab = slot.Tabs[n];
            var (machine, address) = Resolve(tab.Ref);
            tab.Item = machine is null || address is null ? null : machine.Terminals.Find(address);
            tab.Title = tab.Item?.Title ?? address ?? tab.Ref;
            tab.Address = tab.Item is null ? "" : address ?? "";
            tab.IsShown = tab.Ref == shown;
            tab.AccessibleName = Fmt(Tr.Pane_TabName, tab.Item?.AccessibleName ?? tab.Title, n + 1, slot.Tabs.Count);
        }

        slot.HasTabs = slot.Tabs.Count > 1;
    }

    void SyncSlots(WorkspaceTab? tab)
    {
        if (tab?.Id != _slotsTabId)
        {
            // Another tab: every pane of the old one detaches (ADR-0008: hidden tabs are not attached).
            foreach (var slot in Slots)
                Detach(slot);
            Slots.Clear();
            _slotsTabId = tab?.Id;
        }

        // The workspace's colours, under each terminal's own: a pane whose look changes attaches again (below).
        _slotsScheme = _store.Document.Find(_workspaceId)?.Scheme;

        var tree = tab?.Tree ?? SplitNode.Leaf(0);
        var count = tab is null ? 0 : tab.PaneCount;
        // A divider being dragged places the panes where it is held, not where the document has it: a
        // refresh in the middle of the drag (a terminal's status, its new size) would put them back.
        var rects = SplitGeometry.Rects(_heldRatio is { } held && tab is not null ? tab.WithRatio(held.Path, held.Ratio).Tree : tree);
        var readingOrder = tree.Leaves().ToList();
        var wanted = Enumerable.Range(0, count).Select(i => LayoutPlanner.PaneAt(tab!, i)).ToList();

        // A slot follows its terminal (panes removed before it move it down an index); the rest keep
        // their index if they can. Only slots whose terminal changed detach and attach.
        var free = Slots.ToList();
        var assigned = new PaneSlotViewModel?[count];
        for (var i = 0; i < count; i++)
        {
            if (wanted[i] is { } pane && free.FirstOrDefault(s => s.Ref == pane) is { } same)
            {
                assigned[i] = same;
                free.Remove(same);
            }
        }

        for (var i = 0; i < count; i++)
        {
            if (assigned[i] is not null)
                continue;
            // A pane that switched tabs keeps its slot (its index), so the view stays where it is.
            var reuse = free.FirstOrDefault(s => s.Index == i && s.IsEmpty) ?? free.FirstOrDefault(s => s.Index == i && s.Tabs.Count > 1)
                ?? free.FirstOrDefault(s => s.IsEmpty) ?? free.FirstOrDefault();
            if (reuse is not null)
                free.Remove(reuse);
            assigned[i] = reuse ?? new PaneSlotViewModel(i);
        }

        foreach (var gone in free)
        {
            Detach(gone);
            Slots.Remove(gone);
        }

        _focusedPane = Math.Clamp(_focusedPane, 0, Math.Max(0, count - 1));
        for (var i = 0; i < count; i++)
        {
            var slot = assigned[i]!;
            slot.Index = i;
            slot.Rect = rects.GetValueOrDefault(i, new UnitRect(0, 0, 1, 1));
            if (!Slots.Contains(slot))
                Slots.Add(slot);
            var pane = wanted[i];
            // The pane's terminal and its computer: another computer's attaches through that computer's
            // connection and waits for it while it is away; one this window lacks stays unattached.
            var (machine, address) = pane is null ? (null, null) : Resolve(pane);
            // Its own colours over its workspace's, its own font size over Settings': set when it attaches,
            // so a change attaches it again (the program runs on).
            var own = machine is null || address is null ? null : machine.Store.Document.Looks?.GetValueOrDefault(address);
            var look = (own?.Scheme ?? _slotsScheme, own?.FontSize);
            if (slot.Ref != pane || slot.Computer != machine || slot.Look != look)
            {
                Detach(slot);
                (slot.Ref, slot.Computer, slot.Look) = (pane, machine, look);
                if (machine is not null && address is not null)
                    slot.Pane = Attach(machine, address, look, wantsFocus: i == _focusedPane);
            }

            slot.Item = machine is null || address is null ? null : machine.Terminals.Find(address);
            slot.Away = machine is not null && machine != Computers.Primary ? machine : null;
            slot.Note = pane is not null && machine is null ? Fmt(Tr.Pane_UnknownComputer, address!) : "";
            slot.Title = slot.Item is { } item ? $"{item.Title} · {item.Address}" : address ?? Tr.Pane_Empty;
            // One pane at a time shows no pane header and no focus accent: the switcher says which.
            slot.OnePane = OnePane;
            slot.IsSplit = count > 1 && !OnePane;
            slot.IsFocused = i == _focusedPane;
            // Numbered as read on screen (left to right, top to bottom), not by index: indices follow creation.
            // Another computer's terminal says which computer.
            slot.AccessibleName = (slot.Item is { } it ? Fmt(Tr.Pane_TerminalName, it.Title, it.Address) : slot.Note.Length > 0 ? slot.Note : Tr.Pane_Empty)
                + (machine is not null && machine != _current ? $", {machine.Name}" : "")
                + (count > 1 ? Fmt(Tr.Pane_Position, readingOrder.IndexOf(i) + 1, count) : "");
            slot.Pane?.SetAccessibleName(slot.AccessibleName);
            SyncTabs(slot, tab!.StackAt(i), pane);
        }

        NotifyPaneSwitcher();
        var dividers = count > 1 ? SplitGeometry.Dividers(tree) : [];
        if (!dividers.SequenceEqual(Dividers.Select(d => d.Divider)))
        {
            Dividers.Clear();
            foreach (var d in dividers)
                Dividers.Add(new DividerViewModel(d));
        }
    }

    TerminalPaneViewModel Attach(Machine machine, string address, (string? Scheme, double? FontSize) look, bool wantsFocus)
    {
        var view = _views();
        view.ColorScheme = look.Scheme;
        view.FontSize = look.FontSize;
        view.ConfirmPaste = (lines, characters) => ConfirmPaste?.Invoke(address, lines, characters) ?? Task.FromResult(false);
        var supervisor = machine.Supervisor;
        var session = new TerminalSession(address, view, ct => supervisor.WaitForConnectionAsync(ct), _loggers.CreateLogger<TerminalSession>());
        var pane = new TerminalPaneViewModel(session, view, _ui);
        if (wantsFocus)
            pane.RequestFocus();
        pane.Start();
        return pane;
    }

    /// <summary>Detaches the slot's terminal; it keeps running.</summary>
    void Detach(PaneSlotViewModel slot)
    {
        // Forgotten with the pane, so the next sync attaches again whatever the pane holds.
        (slot.Ref, slot.Computer) = (null, null);
        if (slot.Pane is not { } pane)
            return;
        slot.Pane = null;
        _detaching.RemoveAll(t => t.IsCompleted);
        _detaching.Add(pane.DisposeAsync().AsTask());
    }

    /// <summary>The person clicked or tabbed into a pane.</summary>
    public void FocusPane(int index)
    {
        _focusedPane = index;
        foreach (var slot in Slots)
            slot.IsFocused = slot.Index == index;
        NotifyPaneSwitcher();
        SyncTreeSelection();
        NoteOpened();
        if (Slots.FirstOrDefault(s => s.Index == index)?.Pane is { } pane)
            pane.RequestFocus();
    }

    /// <summary>
    /// The sidebar highlights the focused pane's terminal, however it got there (tree, agents section,
    /// palette, a click in a pane). Guarded like a refresh: following focus never opens anything.
    /// </summary>
    void SyncTreeSelection()
    {
        var wasRefreshing = _refreshing;
        _refreshing = true;
        try
        {
            SelectedNode = FocusedTerminal;
        }
        finally
        {
            _refreshing = wasRefreshing;
        }

        // A new terminal starts on the focused terminal's computer, which may be away.
        NewTerminalCommand.NotifyCanExecuteChanged();
        // The Pasture's shepherd stands by the sheep you are working with (design 23 G15).
        Pasture.Watch(FocusedTerminal, _inFront);
    }

    /// <summary>Gives keyboard focus back to the focused pane (after a button outside the panes took it).</summary>
    public void RefocusPane() => FocusPane(_focusedPane);

    /// <summary>Marks a pane focused without moving keyboard focus (it is already there).</summary>
    public void PaneGotFocus(PaneSlotViewModel slot)
    {
        _focusedPane = slot.Index;
        foreach (var s in Slots)
            s.IsFocused = ReferenceEquals(s, slot);
        NotifyPaneSwitcher();
        SyncTreeSelection();
        NoteOpened();
    }

    // ---- Workspaces -------------------------------------------------------------------------

    [RelayCommand]
    private async Task NewWorkspaceAsync()
    {
        var (w, t) = (WorkspaceDocument.NewId("w-"), WorkspaceDocument.NewId("t-"));
        if (await _store.UpdateAsync(d => d.AddWorkspace(w, LayoutPlanner.NextWorkspaceName(d, Tr.Workspaces_Default), t)))
            Show(w, t, 0);
    }

    /// <summary>Renames a workspace.</summary>
    public async Task RenameWorkspaceAsync(string id, string name)
    {
        name = name.Trim();
        if (name.Length > 0)
            await _store.UpdateAsync(d => d.WithWorkspace(id, w => w with { Name = name }));
    }

    /// <summary>
    /// Sets a workspace's terminal colours (null: the default). Stored in the core's document, so other
    /// viewers follow; its shown panes reattach to take them. Programs are not touched.
    /// </summary>
    public Task SetSchemeAsync(string id, string? scheme) =>
        _store.UpdateAsync(d => d.WithWorkspace(id, w => w with { Scheme = scheme == TerminalSchemes.Default ? null : scheme }));

    /// <summary>A workspace's terminal colours, by name (the default when it sets none).</summary>
    public string SchemeOf(string id) => _store.Document.Find(id)?.Scheme ?? TerminalSchemes.Default;

    /// <summary>The font sizes a terminal's menu offers.</summary>
    public static IReadOnlyList<double> FontSizes { get; } = [9, 10, 11, 12, 13, 14, 16, 18, 20];

    /// <summary>A terminal's own look (null: as its workspace and Settings), from its own computer's layout.</summary>
    public TerminalLook? LookOf(TerminalItemViewModel item) => StoreOf(item).Document.Looks?.GetValueOrDefault(item.Address);

    /// <summary>
    /// Sets a terminal's own colours (null: its workspace's), in its own computer's layout, so other
    /// viewers follow; where it is shown it attaches again to take them. Its program is not touched.
    /// </summary>
    public Task SetTerminalSchemeAsync(TerminalItemViewModel item, string? scheme) =>
        StoreOf(item).UpdateAsync(d => d.WithLook(item.Address, l => l with { Scheme = scheme }));

    /// <summary>Sets a terminal's own font size (null: the one in Settings), as <see cref="SetTerminalSchemeAsync"/>.</summary>
    public Task SetTerminalFontSizeAsync(TerminalItemViewModel item, double? size) =>
        StoreOf(item).UpdateAsync(d => d.WithLook(item.Address, l => l with { FontSize = size }));

    /// <summary>Removes a workspace from the layout: its panes detach, its terminals show as unassigned. Nothing ends.</summary>
    public Task RemoveWorkspaceAsync(string id) => _store.UpdateAsync(d => d.RemoveWorkspace(id));

    /// <summary>
    /// Puts a terminal in a workspace (null: none) with label <c>peguwire.workspace</c>, which other clients
    /// see and may ignore. Labels never touch the program.
    /// </summary>
    public async Task MoveToWorkspaceAsync(TerminalItemViewModel item, string? workspaceId)
    {
        if (await ActionsOf(item).LabelAsync(item.Address, new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspaceId ?? "" }) is { } error)
        {
            ShowError(error);
            return;
        }

        // A workspace's split holds only its own terminals: leaving one empties its pane there (it
        // detaches; the program runs on). A workspace it joins does not open it in a pane by itself.
        var store = StoreOf(item);
        IEnumerable<(Workspace Workspace, WorkspaceTab Tab, int Pane)> Left(WorkspaceDocument d) => d.Locate(item.Address).Where(l => l.Workspace.Id != workspaceId);
        if (Left(store.Document).Any())
            await store.UpdateAsync(d => Left(d).Aggregate(d, (doc, l) => doc.WithTab(l.Workspace.Id, l.Tab.Id, x => x.Without(item.Address))));
    }

    /// <summary>
    /// Where a terminal (a pane value) dropped on the sidebar would go: on a workspace, or on a terminal in
    /// it, that workspace's id; on a terminal in no workspace, or where there is no row (<paramref name="row"/>
    /// null), "" for none. Null when the drop would change nothing or crosses computers (membership is
    /// each core's own label).
    /// </summary>
    public string? SidebarDropTarget(string pane, object? row)
    {
        if (ItemOf(pane) is not { } item)
            return null;
        var workspaces = StoreOf(item).Document.Workspaces;
        string? Existing(string? id) => id is not null && workspaces.Any(w => w.Id == id) ? id : "";
        var target = row switch
        {
            null => "",
            WorkspaceGroupViewModel group when workspaces.Any(w => w.Id == group.WorkspaceId) => group.WorkspaceId,
            TerminalItemViewModel other when OwnerOf(other) == OwnerOf(item) =>
                Existing(other.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel)),
            _ => null,
        };
        return target is null || target == Existing(item.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel)) ? null : target;
    }

    /// <summary>
    /// A terminal dropped on the sidebar: into the workspace it was dropped on, or out of its workspace
    /// (<see cref="SidebarDropTarget"/>), as the menu's <i>Move to</i> and <i>Remove from workspace</i> do.
    /// </summary>
    public Task DropOnSidebarAsync(string pane, object? row) =>
        SidebarDropTarget(pane, row) is { } target && ItemOf(pane) is { } item
            ? MoveToWorkspaceAsync(item, target.Length == 0 ? null : target)
            : Task.CompletedTask;

    async Task Report(Task<string?> action)
    {
        if (await action is { } error)
            ShowError(error);
    }

    // ---- Terminal actions (P8, P13) ---------------------------------------------------------

    /// <summary>Sets <c>herdr.seen</c> to the terminal's turn (P8). Explicit, or after focus held for a second.</summary>
    public Task MarkReadAsync(TerminalItemViewModel item) =>
        item.IsUnread ? Report(ActionsOf(item).LabelAsync(item.Address, TerminalLabels.Seen(item.Terminal))) : Task.CompletedTask;

    /// <summary>Pins or unpins (<c>herdr.pinned</c>, shared with other Herdr clients).</summary>
    public Task TogglePinAsync(TerminalItemViewModel item) => Report(ActionsOf(item).LabelAsync(item.Address, TerminalLabels.Pinned(!item.IsPinned)));

    /// <summary>
    /// Ends the program; with <paramref name="remove"/>, its record too, once the core has it finished (the
    /// core removes only a finished terminal). Only from the confirmation dialog (P13, ADR-0009), whose
    /// one answer covers both.
    /// </summary>
    public async Task EndConfirmedAsync(TerminalItemViewModel item, bool remove = false)
    {
        if (await ActionsOf(item).EndAsync(item.Address) is { } error)
        {
            ShowError(error);
            return;
        }

        if (!remove)
            return;
        if (!await EndedAsync(item, EndWait))
        {
            ShowError(Fmt(Tr.Notice_EndedNotRemoved, item.Title));
            return;
        }

        await RemoveConfirmedAsync(item);
    }

    /// <summary>How long <i>End and remove</i> waits for the core to report the program finished.</summary>
    internal TimeSpan EndWait { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>True once <paramref name="item"/> shows ended (the mirror's finished event), false after <paramref name="within"/>.</summary>
    static async Task<bool> EndedAsync(TerminalItemViewModel item, TimeSpan within)
    {
        if (item.IsEnded)
            return true;
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (item.IsEnded)
                ended.TrySetResult();
        }

        item.PropertyChanged += Changed;
        try
        {
            await Task.WhenAny(ended.Task, Task.Delay(within));
            return item.IsEnded;
        }
        finally
        {
            item.PropertyChanged -= Changed;
        }
    }

    /// <summary>
    /// Terminals that left <paramref name="machine"/>'s list without Peguwire removing them (<see cref="RemovalWatch"/>):
    /// each is logged; two or more in one burst are said too, as the person may think their own click did it.
    /// </summary>
    internal void SayGone(Machine machine, IReadOnlyList<Terminal> gone, DateTimeOffset now)
    {
        var (unasked, burst) = machine.Removals.Seen(gone, now);
        foreach (var t in unasked)
            _logger.LogWarning("{Computer} {Terminal} was removed, not by Peguwire (it was {State}, {Reason})", machine.Key, t.Address, t.State, t.Reason ?? "-");
        if (burst is null)
            return;
        _logger.LogWarning("{Computer} lost {Count} terminals in one burst, not by Peguwire", machine.Key, burst.Count);
        var addresses = burst.OrderBy(TerminalDisplayRules.Number).ThenBy(a => a, StringComparer.Ordinal);
        ShowNotice(Fmt(Tr.Notice_RemovedNotByUs, burst.Count, machine.Name, string.Join(", ", addresses)), TimeSpan.FromSeconds(20));
    }

    /// <summary>Removes <paramref name="address"/>'s record on <paramref name="owner"/>, telling its <see cref="RemovalWatch"/> first.</summary>
    static Task<string?> RemoveOnAsync(Machine owner, string address, ITerminalActions? actions = null)
    {
        owner.Removals.Requested(address, DateTimeOffset.UtcNow);
        return (actions ?? owner.Actions).RemoveAsync(address);
    }

    /// <summary>Removes a finished terminal's record and empties the panes that showed it. Only from the confirmation dialog.</summary>
    public async Task RemoveConfirmedAsync(TerminalItemViewModel item)
    {
        if (await RemoveOnAsync(OwnerOf(item), item.Address, ActionsOf(item)) is { } error)
        {
            ShowError(error);
            return;
        }

        var owner = OwnerOf(item);
        await owner.Store.UpdateAsync(d => d.ForgetTerminal(item.Address));
        // Panes of other computers' layouts that showed it, as another core's terminal (phase D).
        if (owner.KnownCoreId is not { } core)
            return;
        foreach (var other in Computers.All.Where(m => m != owner))
        {
            var pane = PaneRef.Of(item.Address, core, other.KnownCoreId);
            if (pane != item.Address && other.Store.Document.Locate(pane).Any())
                await other.Store.UpdateAsync(d => d.ForgetTerminal(pane));
        }
    }

    /// <summary>
    /// Starts a finished terminal again (after a reboot, say): Herdr Core cannot revive one, so a new terminal
    /// runs its command in its folder, with its name, labels (its workspace among them) and keep, and takes
    /// its place in every layout that showed it. When an agent reported in it, the command it ran is typed
    /// into the new shell (<see cref="RememberPrograms"/>). Once the new one runs, the ended one's record is removed:
    /// the press is the person's explicit action (ADR-0009), and nothing ends, as its program had finished.
    /// A start that fails leaves it listed. An agent whose session was never recorded is not started again
    /// at all (<see cref="NotResumable(TerminalItemViewModel)"/>): it would begin a new one.
    /// </summary>
    public async Task StartAgainAsync(TerminalItemViewModel item)
    {
        if (await StartAgainCoreAsync(item) is { } error)
            ShowError(error);
    }

    /// <summary>Starts every ended terminal of a workspace again, as <see cref="StartAgainAsync"/>; the first failure is shown.</summary>
    public async Task StartAllAgainAsync(WorkspaceGroupViewModel group)
    {
        string? first = null;
        foreach (var item in group.Terminals.Where(t => t.IsEnded).ToList())
            first ??= await StartAgainCoreAsync(item);
        if (first is not null)
            ShowError(first);
    }

    [RelayCommand]
    private Task StartAgain(TerminalItemViewModel? item) => item is null ? Task.CompletedTask : StartAgainAsync(item);

    /// <summary>
    /// Why *Start again* cannot bring back <paramref name="item"/>'s agent, for its menu item's tooltip and the
    /// message a press shows; null when it can start it (design 32 §6).
    /// </summary>
    public string? NotResumable(TerminalItemViewModel item) =>
        ResumesNothing(item.Terminal, OwnerOf(item).Store.Document.Programs?.GetValueOrDefault(item.Address))
            ? Fmt(Tr.Notice_NotResumable, item.Title) : null;

    /// <summary>
    /// True when an agent ran in <paramref name="terminal"/> but no session it can resume was recorded: it
    /// reported (OSC 7501) with nothing recorded, or what was recorded names no session
    /// (<see cref="AgentSessions.ResumedIn"/>; an agent with no resume of its own names none). Only an agent
    /// that reported has a command recorded (<see cref="RememberPrograms"/>). Started again it would begin a
    /// new session, never the one that ended; and <c>--continue</c> opens the wrong one when two share a
    /// folder (owner, 2026-12-11). A program no agent reported in starts again as it was.
    /// </summary>
    internal static bool ResumesNothing(Terminal terminal, TerminalProgram? program) =>
        program is { Argv.Count: > 0 } ? AgentSessions.ResumedIn(program.Argv) is null : terminal.Reported;

    /// <summary>
    /// What *Start fresh* would type and run for <paramref name="item"/> (<see cref="StartFresh.PlanFor"/>),
    /// for the confirmation to show; null when what runs there is not known.
    /// </summary>
    public StartFresh.Plan? PlanStartFresh(TerminalItemViewModel item, DateTimeOffset now) =>
        StartFresh.PlanFor(item.Terminal, OwnerOf(item).Store.Document.Programs?.GetValueOrDefault(item.Address), now);

    /// <summary>
    /// *Start fresh with handoff* (docs/design/22 D19), only after the person confirmed <paramref name="plan"/> (<see cref="MainView"/>):
    /// the agent writes its handoff, then the same agent starts fresh in a new terminal and reads it
    /// (<see cref="StartFresh"/>). The new terminal takes the old one's place wherever it was shown, unless
    /// starting it failed. Only once the fresh agent is <see cref="StartFresh.Outcome.Ready"/> is the old one
    /// ended (owner, 2026-12-04): the confirmation says so, which makes it the person's explicit action
    /// (ADR-0009); it stays listed, ended, for them to remove. Anything short of ready leaves it running.
    /// </summary>
    public async Task StartFreshConfirmedAsync(TerminalItemViewModel item, StartFresh.Plan plan)
    {
        if (!StartFresh.Offered(item))
            return;
        var owner = OwnerOf(item);
        var outcome = await StartFresh.RunAsync(owner.Actions, item.Terminal, item.Title, plan, text => ShowNotice(text));
        // Its handoff arrived and the fresh agent started: the *Start fresh* advice was acted on (design 28).
        if (outcome.Started is not null)
            AdviceActed(item, Sessions.AdviceEvents.StartedFresh);
        if (outcome is { Started: { } started, Failed: false })
            await TakePlaceAsync(owner, item.Address, started);
        if (outcome is { Started: { } fresh, Ready: true })
        {
            if (await owner.Actions.EndAsync(item.Address) is null)
                ShowNotice(Fmt(Tr.Handoff_Replaced, fresh, item.Title));
            else
                ShowError(Fmt(Tr.Handoff_NotEnded, fresh, item.Title));
            return;
        }
        if (outcome.Failed)
            ShowError(outcome.Message);
        else
            ShowNotice(outcome.Message);
    }

    // ---- What agents ran, for Start again ------------------------------------------------------

    /// <summary>Each terminal's last report seen, so only a fresh one records what runs.</summary>
    readonly Dictionary<(Machine, string), TerminalStatus?> _lastReport = [];

    /// <summary>The conversation each terminal's Claude was last seen in, by when that Claude started.</summary>
    readonly Dictionary<(Machine, string), (DateTimeOffset Started, string Id)> _claudeSeen = [];

    /// <summary>When each terminal of this computer was last looked at for what runs in it.</summary>
    readonly Dictionary<(Machine, string), DateTimeOffset> _lastLook = [];

    /// <summary>How often an agent with no fresh report is looked at again (this computer's terminals only).</summary>
    internal TimeSpan RecheckEvery { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Writes under way, so a burst of reports writes once.</summary>
    readonly HashSet<(Machine, string)> _programWrites = [];

    /// <summary>
    /// Notes what each reporting agent runs, in its computer's layout (<see cref="WorkspaceDocument.Programs"/>),
    /// for <i>Start again</i>: at a fresh report (OSC 7501), the foreground command when it is the app that
    /// reported. Only at a fresh report: an agent that quit leaves its last one behind, and the shell's next
    /// command must not be taken for it. On this computer, where the processes under the shell are read,
    /// also every <see cref="RecheckEvery"/> at a sync, when the agent is found running there. Written only
    /// when it changed.
    /// </summary>
    void RememberPrograms(Machine machine)
    {
        foreach (var item in machine.Terminals.Items)
        {
            var key = (machine, item.Address);
            var report = item.Terminal.Status;
            // A Claude's own hooks say which conversation it is in (AgentReport.Session, design 22 D22): a new
            // one (a new Claude, /clear) is news even when its state did not change.
            var reported = ReportedConversation(item.Agent);
            var fresh = report is not null && (!_lastReport.TryGetValue(key, out var last) || last != report
                || (reported is not null && reported != _lastSession.GetValueOrDefault(key)));
            _lastReport[key] = report;
            _lastSession[key] = reported;
            // Only this computer's own core runs its terminals here: a process number elsewhere means nothing.
            var onDevice = machine.Key == Machine.LocalKey && _access.OnComputer && !item.Address.Contains('/');
            // Here the processes say what runs, so an agent that reports nothing new (a Claude sitting idle)
            // is looked at again now and then: what it runs, or its conversation, may be known only now.
            var now = DateTimeOffset.UtcNow;
            var recheck = !fresh && onDevice && report is not null
                && (!_lastLook.TryGetValue(key, out var looked) || now - looked >= RecheckEvery);
            if (!(fresh || recheck) || machine.Store.IsReadOnly)
                continue;
            if (onDevice)
                _lastLook[key] = now;
            if (AgentProgram(item.Terminal, onDevice ? _processes : null, out var agentStarted) is not { } program
                // Looked at again, only an agent seen running counts, never the reporting app's name alone.
                || (recheck && agentStarted is null))
                continue;
            var known = machine.Store.Document.Programs?.GetValueOrDefault(item.Address);
            // Read here from the processes first (Claude); else the session the agent itself reported, which is
            // all another computer's agent has. Only when the program recorded runs that agent (AgentSessions).
            // A command line that names a session itself (started with --resume, then /clear) gives way to the
            // reported one, unless the processes said it (agentStarted: read here, as fresh as a report).
            if ((AgentSessions.ResumedIn(program.Argv) is not { } named || named != reported && agentStarted is null)
                && reported is not null
                && AgentSessions.Of(program.Argv)?.Agent == item.Agent!.Agent
                && AgentSessions.Resuming(program.Argv, reported) is { } resuming)
                program = program with { Argv = resuming };
            var seen = AgentSessions.ResumedIn(program.Argv);
            if (seen is not null && agentStarted is { } started)
                _claudeSeen[key] = (started, seen);
            // An agent whose session was not seen this time keeps the one seen before, but only the same
            // agent: one started since (a new session) must not inherit the last one's. Read here, that is
            // the same process; from a core's report alone, the same program.
            if (seen is null && known is not null && AgentSessions.ResumedIn(known.Argv) is { } before
                && ProgramName(known.Argv[0]) == ProgramName(program.Argv[0])
                && (agentStarted is null || _claudeSeen.GetValueOrDefault(key) == (agentStarted.Value, before))
                && AgentSessions.Resuming(program.Argv, before) is { } kept)
                program = program with { Argv = kept };
            if (known is not null && known.Argv.SequenceEqual(program.Argv) && known.Cwd == program.Cwd)
                continue;
            if (_programWrites.Add(key))
                _ = WriteProgramAsync(machine, item.Address, program);
        }
    }

    /// <summary>Each terminal's Claude conversation last reported, so a new one records what runs again.</summary>
    readonly Dictionary<(Machine, string), string?> _lastSession = [];

    /// <summary>
    /// The session an agent reported it is in, when its resume takes that id (<see cref="SessionIds"/>):
    /// Claude, Copilot, Gemini and Codex by GUID, OpenCode by its <c>ses_</c> id, each resume seen live
    /// (design 32 §5). Null otherwise.
    /// </summary>
    internal static string? ReportedConversation(AgentReport? agent) =>
        agent is { Agent: { } name, Session: { } id } && SessionIds.Resumable(name, id)
        // Gemini saves a session only once a model call has answered: before that its id resumes nothing
        // (Invalid session identifier, exit 42; seen live 2026-12-12). An answer leaves its model on the label.
        && (name != "gemini" || agent.Model is not null || agent.ContextUsed is > 0) ? id : null;

    async Task WriteProgramAsync(Machine machine, string address, TerminalProgram program)
    {
        try
        {
            await machine.Store.UpdateAsync(d => d.WithProgram(address, program));
        }
        finally
        {
            _programWrites.Remove((machine, address));
        }
    }

    /// <summary>
    /// The foreground command of a live terminal when it is the agent that reported: its name, or for a
    /// script run by an interpreter (<c>node …/claude-code/cli.js</c>) its arguments, name the reporting
    /// app (letters and digits compared, so <c>claude.exe</c> is <c>claude</c> and <c>claude-code</c> holds it).
    /// When the core names only the shell (Windows), the agent under it on this computer
    /// (<paramref name="local"/>), else the app's name. Null for anything else.
    /// </summary>
    internal static TerminalProgram? AgentProgram(Terminal terminal, ILocalProcesses? local = null) => AgentProgram(terminal, local, out _);

    /// <inheritdoc cref="AgentProgram(Terminal, ILocalProcesses?)"/>
    /// <param name="agentStarted">When the agent found on this computer started (which Claude this is); null when not read here.</param>
    internal static TerminalProgram? AgentProgram(Terminal terminal, ILocalProcesses? local, out DateTimeOffset? agentStarted) =>
        AgentProgram(terminal, local, out agentStarted, out _);

    /// <summary>
    /// Whether the agent that reported is seen running as a process in <paramref name="terminal"/>: the core's
    /// foreground, or on this computer a program under the shell (<paramref name="local"/>). The reporting app's
    /// name alone is not: any program can report (design 29, an answer's check at confirmation).
    /// </summary>
    internal static bool AgentProcessRuns(Terminal terminal, ILocalProcesses? local) =>
        AgentProgram(terminal, local, out _, out var seen) is not null && seen;

    static TerminalProgram? AgentProgram(Terminal terminal, ILocalProcesses? local, out DateTimeOffset? agentStarted, out bool seen)
    {
        agentStarted = null;
        seen = true;
        // A name shorter than three letters only as a known agent's own (Pi's pi), and then matched whole:
        // inside other names it would be found everywhere (api, pip).
        if (!terminal.IsLive || terminal.Status?.App is not { } app || Plain(app) is not { } named
            || named.Length < 3 && AgentSessions.ForAgent(named) is null)
            return null;
        // The terminal's own program is the agent (hc run -- codex …): the command it was started with, not
        // the process under it, which npm's codex makes a vendored binary whose path every update changes
        // (seen live, 2026-12-12). Only when the core names it (Linux); on Windows it is the shell. Also when
        // it is that very process: Kimi renames itself kimi-code, and Qwen is node …/bin/qwen in a thread
        // called MainThread, neither of them a command; and when the core names no foreground at all, as
        // for Cursor's, whose process it may not read (seen live, 2026-12-12): then in the terminal's folder.
        if (terminal.Argv.Count > 0
            && (ByName(ProgramName(terminal.Argv[0]), terminal.Argv) || AgentSessions.Of(terminal.Argv) is not null && ByScript(terminal.Argv)))
            return Program(terminal.Argv, terminal.Foreground?.Cwd ?? terminal.Cwd);
        if (terminal.Foreground is not { Argv.Count: > 0 } foreground)
            return null;
        if (foreground.Pid != terminal.Pid)
            return ByName(foreground.Name, foreground.Argv) || ByScript(foreground.Argv) ? Program(foreground.Argv, foreground.Cwd) : null;
        // The terminal's own program is the agent (hc run -- claude …): its own command line, never the
        // reporting app's name (Claude's is claude-code, which is no command; seen live 2026-11-30).
        if (ByName(foreground.Name, foreground.Argv) || ByScript(foreground.Argv))
            return Program(foreground.Argv, foreground.Cwd);

        // On Windows the core reports the shell as the foreground whatever runs in it (no process groups;
        // seen with Herdr Core 0.1.21), and the shell's folder as of its last prompt. On this computer the
        // programs under the shell say what runs and where (cd path; claude): the agent by name first,
        // then by a script it runs. A Claude is recorded resuming the conversation it is in, which
        // claude --resume picked from its list does not say (ClaudeSessions).
        var under = terminal.Pid is { } shellPid ? local?.Under(shellPid, foreground.Name) ?? [] : [];
        if ((under.FirstOrDefault(p => ByName(p.Name, p.Argv)) ?? under.FirstOrDefault(p => ByScript(p.Argv))) is { } agent)
        {
            agentStarted = agent.Started;
            // The file a Claude keeps about itself says, idle or not; else the newest program it started.
            var id = named.Contains("claude") ? local!.ClaudeConversation(agent) ?? ClaudeSessions.Of(under, agent) : null;
            return Program(id is not null ? AgentSessions.Resuming(agent.Argv, id) ?? agent.Argv : agent.Argv, agent.Cwd);
        }
        // Elsewhere, the reporting app's own name is the command, in the shell's folder at its last
        // prompt. Only a name that is a command.
        seen = false;
        return app.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.') ? Program([app], foreground.Cwd) : null;

        bool ByName(string name, IReadOnlyList<string> argv)
        {
            var plain = Plain(ProgramName(name.Length > 0 ? name : argv.FirstOrDefault() ?? ""));
            return plain == named || plain.Length >= 3 && named.Length >= 3 && (plain.Contains(named) || named.Contains(plain))
                // A program its row names, whatever the agent calls itself (agy reports as antigravity).
                || AgentSessions.ForAgent(named) is { } row && row.Programs.Any(p => Plain(p) == plain);
        }

        // A script run by an interpreter (node …/claude-code/cli.js) names the app in its arguments.
        bool ByScript(IReadOnlyList<string> argv) => named.Length >= 3 && argv.Skip(1).Any(a => Plain(a).Contains(named));

        static TerminalProgram? Program(IReadOnlyList<string> argv, string? cwd) =>
            argv.Count > 0 ? new TerminalProgram { Argv = argv, Cwd = cwd is { Length: > 0 } ? cwd : null } : null;

        static string Plain(string s) => new([.. s.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
    }

    /// <summary>
    /// A program's name from its path, without folder or extension, whichever computer the path is from:
    /// <c>\</c> and <c>/</c> both end a folder (Path splits only on this computer's, so on Linux a Windows
    /// core's <c>C:\x\pwsh.exe</c> was all one name).
    /// </summary>
    /// <summary>
    /// True when the agent recorded for <paramref name="terminal"/> is that terminal's own program (<c>hc run
    /// codex</c>; a Linux core names the agent itself) rather than a command typed into its shell. Starting
    /// it again then runs it directly and types nothing: typed, the agent would get its own name as a message.
    /// The same agent counts too (<see cref="AgentSessions.Of"/>): the core names <c>gemini</c>, its process is
    /// <c>node …/bin/gemini</c>.
    /// </summary>
    internal static bool RunsItself(Terminal terminal, TerminalProgram? program) =>
        program is { Argv.Count: > 0 } && terminal.Argv.Count > 0
        && (string.Equals(ProgramName(terminal.Argv[0]), ProgramName(program.Argv[0]), StringComparison.OrdinalIgnoreCase)
            || AgentSessions.Of(terminal.Argv) is { } agent && agent == AgentSessions.Of(program.Argv));

    internal static string ProgramName(string path)
    {
        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.LastIndexOf('.') is > 0 and var dot ? name[..dot] : name;
    }

    /// <summary>
    /// <paramref name="argv"/> as a line to type into <paramref name="shell"/> (the terminal's own program):
    /// PowerShell, cmd or a POSIX shell, each quoting its own way; a word with nothing special stays bare.
    /// Null when an argument cannot be typed there as plain text (design 22d step 4): a control character
    /// anywhere (it would end the line early), and for cmd a <c>"</c> (it ends the quotes, so <c>&amp; …</c>
    /// after it runs) or <c>%</c>/<c>!</c> (expanded even inside quotes). Its arguments may come from the
    /// shared layout document, which any client of the core can write: refused, never escaped by guess.
    /// </summary>
    internal static string? CommandLine(IReadOnlyList<string> argv, string? shell)
    {
        if (argv.Count == 0 || argv.Any(a => a.Any(char.IsControl)))
            return null;
        var kind = ProgramName(shell ?? "").ToLowerInvariant();
        if (kind is "pwsh" or "powershell")
        {
            static bool Bare(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./\\:=+".Contains(c));
            // PowerShell takes the typographic quotes ‘ ’ ‚ ‛ as single quotes too: each is doubled like '.
            static string Quoted(string a) => "'" + string.Concat(a.Select(c => c is '\'' or '‘' or '’' or '‚' or '‛' ? $"{c}{c}" : $"{c}")) + "'";
            var line = string.Join(' ', argv.Select(a => Bare(a) ? a : Quoted(a)));
            return Bare(argv[0]) ? line : "& " + line; // a quoted program is a string to PowerShell until called with &
        }

        if (kind is "cmd")
        {
            if (argv.Any(a => a.IndexOfAny(['"', '%', '!']) >= 0))
                return null;
            static bool Bare(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./\\:=+".Contains(c));
            // Inside quotes cmd takes & | < > ^ ( ) as text; the program then reads backslashes before the
            // closing quote as escaping it, so those are doubled.
            static string Quoted(string a) => "\"" + a + new string('\\', a.Length - a.TrimEnd('\\').Length) + "\"";
            return string.Join(' ', argv.Select(a => Bare(a) ? a : Quoted(a)));
        }

        static bool Plain(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./:=+@%,".Contains(c));
        return string.Join(' ', argv.Select(a => Plain(a) ? a : "'" + a.Replace("'", "'\\''") + "'"));
    }

    async Task<string?> StartAgainCoreAsync(TerminalItemViewModel item)
    {
        if (!item.IsEnded)
            return null;
        if (NotResumable(item) is { } why)
            return why;
        var owner = OwnerOf(item);
        // A name is unique among live terminals: one already taken (started by hand meanwhile) is left off.
        var nameTaken = item.Terminal.Name is { Length: > 0 } name
            && owner.Terminals.Items.Any(t => t.Terminal.IsLive && t.Terminal.Name == name);
        // What its agent ran, if one reported (the core knows only the shell it was typed into).
        var program = owner.Store.Document.Programs?.GetValueOrDefault(item.Address);
        var options = AgainOptions(item.Terminal, nameTaken);
        if (program?.Cwd is { } where)
            options = options with { Cwd = where };
        // The agent was the terminal's own program: run it as recorded (a Claude's --resume kept), type nothing.
        var itself = RunsItself(item.Terminal, program);
        if (itself)
            options = options with { Argv = program!.Argv };
        // What will be typed is known before anything starts: a line that cannot be typed safely starts nothing.
        var typed = program is { Argv.Count: > 0 } && !itself;
        var line = typed ? CommandLine(program!.Argv, item.Terminal.Argv.FirstOrDefault()) : null;
        if (typed && line is null)
            return Fmt(Tr.Notice_UnsafeCommand, item.Title);
        var (started, error) = await owner.Actions.RunAsync(options);
        if (started is null)
            return error ?? Tr.Notice_NotStarted;

        await TakePlaceAsync(owner, item.Address, started);

        // Typed into its shell, as the person did: quitting the agent leaves the shell, as before.
        var sent = line is not null ? await owner.Actions.SendAsync(started, line) : null;

        // The ended one is gone from the list: pressing Start again is the person's word for it (owner,
        // 2026-11-28). Only once the new one runs; its program had already finished, so nothing ends.
        if (await RemoveOnAsync(owner, item.Address) is { } removeError)
            return sent ?? removeError;
        await owner.Store.UpdateAsync(d => d.ForgetTerminal(item.Address));
        return sent;
    }

    /// <summary>
    /// Puts <paramref name="started"/> in <paramref name="old"/>'s place wherever it was shown: on its own, in
    /// every pane and tab of its computer's layout, and in other computers' layouts that showed it as another
    /// core's terminal (phase D). For a terminal started to replace another (*Start again*, *Start fresh*).
    /// </summary>
    async Task TakePlaceAsync(Machine owner, string old, string started)
    {
        // Shown on its own: the new one takes its place there too, before the list has heard of it.
        if (_loose is not null && _loose == LoosePane(owner, old))
            _loose = _loosePending = LoosePane(owner, started) ?? started;
        await owner.Store.UpdateAsync(d => d.Replacing(old, started));
        if (owner.KnownCoreId is { } core)
            foreach (var other in Computers.All.Where(m => m != owner))
            {
                var (from, to) = (PaneRef.Of(old, core, other.KnownCoreId), PaneRef.Of(started, core, other.KnownCoreId));
                if (from != old && other.Store.Document.Locate(from).Any())
                    await other.Store.UpdateAsync(d => d.Replacing(from, to));
            }
    }

    /// <summary>
    /// What starts <paramref name="ended"/> again: its command (none: the machine's shell), folder, name,
    /// labels but the read mark, keep, and machine (<c>machine/t7</c> ran on <c>machine</c>).
    /// </summary>
    internal static TerminalRunOptions AgainOptions(Terminal ended, bool nameTaken = false)
    {
        // Not the last report either: the new terminal's agent reports its own, and until it does the old one
        // would show a session (and a state) that may not have come back (design 32 §4).
        var labels = ended.Labels.Where(l => l.Key != TerminalDisplayRules.SeenLabel && l.Key != AgentReport.Label).ToDictionary();
        var slash = ended.Address.IndexOf('/');
        return new TerminalRunOptions
        {
            Argv = ended.Argv.Count > 0 ? ended.Argv : null,
            Name = !nameTaken && ended.Name is { Length: > 0 } name ? name : null,
            Cwd = ended.Cwd is { Length: > 0 } cwd ? cwd : null,
            Labels = labels.Count > 0 ? labels : null,
            Keep = ended.Keep ? true : null,
            On = slash > 0 ? ended.Address[..slash] : null,
        };
    }

    /// <summary>Keeps (or stops keeping) a live terminal after its program is lost (<c>terminal.keep</c>).</summary>
    public Task ToggleKeepAsync(TerminalItemViewModel item) => Report(ActionsOf(item).KeepAsync(item.Address, !item.IsKept));

    /// <summary>Names a terminal in Peguwire (document <c>names</c>; the core cannot rename). Blank: the core's name again.</summary>
    public Task RenameTerminalAsync(string address, string name) => _store.UpdateAsync(d => d.WithName(address, name));

    /// <summary>Renames a terminal in its own computer's layout (names live with the terminal's core).</summary>
    public Task RenameTerminalAsync(TerminalItemViewModel item, string name) => StoreOf(item).UpdateAsync(d => d.WithName(item.Address, name));

    // ---- Clipboard ---------------------------------------------------------------------------

    /// <summary>Asks before a paste of several lines, or a large one (address, lines, characters); true to paste. Set by the window.</summary>
    public Func<string, int, int, Task<bool>>? ConfirmPaste { get; set; }

    TerminalPaneViewModel? FocusedPane => Slots.FirstOrDefault(s => s.Index == _focusedPane)?.Pane;

    // ---- One pane at a time, and keys a touch keyboard lacks (docs/design/18) -----------------

    /// <summary>
    /// A narrow view (a phone) shows the focused pane alone, full size, and moves between panes; it never
    /// edits the tab's split tree, which a wider window (perhaps another device) shows as it is. Set by the view.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPaneSwitcher), nameof(PaneSwitcherText))]
    private bool _onePane;

    partial void OnOnePaneChanged(bool value)
    {
        foreach (var slot in Slots)
            (slot.OnePane, slot.IsSplit) = (value, Slots.Count > 1 && !value);
    }

    /// <summary>The ‹ n of m › strip: one pane at a time, and more than one to move between.</summary>
    public bool ShowsPaneSwitcher => OnePane && Slots.Count > 1;

    /// <summary>"web-shop · t3 — 2 of 4": the shown pane and where it is in reading order.</summary>
    public string PaneSwitcherText
    {
        get
        {
            var order = ReadingOrder();
            if (order.Count == 0 || Slots.FirstOrDefault(s => s.Index == _focusedPane) is not { } slot)
                return "";
            return $"{slot.Title} — {Fmt(Tr.Main_PaneOf, order.IndexOf(_focusedPane) + 1, order.Count)}";
        }
    }

    /// <summary>Pane indices as read on screen (left to right, top to bottom), never by creation.</summary>
    List<int> ReadingOrder() =>
        VisibleTab is { } tab ? tab.Tree.Leaves().Where(i => i < Slots.Count).ToList() : [];

    /// <summary>Shows the next (or previous) pane in reading order, wrapping round.</summary>
    public void CyclePane(int by)
    {
        var order = ReadingOrder();
        if (order.Count < 2)
            return;
        var at = Math.Max(0, order.IndexOf(_focusedPane));
        FocusPane(order[((at + by) % order.Count + order.Count) % order.Count]);
    }

    [RelayCommand]
    private void NextPane() => CyclePane(1);

    [RelayCommand]
    private void PreviousPane() => CyclePane(-1);

    void NotifyPaneSwitcher()
    {
        OnPropertyChanged(nameof(ShowsPaneSwitcher));
        OnPropertyChanged(nameof(PaneSwitcherText));
        MarkFocusedTerminal();
    }

    TerminalItemViewModel? _marked;

    /// <summary>The terminal the focused pane shows is marked (UI-016: its Agents row), and only that one.</summary>
    void MarkFocusedTerminal()
    {
        var now = FocusedTerminal;
        if (now == _marked)
            return;
        if (_marked is { } before)
            before.IsInFocusedPane = false;
        if (now is not null)
            now.IsInFocusedPane = true;
        _marked = now;
    }

    /// <summary>Ctrl and Alt held for the next key, from the touch key row.</summary>
    public TouchKeys Keys { get; } = new();

    /// <summary>
    /// A key from the touch key row (or a letter typed while Ctrl or Alt is held there) to the focused
    /// terminal, with the held modifiers, which it then lets go. The terminal encodes it as it would a
    /// real key, in whatever mode the program asked for.
    /// </summary>
    public void PressKey(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers with = Avalonia.Input.KeyModifiers.None, string? symbol = null)
    {
        var modifiers = with | Keys.Take();
        FocusedPane?.PressKey(key, modifiers, symbol);
    }

    /// <summary>
    /// Copies the focused pane's selection, its lines joined with spaces when <paramref name="oneLine"/>; says
    /// so when there is none or the clipboard stays busy.
    /// </summary>
    public async Task CopyFocusedAsync(bool oneLine = false)
    {
        if (FocusedPane is not { } pane)
            return;
        switch (await ClipboardAttempts.TryAsync<bool?>(async () => await pane.CopyAsync(oneLine), busy: null))
        {
            case null:
                ShowNotice(Tr.Notice_ClipboardBusy, error: true);
                break;
            case false:
                ShowNotice(Tr.Notice_NothingToCopy);
                break;
        }
    }

    /// <summary>Pastes into the focused pane as typed input (bracketed when the program asked); says so when the clipboard stays busy.</summary>
    public async Task PasteFocusedAsync()
    {
        if (FocusedPane is { } pane && !await ClipboardAttempts.TryAsync(pane.PasteAsync))
            ShowNotice(Tr.Notice_ClipboardBusy, error: true);
    }

    /// <summary>A clipboard call from a view (<paramref name="call"/>); says so when the clipboard stays busy.</summary>
    public async Task UseClipboardAsync(Func<Task> call)
    {
        if (!await ClipboardAttempts.TryAsync(call))
            ShowNotice(Tr.Notice_ClipboardBusy, error: true);
    }

    // ---- Settings -------------------------------------------------------------------------------

    /// <summary>The app's shortcuts, from the settings.</summary>
    [ObservableProperty] private ChordMap _chords = ChordMap.Default;

    /// <summary>
    /// After a language change: text the view models built (rows, groups, tabs, panes, banner, hint)
    /// is said again in the new language. Labels in the views follow on their own.
    /// </summary>
    public void RefreshLanguage()
    {
        foreach (var item in AllItems)
            item.Update(item.Terminal);
        // Words set once rather than bound to the language: the agents' group titles, the panes' notes.
        foreach (var group in Agents.Groups)
            group.RefreshLanguage();
        GetStarted.RefreshLanguage();
        foreach (var slot in Slots)
            slot.Pane?.RefreshLanguage();
        Connection.RefreshText();
        ComputerList.Refresh();
        OnChordsChanged(Chords);
        Refresh();
    }

    partial void OnChordsChanged(ChordMap value)
    {
        PaletteGesture = value.Gesture(ChordMap.Palette) ?? "";
        PaletteHint = PaletteGesture.Length > 0 ? Fmt(Tr.Main_PaletteHint, PaletteGesture) : "";
        // Tooltips say their shortcut as it is set now: changed in Settings, the new keys; turned off, none.
        string WithKey(string text, string id) => value.Gesture(id) is { } keys ? $"{text} ({keys})" : text;
        NewTerminalTip = WithKey(Tr.Main_NewTerminal, ChordMap.NewTerminal);
        PaletteTip = WithKey(Tr.Main_PaletteTip, ChordMap.Palette);
        ClosePaneTip = WithKey(Tr.Main_ClosePaneTip, ChordMap.ClosePane);
        SplitRightKey = value.KeyOf(ChordMap.SplitRight);
        SplitDownKey = value.KeyOf(ChordMap.SplitDown);
    }

    /// <summary>The new-terminal button's tooltip, with its shortcut.</summary>
    [ObservableProperty] private string _newTerminalTip = "";

    /// <summary>The palette buttons' tooltip, with its shortcut.</summary>
    [ObservableProperty] private string _paletteTip = "";

    /// <summary>A pane's close button's tooltip, with its shortcut.</summary>
    [ObservableProperty] private string _closePaneTip = "";

    /// <summary>The layout menu's split items' shortcuts, shown in the menu's own column.</summary>
    [ObservableProperty] private Avalonia.Input.KeyGesture? _splitRightKey;

    [ObservableProperty] private Avalonia.Input.KeyGesture? _splitDownKey;

    /// <summary>Raised to show the settings window; the view opens it.</summary>
    public event Action<SettingsViewModel>? SettingsRequested;

    /// <summary>Raised after saved settings are in use, for what only the view can apply (the theme).</summary>
    public event Action<AppSettings>? SettingsApplied;

    /// <summary>The theme in use, as a <see cref="Themes"/> word: the tab bar's theme menu marks it.</summary>
    public string Theme => Themes.Normalize(_settings.Current.Theme);

    /// <summary>The tab bar's theme menu: saved and in use at once, as Settings would.</summary>
    [RelayCommand]
    private void SetTheme(string? theme)
    {
        if (theme is null || !Themes.All.Contains(theme) || theme == Theme)
            return;
        _settings.Update(s => s with { Theme = theme });
        OnPropertyChanged(nameof(Theme));
        SettingsApplied?.Invoke(_settings.Current);
    }

    /// <summary>The language chosen in settings (ISO 639-2), or null to follow the system: the bar's language menu marks it.</summary>
    public string? Language => _settings.Current.Language is { Length: > 0 } code ? code : null;

    /// <summary>The flag of the language in use (the system's, when that is followed): the bar's language button shows it.</summary>
    public string LanguageFlag => Localization.Localizer.Instance.Current.FlagCountry;

    /// <summary>"Language: Português": the language button's tooltip and accessible name (a flag never stands alone).</summary>
    public string LanguageTip => $"{Tr.Settings_Language}: {Localization.Localizer.Instance.Current.DisplayName}";

    /// <summary>The bar's language menu: following the system, then every language compiled in, the chosen one marked.</summary>
    public IReadOnlyList<LanguageMenuEntry> LanguageMenu =>
    [
        new(null, Tr.Settings_LanguageSystem, null, Language is null),
        .. Localization.Localizer.Instance.Available.Select(l => new LanguageMenuEntry(l.Iso6392, l.DisplayName, l.FlagCountry,
            string.Equals(Language, l.Iso6392, StringComparison.OrdinalIgnoreCase))),
    ];

    /// <summary>The bar's language menu: saved and in use at once, as Settings would. Empty: follow the system.</summary>
    [RelayCommand]
    private void SetLanguage(string? code)
    {
        var chosen = code is { Length: > 0 } ? code : null;
        if (chosen == Language)
            return;
        _settings.Update(s => s with { Language = chosen });
        SettingsApplied?.Invoke(_settings.Current);
        OnLanguageShown();
    }

    /// <summary>The language button's flag and words follow the language in use.</summary>
    void OnLanguageShown()
    {
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(LanguageFlag));
        OnPropertyChanged(nameof(LanguageTip));
    }

    /// <summary>Raised to open the *Agents* window (design 25): the archived sessions compared.</summary>
    public event Action<Sessions.CompareViewModel>? CompareRequested;

    /// <summary>
    /// Opens the *Agents* window on the sessions this device archived, as they are now. Folders worked in on
    /// this computer name their projects first (design 25 Q1).
    /// </summary>
    [RelayCommand]
    private void OpenCompare()
    {
        LearnProjectNames();
        var computers = Computers.All.Where(m => m.KnownCoreId is { Length: > 0 }).Select(m => (CoreId: m.KnownCoreId!, m.Name)).ToList();
        var entries = Sessions.HistoryArchive.ReadAll(_settings.Folder, computers.Select(c => c.CoreId));
        var advice = Sessions.AdviceLog.ReadAll(_settings.Folder, computers.Select(c => c.CoreId));
        CompareRequested?.Invoke(new Sessions.CompareViewModel(entries, computers, _settings.Current.ProjectNames, SaveProjectName, DateTimeOffset.Now, advice));
    }

    /// <summary>Keeps a project's name on this device; null takes it away.</summary>
    void SaveProjectName(string key, string? name) => _settings.Update(s =>
    {
        var names = new Dictionary<string, string>(s.ProjectNames);
        if (name is null)
            names.Remove(key);
        else
            names[key] = name;
        return s with { ProjectNames = names };
    });

    /// <summary>
    /// Names the projects of the folders this computer's terminals work in, with the reporter's salt beside
    /// it (design 25 Q1): only this computer's, only the folder's last name, never over a name already kept.
    /// Kept, so a folder named once stays named after its terminals are gone.
    /// </summary>
    void LearnProjectNames()
    {
        var local = Computers.All.FirstOrDefault(m => m.Key == Machine.LocalKey && !m.Active.IsRemote);
        if (local?.KnownCoreId is not { Length: > 0 } core)
            return;
        var windows = OperatingSystem.IsWindows();
        if (Fili.Peguwire.Agents.ProjectId.ReadSalt(Sessions.ProjectNames.LocalSaltFile(windows, Environment.GetEnvironmentVariable)) is not { } salt)
            return;
        var folders = local.Terminals.Items.Select(i => i.Terminal.Cwd)
            .Concat(local.Store.Document.Programs?.Values.Select(p => p.Cwd) ?? []);
        var learnt = Sessions.ProjectNames.Learn(core, salt, folders, windows, _settings.Current.ProjectNames);
        if (learnt.Count > 0)
            _settings.Update(s => s with { ProjectNames = new(s.ProjectNames.Concat(learnt.Where(l => !s.ProjectNames.ContainsKey(l.Key)))) });
    }

    /// <summary>
    /// The connections Settings saves: the window's list, less any joined computer forgotten while it was open
    /// (that computer unpaired this one: its key is gone), plus any joined while it was open, which the window
    /// never listed. Joined computers are told apart by pairing id.
    /// </summary>
    internal static List<ConnectionProfile> SavedConnections(IReadOnlyList<ConnectionProfile> opened, IReadOnlyList<ConnectionProfile> saved,
        IReadOnlyList<ConnectionProfile> now)
    {
        bool Has(IReadOnlyList<ConnectionProfile> list, string id) => list.Any(c => c.Paired?.Id == id);
        // The link mark is the store's, not the window's (a link made or taken back meanwhile stays so), and a
        // rename in the window drops it: hc's link names the computer.
        ConnectionProfile Marked(ConnectionProfile c) => c.Paired is { } p && now.FirstOrDefault(n => n.Paired?.Id == p.Id) is { } current
            ? c with { Linked = current.Linked == true && current.Name == c.Name ? true : null }
            : c;
        return saved.Where(c => c.Paired is null || Has(now, c.Paired.Id)).Select(Marked)
            .Concat(now.Where(c => c.Paired is { } p && !Has(opened, p.Id) && !Has(saved, p.Id)))
            .ToList();
    }

    [RelayCommand]
    private void OpenSettings() => ShowSettings(atCompanion: false);

    void ShowSettings(bool atCompanion)
    {
        var opened = _settings.Current.Connections;
        SettingsRequested?.Invoke(new SettingsViewModel(_settings.Current, saved => SaveSettings(opened, saved),
            onComputer: _access.OnComputer, notifier: Notifications, companion: Companion is not null)
            {
                AgentSetup = AgentSetupForSettings(), Companion = Companion, AtCompanion = atCompanion, Log = Log, Diagnostics = DiagnosticsText,
            });
    }

    void SaveSettings(IReadOnlyList<ConnectionProfile> opened, AppSettings saved)
    {
        var before = _settings.Current;
        // A joined computer removed in Settings takes its key with it: one the window listed and no longer does
        // (one joined while it was open was never listed, so is not removed).
        foreach (var gone in opened.Where(c => c.Paired is not null && saved.Connections.All(s => s.Paired?.Id != c.Paired.Id)
                     && before.Connections.Any(n => n.Paired?.Id == c.Paired.Id)))
            Joins?.Forget(gone.Paired!.Id);
        // One renamed: its link names it by the old name, which a computer joined later could take; it goes, and
        // Link is offered again under the new name.
        foreach (var renamed in before.Connections.Where(c => c.Paired is not null
                     && saved.Connections.Any(s => s.Paired?.Id == c.Paired.Id && !string.Equals(s.Name, c.Name, StringComparison.Ordinal))))
            _ = Links?.ForgetLinkAsync(renamed.Name);
        // Only the window's fields: the last view may have moved on while it was open.
        _settings.Update(s => s with
        {
            Language = saved.Language, Theme = saved.Theme, FontFace = saved.FontFace, FontSize = saved.FontSize, HcPath = saved.HcPath, CheckForUpdates = saved.CheckForUpdates,
            Chords = saved.Chords, Connections = SavedConnections(opened, saved.Connections, s.Connections),
            Sidebar = saved.Sidebar, LocalBadge = saved.LocalBadge, LocalAccent = saved.LocalAccent, LocalName = saved.LocalName,
            PastureAtStart = saved.PastureAtStart, PastureSeasons = saved.PastureSeasons,
            PastureShirt = saved.PastureShirt, PastureQuiet = saved.PastureQuiet, PastureBleat = saved.PastureBleat,
            Notifications = saved.Notifications, KeepRunning = saved.KeepRunning, DetailedLog = saved.DetailedLog,
        });
        // The log follows at once (RunLog): no restart for a detailed log.
        if (Log is { } log)
            log.Detailed = saved.DetailedLog == true;
        ApplyKeepRunning();
        ApplySettings(fontChanged: (before.FontFace, before.FontSize) != (saved.FontFace, saved.FontSize));
        OnPropertyChanged(nameof(Theme));
        SettingsApplied?.Invoke(saved);
        OnLanguageShown();
    }

    /// <summary>This run's always-on log (the desktop's); null where there is none (a phone, a page, <c>--log</c>).</summary>
    public RunLog? Log { get; set; }

    /// <summary>What *Copy diagnostics* copies (docs/design/26): version, system, each computer and how it is reached, the log's end.</summary>
    public string DiagnosticsText() => Common.Diagnostics.Build(
        Computers.All.Select(m => new DiagnosticsComputer(m.Name, m.Connection.IsConnected,
            Common.Diagnostics.Way(m.Active.Profile?.Paired, m.Active.Profile is not null))),
        Log, DateTimeOffset.Now);

    /// <summary>
    /// Shows a planned settings change and asks before it is made (the view's dialog). Null: no view
    /// to ask in, so Settings › Agents is not offered.
    /// </summary>
    public Func<AgentSetup.SetupPreview, Task<bool>>? ConfirmSetup { get; set; }

    /// <summary>The reporters this app carries (the desktop's build ships them); replaced in tests.</summary>
    public AgentSetup.IReporterBinaries? Reporters { get; set; } = new AgentSetup.ShippedReporters();

    /// <summary>Settings › Agents for every computer in the window; null where it cannot be offered (no reporter, no view, not a computer).</summary>
    AgentSetup.AgentSetupViewModel? AgentSetupForSettings() =>
        _access.OnComputer && ConfirmSetup is { } confirm && Reporters is { } reporters
            && (reporters is not AgentSetup.ShippedReporters shipped || shipped.Any)
            ? new AgentSetup.AgentSetupViewModel(
                Computers.All.Select(m => (m.Name, (AgentSetup.IComputerFiles)new AgentSetup.CoreComputerFiles(m.Supervisor))), reporters, confirm)
            {
                ClearAdvice = _settings.Folder is null ? null : ClearAdviceLogAsync,
            }
            : null;

    /// <summary>
    /// Takes the saved settings into use: shortcuts at once; a new font by reattaching the visible panes,
    /// each at its new size in cells (ADR-0008). Programs are not touched.
    /// </summary>
    public void ApplySettings(bool fontChanged)
    {
        Chords = new ChordMap(_settings.Current.Chords);
        // A connection added, changed or removed in Settings: that computer comes or goes now.
        Computers.Reconcile();
        ApplyBadges();
        OnPropertyChanged(nameof(IsOneList));
        Refresh();
        if (!fontChanged || _closing)
            return;
        foreach (var slot in Slots)
            Detach(slot);
        Refresh();
    }

    /// <summary>The terminal in the focused pane, if any.</summary>
    public TerminalItemViewModel? FocusedTerminal => Slots.FirstOrDefault(s => s.Index == _focusedPane)?.Item;

    /// <summary>Where keyboard focus is: a pane's terminal, or null (sidebar, dialog). From the window.</summary>
    public void KeyboardFocusIn(PaneSlotViewModel? slot)
    {
        if (slot is not null)
            PaneGotFocus(slot);
        _seen.Focused(slot?.Ref);
    }

    /// <summary>
    /// The window became active or inactive (a phone's app came to the front or went to the background):
    /// an inactive window marks nothing read, and its alerts go to the system's notifications.
    /// </summary>
    public void WindowActive(bool active)
    {
        if (Companion is { } companion && active != _inFront)
            _ = companion.WindowActiveChangedAsync(active);
        _inFront = active;
        _seen.WindowActive(active);
        Pasture.Watch(FocusedTerminal, active);
    }

    // ---- Alerts (docs/design/22 step 4) --------------------------------------------------------

    bool _inFront = true;
    AlertDesk? _desk;

    /// <summary>
    /// Where alerts are decided, for the window and, while a phone's app is out of sight, for
    /// <see cref="HiddenAlerts"/> (whose platform sets <see cref="AlertDesk.Hidden"/>).
    /// </summary>
    public AlertDesk Alerts => _desk ??= new AlertDesk(() => Notifications,
        () => Notifications is { } n && _settings.Current.NotificationsOn(n.OnByDefault), _logger,
        speaker: Speaker, speakOn: () => Companion is not null && _settings.Current.SpeakAlerts == true);

    /// <summary>The head's voices, where it has them (set by the app before the view shows, as <see cref="Notifications"/>).</summary>
    public ISpeechOut? Speech { get; set; }

    Voice.Speaker? _speaker;

    /// <summary>Says the app's lines through <see cref="Speech"/>, one after another (F5, the read-back).</summary>
    public Voice.Speaker Speaker
    {
        get
        {
            if (_speaker is null)
            {
                _speaker = new Voice.Speaker(() => Speech, _logger);
                _speaker.NoVoice += notice => _ui.Post(() => ShowNotice(notice));
            }
            return _speaker;
        }
    }

    /// <summary>The system's notifications, where the head has them (set by the app before the view shows).</summary>
    public ISystemNotifications? Notifications { get; set; }

    /// <summary>
    /// Says what changed that the person would want to hear (<see cref="AgentAlertWatch"/>): a usage
    /// limit that reset is a notice in the window (the reset notice); while the window is not in front,
    /// that and an agent coming to need the person are a system notification too, if they are on
    /// (D15). Runs at every refresh and on the window's timer, as a reset time passes with no report.
    /// </summary>
    public void CheckAlerts() => CheckAlerts(AllItems);

    void CheckAlerts(IEnumerable<TerminalItemViewModel> items)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        if (Alerts.FromWindow(live.Select(AlertDesk.Of), _inFront, ShowsPasture) is { } notice)
            ShowNotice(notice);
        // Agents in one working tree that began working at once (design 26): said in the window, never the system (D27 Q4).
        foreach (var group in _sharedTrees.Started(live.Select(i => SharedTrees.MemberOf(i, i.Owner?.Key ?? "")).OfType<SharedTrees.Member>()))
            ShowNotice(Fmt(Tr.Notice_SharedTree, string.Join(", ", group.Select(m => m.Title))));
        // An agent that came to look stuck (design 27): said in the window, never the system (D28 Q3).
        foreach (var (_, title) in _stuck.Started(live.Where(i => i.MayBeStuck).Select(i => ($"{i.Owner?.Key}/{i.Address}", i.Title))))
            ShowNotice(Fmt(Tr.Notice_MayBeStuck, title));
        // The advice log (design 28): what was shown and what followed, on this device only; it changes nothing shown.
        NoteOpened();
        var shares = SharedTrees.Of(live.Select(i => SharedTrees.MemberOf(i, i.Owner?.Key ?? "")).OfType<SharedTrees.Member>());
        LogAdvice(_advice.Look(live.Where(i => OwnerOf(i).KnownCoreId is { Length: > 0 }).Select(i =>
        {
            var key = AdviceKey(i);
            return new AdviceWatch.Seen(key, OwnerOf(i).KnownCoreId!, i.Agent, i.State == TerminalDisplayState.Working,
                i.HasFreshCue, i.MayBeStuck, shares.GetValueOrDefault(key));
        })));
    }

    readonly SharedTreeWatch _sharedTrees = new();
    readonly StuckWatch _stuck = new();

    // ---- The advice log (design 28, D29) ---------------------------------------------------------

    readonly AdviceWatch _advice = new();
    Sessions.AdviceLog? _adviceLog;

    Sessions.AdviceLog AdviceLog => _adviceLog ??= new Sessions.AdviceLog(_settings.Folder, _logger);

    /// <summary>A terminal's key in the watches: its computer and address.</summary>
    static string AdviceKey(TerminalItemViewModel item) => $"{item.Owner?.Key}/{item.Address}";

    void LogAdvice(IReadOnlyList<(string CoreId, Sessions.AdviceEntry Entry)> changed)
    {
        if (changed.Count > 0)
            _ = AdviceLog.SaveAsync(changed, DateTimeOffset.Now);
    }

    /// <summary>The person acted through Peguwire on <paramref name="item"/> while it showed advice (<see cref="Sessions.AdviceEvents"/>).</summary>
    void AdviceActed(TerminalItemViewModel? item, string how)
    {
        if (item is not null)
            LogAdvice(_advice.Acted(AdviceKey(item), how));
    }

    string? _openedKey;

    /// <summary>
    /// The focused pane came to hold another terminal (the person opened it, from wherever): advice showing on
    /// it was acted on, *opened*. Focus coming back to the same terminal is not an opening.
    /// </summary>
    void NoteOpened()
    {
        var focused = FocusedTerminal;
        var key = focused is null ? null : AdviceKey(focused);
        if (key == _openedKey)
            return;
        _openedKey = key;
        AdviceActed(focused, Sessions.AdviceEvents.Opened);
    }

    /// <summary>Deletes this device's advice log (*Settings › Agents*); advice showing now is not written again.</summary>
    public async Task ClearAdviceLogAsync()
    {
        _advice.Forget();
        await AdviceLog.ClearAsync();
    }

    /// <summary>Keeps the app running in the background as the settings say, where the head can (Android).</summary>
    public void ApplyKeepRunning()
    {
        if (Notifications is { CanKeepRunning: true } system)
            system.KeepRunning(_settings.Current.KeepRunning == true);
    }

    // ---- New terminal (P5) ------------------------------------------------------------------

    /// <summary>Raised to show the new-terminal dialog; the view opens it.</summary>
    public event Action<NewTerminalViewModel>? NewTerminalRequested;

    /// <summary>A template is to be made or edited (from the new-terminal dialog): the view shows the editor.</summary>
    public event Action<TemplateEditorViewModel>? TemplateEditorRequested;

    /// <summary>The person's saved templates on every connected computer, merged (design 33 §4.5).</summary>
    public SavedTemplatesSync SavedTemplates { get; }

    /// <summary>Each computer's copy of the saved templates.</summary>
    readonly Dictionary<Machine, SavedTemplatesStore> _templateStores = [];

    /// <summary>Each computer's open asks (core document <c>peguwire.asks</c>).</summary>
    readonly Dictionary<Machine, AsksStore> _askStores = [];

    /// <summary>
    /// Agents asking the person to look (design 21 §5), oldest first: one per terminal, on a terminal this
    /// window lists. Shown and cleared here; an ask on a terminal not listed waits until it is.
    /// </summary>
    public ObservableCollection<AskNotice> Asks { get; } = [];

    [ObservableProperty] private bool _hasAsks;

    void RefreshAsks()
    {
        var now = new List<(string Key, Machine Machine, TerminalItemViewModel Item, Ask Ask)>();
        foreach (var (machine, store) in _askStores)
            foreach (var (address, ask) in store.Document.Asks)
                if (machine.Terminals.Find(address) is { } item)
                    now.Add(($"{machine.Key}|{address}|{ask.At}", machine, item, ask));
        now.Sort((a, b) => a.Ask.At.CompareTo(b.Ask.At));
        if (now.Select(n => n.Key).SequenceEqual(Asks.Select(a => a.Key))
            && now.Select(n => n.Item.Title).SequenceEqual(Asks.Select(a => a.Terminal)))
            return;
        Asks.Clear();
        foreach (var (key, machine, item, ask) in now)
        {
            var (address, at) = (item.Address, ask.At);
            Asks.Add(new AskNotice(key, item.Title, ask,
                async () =>
                {
                    if (machine.Terminals.Find(address) is { } shown)
                        await OpenAsync(shown);
                    await ClearAskAsync(machine, address, at);
                },
                () => ClearAskAsync(machine, address, at)));
        }
        HasAsks = Asks.Count > 0;
    }

    async Task ClearAskAsync(Machine machine, string address, long at)
    {
        if (_askStores.GetValueOrDefault(machine) is { } store && !await store.ClearAsync(address, at))
            ShowError(Tr.Core_NotConnected);
        RefreshAsks();
    }

    /// <summary>
    /// The computer a new terminal starts on: the focused terminal's (docs/design/16), else the shown
    /// computer. It is shown here either way.
    /// </summary>
    Machine StartsOn => FocusedTerminal is { } focused && OwnerOf(focused).KnownCoreId is not null ? OwnerOf(focused) : _current;

    /// <summary>Whether a terminal can be started now: only through a connected core.</summary>
    public bool CanStartTerminal => StartsOn.Connection.IsConnected;

    [RelayCommand(CanExecute = nameof(CanStartTerminal))]
    private async Task NewTerminalAsync()
    {
        // The chord calls Execute, which does not ask CanExecute first.
        if (!CanStartTerminal)
            return;
        await OpenNewTerminalAsync(StartsOn, null);
    }

    /// <summary>The new-terminal dialog on <paramref name="on"/>, filled from a companion's plan when there is one.</summary>
    async Task OpenNewTerminalAsync(Machine on, ProposedStart? proposal)
    {
        // Every connected computer may run it (it shows here either way); the focused terminal's first.
        var choices = Computers.All.Where(m => m.Connection.IsConnected)
            .Select(m => new ComputerChoice(m.Key, m.Name, m.Active.IsRemote)).ToList();
        var dialog = new NewTerminalViewModel(WorkspaceChoices(on),
            request => StartTerminalAsync(request, Computers.Find(request.Computer ?? "") ?? on), remote: on.Active.IsRemote,
            computers: choices, computer: on.Key);
        dialog.ComputerChanged += async choice =>
        {
            if (Computers.Find(choice.Key) is not { } machine)
                return;
            // A terminal joins a workspace of the computer it starts on: that computer's are offered.
            dialog.SetWorkspaces(WorkspaceChoices(machine));
            dialog.Recall(_settings.Current.AgentStarts?.GetValueOrDefault(machine.Key), choose: false);
            _ = FindAgentsAsync(dialog, choice, machine);
        };
        // Saved templates are every computer's: the list follows them while the dialog is open.
        dialog.SetSavedTemplates(SavedTemplates.Shown);
        void TemplatesChanged() => _ui.Post(() => dialog.SetSavedTemplates(SavedTemplates.Shown));
        SavedTemplates.Changed += TemplatesChanged;
        dialog.Closed += _ => SavedTemplates.Changed -= TemplatesChanged;
        // A template is made or edited, kept on every connected computer; the list is set again after, choosing it.
        dialog.TemplateEditRequested += async editing =>
        {
            var editor = new TemplateEditorViewModel(SavedTemplates.SaveAsync, SavedTemplates.DeleteAsync, SavedTemplates.Shown, editing,
                dialog.Agent?.Template.Row.Agent, dialog.AgentOptions);
            var closed = new TaskCompletionSource<SavedTemplate?>();
            editor.Closed += closed.SetResult;
            TemplateEditorRequested?.Invoke(editor);
            var saved = await closed.Task;
            dialog.SetSavedTemplates(SavedTemplates.Shown, saved?.Id);
        };
        if (proposal is not null)
            dialog.Propose(proposal);
        else
            dialog.Recall(_settings.Current.AgentStarts?.GetValueOrDefault(on.Key), choose: true);
        // This device remembers the last agent started on each computer (design 33 §4.4).
        dialog.AgentStarted += memory =>
        {
            var key = dialog.Computer?.Key ?? on.Key;
            _settings.Update(s => s with { AgentStarts = new Dictionary<string, AgentStartMemory>(s.AgentStarts ?? []) { [key] = memory } });
        };
        NewTerminalRequested?.Invoke(dialog);
        await FindAgentsAsync(dialog, dialog.Computer, on);
    }

    /// <summary>
    /// Tells the dialog which agents <paramref name="machine"/> has, as Settings › Agents finds them, and whether
    /// its shell is Windows' (design 33 §4.1). Only if <paramref name="choice"/> is still the dialog's computer:
    /// a slower answer for the one before must not land. A computer that cannot say leaves every agent offered,
    /// quoted for a POSIX shell only when it answered as one.
    /// </summary>
    static async Task FindAgentsAsync(NewTerminalViewModel dialog, ComputerChoice? choice, Machine machine)
    {
        IReadOnlySet<string>? found = null;
        bool? windows = null;
        try
        {
            var service = new AgentSetup.AgentSetupService(new AgentSetup.CoreComputerFiles(machine.Supervisor), NoReporters.Instance);
            if (await service.PlacesAsync() is { } places)
            {
                windows = places.Windows;
                var have = new HashSet<string>(StringComparer.Ordinal);
                foreach (var agent in AgentStart.All)
                    if (await service.StateAsync(places, agent.Setup) != AgentSetup.SetupState.NotFound)
                        have.Add(agent.Row.Agent);
                found = have;
            }
        }
        catch (Exception e) when (e is HerdrException or IOException or InvalidOperationException)
        {
            // Not found out: every agent stays offered.
        }
        // This computer's system is known without asking; another's only from its answer.
        if (windows is null && choice is not { Remote: true })
            windows = OperatingSystem.IsWindows();
        if (dialog.Computer != choice)
            return;
        if (windows is { } isWindows)
            dialog.SetAgents(found, isWindows);
        else
            dialog.AgentNoAnswer = true;
    }

    /// <summary>No reporter: the dialog only asks where things are and which agents are there.</summary>
    sealed class NoReporters : AgentSetup.IReporterBinaries
    {
        public static readonly NoReporters Instance = new();
        public byte[]? For(string rid) => null;
        public Version? Version => null;
    }

    /// <summary>The workspaces the new-terminal dialog offers on <paramref name="machine"/>: its own.</summary>
    static IReadOnlyList<WorkspaceChoice> WorkspaceChoices(Machine machine) =>
        [.. machine.Store.Document.Workspaces.Select(w => new WorkspaceChoice(w.Id, w.Name))];

    /// <summary>Starts the terminal on the computer the request names (else the shown one), then shows it.</summary>
    internal Task<string?> StartTerminalAsync(NewTerminalRequest request) =>
        StartTerminalAsync(request, Computers.Find(request.Computer ?? "") ?? _current);

    /// <summary>
    /// Starts the terminal on <paramref name="on"/>, then shows it here: in the focused pane (an empty one
    /// first). One that joins a workspace of another computer shows in that workspace, on that computer.
    /// </summary>
    async Task<string?> StartTerminalAsync(NewTerminalRequest request, Machine on)
    {
        // The workspace label names a workspace of its own core's layout (membership is that core's label):
        // kept when the workspace is on the computer it starts on, dropped otherwise.
        var joinsOwn = request.Workspace is { } chosen && on.Store.Document.Find(chosen) is not null;
        var options = on == _current || joinsOwn ? request.Options : request.Options with { Labels = null };
        // An agent's long task goes into its folder first (design 33 §4.3): without it, nothing starts.
        if (request.File is { } file && await on.Actions.WriteFileAsync(file.Path, file.Text, options.Cwd) is { } fileError)
            return Fmt(Tr.NewTerminal_AgentFileFailed, fileError);
        var (started, error) = await on.Actions.RunAsync(options);
        if (started is null)
            return error ?? Tr.Notice_NotStarted;
        if (request.AsAdministrator)
            _ = BecomeAdministratorAsync(on, started);
        if (joinsOwn)
            SetCurrent(on);

        // Started in no workspace, on any computer: it stays out of every workspace's split (they hold only
        // their own), is listed beside the workspaces and shows on its own.
        if (request.Workspace is null)
        {
            ShowLoose(on, started, started: true);
            return null;
        }

        var address = on == _current ? started : PaneRef.Of(started, on.KnownCoreId, _current.KnownCoreId);
        var document = _store.Document;
        var placement = LayoutPlanner.Place(document, address, request.Workspace, _workspaceId, _focusedPane, areaAspect: PaneAreaAspect,
            workspaceName: Tr.Workspaces_Default);
        if (placement.Change is null || await _store.UpdateAsync(placement.Change))
            Show(placement.Workspace, placement.Tab, placement.Pane);
        return null; // it runs; a layout write that failed only means it shows in the sidebar
    }

    /// <summary>
    /// Types into a shell just started the <c>sudo</c> that makes it an administrator's (<see cref="AdministratorLine"/>),
    /// once its computer's list says which shell it is. Nothing is typed when that never comes: a guess could
    /// be a command the shell does not know.
    /// </summary>
    async Task BecomeAdministratorAsync(Machine on, string address)
    {
        if (await ShellOfAsync(on, address, TimeSpan.FromSeconds(5)) is not { } shell)
        {
            ShowNotice(Tr.NewTerminal_AsAdministratorUnknown);
            return;
        }

        if (await on.Actions.SendAsync(address, AdministratorLine(shell)) is { } failed)
            ShowNotice(failed);
    }

    /// <summary>The program a terminal runs, once its computer's list has it; null if it does not within <paramref name="wait"/>.</summary>
    static async Task<string?> ShellOfAsync(Machine on, string address, TimeSpan wait)
    {
        string? Found() => on.Terminals.Items.FirstOrDefault(t => t.Address == address)?.Terminal.Argv.FirstOrDefault();
        if (Found() is { } now)
            return now;
        var found = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check()
        {
            if (Found() is { } shell)
                found.TrySetResult(shell);
        }
        on.Terminals.Synced += Check;
        try
        {
            Check(); // a sync between the first look and the subscription
            return await found.Task.WaitAsync(wait);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            on.Terminals.Synced -= Check;
        }
    }

    /// <summary>
    /// What makes <paramref name="shell"/> an administrator's: on Windows the same shell under Windows' own
    /// <c>sudo</c> (its Inline mode keeps it in this terminal), elsewhere <c>sudo -s</c>, a root shell of the
    /// person's own kind. Leaving it (<c>exit</c>) comes back to the shell it was typed into.
    /// </summary>
    internal static string AdministratorLine(string shell) =>
        LooksWindows(shell) ? "sudo " + ProgramName(shell).ToLowerInvariant() : "sudo -s";

    /// <summary>A Windows program: a drive, a backslash or an .exe, or a shell only Windows starts by default (pwsh too: sudo pwsh works anywhere).</summary>
    static bool LooksWindows(string path) =>
        path.Contains('\\') || path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || (path.Length > 1 && path[1] == ':')
        || ProgramName(path).ToLowerInvariant() is "pwsh" or "powershell" or "cmd";

    // ---- Navigation and the palette -------------------------------------------------------

    /// <summary>Moves pane focus to the pane left/right/up/down of the focused one, by where they are on screen.</summary>
    public void FocusPaneBy(int columns, int rows)
    {
        if (VisibleTab is { } tab && SplitGeometry.Neighbour(SplitGeometry.Rects(tab.Tree), _focusedPane, columns, rows) is { } next
            && next < Slots.Count)
            FocusPane(next);
    }

    WorkspaceTab? VisibleTab => _store.Document.Find(_workspaceId)?.Tabs.FirstOrDefault();

    /// <summary>
    /// Opens the next terminal that needs the person, after the focused one, longest wait first: the order the
    /// Pasture's sheepdog keeps (<see cref="NeedsYouOrder"/>), so the first press goes where the dog sits.
    /// </summary>
    public Task JumpToNextNeedsYouAsync()
    {
        var waiting = NeedsYouOrder.LongestWaitFirst(AllItems).ToList();
        if (waiting.Count == 0)
        {
            ShowNotice(Tr.Notice_NothingNeedsYou);
            return Task.CompletedTask;
        }

        var after = FocusedTerminal is { } focused ? waiting.IndexOf(focused) : -1;
        return OpenAsync(waiting[(after + 1) % waiting.Count]);
    }

    /// <summary>Marks the focused pane's terminal read (<c>Ctrl+Shift+R</c>).</summary>
    public Task MarkFocusedReadAsync() => FocusedTerminal is { } item ? MarkReadAsync(item) : Task.CompletedTask;

    /// <summary>Opens the palette with every action and every terminal.</summary>
    public void OpenPalette()
    {
        var commands = new List<PaletteCommand>
        {
            new(Tr.Palette_NewTerminal, Chords.Gesture(ChordMap.NewTerminal), () => NewTerminalCommand.ExecuteAsync(null)),
            new(Tr.Main_NewWorkspace, null, () => NewWorkspaceCommand.ExecuteAsync(null)),
            new(Tr.Palette_NextNeedsYou, Chords.Gesture(ChordMap.NextNeedsYou), JumpToNextNeedsYouAsync),
            new(Tr.Palette_MarkRead, Chords.Gesture(ChordMap.MarkRead), MarkFocusedReadAsync),
            new(Tr.Palette_Copy, Chords.Gesture(ChordMap.Copy), () => CopyFocusedAsync()),
            new(Tr.Palette_CopyOneLine, null, () => CopyFocusedAsync(oneLine: true)),
            new(Tr.Palette_Paste, Chords.Gesture(ChordMap.Paste), PasteFocusedAsync),
            new(Tr.Palette_Settings, null, () => { OpenSettingsCommand.Execute(null); return Task.CompletedTask; }),
            new(Tr.Compare_Open, null, () => { OpenCompareCommand.Execute(null); return Task.CompletedTask; }),
            new(Tr.Palette_CheckUpdates, null, () => Updates.CheckNowCommand.ExecuteAsync(null)),
            new(Tr.Palette_About, null, () => { AboutRequested?.Invoke(); return Task.CompletedTask; }),
            new(Tr.GetStarted_Title, null, () => { GetStarted.Bring(); GetStartedRequested?.Invoke(); return Task.CompletedTask; }),
        };
        // The Pasture, beside the other ways to find who needs you; while it shows, the way back to the panes.
        commands.Insert(3, new(ShowsPasture ? Tr.Main_ShowTerminals : Tr.Palette_Pasture, Chords.Gesture(ChordMap.Pasture),
            () => { SwitchPasture(); return Task.CompletedTask; }));
        commands.Insert(4, new(Tr.Pasture_StudyFind, null, () => { OpenValleyResearch(inbox: false); return Task.CompletedTask; }));
        commands.Insert(5, new(Fmt(Tr.Pasture_StudyInbox, Valley.Research.Sessions.Count(s => s.NeedsAttention)), null,
            () => { OpenValleyResearch(inbox: true); return Task.CompletedTask; }));
        // A pane with tabs (ADR-0020): its next and previous, with their keys.
        if (FocusedTabCount > 1)
        {
            commands.Add(new(Tr.Chord_NextTab, Chords.Gesture(ChordMap.NextPaneTab), () => ShowNextTabAsync(1)));
            commands.Add(new(Tr.Chord_PreviousTab, Chords.Gesture(ChordMap.PreviousPaneTab), () => ShowNextTabAsync(-1)));
        }
        // One pane at a time (a phone): moving between panes, and nothing that edits the shared layout,
        // which a desktop shows as splits (docs/design/18, UX-007).
        if (OnePane)
        {
            commands.Add(new(Tr.Main_NextPane, null, () => { CyclePane(1); return Task.CompletedTask; }));
            commands.Add(new(Tr.Main_PreviousPane, null, () => { CyclePane(-1); return Task.CompletedTask; }));
        }
        else if (IsLoose)
        {
            // A lone terminal has no layout to edit: closing its pane goes back to the workspace.
            commands.Add(new(Tr.Main_ClosePaneTip, Chords.Gesture(ChordMap.ClosePane), CloseFocusedPaneAsync));
        }
        else
        {
            commands.AddRange(
            [
                new(Tr.Main_SplitRight, Chords.Gesture(ChordMap.SplitRight), () => SplitFocusedAsync(SplitSide.Right)),
                new(Tr.Main_SplitDown, Chords.Gesture(ChordMap.SplitDown), () => SplitFocusedAsync(SplitSide.Bottom)),
                new(Tr.Main_ClosePaneTip, Chords.Gesture(ChordMap.ClosePane), CloseFocusedPaneAsync),
                new(Tr.Palette_Wider, null, () => GrowFocusedAsync(SplitDirections.Row, 0.1)),
                new(Tr.Palette_Narrower, null, () => GrowFocusedAsync(SplitDirections.Row, -0.1)),
                new(Tr.Palette_Taller, null, () => GrowFocusedAsync(SplitDirections.Column, 0.1)),
                new(Tr.Palette_Shorter, null, () => GrowFocusedAsync(SplitDirections.Column, -0.1)),
                new(Fmt(Tr.Palette_Layout, Tr.Main_OnePane), null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Single)),
                new(Fmt(Tr.Palette_Layout, Tr.Main_TwoSideBySide), null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Columns)),
                new(Fmt(Tr.Palette_Layout, Tr.Main_TwoStacked), null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Rows)),
                new(Fmt(Tr.Palette_Layout, Tr.Main_TwoByTwo), null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Grid))
            ]);
        }
        // Offered only when it can work (a connected core); the first entry is what Enter runs.
        if (!CanStartTerminal)
            commands.RemoveAt(0);
        // Terminals before the actions on one terminal or workspace: typing a name ("web") means
        // going there far more often than pinning it, and the first match is what Enter runs.
        foreach (var item in AllItems.Where(i => !i.IsEnded))
            commands.Add(new(Fmt(Tr.Palette_GoTo, item.Title, item.Address), null, () => OpenAsync(item), item));
        if (FocusedTerminal is { } focused)
            commands.Add(new(Fmt(focused.IsPinned ? Tr.Palette_Unpin : Tr.Palette_Pin, focused.Title), null, () => TogglePinAsync(focused)));
        if (_workspaceId is { } wid && !IsLayoutReadOnly)
            foreach (var scheme in TerminalSchemes.All.Where(s => s != SchemeOf(wid)))
                commands.Add(new(Fmt(Tr.Palette_Colours, scheme), null, () => SetSchemeAsync(wid, scheme)));
        if (CanPair)
            commands.Add(new(Tr.Palette_PairDevice, null, () => { RequestPair(); return Task.CompletedTask; }));
        if (HasRecentNotices)
            commands.Add(new(Tr.Palette_RecentNotices, null, () => { ShowRecentNotices(); return Task.CompletedTask; }));
        // The other paired computers: switch from the palette too.
        if (Computer is not null)
            foreach (var other in Computer.Machines.Where(m => m.Id != Computer.Machine?.Id))
                commands.Add(new(Fmt(Tr.Palette_UseComputer, other.Name), null, () => { Computer.Switch(other.Id); return Task.CompletedTask; }));
        // A window showing every computer already has them all; a one-computer run may still open others.
        if (_windows.CanOpen && !Computers.ShowsComputers)
        {
            if (_active.IsRemote)
                commands.Add(new(Tr.Palette_OpenLocal, null, () => OpenWindow(null)));
            foreach (var profile in _settings.Current.Connections.Where(c => c.Name != _active.Profile?.Name))
                commands.Add(new(Fmt(Tr.Palette_OpenProfile, profile.Name), null, () => OpenWindow(profile)));
        }
        Palette.Open(commands);
    }

    /// <summary>
    /// Opens another core in a window of its own (<see cref="IWindowLauncher"/>). One window shows
    /// one core; this one stays as it is.
    /// </summary>
    Task OpenWindow(ConnectionProfile? profile)
    {
        try
        {
            _windows.Open(profile);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ShowError(Fmt(Tr.Notice_NoNewWindow, e.Message));
        }

        return Task.CompletedTask;
    }

    /// <summary>Workspaces a terminal can move to: id and name.</summary>
    public IReadOnlyList<(string Id, string Name)> WorkspaceChoices() => [.. _store.Document.Workspaces.Select(w => (w.Id, w.Name))];

    /// <summary>The workspaces of the computer <paramref name="item"/> is on (membership is that core's label).</summary>
    public IReadOnlyList<(string Id, string Name)> WorkspaceChoices(TerminalItemViewModel item) =>
        [.. StoreOf(item).Document.Workspaces.Select(w => (w.Id, w.Name))];

    /// <summary>The workspace document cannot be written by this build (a newer Peguwire wrote it).</summary>
    public bool IsLayoutReadOnly => _store.IsReadOnly;

    // ---- Panes --------------------------------------------------------------------------

    [RelayCommand]
    private async Task SetPresetAsync(string preset)
    {
        if ((_workspaceId, _tabId) is ({ } w, { } t))
            await _store.UpdateAsync(d => d.WithTab(w, t, x => x.WithPreset(preset)));
    }

    /// <summary>
    /// Closes a pane: in a split it goes and its neighbour takes the room; a single pane is emptied.
    /// Its terminal detaches and keeps running.
    /// </summary>
    [RelayCommand]
    private Task ClosePaneAsync(PaneSlotViewModel slot) => RemovePaneAsync(slot.Index);

    /// <summary>Closes the focused pane (shortcut, palette).</summary>
    public Task CloseFocusedPaneAsync() => Slots.Count > 0 ? RemovePaneAsync(_focusedPane) : Task.CompletedTask;

    async Task RemovePaneAsync(int index)
    {
        var running = index < Slots.Count && ItemOf(Slots[index].Ref) is { IsEnded: false };
        await RemovePaneCoreAsync(index);
        if (running)
            Reached(Tips.KeepsRunning);
    }

    // ---- One-time tips (design 19 §4 D) -------------------------------------------------------

    bool _tipShown;

    /// <summary>
    /// Shows a tip by what it is about (<see cref="Tips"/>), set by the view, which places it: false when what it points at
    /// is not on screen (not laid out yet, a closed drawer), so it waits for the next time.
    /// </summary>
    public Func<string, bool>? ShowTip { get; set; }

    /// <summary>Whether a keyboard is the usual way in here: the palette's chord is taught only then.</summary>
    public bool HasKeyboard { get; init; } = PlatformDefaults.HasKeyboard;

    /// <summary>
    /// The person reached what <paramref name="tip"/> is about: it is shown if it never was on this device, and if no
    /// other was this run (spaced out, never two at once). Counted as seen only once the view showed it.
    /// </summary>
    internal void Reached(string tip)
    {
        if (_tipShown || ShowTip is not { } show || (tip == Tips.Palette && !HasKeyboard) || _settings.Current.TipsSeen?.Contains(tip) == true
            || !show(tip))
            return;
        _tipShown = true;
        _settings.Update(s => s with { TipsSeen = (s.TipsSeen ?? []).Append(tip).ToList() });
    }

    async Task RemovePaneCoreAsync(int index)
    {
        // Closing a lone terminal's pane goes back to the workspace from before (it keeps running).
        if (_loose is not null)
        {
            var before = _beforeLoose;
            Show(before, null, 0);
            return;
        }

        if ((_workspaceId, _tabId) is not ({ } w, { } t))
            return;
        // Focus stays on the same pane (one index lower when a pane before it went); losing it, the one before.
        var focus = _focusedPane >= index ? Math.Max(0, _focusedPane - 1) : _focusedPane;
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.RemovePane(index))))
            Show(w, t, focus);
    }

    // ---- Tabs in a pane (ADR-0020) ----------------------------------------------------------

    /// <summary>A tab clicked: it shows in its pane, which takes focus.</summary>
    [RelayCommand]
    private Task ShowTabAsync(PaneTabViewModel tab) => ShowTabInAsync(tab.Slot.Index, tab.Ref);

    /// <summary>A tab's ×: it leaves the pane and detaches; the program runs on (ADR-0009).</summary>
    [RelayCommand]
    private async Task CloseTabAsync(PaneTabViewModel tab)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t))
            return;
        var (index, reference) = (tab.Slot.Index, tab.Ref);
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.CloseInPane(index, reference))))
            Show(w, t, index);
    }

    /// <summary>How many tabs the focused pane has (one or none: no tabs).</summary>
    public int FocusedTabCount => FocusedSlot?.Tabs.Count ?? 0;

    PaneSlotViewModel? FocusedSlot => Slots.FirstOrDefault(s => s.Index == _focusedPane);

    /// <summary>The next (<paramref name="by"/> 1) or previous (-1) tab of the focused pane, wrapping round.</summary>
    public Task ShowNextTabAsync(int by)
    {
        if (FocusedSlot is not { Tabs.Count: > 1 } slot)
            return Task.CompletedTask;
        var at = Math.Max(0, slot.Tabs.ToList().FindIndex(t => t.IsShown));
        var next = slot.Tabs[((at + by) % slot.Tabs.Count + slot.Tabs.Count) % slot.Tabs.Count];
        return ShowTabInAsync(slot.Index, next.Ref);
    }

    /// <summary>The focused pane's tab <paramref name="number"/> (from 1); nothing past its last.</summary>
    public Task ShowTabNumberAsync(int number) =>
        FocusedSlot is { } slot && number >= 1 && number <= slot.Tabs.Count ? ShowTabInAsync(slot.Index, slot.Tabs[number - 1].Ref) : Task.CompletedTask;

    async Task ShowTabInAsync(int pane, string reference)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t))
            return;
        if (VisibleTab is { } tab && LayoutPlanner.PaneAt(tab, pane) == reference)
        {
            Show(w, t, pane);   // shown already: only focus
            return;
        }

        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.ShowInPane(pane, reference))))
            Show(w, t, pane);
    }

    /// <summary>The toolbar's split buttons: <c>right</c> or <c>down</c>.</summary>
    [RelayCommand]
    private Task SplitAsync(string side) => SplitFocusedAsync(side == "down" ? SplitSide.Bottom : SplitSide.Right);

    /// <summary>
    /// Splits the focused pane: a new pane on <paramref name="side"/>, focused. A pane with tabs gives it
    /// its shown terminal (ADR-0020); otherwise it is empty (pick a terminal for it).
    /// </summary>
    public async Task SplitFocusedAsync(SplitSide side)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t) || VisibleTab is not { } tab)
            return;
        if (tab.SplitOutShown(_focusedPane, side) is not { } split)
        {
            ShowNotice(Fmt(Tr.Notice_MaxPanes, LayoutPresets.MaxPanes));
            return;
        }

        var focus = _focusedPane;
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.SplitOutShown(focus, side)?.Tab ?? x)))
            Show(w, t, split.Pane);
    }

    /// <summary>
    /// A terminal dropped on pane <paramref name="target"/>: on an edge (<paramref name="side"/>) it gets
    /// a new pane there, in the middle it takes the pane. Dragged from another pane of this tab
    /// (<paramref name="fromPane"/>), it moves: that pane closes, or the two swap in the middle. A
    /// terminal shown in this tab already moves the same way. Nothing ends; the panes that lose a
    /// terminal detach it.
    /// <paramref name="address"/> is the pane value (<see cref="PaneRef"/>, from <see cref="PaneRefOf"/> or
    /// the dragged pane), so another computer's terminal drops in too.
    /// </summary>
    public async Task DropAsync(string address, int target, SplitSide? side, int? fromPane, bool asTab = false)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t) || VisibleTab is not { } tab)
            return;
        fromPane ??= Enumerable.Range(0, tab.PaneCount).Cast<int?>().FirstOrDefault(i => LayoutPlanner.PaneAt(tab, i!.Value) == address);
        if (asTab)
        {
            if (tab.StackAt(target).Contains(address) && LayoutPlanner.PaneAt(tab, target) == address)
                return;
            if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.AddToPane(target, address))))
            {
                Show(w, t, target);
                await JoinIfLooseAsync(ItemOf(address), w);
            }
            return;
        }

        if (fromPane == target && side is null)
            return;
        // A new pane is needed unless a whole pane moves (a tab of several leaves its pane behind).
        if (side is { } s && (fromPane is not { } moving || tab.StackAt(moving).Count > 1) && tab.PaneCount >= LayoutPresets.MaxPanes)
        {
            ShowNotice(Fmt(Tr.Notice_MaxPanes, LayoutPresets.MaxPanes));
            return;
        }

        var from = fromPane;
        var edit = (WorkspaceTab x) => Drop(x, address, target, side, from);
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => edit(x).Tab)))
        {
            Show(w, t, edit(tab).Focus);
            await JoinIfLooseAsync(ItemOf(address), w);
        }
    }

    /// <summary>The drop as a pure edit of the tab, and the pane to focus after it.</summary>
    internal static (WorkspaceTab Tab, int Focus) Drop(WorkspaceTab tab, string address, int target, SplitSide? side, int? from)
    {
        // In a hidden tab of some pane: it leaves that pane's tabs first, so it is never in two panes.
        if (from is null && tab.PaneHolding(address) is var held and >= 0 && LayoutPlanner.PaneAt(tab, held) != address)
            tab = tab.CloseInPane(held, address);
        // One tab of several dragged out (ADR-0020): it alone leaves its pane, which stays with the rest.
        if (from is { } source0 && tab.StackAt(source0) is { Count: > 1 } stack && stack.Contains(address))
        {
            tab = tab.CloseInPane(source0, address);
            // On another pane's middle it joins that pane's tabs, so nothing leaves the layout (owner,
            // 2026-12-14); before, it took the pane and sent that pane's terminal to the sidebar.
            if (side is null && source0 != target)
                return (tab.AddToPane(target, address), target);
            from = null;
        }
        if (side is null)
        {
            var displaced = LayoutPlanner.PaneAt(tab, target);
            var swapped = tab.WithPane(target, address);
            if (from is { } f && f != target)
                swapped = swapped.WithPane(f, displaced);
            return (swapped, target);
        }

        // Moving a pane out first frees a place, so a full tab can still rearrange.
        var start = tab;
        var at = target;
        if (from is { } source)
        {
            if (source == target)
                return (tab, target);
            start = tab.RemovePane(source);
            at = target > source ? target - 1 : target;
        }

        return start.SplitPane(at, side.Value, address) is { } split ? (split.Tab, split.Pane) : (tab, target);
    }

    /// <summary>The keyboard's way to move a divider: the focused pane grows or shrinks by a tenth of its split.</summary>
    public async Task GrowFocusedAsync(string dir, double by)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t))
            return;
        var pane = _focusedPane;
        await _store.UpdateAsync(d => d.WithTab(w, t, x => x.GrowPane(pane, dir, by)));
        FocusPane(pane);
    }

    /// <summary>
    /// A divider is being dragged: the panes take the places it would give them, live, and nothing is
    /// stored (<see cref="SetRatioAsync"/> stores it when let go). The dividers are left where they are,
    /// so the one held keeps its pointer capture and its drag vector (measured from the press).
    /// A terminal sends RESIZE only when its columns or rows change, as when the window is resized.
    /// </summary>
    public void PreviewRatio(string path, double ratio)
    {
        if (OnePane || VisibleTab is not { } tab)
            return;
        _heldRatio = (path, ratio);
        PlaceSlots(tab);
    }

    /// <summary>A divider drag ended without a place to store: the panes go back to the document's.</summary>
    public void CancelRatioPreview()
    {
        _heldRatio = null;
        if (VisibleTab is { } tab)
            PlaceSlots(tab);
    }

    /// <summary>Where a dragged divider is held, until it is stored (<see cref="SyncSlots"/> places the panes by it).</summary>
    (string Path, double Ratio)? _heldRatio;

    void PlaceSlots(WorkspaceTab tab)
    {
        var rects = SplitGeometry.Rects(_heldRatio is { } held ? tab.WithRatio(held.Path, held.Ratio).Tree : tab.Tree);
        foreach (var slot in Slots)
            if (rects.TryGetValue(slot.Index, out var rect))
                slot.Rect = rect;
    }

    /// <summary>The sidebar's width on a wide view, dragged by its edge; kept per device.</summary>
    public double SidebarWidth => Math.Clamp(_settings.Current.SidebarWidth ?? SidebarWidths.Default, SidebarWidths.Min, SidebarWidths.Max);

    /// <summary>The sidebar hidden on a wide view; kept per device, as its width is.</summary>
    public bool SidebarHidden => _settings.Current.SidebarHidden == true;

    public void SaveSidebarHidden(bool hidden)
    {
        if (hidden != SidebarHidden)
            _settings.Update(s => s with { SidebarHidden = hidden ? true : null });
    }

    /// <summary>The sidebar's tree folded to its heading; kept per device, as the sidebar's width is.</summary>
    public bool SidebarTreeFolded => _settings.Current.SidebarTreeFolded == true;

    /// <summary>The sidebar's agents folded to their heading; kept per device.</summary>
    public bool SidebarAgentsFolded => _settings.Current.SidebarAgentsFolded == true;

    /// <summary>Keeps the sidebar's folds; written only when one changed.</summary>
    public void SaveSidebarFolds(bool treeFolded, bool agentsFolded)
    {
        if (treeFolded != SidebarTreeFolded || agentsFolded != SidebarAgentsFolded)
            _settings.Update(s => s with { SidebarTreeFolded = treeFolded ? true : null, SidebarAgentsFolded = agentsFolded ? true : null });
    }

    public void SaveSidebarWidth(double width)
    {
        var w = Math.Round(Math.Clamp(width, SidebarWidths.Min, SidebarWidths.Max));
        if (w != SidebarWidth)
            _settings.Update(s => s with { SidebarWidth = w });
    }

    /// <summary>A divider was dragged: stores where it now is.</summary>
    public async Task SetRatioAsync(string path, double ratio)
    {
        try
        {
            if ((_workspaceId, _tabId) is ({ } w, { } t))
                await _store.UpdateAsync(d => d.WithTab(w, t, x => x.WithRatio(path, ratio)));
        }
        finally
        {
            // Stored (or refused): from now on the document places the panes again.
            _heldRatio = null;
            if (VisibleTab is { } tab)
                PlaceSlots(tab);
        }
    }

    /// <summary>Detaches every pane. Called when the window closes; programs keep running.</summary>
    public async Task CloseAsync()
    {
        _closing = true;
        foreach (var slot in Slots)
            Detach(slot);
        await Task.WhenAll(_detaching);
    }
}
