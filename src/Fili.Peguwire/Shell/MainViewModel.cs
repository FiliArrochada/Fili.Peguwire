using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Updates;
using Fili.Peguwire.Workspaces;
using HerdrNet;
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
    readonly CoreAccess _access;

    /// <summary>
    /// Over the window's computers (<see cref="MachineRegistry"/>). Phase A of docs/design/16: everything
    /// still follows the primary computer; later phases spread it over all of them.
    /// </summary>
    public MainViewModel(MachineRegistry computers, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        Pairing.IPhonePairing? phones = null, Pairing.IComputerPairing? computer = null, CoreAccess? access = null,
        Pairing.IComputerJoining? joins = null, SshQuestions? questions = null)
        : this(computers, computers.Primary, settings, ui, views, loggers, updates, windows, phones, computer, access, joins, questions)
    {
    }

    MainViewModel(MachineRegistry computers, Machine primary, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        Pairing.IPhonePairing? phones, Pairing.IComputerPairing? computer, CoreAccess? access, Pairing.IComputerJoining? joins,
        SshQuestions? questions)
    {
        Computers = computers;
        Questions = questions;
        var (connection, terminals, store, active, machines) =
            (primary.Connection, primary.Terminals, primary.Store, primary.Active, primary.Joined);
        _current = primary; // until the saved connections are made (below)
        _access = access ?? CoreAccess.Available;
        Phones = phones;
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
        // The + beside Computers pairs a device (docs/design/17); where nothing pairs, it opens the connections.
        ComputerRows = new ComputersViewModel(computers, () => { if (CanPair) RequestPair(); else OpenSettingsCommand.Execute(null); });
        // Other computers start connecting now, on the UI thread: their state is posted to it, and
        // Avalonia must be up before anything posts (CLAUDE.md). Made before this window listens and
        // picks the computer to show: the one shown last may be a saved connection, and this
        // computer's panes must not attach first only to detach at once.
        computers.Reconcile();
        _current = computers.Find(settings.Current.LastComputer ?? "") ?? primary;
        foreach (var m in computers.All)
            Follow(m);
        computers.Changed += OnComputersChanged;
        ApplyBadges();
        Refresh();

        // A phone that switches computers, or forgets the one in use, shows nothing of the old core:
        // a loss keeps the last view (greyed), but this core is not coming back here.
        if (computer is not null)
        {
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
        machine.Store.Changed += Refresh;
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
            // Its node greys or lights up; in one list its workspaces come or go.
            if (Computers.ShowsComputers && !_refreshing)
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
        _seen.Focused(null);
        _current = machine;
        NewTerminalCommand.NotifyCanExecuteChanged();
        if (_settings.Current.LastComputer != machine.Key)
            _settings.Update(s => s with { LastComputer = machine.Key });
    }

    /// <summary>Every computer's terminals, the primary's first.</summary>
    IEnumerable<TerminalItemViewModel> AllItems => Computers.All.SelectMany(m => m.Terminals.Items);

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
    TerminalItemViewModel? ItemOf(string? pane) =>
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
        if (await _store.UpdateAsync(d => d.AddWorkspace(w, LayoutPlanner.NextWorkspaceName(d), t)))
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
    void ShowError(string text) => ShowNotice(text, error: true);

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
    /// file that could not be read. Long enough to read a path.
    /// </summary>
    public void ShowStartupProblems()
    {
        if (_settings.Problem is { } problem)
            ShowError(problem);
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

    /// <summary>Lets other devices in to this machine's core (desktop); null where that is not offered.</summary>
    public Pairing.IPhonePairing? Phones { get; }

    /// <summary>Joins this device to computers by a pairing code (Android, iOS); null elsewhere.</summary>
    public Pairing.IComputerPairing? Computer { get; }

    /// <summary>Joins this desktop to other computers by a pairing code, each one more computer in the window; null elsewhere.</summary>
    public Pairing.IComputerJoining? Joins { get; }

    /// <summary>What ssh asks while connecting a saved connection (ADR-0016): the view shows each one.</summary>
    public SshQuestions? Questions { get; }

    /// <summary>The joining side of Pair: a desktop's, else a phone's.</summary>
    public Pairing.IComputerPairing? JoinSide => (Pairing.IComputerPairing?)Joins ?? Computer;

    /// <summary>Whether this head pairs at all (either side of docs/design/17).</summary>
    public bool CanPair => Phones is not null || JoinSide is not null;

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

    /// <summary>Opens an agent's terminal from the agents section, as a sidebar row would.</summary>
    [RelayCommand]
    private Task OpenAgentAsync(TerminalItemViewModel? item) => item is null ? Task.CompletedTask : OpenAsync(item);

    /// <summary>The sidebar: workspaces, then <i>Unassigned</i>.</summary>
    public WorkspaceTreeViewModel Tree => Computers.Primary.Tree;

    /// <summary>The current workspace's tabs.</summary>
    public ObservableCollection<TabViewModel> Tabs { get; } = [];

    /// <summary>The visible tab's panes; each is placed by its <see cref="PaneSlotViewModel.Rect"/>, not its position here.</summary>
    public ObservableCollection<PaneSlotViewModel> Slots { get; } = [];

    /// <summary>The visible tab's dividers, for dragging.</summary>
    public ObservableCollection<DividerViewModel> Dividers { get; } = [];

    /// <summary>The layout presets offered for the visible tab.</summary>
    public IReadOnlyList<string> Presets => LayoutPresets.All;

    [ObservableProperty] private object? _selectedNode;
    [ObservableProperty] private TabViewModel? _activeTab;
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

    partial void OnActiveTabChanged(TabViewModel? value)
    {
        if (!_refreshing && value is not null && value.Id != _tabId)
            Show(_workspaceId, value.Id, 0);
    }

    /// <summary>Shows a workspace and tab (null: the first) with a pane focused.</summary>
    void Show(string? workspace, string? tab, int pane)
    {
        (_workspaceId, _tabId, _focusedPane) = (workspace, tab, pane);
        Refresh();
        FocusPane(pane);
    }

    /// <summary>Opens a terminal from the sidebar (<see cref="LayoutPlanner.Place"/>), storing the layout change first.</summary>
    async Task OpenAsync(TerminalItemViewModel item)
    {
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
        var placement = LayoutPlanner.Place(document, pane, membership, _workspaceId, _tabId, _focusedPane);
        if (placement.Change is { } change && !await _store.UpdateAsync(change))
            return;
        Show(placement.Workspace, placement.Tab, placement.Pane);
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
            var workspace = document.Find(_workspaceId) ?? document.Workspaces.FirstOrDefault();
            var tab = workspace?.FindTab(_tabId) ?? workspace?.Tabs.FirstOrDefault();
            if (_store.IsLoaded)
                (_workspaceId, _tabId) = (workspace?.Id, tab?.Id);

            SyncTree(workspace?.Id);
            HasWorkspace = workspace is not null;
            HasTab = tab is not null;
            WorkspaceName = workspace?.Name ?? "";
            SyncTabs(workspace);
            ActiveTab = Tabs.FirstOrDefault(t => t.Id == tab?.Id);
            SyncSlots(tab);

            var all = AllItems.ToList();
            var needYou = all.Count(i => i.State == TerminalDisplayState.NeedsYou);
            WindowTitle = needYou > 0 ? $"{_baseTitle} — {Count(needYou, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}" : _baseTitle;
            Agents.Sync(all);
            SyncTreeSelection();
            (Summary, NeedsYouText) = StatusSummary(all);
            (LiveCount, WorkingCount, NeedsYouCount) = StatusCounts(all);
            HasNeedsYou = NeedsYouText.Length > 0;
            SaveView();
        }
        finally
        {
            _refreshing = false;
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
            // An away computer with nothing listed shows no "Unassigned (0)".
            machine.Tree.Sync(document, machine.Terminals.Items, machine == _current ? currentWorkspace : null,
                emptyUnassigned: !Computers.ShowsComputers || machine.Connection.IsConnected);
        }

        // A phone or a one-computer run: no computer level. A window showing every computer always has
        // it (its + adds a computer, each node's + a workspace there), unless the person chose one list.
        ShowsComputerNodes = Computers.ShowsComputers && !IsOneList;
        if (!Computers.ShowsComputers && Computers.All.Count == 1)
        {
            TreeRoots.SyncTo([.. Computers.Primary.Tree.Groups]);
            return;
        }

        var roots = new List<object>();
        foreach (var machine in Computers.All)
        {
            if (!_nodes.TryGetValue(machine, out var node))
                _nodes[machine] = node = new ComputerNodeViewModel(machine, Computers);
            node.IsCurrent = machine == _current;
            // One list: every connected computer's workspaces side by side, each with its badge; one that
            // is away keeps its node, where its Reconnect is.
            if (IsOneList && machine.Connection.IsConnected)
                roots.AddRange(machine.Tree.Groups);
            else
                roots.Add(node);
        }

        TreeRoots.SyncTo(roots);
    }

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
                machine.SetBadge(settings.LocalBadge, settings.LocalAccent);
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
        if (_supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core || _restoredCore != core)
            return;
        var view = new LastView(_workspaceId, _tabId);
        if (_settings.Current.LastViewByCore.GetValueOrDefault(core) != view)
            _settings.Update(s => s with { LastViewByCore = new(s.LastViewByCore) { [core] = view } });
    }

    void SyncTabs(Workspace? workspace)
    {
        var known = Tabs.ToDictionary(t => t.Id);
        var wanted = new List<TabViewModel>();
        foreach (var (tab, n) in (workspace?.Tabs ?? []).Select((t, n) => (t, n)))
        {
            var vm = known.GetValueOrDefault(tab.Id) ?? new TabViewModel(tab.Id);
            // In reading order: the tab is named after its top-left terminal.
            var shown = tab.Tree.Leaves()
                .Select(i => ItemOf(LayoutPlanner.PaneAt(tab, i)))
                .OfType<TerminalItemViewModel>().ToList();
            vm.Title = tab.Name is { Length: > 0 } name ? name
                : shown.Count > 0 ? shown[0].Title + (shown.Count > 1 ? $" +{shown.Count - 1}" : "")
                : Fmt(Tr.Tab_Default, n + 1);
            var needYou = shown.Count(i => i.State == TerminalDisplayState.NeedsYou);
            var unread = shown.Count(i => i.IsUnread);
            vm.Badge = string.Join(", ", new[] { needYou > 0 ? Fmt(Tr.Tab_BadgeNeedsYou, needYou) : "", unread > 0 ? $"{Tr.Main_Unread} {unread}" : "" }.Where(s => s.Length > 0));
            (vm.NeedsYouCount, vm.UnreadCount) = (needYou, unread);
            vm.HasBadge = vm.Badge.Length > 0;
            vm.BadgeState = needYou > 0 ? TerminalDisplayState.NeedsYou : TerminalDisplayState.Done;
            wanted.Add(vm);
        }

        Tabs.SyncTo(wanted);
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

        // The workspace's colours are set when a pane attaches: a new scheme reattaches what is shown.
        var scheme = _store.Document.Find(_workspaceId)?.Scheme;
        if (scheme != _slotsScheme)
        {
            foreach (var slot in Slots)
                Detach(slot);
            _slotsScheme = scheme;
        }

        var tree = tab?.Tree ?? SplitNode.Leaf(0);
        var count = tab is null ? 0 : tab.PaneCount;
        var rects = SplitGeometry.Rects(tree);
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
            var reuse = free.FirstOrDefault(s => s.Index == i && s.IsEmpty) ?? free.FirstOrDefault(s => s.IsEmpty) ?? free.FirstOrDefault();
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
            if (slot.Ref != pane || slot.Computer != machine)
            {
                Detach(slot);
                (slot.Ref, slot.Computer) = (pane, machine);
                if (machine is not null && address is not null)
                    slot.Pane = Attach(machine, address, wantsFocus: i == _focusedPane);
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

    TerminalPaneViewModel Attach(Machine machine, string address, bool wantsFocus)
    {
        var view = _views();
        view.ColorScheme = _slotsScheme;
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
    }

    // ---- Workspaces -------------------------------------------------------------------------

    [RelayCommand]
    private async Task NewWorkspaceAsync()
    {
        var (w, t) = (WorkspaceDocument.NewId("w-"), WorkspaceDocument.NewId("t-"));
        if (await _store.UpdateAsync(d => d.AddWorkspace(w, LayoutPlanner.NextWorkspaceName(d), t)))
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

    /// <summary>Removes a workspace from the layout: its panes detach, its terminals show as unassigned. Nothing ends.</summary>
    public Task RemoveWorkspaceAsync(string id) => _store.UpdateAsync(d => d.RemoveWorkspace(id));

    /// <summary>
    /// Puts a terminal in a workspace (null: none) with label <c>peguwire.workspace</c>, which other clients
    /// see and may ignore. Labels never touch the program.
    /// </summary>
    public Task MoveToWorkspaceAsync(TerminalItemViewModel item, string? workspaceId) =>
        Report(ActionsOf(item).LabelAsync(item.Address, new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspaceId ?? "" }));

    async Task Report(Task<string?> action)
    {
        if (await action is { } error)
            ShowError(error);
    }

    // ---- Terminal actions (06 §4, P8, P13) -------------------------------------------------

    /// <summary>Sets <c>herdr.seen</c> to the terminal's turn (P8). Explicit, or after focus held for a second.</summary>
    public Task MarkReadAsync(TerminalItemViewModel item) =>
        item.IsUnread ? Report(ActionsOf(item).LabelAsync(item.Address, TerminalLabels.Seen(item.Terminal))) : Task.CompletedTask;

    /// <summary>Pins or unpins (<c>herdr.pinned</c>, shared with other Herdr clients).</summary>
    public Task TogglePinAsync(TerminalItemViewModel item) => Report(ActionsOf(item).LabelAsync(item.Address, TerminalLabels.Pinned(!item.IsPinned)));

    /// <summary>Ends the program. Only from the confirmation dialog (P13, ADR-0009).</summary>
    public Task EndConfirmedAsync(TerminalItemViewModel item) => Report(ActionsOf(item).EndAsync(item.Address));

    /// <summary>Removes a finished terminal's record and empties the panes that showed it. Only from the confirmation dialog.</summary>
    public async Task RemoveConfirmedAsync(TerminalItemViewModel item)
    {
        if (await ActionsOf(item).RemoveAsync(item.Address) is { } error)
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

    /// <summary>Keeps (or stops keeping) a live terminal after its program is lost (<c>terminal.keep</c>).</summary>
    public Task ToggleKeepAsync(TerminalItemViewModel item) => Report(ActionsOf(item).KeepAsync(item.Address, !item.IsKept));

    /// <summary>Names a terminal in Peguwire (document <c>names</c>; the core cannot rename). Blank: the core's name again.</summary>
    public Task RenameTerminalAsync(string address, string name) => _store.UpdateAsync(d => d.WithName(address, name));

    /// <summary>Renames a terminal in its own computer's layout (names live with the terminal's core).</summary>
    public Task RenameTerminalAsync(TerminalItemViewModel item, string name) => StoreOf(item).UpdateAsync(d => d.WithName(item.Address, name));

    /// <summary>Names a tab of the current workspace. Blank: named after its first terminal again.</summary>
    public async Task RenameTabAsync(string tabId, string name)
    {
        name = name.Trim();
        if (_workspaceId is { } w)
            await _store.UpdateAsync(d => d.WithTab(w, tabId, t => t with { Name = name.Length > 0 ? name : null }));
    }

    /// <summary>A tab's stored name, if it has one.</summary>
    public string? TabName(string tabId) => _store.Document.Find(_workspaceId)?.FindTab(tabId)?.Name;

    // ---- Clipboard (06 §5) ---------------------------------------------------------------------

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

    /// <summary>Copies the focused pane's selection.</summary>
    public async Task CopyFocusedAsync()
    {
        if (FocusedPane is { } pane && !await pane.CopyAsync())
            ShowNotice(Tr.Notice_NothingToCopy);
    }

    /// <summary>Pastes into the focused pane as typed input (bracketed when the program asked).</summary>
    public Task PasteFocusedAsync() => FocusedPane?.PasteAsync() ?? Task.CompletedTask;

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
        Connection.RefreshText();
        ComputerList.Refresh();
        OnChordsChanged(Chords);
        Refresh();
    }

    partial void OnChordsChanged(ChordMap value)
    {
        PaletteGesture = value.Gesture(ChordMap.Palette) ?? "";
        PaletteHint = PaletteGesture.Length > 0 ? Fmt(Tr.Main_PaletteHint, PaletteGesture) : "";
    }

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

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(new SettingsViewModel(_settings.Current, saved =>
    {
        var before = _settings.Current;
        // A joined computer removed in Settings takes its key with it.
        foreach (var gone in before.Connections.Where(c => c.Paired is not null && saved.Connections.All(s => s.Paired?.Id != c.Paired.Id)))
            Joins?.Forget(gone.Paired!.Id);
        // Only the window's fields: the last view may have moved on while it was open.
        _settings.Update(s => s with
        {
            Language = saved.Language, Theme = saved.Theme, FontFace = saved.FontFace, FontSize = saved.FontSize, HcPath = saved.HcPath, CheckForUpdates = saved.CheckForUpdates,
            Chords = saved.Chords, Connections = saved.Connections,
            Sidebar = saved.Sidebar, LocalBadge = saved.LocalBadge, LocalAccent = saved.LocalAccent,
        });
        ApplySettings(fontChanged: (before.FontFace, before.FontSize) != (saved.FontFace, saved.FontSize));
        OnPropertyChanged(nameof(Theme));
        SettingsApplied?.Invoke(saved);
    }, onComputer: _access.OnComputer));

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

    /// <summary>The window became active or inactive: an inactive window marks nothing read.</summary>
    public void WindowActive(bool active) => _seen.WindowActive(active);

    // ---- New terminal (P5) ------------------------------------------------------------------

    /// <summary>Raised to show the new-terminal dialog; the view opens it.</summary>
    public event Action<NewTerminalViewModel>? NewTerminalRequested;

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
        var on = StartsOn;
        // Every connected computer may run it (it shows here either way); the focused terminal's first.
        var choices = Computers.All.Where(m => m.Connection.IsConnected)
            .Select(m => new ComputerChoice(m.Key, m.Name, m.Active.IsRemote)).ToList();
        var dialog = new NewTerminalViewModel([.. _store.Document.Workspaces.Select(w => new WorkspaceChoice(w.Id, w.Name))], _workspaceId,
            request => StartTerminalAsync(request, Computers.Find(request.Computer ?? "") ?? on), remote: on.Active.IsRemote,
            computers: choices, computer: on.Key);
        dialog.ComputerChanged += async choice =>
        {
            if (Computers.Find(choice.Key) is not { } machine)
                return;
            var templates = await machine.Actions.TemplatesAsync();
            // Only if it is still the choice: a slower answer for the one before must not land.
            if (dialog.Computer == choice)
                dialog.SetTemplates(templates);
        };
        NewTerminalRequested?.Invoke(dialog);
        var first = await on.Actions.TemplatesAsync();
        if (dialog.Computer is null || dialog.Computer.Key == on.Key)
            dialog.SetTemplates(first);
    }

    /// <summary>Starts the terminal on the computer the request names (else the shown one), then shows it.</summary>
    internal Task<string?> StartTerminalAsync(NewTerminalRequest request) =>
        StartTerminalAsync(request, Computers.Find(request.Computer ?? "") ?? _current);

    /// <summary>
    /// Starts the terminal on <paramref name="on"/>, then shows it here: a new tab, or the focused pane
    /// (an empty one first).
    /// </summary>
    async Task<string?> StartTerminalAsync(NewTerminalRequest request, Machine on)
    {
        // The workspace label names a workspace of the shown computer's layout: only its own core's
        // terminals carry it (membership is that core's label).
        var options = on == _current ? request.Options : request.Options with { Labels = null };
        var (started, error) = await on.Actions.RunAsync(options);
        if (started is null)
            return error ?? Tr.Notice_NotStarted;

        var address = on == _current ? started : PaneRef.Of(started, on.KnownCoreId, _current.KnownCoreId);
        var document = _store.Document;
        if (request.NewTab)
        {
            var w = request.Workspace ?? _workspaceId;
            var t = WorkspaceDocument.NewId("t-");
            var created = w is null || document.Find(w) is null;
            if (created)
                w = WorkspaceDocument.NewId("w-");
            var id = w!;
            if (await _store.UpdateAsync(d => (created ? d.AddWorkspace(id, LayoutPlanner.NextWorkspaceName(d), t) : d.WithWorkspace(id, x => x.AddTab(t)))
                    .WithTab(id, t, x => x.WithPane(0, address))))
                Show(id, t, 0);
            return null;
        }

        var placement = LayoutPlanner.Place(document, address, request.Workspace, _workspaceId, _tabId, _focusedPane);
        if (placement.Change is null || await _store.UpdateAsync(placement.Change))
            Show(placement.Workspace, placement.Tab, placement.Pane);
        return null; // it runs; a layout write that failed only means it shows in the sidebar
    }

    // ---- Navigation and the palette (06 §5) -------------------------------------------------

    /// <summary>Next (+1) or previous (-1) tab of the current workspace, wrapping.</summary>
    public void CycleTab(int by)
    {
        if (Tabs.Count < 2)
            return;
        var i = Tabs.IndexOf(ActiveTab!);
        Show(_workspaceId, Tabs[((i + by) % Tabs.Count + Tabs.Count) % Tabs.Count].Id, 0);
    }

    /// <summary>Moves pane focus to the pane left/right/up/down of the focused one, by where they are on screen.</summary>
    public void FocusPaneBy(int columns, int rows)
    {
        if (VisibleTab is { } tab && SplitGeometry.Neighbour(SplitGeometry.Rects(tab.Tree), _focusedPane, columns, rows) is { } next
            && next < Slots.Count)
            FocusPane(next);
    }

    WorkspaceTab? VisibleTab => _store.Document.Find(_workspaceId)?.FindTab(_tabId);

    /// <summary>Opens the next terminal that needs the person, after the focused one in list order.</summary>
    public Task JumpToNextNeedsYouAsync()
    {
        var waiting = AllItems.Where(i => i.State == TerminalDisplayState.NeedsYou).ToList();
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
            new(Tr.Main_NewTab, null, () => NewTabCommand.ExecuteAsync(null)),
            new(Tr.Main_NewWorkspace, null, () => NewWorkspaceCommand.ExecuteAsync(null)),
            new(Tr.Palette_NextTab, Chords.Gesture(ChordMap.NextTab), () => { CycleTab(1); return Task.CompletedTask; }),
            new(Tr.Palette_PreviousTab, Chords.Gesture(ChordMap.PreviousTab), () => { CycleTab(-1); return Task.CompletedTask; }),
            new(Tr.Palette_NextNeedsYou, Chords.Gesture(ChordMap.NextNeedsYou), JumpToNextNeedsYouAsync),
            new(Tr.Palette_MarkRead, Chords.Gesture(ChordMap.MarkRead), MarkFocusedReadAsync),
            new(Tr.Palette_Copy, Chords.Gesture(ChordMap.Copy), CopyFocusedAsync),
            new(Tr.Palette_Paste, Chords.Gesture(ChordMap.Paste), PasteFocusedAsync),
            new(Tr.Palette_Settings, null, () => { OpenSettingsCommand.Execute(null); return Task.CompletedTask; }),
            new(Tr.Palette_CheckUpdates, null, () => Updates.CheckNowCommand.ExecuteAsync(null)),
            new(Tr.Palette_About, null, () => { AboutRequested?.Invoke(); return Task.CompletedTask; }),
        };
        // One pane at a time (a phone): moving between panes, and nothing that edits the shared layout,
        // which a desktop shows as splits (docs/design/18, UX-007).
        if (OnePane)
        {
            commands.Add(new(Tr.Main_NextPane, null, () => { CyclePane(1); return Task.CompletedTask; }));
            commands.Add(new(Tr.Main_PreviousPane, null, () => { CyclePane(-1); return Task.CompletedTask; }));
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

    // ---- Tabs and panes ---------------------------------------------------------------------

    [RelayCommand]
    private async Task NewTabAsync()
    {
        var t = WorkspaceDocument.NewId("t-");
        if (_workspaceId is not { } w)
        {
            w = WorkspaceDocument.NewId("w-");
            if (await _store.UpdateAsync(d => d.AddWorkspace(w, LayoutPlanner.NextWorkspaceName(d), t)))
                Show(w, t, 0);
            return;
        }

        if (await _store.UpdateAsync(d => d.WithWorkspace(w, x => x.AddTab(t))))
            Show(w, t, 0);
    }

    [RelayCommand]
    private async Task CloseTabAsync(TabViewModel tab)
    {
        if (_workspaceId is not { } w)
            return;
        var index = Tabs.IndexOf(tab);
        var next = tab.Id == _tabId ? Tabs.ElementAtOrDefault(index + 1) ?? Tabs.ElementAtOrDefault(index - 1) : ActiveTab;
        if (await _store.UpdateAsync(d => d.WithWorkspace(w, x => x.RemoveTab(tab.Id))))
            Show(w, next?.Id, 0);
    }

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
        if ((_workspaceId, _tabId) is not ({ } w, { } t))
            return;
        // Focus stays on the same pane (one index lower when a pane before it went); losing it, the one before.
        var focus = _focusedPane >= index ? Math.Max(0, _focusedPane - 1) : _focusedPane;
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.RemovePane(index))))
            Show(w, t, focus);
    }

    /// <summary>The toolbar's split buttons: <c>right</c> or <c>down</c>.</summary>
    [RelayCommand]
    private Task SplitAsync(string side) => SplitFocusedAsync(side == "down" ? SplitSide.Bottom : SplitSide.Right);

    /// <summary>Splits the focused pane: a new, empty pane on <paramref name="side"/>, focused (pick a terminal for it).</summary>
    public async Task SplitFocusedAsync(SplitSide side)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t) || VisibleTab is not { } tab)
            return;
        if (tab.SplitPane(_focusedPane, side, null) is not { } split)
        {
            ShowNotice(Fmt(Tr.Notice_MaxPanes, LayoutPresets.MaxPanes));
            return;
        }

        var focus = _focusedPane;
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => x.SplitPane(focus, side, null)?.Tab ?? x)))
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
    public async Task DropAsync(string address, int target, SplitSide? side, int? fromPane)
    {
        if ((_workspaceId, _tabId) is not ({ } w, { } t) || VisibleTab is not { } tab)
            return;
        fromPane ??= Enumerable.Range(0, tab.PaneCount).Cast<int?>().FirstOrDefault(i => LayoutPlanner.PaneAt(tab, i!.Value) == address);
        if (fromPane == target && side is null)
            return;
        if (side is { } s && fromPane is null && tab.PaneCount >= LayoutPresets.MaxPanes)
        {
            ShowNotice(Fmt(Tr.Notice_MaxPanes, LayoutPresets.MaxPanes));
            return;
        }

        var from = fromPane;
        var edit = (WorkspaceTab x) => Drop(x, address, target, side, from);
        if (await _store.UpdateAsync(d => d.WithTab(w, t, x => edit(x).Tab)))
            Show(w, t, edit(tab).Focus);
    }

    /// <summary>The drop as a pure edit of the tab, and the pane to focus after it.</summary>
    internal static (WorkspaceTab Tab, int Focus) Drop(WorkspaceTab tab, string address, int target, SplitSide? side, int? from)
    {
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

    /// <summary>A divider was dragged: stores where it now is.</summary>
    public async Task SetRatioAsync(string path, double ratio)
    {
        if ((_workspaceId, _tabId) is ({ } w, { } t))
            await _store.UpdateAsync(d => d.WithTab(w, t, x => x.WithRatio(path, ratio)));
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
