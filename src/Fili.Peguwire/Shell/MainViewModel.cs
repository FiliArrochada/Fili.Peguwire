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

namespace Fili.Peguwire.Shell;

/// <summary>
/// The window: the workspace tree, the current workspace's tabs, and the visible tab's panes. The layout
/// comes from the core's document (<see cref="WorkspaceStore"/>); every change is a document edit, and
/// the screen follows the document, so another viewer's edit shows here too. Only the visible tab's
/// panes are attached (ADR-0008); switching tabs detaches the others. Nothing here ends a program.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    readonly ConnectionSupervisor _supervisor;
    readonly WorkspaceStore _store;
    readonly SettingsStore _settings;
    readonly IUiDispatcher _ui;
    readonly Func<ITerminalView> _views;
    readonly ILoggerFactory _loggers;
    readonly ILogger _logger;
    readonly ITerminalActions _actions;
    readonly SeenTracker _seen;
    readonly List<Task> _detaching = [];
    IDisposable? _noticeTimer;
    string? _workspaceId;
    string? _tabId;
    string? _slotsTabId;
    string? _slotsScheme;
    int _focusedPane;
    bool _restored;
    bool _refreshing;
    bool _closing;

    readonly ActiveConnection _active;

    public MainViewModel(ConnectionSupervisor supervisor, ConnectionViewModel connection, TerminalListViewModel terminals,
        WorkspaceStore store, SettingsStore settings, ITerminalActions actions, IUiDispatcher ui, Func<ITerminalView> views, ILoggerFactory loggers,
        UpdatesViewModel updates, ActiveConnection active, MachinesViewModel machines)
    {
        Updates = updates;
        Machines = machines;
        _active = active;
        _baseTitle = active.Profile is { } p ? $"Peguwire · {p.Name}" : "Peguwire";
        _windowTitle = _baseTitle;
        _supervisor = supervisor;
        _store = store;
        _settings = settings;
        _actions = actions;
        _ui = ui;
        _views = views;
        _loggers = loggers;
        _logger = loggers.CreateLogger<MainViewModel>();
        Connection = connection;
        Terminals = terminals;
        _seen = new SeenTracker(ui.PostAfter, a => terminals.Find(a)?.IsUnread == true, a => _ = MarkReadAsync(a));
        terminals.Synced += Refresh;
        terminals.Synced += _seen.TerminalsChanged;
        store.Changed += Refresh;
        _chords = new ChordMap(settings.Current.Chords);
    }

    /// <summary>The command palette.</summary>
    public CommandPaletteViewModel Palette { get; } = new();

    /// <summary>A short message about the last action (an error from the core, mostly); clears itself.</summary>
    [ObservableProperty] private string _notice = "";
    [ObservableProperty] private bool _hasNotice;

    void ShowNotice(string text)
    {
        _noticeTimer?.Dispose();
        (Notice, HasNotice) = (text, true);
        _noticeTimer = _ui.PostAfter(TimeSpan.FromSeconds(6), () => HasNotice = false);
    }

    public ConnectionViewModel Connection { get; }

    /// <summary>The core's other machines (sidebar).</summary>
    public MachinesViewModel Machines { get; }

    readonly string _baseTitle;

    /// <summary>Peguwire's own updates (never the core's).</summary>
    public UpdatesViewModel Updates { get; }

    /// <summary>Raised to show the About window (version, licence, third-party notices).</summary>
    public event Action? AboutRequested;

    public TerminalListViewModel Terminals { get; }

    /// <summary>The sidebar: workspaces, then <i>Unassigned</i>.</summary>
    public WorkspaceTreeViewModel Tree { get; } = new();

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
    [ObservableProperty] private string _windowTitle = "Peguwire";

    partial void OnSelectedNodeChanged(object? value)
    {
        if (_refreshing || _closing)
            return;
        switch (value)
        {
            case TerminalItemViewModel item:
                _ = OpenAsync(item);
                break;
            case WorkspaceGroupViewModel { WorkspaceId: { } id }:
                Show(id, null, 0);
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
        var document = _store.Document;
        var placement = LayoutPlanner.Place(document, item.Address, WorkspaceTreeViewModel.MembershipOf(item, document),
            _workspaceId, _tabId, _focusedPane);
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

            foreach (var item in Terminals.Items)
                item.SetDisplayName(document.Names.GetValueOrDefault(item.Address));
            Tree.Sync(document, Terminals.Items, workspace?.Id);
            HasWorkspace = workspace is not null;
            WorkspaceName = workspace?.Name ?? "";
            SyncTabs(workspace);
            ActiveTab = Tabs.FirstOrDefault(t => t.Id == tab?.Id);
            SyncSlots(tab);

            var needYou = Terminals.Items.Count(i => i.State == TerminalDisplayState.NeedsYou);
            WindowTitle = needYou > 0 ? $"{_baseTitle} — {needYou} need{(needYou == 1 ? "s" : "")} you" : _baseTitle;
            SaveView();
        }
        finally
        {
            _refreshing = false;
        }
    }

    void RestoreOnce()
    {
        if (_restored || !_store.IsLoaded || _supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core)
            return;
        _restored = true;
        if (_workspaceId is null && _settings.Current.LastViewByCore.TryGetValue(core, out var last))
            (_workspaceId, _tabId) = (last.Workspace, last.Tab);
    }

    void SaveView()
    {
        if (!_restored || _supervisor.Current?.Hello.Core.Id is not { Length: > 0 } core)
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
                .Select(i => LayoutPlanner.PaneAt(tab, i) is { } a ? Terminals.Find(a) : null)
                .OfType<TerminalItemViewModel>().ToList();
            vm.Title = tab.Name is { Length: > 0 } name ? name
                : shown.Count > 0 ? shown[0].Title + (shown.Count > 1 ? $" +{shown.Count - 1}" : "")
                : $"Tab {n + 1}";
            var needYou = shown.Count(i => i.State == TerminalDisplayState.NeedsYou);
            var unread = shown.Count(i => i.IsUnread);
            vm.Badge = string.Join(" ", new[] { needYou > 0 ? $"needs you {needYou}" : "", unread > 0 ? $"• {unread}" : "" }.Where(s => s.Length > 0));
            vm.HasBadge = vm.Badge.Length > 0;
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
            if (wanted[i] is { } address && free.FirstOrDefault(s => s.Address == address) is { } same)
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
            var address = wanted[i];
            if (slot.Address != address)
            {
                Detach(slot);
                if (address is not null)
                    slot.Pane = Attach(address, wantsFocus: i == _focusedPane);
            }

            slot.Item = address is null ? null : Terminals.Find(address);
            slot.Title = slot.Item is { } item ? $"{item.Title} · {item.Address}" : address ?? "Empty pane";
            slot.IsSplit = count > 1;
            slot.IsFocused = i == _focusedPane;
            // Numbered as read on screen (left to right, top to bottom), not by index: indices follow creation.
            slot.AccessibleName = (slot.Item is { } it ? $"Terminal {it.Title}, {it.Address}" : "Empty pane")
                + (count > 1 ? $", pane {readingOrder.IndexOf(i) + 1} of {count}" : "");
            slot.Pane?.SetAccessibleName(slot.AccessibleName);
        }

        var dividers = count > 1 ? SplitGeometry.Dividers(tree) : [];
        if (!dividers.SequenceEqual(Dividers.Select(d => d.Divider)))
        {
            Dividers.Clear();
            foreach (var d in dividers)
                Dividers.Add(new DividerViewModel(d));
        }
    }

    TerminalPaneViewModel Attach(string address, bool wantsFocus)
    {
        var view = _views();
        view.ColorScheme = _slotsScheme;
        view.ConfirmPaste = (lines, characters) => ConfirmPaste?.Invoke(address, lines, characters) ?? Task.FromResult(false);
        var session = new TerminalSession(address, view, ct => _supervisor.WaitForConnectionAsync(ct), _loggers.CreateLogger<TerminalSession>());
        var pane = new TerminalPaneViewModel(session, view, _ui);
        if (wantsFocus)
            pane.RequestFocus();
        pane.Start();
        return pane;
    }

    /// <summary>Detaches the slot's terminal; it keeps running.</summary>
    void Detach(PaneSlotViewModel slot)
    {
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
        if (Slots.FirstOrDefault(s => s.Index == index)?.Pane is { } pane)
            pane.RequestFocus();
    }

    /// <summary>Gives keyboard focus back to the focused pane (after a button outside the panes took it).</summary>
    public void RefocusPane() => FocusPane(_focusedPane);

    /// <summary>Marks a pane focused without moving keyboard focus (it is already there).</summary>
    public void PaneGotFocus(PaneSlotViewModel slot)
    {
        _focusedPane = slot.Index;
        foreach (var s in Slots)
            s.IsFocused = ReferenceEquals(s, slot);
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
        Report(_actions.LabelAsync(item.Address, new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspaceId ?? "" }));

    async Task Report(Task<string?> action)
    {
        if (await action is { } error)
            ShowNotice(error);
    }

    // ---- Terminal actions (06 §4, P8, P13) -------------------------------------------------

    /// <summary>Sets <c>herdr.seen</c> to the terminal's turn (P8). Explicit, or after focus held for a second.</summary>
    public Task MarkReadAsync(string address) =>
        Terminals.Find(address) is { IsUnread: true } item ? Report(_actions.LabelAsync(address, TerminalLabels.Seen(item.Terminal))) : Task.CompletedTask;

    /// <summary>Pins or unpins (<c>herdr.pinned</c>, shared with other Herdr clients).</summary>
    public Task TogglePinAsync(TerminalItemViewModel item) => Report(_actions.LabelAsync(item.Address, TerminalLabels.Pinned(!item.IsPinned)));

    /// <summary>Ends the program. Only from the confirmation dialog (P13, ADR-0009).</summary>
    public Task EndConfirmedAsync(TerminalItemViewModel item) => Report(_actions.EndAsync(item.Address));

    /// <summary>Removes a finished terminal's record and empties the panes that showed it. Only from the confirmation dialog.</summary>
    public async Task RemoveConfirmedAsync(TerminalItemViewModel item)
    {
        if (await _actions.RemoveAsync(item.Address) is { } error)
        {
            ShowNotice(error);
            return;
        }

        await _store.UpdateAsync(d => d.ForgetTerminal(item.Address));
    }

    /// <summary>Keeps (or stops keeping) a live terminal after its program is lost (<c>terminal.keep</c>).</summary>
    public Task ToggleKeepAsync(TerminalItemViewModel item) => Report(_actions.KeepAsync(item.Address, !item.IsKept));

    /// <summary>Names a terminal in Peguwire (document <c>names</c>; the core cannot rename). Blank: the core's name again.</summary>
    public Task RenameTerminalAsync(string address, string name) => _store.UpdateAsync(d => d.WithName(address, name));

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

    /// <summary>Copies the focused pane's selection.</summary>
    public async Task CopyFocusedAsync()
    {
        if (FocusedPane is { } pane && !await pane.CopyAsync())
            ShowNotice("Nothing selected to copy.");
    }

    /// <summary>Pastes into the focused pane as typed input (bracketed when the program asked).</summary>
    public Task PasteFocusedAsync() => FocusedPane?.PasteAsync() ?? Task.CompletedTask;

    // ---- Settings -------------------------------------------------------------------------------

    /// <summary>The app's shortcuts, from the settings.</summary>
    [ObservableProperty] private ChordMap _chords = ChordMap.Default;

    /// <summary>Raised to show the settings window; the view opens it.</summary>
    public event Action<SettingsViewModel>? SettingsRequested;

    /// <summary>Raised after saved settings are in use, for what only the view can apply (the theme).</summary>
    public event Action<AppSettings>? SettingsApplied;

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(new SettingsViewModel(_settings.Current, saved =>
    {
        var before = _settings.Current;
        // Only the window's fields: the last view may have moved on while it was open.
        _settings.Update(s => s with
        {
            Theme = saved.Theme, FontFace = saved.FontFace, FontSize = saved.FontSize, HcPath = saved.HcPath, CheckForUpdates = saved.CheckForUpdates,
            Chords = saved.Chords, Connections = saved.Connections, StartWith = saved.StartWith,
        });
        ApplySettings(fontChanged: (before.FontFace, before.FontSize) != (saved.FontFace, saved.FontSize));
        SettingsApplied?.Invoke(saved);
    }));

    /// <summary>
    /// Takes the saved settings into use: shortcuts at once; a new font by reattaching the visible panes,
    /// each at its new size in cells (ADR-0008). Programs are not touched.
    /// </summary>
    public void ApplySettings(bool fontChanged)
    {
        Chords = new ChordMap(_settings.Current.Chords);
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
        _seen.Focused(slot?.Address);
    }

    /// <summary>The window became active or inactive: an inactive window marks nothing read.</summary>
    public void WindowActive(bool active) => _seen.WindowActive(active);

    // ---- New terminal (P5) ------------------------------------------------------------------

    /// <summary>Raised to show the new-terminal dialog; the view opens it.</summary>
    public event Action<NewTerminalViewModel>? NewTerminalRequested;

    [RelayCommand]
    private async Task NewTerminalAsync()
    {
        var dialog = new NewTerminalViewModel([.. _store.Document.Workspaces.Select(w => new WorkspaceChoice(w.Id, w.Name))], _workspaceId, StartTerminalAsync,
            remote: _active.IsRemote);
        NewTerminalRequested?.Invoke(dialog);
        dialog.SetTemplates(await _actions.TemplatesAsync());
    }

    /// <summary>Starts the terminal, then shows it: a new tab, or the focused pane (an empty one first).</summary>
    internal async Task<string?> StartTerminalAsync(NewTerminalRequest request)
    {
        var (address, error) = await _actions.RunAsync(request.Options);
        if (address is null)
            return error ?? "Herdr Core did not start the terminal.";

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
        var waiting = Terminals.Items.Where(i => i.State == TerminalDisplayState.NeedsYou).ToList();
        if (waiting.Count == 0)
        {
            ShowNotice("Nothing needs you.");
            return Task.CompletedTask;
        }

        var after = waiting.FindIndex(i => i.Address == FocusedTerminal?.Address);
        return OpenAsync(waiting[(after + 1) % waiting.Count]);
    }

    /// <summary>Marks the focused pane's terminal read (<c>Ctrl+Shift+R</c>).</summary>
    public Task MarkFocusedReadAsync() => FocusedTerminal is { } item ? MarkReadAsync(item.Address) : Task.CompletedTask;

    /// <summary>Opens the palette with every action and every terminal.</summary>
    public void OpenPalette()
    {
        var commands = new List<PaletteCommand>
        {
            new("New terminal…", Chords.Gesture(ChordMap.NewTerminal), () => NewTerminalCommand.ExecuteAsync(null)),
            new("New tab", null, () => NewTabCommand.ExecuteAsync(null)),
            new("New workspace", null, () => NewWorkspaceCommand.ExecuteAsync(null)),
            new("Next tab", Chords.Gesture(ChordMap.NextTab), () => { CycleTab(1); return Task.CompletedTask; }),
            new("Previous tab", Chords.Gesture(ChordMap.PreviousTab), () => { CycleTab(-1); return Task.CompletedTask; }),
            new("Jump to next that needs you", Chords.Gesture(ChordMap.NextNeedsYou), JumpToNextNeedsYouAsync),
            new("Mark read", Chords.Gesture(ChordMap.MarkRead), MarkFocusedReadAsync),
            new("Copy selection", Chords.Gesture(ChordMap.Copy), CopyFocusedAsync),
            new("Paste", Chords.Gesture(ChordMap.Paste), PasteFocusedAsync),
            new("Settings…", null, () => { OpenSettingsCommand.Execute(null); return Task.CompletedTask; }),
            new("Check for updates", null, () => Updates.CheckNowCommand.ExecuteAsync(null)),
            new("About Peguwire", null, () => { AboutRequested?.Invoke(); return Task.CompletedTask; }),
            new("Split pane right", Chords.Gesture(ChordMap.SplitRight), () => SplitFocusedAsync(SplitSide.Right)),
            new("Split pane down", Chords.Gesture(ChordMap.SplitDown), () => SplitFocusedAsync(SplitSide.Bottom)),
            new("Close pane (the program keeps running)", Chords.Gesture(ChordMap.ClosePane), CloseFocusedPaneAsync),
            new("Pane: wider", null, () => GrowFocusedAsync(SplitDirections.Row, 0.1)),
            new("Pane: narrower", null, () => GrowFocusedAsync(SplitDirections.Row, -0.1)),
            new("Pane: taller", null, () => GrowFocusedAsync(SplitDirections.Column, 0.1)),
            new("Pane: shorter", null, () => GrowFocusedAsync(SplitDirections.Column, -0.1)),
            new("Layout: one pane", null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Single)),
            new("Layout: two side by side", null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Columns)),
            new("Layout: two stacked", null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Rows)),
            new("Layout: two by two", null, () => SetPresetCommand.ExecuteAsync(LayoutPresets.Grid)),
        };
        if (FocusedTerminal is { } focused)
            commands.Add(new($"{(focused.IsPinned ? "Unpin" : "Pin")} {focused.Title}", null, () => TogglePinAsync(focused)));
        if (_workspaceId is { } wid && !IsLayoutReadOnly)
            foreach (var scheme in TerminalSchemes.All.Where(s => s != SchemeOf(wid)))
                commands.Add(new($"Workspace colours: {scheme}", null, () => SetSchemeAsync(wid, scheme)));
        if (_active.IsRemote)
            commands.Add(new("Open this machine's core in a new window", null, () => OpenWindow(null)));
        foreach (var profile in _settings.Current.Connections.Where(c => c.Name != _active.Profile?.Name))
            commands.Add(new($"Open {profile.Name} in a new window", null, () => OpenWindow(profile)));
        foreach (var item in Terminals.Items.Where(i => !i.IsEnded))
            commands.Add(new($"Go to {item.Title} · {item.Address}{(item.HasState ? $" · {item.StateText}" : "")}", null, () => OpenAsync(item)));
        Palette.Open(commands);
    }

    /// <summary>
    /// Opens another core in a window of its own: a new Peguwire process with <c>--profile</c> (or
    /// <c>--local</c>). One window shows one core; this one stays as it is.
    /// </summary>
    Task OpenWindow(ConnectionProfile? profile)
    {
        try
        {
            var start = SelfStart.Info();
            if (profile is null)
                start.ArgumentList.Add("--local");
            else
            {
                start.ArgumentList.Add("--profile");
                start.ArgumentList.Add(profile.Name);
            }

            System.Diagnostics.Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ShowNotice($"Could not open a new window: {e.Message}");
        }

        return Task.CompletedTask;
    }

    /// <summary>Workspaces a terminal can move to: id and name.</summary>
    public IReadOnlyList<(string Id, string Name)> WorkspaceChoices() => [.. _store.Document.Workspaces.Select(w => (w.Id, w.Name))];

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
            ShowNotice($"A tab shows at most {LayoutPresets.MaxPanes} panes.");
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
            ShowNotice($"A tab shows at most {LayoutPresets.MaxPanes} panes.");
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
