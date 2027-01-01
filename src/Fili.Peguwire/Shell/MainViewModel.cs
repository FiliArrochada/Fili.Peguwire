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
using static Fili.Peguwire.Common.ShellCommand;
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
    readonly SettingsStore _settings;
    readonly IUiDispatcher _ui;
    readonly Func<ITerminalView> _views;
    readonly ILoggerFactory _loggers;
    readonly ILogger _logger;
    readonly SeenTracker _seen;
    readonly List<Task> _detaching = [];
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
    readonly AgentPrograms _programs;

    /// <inheritdoc cref="AgentPrograms.RecheckEvery"/>
    internal TimeSpan RecheckEvery { get => _programs.RecheckEvery; set => _programs.RecheckEvery = value; }

    /// <summary>How many entries <see cref="AgentPrograms"/> keeps about terminals (tests: none once they are gone).</summary>
    internal int ProgramsKept => _programs.Kept;

    /// <summary>
    /// Over the window's computers (<see cref="MachineRegistry"/>). Rows, panes and the agents list
    /// span them all (docs/design/16); a pane may show another computer's terminal (<see cref="PaneRef"/>).
    /// </summary>
    public MainViewModel(MachineRegistry computers, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        IEnumerable<Transport.IPairingMethod>? pairingMethods = null, Pairing.IComputerPairing? computer = null, CoreAccess? access = null,
        Pairing.IComputerJoining? joins = null, SshQuestions? questions = null, ILocalProcesses? processes = null,
        Func<Machine, MailStore>? mailStores = null, Func<Machine, AsksStore>? asksStores = null, Func<Machine, BoardStore>? boardStores = null,
        Func<Machine, LeasesStore>? leasesStores = null)
        : this(computers, computers.Primary, settings, ui, views, loggers, updates, windows, pairingMethods, computer, access, joins, questions, processes, mailStores, asksStores, boardStores, leasesStores)
    {
    }

    MainViewModel(MachineRegistry computers, Machine primary, SettingsStore settings, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, IWindowLauncher windows,
        IEnumerable<Transport.IPairingMethod>? pairingMethods, Pairing.IComputerPairing? computer, CoreAccess? access, Pairing.IComputerJoining? joins,
        SshQuestions? questions, ILocalProcesses? processes, Func<Machine, MailStore>? mailStores,
        Func<Machine, AsksStore>? asksStores, Func<Machine, BoardStore>? boardStores, Func<Machine, LeasesStore>? leasesStores)
    {
        Computers = computers;
        _processes = processes;
        _makeMailStore = mailStores;
        _makeAsksStore = asksStores;
        _makeBoardStore = boardStores;
        _makeLeasesStore = leasesStores;
        Questions = questions;
        var (connection, terminals, store, active, machines) =
            (primary.Connection, primary.Terminals, primary.Store, primary.Active, primary.Joined);
        _current = primary; // until the saved connections are made (below)
        _access = access ?? CoreAccess.Available;
        _programs = new AgentPrograms(processes, _access);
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
        MachinesPane = new MachinesPaneViewModel(machines);
        Sidebar = new SidebarTreeViewModel(computers, settings);
        _baseTitle = active.Profile is { } p ? $"Peguwire · {p.Name}" : "Peguwire";
        _windowTitle = _baseTitle;
        _settings = settings;
        Agents.Pace = new UsagePace(settings); // a long window's forecast from the last day's use (design 34)
        _showsPasture = settings.Current.PastureAtStart == true; // Settings: open on the Pasture
        _ui = ui;
        Notices = new NoticesViewModel(ui);
        _views = views;
        _loggers = loggers;
        _logger = loggers.CreateLogger<MainViewModel>();
        _alerts = new WindowAlerts(settings, _logger, ui, (notice, action) => Notices.Show(notice, action: action), () => Companion is not null,
            () => FocusedTerminal, item => OwnerOf(item).KnownCoreId, ShowBoth, item => OpenAsync(item));
        _lifecycle = new TerminalLifecycle(computers, _logger, OwnerOf, ActionsOf, ShowError, (text, showFor) => ShowNotice(text, showFor),
            item => _alerts.Acted(item, Sessions.AdviceEvents.StartedFresh), ReplaceLoose);
        Connection = connection;
        Terminals = terminals;
        // What counts as read follows the panes, which show the current computer's terminals.
        // Keyed by pane value: a pane may show another computer's terminal (phase D).
        _seen = new SeenTracker(ui.PostAfter, p => ItemOf(p)?.IsUnread == true, p =>
        {
            if (ItemOf(p) is { } item)
                Fire(MarkReadAsync(item), "MarkReadAsync");
        });
        Chords = new ChordMap(settings.Current.Chords);
        // Step 4 only where this device lets others in (a computer); it ticks once any way in lists a device.
        GetStarted = new GetStartedViewModel(settings, () => NewTerminalCommand.ExecuteAsync(null), () => View?.ShowStates(),
            PairingMethods.Count > 0 ? () => RequestPair() : null);
        CheckPaired();
        // The + beside Computers pairs a device (docs/design/17); where nothing pairs, it opens the connections.
        ComputerRows = new ComputersViewModel(computers, () => { if (CanPair) RequestPair(); else OpenSettingsCommand.Execute(null); });
        // Other computers start connecting now, on the UI thread: their state is posted to it, and
        // Avalonia must be up before anything posts (CLAUDE.md). Made before this window listens and
        // picks the computer to show: the one shown last may be a saved connection, and this
        // computer's panes must not attach first only to detach at once.
        computers.Reconcile();
        // Never one the person disconnected (D124): it has nothing to show.
        _current = computers.Find(settings.Current.LastComputer ?? "") is { IsOff: false } last ? last : primary;
        // Saved templates (design 33 §4.5): a copy on each computer's core, kept in step, shown merged.
        SavedTemplates = new SavedTemplatesSync(() => _templateStores.Values.ToList());
        _newTerminals = new NewTerminalFlow(computers, settings, ui, SavedTemplates, (request, on) => StartTerminalAsync(request, on),
            dialog => View?.ShowNewTerminal(dialog), editor => View?.ShowTemplateEditor(editor), notice => ShowNotice(notice));
        Proposals = new ProposalDesk(ui, computers, settings, _newTerminals, _access, processes, () => Companion is not null, () => Speaker,
            item => OpenAsync(item), () => View, FocusShown);
        // A link request (peguwire link) is this window's to act on only where its links reach that core: this
        // computer's own, the core the bridge and the joined computers' keys belong to (design 21 §9.1).
        AskList = new AskList(item => OpenAsync(item), error => ShowError(error),
            (machine, computer) => Links is null || machine != Computers.Local ? LinkReach.Elsewhere
                : JoinSide?.Machines.Any(m => m.Name == computer) == true ? LinkReach.Here : LinkReach.NotJoined,
            computer => View?.ShowLinkAsync(computer) ?? Task.CompletedTask,
            text => UseClipboardAsync(() => View?.CopyText(text) ?? Task.CompletedTask));
        // This computer, or the only one shown, is "this computer"; another is named.
        Rebooted = new RebootedOffer(ReviewRebootedAsync, m => m == Computers.Local || Computers.All.Count() <= 1);
        _settingsFlow = new SettingsFlow(settings, () => computers.All, Joins, () => Links);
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
        machine.Terminals.Synced += () => _programs.Remember(machine);
        // After a restart, one offer to start again what it ended (design 36 §5, D91).
        machine.Terminals.Synced += () => Rebooted.Seen(machine);
        machine.Terminals.Gone += gone => SayGone(machine, gone, DateTimeOffset.UtcNow);
        machine.Store.Changed += Refresh;
        _templateStores[machine] = new SavedTemplatesStore(machine.Supervisor, _ui, _loggers.CreateLogger<SavedTemplatesStore>());
        // Agents asking the person to look (peguwire flag, design 21 §5): shown with the terminal's name, so
        // again as the terminals list.
        var asks = _makeAsksStore?.Invoke(machine) ?? new AsksStore(machine.Supervisor, _ui, _loggers.CreateLogger<AsksStore>());
        // Mail between agents (peguwire mail): only how many wait for each terminal, never their words (D84); the one
        // message written is the person's answer to a question (D117).
        var mail = _makeMailStore?.Invoke(machine) ?? new MailStore(machine.Supervisor, _ui, _loggers.CreateLogger<MailStore>());
        AskList.Follow(machine, asks, mail);
        // The board (peguwire board, design 38): read for its page and the companion's counts, never written.
        var board = _makeBoardStore?.Invoke(machine) ?? new BoardStore(machine.Supervisor, _ui, _loggers.CreateLogger<BoardStore>());
        _boardStores[machine] = board;
        // Leases (peguwire lease, design 39): read for the Board page alone, never written.
        _leasesStores[machine] = _makeLeasesStore?.Invoke(machine) ?? new LeasesStore(machine.Supervisor, _ui, _loggers.CreateLogger<LeasesStore>());
        board.Changed += Refresh;
        _mailStores[machine] = mail;
        _asksStores[machine] = asks;
        asks.Changed += Refresh;
        mail.Changed += Refresh;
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
        Sidebar.Keep(Computers.All);
        // A computer that left no longer counts among the saved templates' copies.
        foreach (var gone in _templateStores.Keys.Where(m => !Computers.All.Contains(m)).ToList())
            _templateStores.Remove(gone);
        AskList.Keep(Computers.All);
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
        (_loose, _beforeLoose, _both) = (null, null, null);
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
    /// computer, not twice. Should that computer drop, they come back here, still reachable this way; one the
    /// person disconnected shows them nowhere (D124).
    /// </summary>
    internal IEnumerable<TerminalItemViewModel> ShownItems(Machine machine) =>
        machine.IsOff ? [] : machine.Terminals.Items.Where(item => !Computers.ListedElsewhere(machine, item.Address));

    /// <summary>
    /// A pane value naming a terminal no pane shows: one of a computer the person disconnected, reached directly or
    /// through another core's machine (D124). Its pane stays empty and its tab goes.
    /// </summary>
    bool OffPane(string pane) =>
        Resolve(pane) is ({ } machine, var address) && (machine.IsOff || Computers.Reached(machine, address)?.IsOff == true);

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

    /// <summary>The short message about the last action, and the ones before it (<see cref="NoticesViewModel"/>).</summary>
    public NoticesViewModel Notices { get; }

    [RelayCommand]
    private void ShowRecentNotices() => View?.ShowRecentNotices();

    /// <summary>The view, once it has attached itself: what only it can do (<see cref="IShellView"/>).</summary>
    public IShellView? View { get; private set; }

    /// <summary>The view attaches itself once its view model is set.</summary>
    public void Attach(IShellView view) => View = view;

    /// <summary>A dialog could not open: say so, and log what happened (type and message, no content).</summary>
    public void ReportDialogFailure(Exception e)
    {
        _logger.LogError(e, "A dialog failed to open");
        ShowError(Fmt(Tr.Main_DialogFailed, e.Message));
    }

    /// <summary>
    /// Runs work nobody waits for (a chord, a drop, a handler): a failure is logged and shown as an error, never
    /// lost and never fatal. The error is shown on the UI thread, whichever thread the work ended on.
    /// </summary>
    public async void Fire(Task work, string what)
    {
        try
        {
            await work;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "{What} failed", what);
            var text = Fmt(Tr.Main_ActionFailed, e.Message);
            _ui.Post(() => ShowError(text));
        }
    }

    /// <summary>Something did not work: shown until dismissed, and kept.</summary>
    internal void ShowError(string text) => ShowNotice(text, error: true);

    void ShowNotice(string text, TimeSpan? showFor = null, bool error = false) => Notices.Show(text, showFor, error);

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


    /// <summary>The *Get started* card (design 19 §4 A), in the empty pane area and from the palette.</summary>
    public GetStartedViewModel GetStarted { get; }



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
    void ShowAbout() => View?.ShowAbout();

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


    /// <summary>
    /// Opens the Pair dialog: the + beside Computers, the palette, the banner's button, or a
    /// scanned link (which only fills in the code: joining still waits for Pair).
    /// </summary>
    public void RequestPair(string? link = null)
    {
        if (CanPair)
            View?.ShowPair(link);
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

    /// <summary>The status bar's counts of every terminal shown, and the app icon's badge (<see cref="StatusBarViewModel"/>).</summary>
    public StatusBarViewModel StatusBar { get; } = new();

    /// <summary>The status bar's reminder of the palette chord: "Ctrl+Shift+P  commands".</summary>
    [ObservableProperty] private string _paletteHint = "";

    /// <summary>The palette's chord alone ("Ctrl+Shift+P"), shown beside a keyboard; empty when none is bound.</summary>
    [ObservableProperty] private string _paletteGesture = "";

    partial void OnSelectedNodeChanged(object? value)
    {
        if (_refreshing || _closing)
            return;
        switch (value)
        {
            case TerminalItemViewModel item:
                Fire(OpenAsync(item), "OpenAsync");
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
        (_loose, _beforeLoose, _both) = (null, null, null);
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

        if (_loose is null && _both is null)
            _beforeLoose = _workspaceId;
        (_loose, _both) = (pane, null);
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

    // ---- Two terminals side by side, outside every layout (D103) ------------------------------

    /// <summary>The two terminals *Show both* put side by side (pane values of the shown computer), or null.</summary>
    (string First, string Second)? _both;

    /// <summary>The id of the two-pane layout *Show both* makes: never stored, never a workspace's.</summary>
    const string BothTabId = "peguwire-both";

    /// <summary>
    /// *Show both* (a shared-tree notice, design 26 §3.3): the two terminals side by side, loose, wherever they
    /// are (owner, 2026-12-24, D103): no workspace's layout is written, as for a lone terminal; opening a
    /// workspace or closing a pane ends it, and the workspace from before comes back. A terminal another
    /// computer's core never reached cannot be shown here: then the first is opened as usual.
    /// </summary>
    internal void ShowBoth(TerminalItemViewModel first, TerminalItemViewModel second)
    {
        var owner = OwnerOf(first);
        if (OwnerOf(second) != owner && LoosePane(OwnerOf(second), second.Address) is null)
        {
            Fire(OpenAsync(first), "OpenAsync");
            return;
        }
        if (owner != _current && LoosePane(owner, first.Address) is null)
            SetCurrent(owner);
        if (LoosePane(owner, first.Address) is not { } a || LoosePane(OwnerOf(second), second.Address) is not { } b || a == b)
        {
            Fire(OpenAsync(first), "OpenAsync");
            return;
        }

        ShowsPasture = false;
        if (_loose is null && _both is null)
            _beforeLoose = _workspaceId;
        (_loose, _loosePending) = (null, null);
        _both = (a, b);
        (_workspaceId, _tabId, _focusedPane) = (null, null, 0);
        Refresh();
        FocusPane(0);
    }

    /// <summary>The two-pane layout *Show both* made, while both terminals are still there; else null, and the workspace from before comes back.</summary>
    WorkspaceTab? BothShown()
    {
        if (_both is not ({ } a, { } b))
            return null;
        if (Resolve(a) is ({ } m1, var x1) && m1.Terminals.Find(x1) is { IsEnded: false }
            && Resolve(b) is ({ } m2, var x2) && m2.Terminals.Find(x2) is { IsEnded: false }
            && WorkspaceTab.Create(BothTabId).WithPane(0, a).SplitPane(0, SplitSide.Right, b) is { Tab: var tab })
            return tab;
        (_both, _workspaceId) = (null, _workspaceId ?? _beforeLoose);
        _beforeLoose = null;
        return null;
    }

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
            var both = loose is null ? BothShown() : null;
            IsLoose = loose is not null || both is not null;
            var workspace = IsLoose ? null : document.Find(_workspaceId) ?? document.Workspaces.FirstOrDefault();
            // A workspace is one layout: its first stored tab (extra ones from older builds are ignored).
            // A lone terminal has a one-pane layout of its own, and *Show both* a two-pane one, made here and never stored.
            var tab = loose is not null ? WorkspaceTab.Create(LooseTabId).WithPane(0, loose) : both ?? workspace?.Tabs.FirstOrDefault();
            if (_store.IsLoaded && !IsLoose)
                (_workspaceId, _tabId) = (workspace?.Id, tab?.Id);

            SyncTree(workspace?.Id);
            HasWorkspace = workspace is not null;
            HasTab = tab is not null;
            WorkspaceName = loose is not null ? Tr.Workspaces_None : both is not null ? Tr.Main_SideBySide : workspace?.Name ?? "";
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
            // A computer the person disconnected has no farm, house or sheep (D124).
            Pasture.Sync(Computers.All.Where(m => !m.IsOff).Select(m => ((Connection.Machine?)m, m.Tree)), includeAgentsWithoutStatus: true);
            // A phone or a page paired with nothing has no core to draw: no house, no Reconnect.
            // Each farm's field shows its board's queue (design 40), read as the Board page reads it.
            Valley.Sync(Computers.All.Where(m => !m.IsOff && m.Connection.HasCore && Computers.DuplicateOf(m) is null), all, Pasture.Paddocks, DateTimeOffset.UtcNow,
                m => _boardStores.GetValueOrDefault(m)?.Document);
            SyncTreeSelection();
            StatusBar.Sync(all);
            _alerts.Check(all, ShowsPasture);
            SaveView();
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>
    /// Each computer's names, mail and asks on its terminal rows from its own documents; then the tree
    /// (<see cref="Sidebar"/>), and the computers it left out to the Machines pane.
    /// </summary>
    void SyncTree(string? currentWorkspace)
    {
        foreach (var machine in Computers.All)
        {
            var document = machine.Store.Document;
            var waiting = _mailStores.TryGetValue(machine, out var mail)
                ? MailStore.Waiting(mail.Document, machine.Terminals.Items.Select(i => i.Terminal).ToList(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                : null;
            var asked = _asksStores.TryGetValue(machine, out var asks) ? asks.Document.Asks : null;
            // The board's counts go on the lead's row alone, resolved now as the command resolves it (D86).
            var lead = TerminalRoles.Holder(machine.Terminals.Items, BoardDocument.LeadRole, i => i.Terminal.Labels, i => !i.IsEnded, i => i.Address);
            var counts = lead is not null && _boardStores.TryGetValue(machine, out var board)
                ? BoardStore.Counts(board.Document, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                : null;
            foreach (var item in machine.Terminals.Items)
            {
                item.SetDisplayName(document.Names.GetValueOrDefault(item.Address));
                item.SetWaitingMail(waiting?.GetValueOrDefault(item.Address) ?? 0);
                item.SetAskWaiting(asked?.GetValueOrDefault(item.Address)?.Wants);
                item.SetBoard(item == lead ? counts : null);
            }
        }

        var (away, awayCores) = Sidebar.Sync(_current, currentWorkspace, m => ShownItems(m).ToList());
        MachinesPane.SyncAway(away, awayCores); // its heading counts them, whether or not one came or went
    }

    /// <summary>The sidebar's tree: workspaces, computer nodes and loose terminals (docs/design/16).</summary>
    public SidebarTreeViewModel Sidebar { get; }

    /// <summary>The sidebar's Machines pane (D99): the core's machines and this window's computers that are not connected.</summary>
    public MachinesPaneViewModel MachinesPane { get; }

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
        if (_supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core || _restoredCore != core || _loose is not null || _both is not null)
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
            // One of a computer the person disconnected: the pane shows nothing at all (D124).
            var off = pane is not null && OffPane(pane);
            var (machine, address) = pane is null || off ? (null, null) : Resolve(pane);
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
            slot.Note = pane is not null && machine is null && !off ? Fmt(Tr.Pane_UnknownComputer, Resolve(pane).Address) : "";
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
            // A disconnected computer's terminal has no tab either (D124).
            SyncTabs(slot, tab!.StackAt(i).Where(r => !OffPane(r)).ToList(), pane);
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
        view.ConfirmPaste = (lines, characters) => View?.ConfirmPasteAsync(address, lines, characters) ?? Task.FromResult(false);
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
        _alerts.NoteOpened();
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
        Pasture.Watch(FocusedTerminal, _alerts.InFront);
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
        _alerts.NoteOpened();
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
    /// Gives <paramref name="item"/> the role <paramref name="text"/> (design 35, D86), or takes its role away
    /// when empty. Refused when it is not a role, or when another live terminal on the same computer holds
    /// it: the person takes it from that one first, so no message is ever redirected without their word.
    /// </summary>
    public Task SetRoleAsync(TerminalItemViewModel item, string text) => Report(SetRoleCoreAsync(item, text));

    internal Task<string?> SetRoleCoreAsync(TerminalItemViewModel item, string text)
    {
        if (TerminalRoles.Normalize(text) is not { } role)
            return Task.FromResult<string?>(Fmt(Tr.Role_Invalid, text.Trim(), TerminalRoles.MaxLength));
        if (role.Length > 0 && TerminalRoles.Holder(OwnerOf(item).Terminals.Items.Where(t => t != item), role,
                t => t.Terminal.Labels, t => t.Terminal.IsLive, t => t.Address) is { } holder)
            return Task.FromResult<string?>(Fmt(Tr.Role_Taken, holder.Title, role));
        return ActionsOf(item).LabelAsync(item.Address, TerminalLabels.Role(role));
    }

    /// <inheritdoc cref="TerminalLifecycle.EndConfirmedAsync"/>
    public Task EndConfirmedAsync(TerminalItemViewModel item, bool remove = false) => _lifecycle.EndConfirmedAsync(item, remove);

    /// <inheritdoc cref="TerminalLifecycle.EndWait"/>
    internal TimeSpan EndWait { get => _lifecycle.EndWait; set => _lifecycle.EndWait = value; }

    /// <inheritdoc cref="TerminalLifecycle.SayGone"/>
    internal void SayGone(Machine machine, IReadOnlyList<Terminal> gone, DateTimeOffset now) => _lifecycle.SayGone(machine, gone, now);

    /// <inheritdoc cref="TerminalLifecycle.RemoveConfirmedAsync"/>
    public Task RemoveConfirmedAsync(TerminalItemViewModel item) => _lifecycle.RemoveConfirmedAsync(item);

    /// <inheritdoc cref="TerminalLifecycle.StartAgainAsync"/>
    public Task StartAgainAsync(TerminalItemViewModel item) => _lifecycle.StartAgainAsync(item);

    /// <summary>The offer to start again what a computer's restart ended (design 36 §5).</summary>
    public RebootedOffer Rebooted { get; }

    /// <summary>
    /// The offer's confirmation: each terminal a restart ended, and why any cannot resume; on a yes, *Start again*
    /// for each that can, as from its own menu (the person's press, so each ended record goes once its new one
    /// runs, ADR-0009). The first failure is shown.
    /// </summary>
    async Task ReviewRebootedAsync(Machine machine)
    {
        var ended = RebootedOffer.Ended(machine);
        if (ended.Count == 0 || View is not { } view)
            return;
        var question = Shell.Questions.Rebooted(ended, _lifecycle.NotResumable);
        if (!await view.ConfirmAsync(question, Tr.Rebooted_Confirm))
            return;
        string? first = null;
        foreach (var item in ended.Where(t => _lifecycle.NotResumable(t) is null))
            first ??= await _lifecycle.StartAgainCoreAsync(item);
        if (first is not null)
            ShowError(first);
    }

    /// <inheritdoc cref="TerminalLifecycle.StartAllAgainAsync"/>
    public Task StartAllAgainAsync(WorkspaceGroupViewModel group) => _lifecycle.StartAllAgainAsync(group);

    [RelayCommand]
    private Task StartAgain(TerminalItemViewModel? item) => item is null ? Task.CompletedTask : StartAgainAsync(item);

    /// <inheritdoc cref="TerminalLifecycle.NotResumable"/>
    public string? NotResumable(TerminalItemViewModel item) => _lifecycle.NotResumable(item);

    /// <inheritdoc cref="TerminalLifecycle.PlanStartFresh"/>
    public StartFresh.Plan? PlanStartFresh(TerminalItemViewModel item, DateTimeOffset now) => _lifecycle.PlanStartFresh(item, now);

    /// <inheritdoc cref="TerminalLifecycle.StartFreshConfirmedAsync"/>
    public Task StartFreshConfirmedAsync(TerminalItemViewModel item, StartFresh.Plan plan) => _lifecycle.StartFreshConfirmedAsync(item, plan);

    /// <summary>End, remove, Start again and Start fresh (<see cref="TerminalLifecycle"/>).</summary>
    readonly TerminalLifecycle _lifecycle;

    /// <summary>A terminal started in <paramref name="old"/>'s place takes it on screen too when it was shown on its own.</summary>
    void ReplaceLoose(Machine owner, string old, string started)
    {
        if (_loose is not null && _loose == LoosePane(owner, old))
            _loose = _loosePending = LoosePane(owner, started) ?? started;
    }

    /// <summary>Keeps (or stops keeping) a live terminal after its program is lost (<c>terminal.keep</c>).</summary>
    public Task ToggleKeepAsync(TerminalItemViewModel item) => Report(ActionsOf(item).KeepAsync(item.Address, !item.IsKept));

    /// <summary>Names a terminal in Peguwire (document <c>names</c>; the core cannot rename). Blank: the core's name again.</summary>
    public Task RenameTerminalAsync(string address, string name) => _store.UpdateAsync(d => d.WithName(address, name));

    /// <summary>Renames a terminal in its own computer's layout (names live with the terminal's core).</summary>
    public Task RenameTerminalAsync(TerminalItemViewModel item, string name) => StoreOf(item).UpdateAsync(d => d.WithName(item.Address, name));

    // ---- Clipboard ---------------------------------------------------------------------------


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
    public void PressKey(ChordKey key, ChordModifiers with = ChordModifiers.None, string? symbol = null)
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
    [ObservableProperty] private Chord? _splitRightKey;

    [ObservableProperty] private Chord? _splitDownKey;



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
        View?.ApplySettings(_settings.Current);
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
        View?.ApplySettings(_settings.Current);
        ApplyLanguage(chosen: true);
    }

    /// <summary>
    /// The language saved is the one in use: every word the app shows follows at once, whether or not a view
    /// is attached (<see cref="IShellView.ApplySettings"/> is the theme and motion). Only a new choice switches it, so saving other settings never
    /// touches the language in use.
    /// </summary>
    void ApplyLanguage(bool chosen)
    {
        if (!chosen)
            return;
        var before = Localization.Localizer.Instance.Current;
        Localization.Localizer.Instance.SetLanguage(_settings.Current.Language);
        if (Localization.Localizer.Instance.Current != before)
            RefreshLanguage();
        OnLanguageShown();
    }

    /// <summary>The language button's flag and words follow the language in use.</summary>
    void OnLanguageShown()
    {
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(LanguageFlag));
        OnPropertyChanged(nameof(LanguageTip));
    }


    readonly SettingsFlow _settingsFlow;

    /// <inheritdoc cref="SettingsFlow.Compare"/>
    [RelayCommand]
    private void OpenCompare() => View?.ShowCompare(_settingsFlow.Compare());

    /// <summary>
    /// <paramref name="machine"/>'s Board page (design 38 §5), read again whenever its board, terminals or asks change
    /// while it is open. Show goes to a terminal by the usual rules; nothing else on it acts.
    /// </summary>
    internal void OpenBoard(Machine machine)
    {
        if (View is not { } view || !_boardStores.TryGetValue(machine, out var store))
            return;
        var page = new BoardViewModel(machine.Name, () => store.Document, () => machine.Terminals.Items.ToList(), TimeProvider.System, item => OpenAsync(item),
            _leasesStores.TryGetValue(machine, out var leases) ? () => leases.Document : null);
        // After the handlers that set each row's ask, which run on the same change.
        void Again() => _ui.Post(page.Refresh);
        store.Changed += Again;
        if (leases is not null)
            leases.Changed += Again;
        machine.Terminals.Synced += Again;
        if (_asksStores.TryGetValue(machine, out var asks))
            asks.Changed += Again;
        _ = store.RefreshAsync();
        if (leases is not null)
            _ = leases.RefreshAsync();
        view.ShowBoard(page, () =>
        {
            store.Changed -= Again;
            if (leases is not null)
                leases.Changed -= Again;
            machine.Terminals.Synced -= Again;
            if (asks is not null)
                asks.Changed -= Again;
        });
    }

    /// <summary>
    /// A ready item on a farm's field, from its card (design 40 §4, D125: "Dialog, prefilled"): New terminal › Agent on
    /// that computer, its task the item framed by its place on the board, its folder the lead's when known. The person
    /// picks the agent, sees the line word for word and starts it; nothing is marked given (the lead does that).
    /// </summary>
    internal Task StartOnWorkAsync(Machine machine, global::Fili.Peguwire.Pasture.WorkPlot plot)
    {
        if (!machine.Connection.IsConnected || plot.State != BoardItemState.Ready)
            return Task.CompletedTask;
        return _newTerminals.OpenAsync(machine, null, new NewTerminal.AgentTaskStart(plot.Task, global::Fili.Peguwire.Pasture.PastureWork.LeadFolder(machine.Terminals.Items.ToList())));
    }

    /// <summary>
    /// The Board of the computer on screen, from the tree's heading: the way in where the tree has no computer row
    /// whose menu holds it (one computer, a phone, or the one-list look).
    /// </summary>
    [RelayCommand]
    private void OpenShownBoard() => OpenBoard(_current);

    [RelayCommand]
    private void OpenSettings() => ShowSettings(atCompanion: false);

    void ShowSettings(bool atCompanion)
    {
        var opened = _settings.Current.Connections;
        View?.ShowSettings(new SettingsViewModel(_settings.Current, saved => SaveSettings(opened, saved),
            onComputer: _access.OnComputer, notifier: Notifications, companion: Companion is not null)
            {
                AgentSetup = AgentSetupForSettings(), Companion = Companion, AtCompanion = atCompanion, Log = Log, Diagnostics = DiagnosticsText,
                HasSound = Pasture.Sound is not null,
            });
    }

    /// <summary>Keeps what the settings window saved (<see cref="SettingsFlow.Save"/>), then takes it into use.</summary>
    void SaveSettings(IReadOnlyList<ConnectionProfile> opened, AppSettings saved)
    {
        var languageChanged = _settings.Current.Language != saved.Language;
        var fontChanged = _settingsFlow.Save(opened, saved, Log);
        ApplyKeepRunning();
        ApplySettings(fontChanged);
        OnPropertyChanged(nameof(Theme));
        View?.ApplySettings(saved);
        ApplyLanguage(languageChanged);
    }

    /// <summary>This run's always-on log (the desktop's); null where there is none (a phone, a page, <c>--log</c>).</summary>
    public RunLog? Log { get; set; }

    /// <inheritdoc cref="SettingsFlow.Diagnostics"/>
    public string DiagnosticsText() => _settingsFlow.Diagnostics(Log);


    /// <summary>The reporters this app carries (the desktop's build ships them); replaced in tests.</summary>
    public AgentSetup.IReporterBinaries? Reporters { get; set; } = new AgentSetup.ShippedReporters();

    /// <summary>Settings › Agents for every computer in the window; null where it cannot be offered (no reporter, no view, not a computer).</summary>
    AgentSetup.AgentSetupViewModel? AgentSetupForSettings() =>
        _access.OnComputer && View is { } shell && Reporters is { } reporters
            && (reporters is not AgentSetup.ShippedReporters shipped || shipped.Any)
            ? new AgentSetup.AgentSetupViewModel(
                Computers.All.Select(m => (m.Name, (AgentSetup.IComputerFiles)new AgentSetup.CoreComputerFiles(m.Supervisor))), reporters, shell.ConfirmSetupAsync)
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
        Sidebar.SettingsChanged();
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
        if (Companion is { } companion && active != _alerts.InFront)
            Fire(companion.WindowActiveChangedAsync(active), "companion.WindowActiveChangedAsync");
        _alerts.InFront = active;
        _seen.WindowActive(active);
        Pasture.Watch(FocusedTerminal, active);
    }

    // ---- Alerts (docs/design/22 step 4) and the advice log (design 28): WindowAlerts ----------------

    readonly WindowAlerts _alerts;

    /// <inheritdoc cref="WindowAlerts.Desk"/>
    public AlertDesk Alerts => _alerts.Desk;

    /// <inheritdoc cref="WindowAlerts.Speech"/>
    public ISpeechOut? Speech { get => _alerts.Speech; set => _alerts.Speech = value; }

    /// <inheritdoc cref="WindowAlerts.Speaker"/>
    public Voice.Speaker Speaker => _alerts.Speaker;

    /// <inheritdoc cref="WindowAlerts.Notifications"/>
    public ISystemNotifications? Notifications { get => _alerts.Notifications; set => _alerts.Notifications = value; }

    /// <inheritdoc cref="WindowAlerts.Check"/>
    public void CheckAlerts() => _alerts.Check(AllItems, ShowsPasture);

    /// <inheritdoc cref="WindowAlerts.ClearAdviceLogAsync"/>
    public Task ClearAdviceLogAsync() => _alerts.ClearAdviceLogAsync();

    /// <inheritdoc cref="WindowAlerts.ApplyKeepRunning"/>
    public void ApplyKeepRunning() => _alerts.ApplyKeepRunning();

    // ---- New terminal (P5): the dialog is NewTerminalFlow's, where it shows is the window's -------------



    /// <summary>The person's saved templates on every connected computer, merged (design 33 §4.5).</summary>
    public SavedTemplatesSync SavedTemplates { get; }

    /// <summary>Each computer's copy of the saved templates.</summary>
    readonly Dictionary<Machine, SavedTemplatesStore> _templateStores = [];

    /// <summary>Each computer's mail between agents, counted on its terminals' rows (design 35 §4 item 3).</summary>
    readonly Dictionary<Machine, MailStore> _mailStores = [];
    readonly Dictionary<Machine, BoardStore> _boardStores = [];
    readonly Dictionary<Machine, LeasesStore> _leasesStores = [];

    /// <summary>Each computer's asks, for what each row's agent asks of the person (the companion's count).</summary>
    readonly Dictionary<Machine, AsksStore> _asksStores = [];

    /// <summary>Makes a computer's mail store in place of one over its core: for tests.</summary>
    readonly Func<Machine, MailStore>? _makeMailStore;

    /// <summary>Makes a computer's asks store in place of one over its core: for tests.</summary>
    readonly Func<Machine, AsksStore>? _makeAsksStore;

    /// <summary>Makes a computer's board store in place of one over its core: for tests.</summary>
    readonly Func<Machine, BoardStore>? _makeBoardStore;
    readonly Func<Machine, LeasesStore>? _makeLeasesStore;

    readonly NewTerminalFlow _newTerminals;

    /// <summary>Agents asking the person to look (design 21 §5).</summary>
    public AskList AskList { get; }

    /// <inheritdoc cref="AskList.Items"/>
    public ObservableCollection<AskNotice> Asks => AskList.Items;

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
        await _newTerminals.OpenAsync(StartsOn, null);
    }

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
            Fire(_newTerminals.BecomeAdministratorAsync(on, started), "BecomeAdministratorAsync");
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
            new(Tr.Palette_About, null, () => { View?.ShowAbout(); return Task.CompletedTask; }),
            new(Tr.GetStarted_Title, null, () => { GetStarted.Bring(); View?.ShowGetStarted(); return Task.CompletedTask; }),
        };
        // Each connected computer's Board page (design 38 §5), after the Agents window.
        commands.InsertRange(commands.Count - 3, Computers.All.Where(m => m.Connection.IsConnected)
            .Select(m => new PaletteCommand(Fmt(Tr.Board_Title, m.Name), null, () => { OpenBoard(m); return Task.CompletedTask; })));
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
        if (Notices.HasRecentNotices)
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


    /// <summary>Whether a keyboard is the usual way in here: the palette's chord is taught only then.</summary>
    public bool HasKeyboard { get; init; } = PlatformDefaults.HasKeyboard;

    /// <summary>
    /// The person reached what <paramref name="tip"/> is about: it is shown if it never was on this device, and if no
    /// other was this run (spaced out, never two at once). Counted as seen only once the view showed it.
    /// </summary>
    internal void Reached(string tip)
    {
        if (_tipShown || View is not { } shell || (tip == Tips.Palette && !HasKeyboard) || _settings.Current.TipsSeen?.Contains(tip) == true
            || !shell.ShowTip(tip))
            return;
        _tipShown = true;
        _settings.Update(s => s with { TipsSeen = (s.TipsSeen ?? []).Append(tip).ToList() });
    }

    async Task RemovePaneCoreAsync(int index)
    {
        // Closing a lone terminal's pane, or one of *Show both*'s, goes back to the workspace from before (they keep running).
        if (_loose is not null || _both is not null)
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
