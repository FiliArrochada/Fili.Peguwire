using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// One agent in the Pasture: a sidebar row seen as a sheep, on a spot of its own in its paddock. Nothing here is new
/// information: its state comes from <see cref="Item"/>, its name from the flock (<c>peguwire.flock</c>) or its terminal.
/// </summary>
public sealed partial class SheepViewModel(TerminalItemViewModel item) : ObservableObject
{
    /// <summary>The sidebar's row, which opens the terminal as a sidebar click does.</summary>
    public TerminalItemViewModel Item { get; } = item;

    /// <summary>Where it stands in its paddock, from 0, left to right then down; it keeps it while it stays there.</summary>
    [ObservableProperty] private int _spot;

    /// <summary>Its terminal's state, as the sidebar shows it.</summary>
    [ObservableProperty] private TerminalDisplayState _state;

    /// <summary>The name the person gave the sheep (its flock, <c>peguwire.flock</c>); null: it goes by its terminal's.</summary>
    [ObservableProperty] private string? _sheepName;

    /// <summary>What it is called: the sheep's own name, else its terminal's.</summary>
    public string DisplayName => SheepName ?? Item.Title;

    internal void Sync()
    {
        SheepName = Item.Owner?.Flock?.SheepOf(Item.Terminal)?.Sheep?.Name;
        OnPropertyChanged(nameof(DisplayName));
        State = Item.State;
    }
}

/// <summary>A paddock: one workspace's sheep, or the open field for agents in no workspace.</summary>
public sealed partial class PaddockViewModel : ObservableObject
{
    readonly Dictionary<TerminalItemViewModel, SheepViewModel> _sheep = [];

    internal PaddockViewModel(Connection.Machine? owner, string? workspaceId) => (Owner, WorkspaceId) = (owner, workspaceId);

    /// <summary>The computer whose core holds the workspace. Null in tests.</summary>
    public Connection.Machine? Owner { get; }

    /// <summary>The workspace; null for the agents in none.</summary>
    public string? WorkspaceId { get; }

    [ObservableProperty] private string _name = "";

    /// <summary>The workspace's colour, 0â€“5 (<c>IdentityPalette</c>); null for the agents in none.</summary>
    [ObservableProperty] private int? _accent;

    /// <summary>Its sheep, in spot order.</summary>
    public ObservableCollection<SheepViewModel> Sheep { get; } = [];

    [ObservableProperty] private bool _hasSheep;

    /// <summary>
    /// Keeps every sheep on the spot it had; a newcomer takes the lowest free spot, in the order given
    /// (the sidebar's), and a sheep that left frees its spot. People learn where a sheep stands, so a
    /// pin or a state change never moves one.
    /// </summary>
    internal void Sync(string name, int? accent, IReadOnlyList<TerminalItemViewModel> items)
    {
        Name = name;
        Accent = accent;

        foreach (var gone in _sheep.Keys.Except(items).ToList())
            _sheep.Remove(gone);
        var taken = _sheep.Values.Select(s => s.Spot).ToHashSet();
        foreach (var item in items)
        {
            if (_sheep.ContainsKey(item))
                continue;
            var spot = 0;
            while (taken.Contains(spot))
                spot++;
            taken.Add(spot);
            _sheep[item] = new SheepViewModel(item) { Spot = spot };
        }

        foreach (var sheep in _sheep.Values)
            sheep.Sync();
        Sheep.SyncTo(_sheep.Values.OrderBy(s => s.Spot).ToList());
        HasSheep = Sheep.Count > 0;
    }
}

/// <summary>
/// The Pasture's flock (ADR-0021): every computer's agents, a paddock per workspace in the sidebar's order, then the
/// agents in none. Built from the sidebar's own tree after each refresh, so it never disagrees with it. UI thread.
/// </summary>
public sealed partial class PastureViewModel : ObservableObject
{
    readonly Dictionary<(Connection.Machine?, string?), PaddockViewModel> _paddocks = [];

    /// <summary>The paddocks: each computer's workspaces in document order, then its agents in none when it has any.</summary>
    public ObservableCollection<PaddockViewModel> Paddocks { get; } = [];

    /// <summary>
    /// A sheep is a terminal whose program has reported a status at least once (OSC 7501): an agent.
    /// A plain shell is not one (ADR-0007), and stays only in the sidebar.
    /// </summary>
    public static bool IsSheep(TerminalItemViewModel item) => item.Terminal.Reported;

    /// <summary>Rebuilds the paddocks from each computer's sidebar tree, already synced.</summary>
    public void Sync(IEnumerable<(Connection.Machine? Owner, WorkspaceTreeViewModel Tree)> computers,
        bool includeAgentsWithoutStatus = false)
    {
        var wanted = new List<PaddockViewModel>();
        foreach (var (owner, tree) in computers)
        {
            foreach (var group in tree.Groups)
                wanted.Add(Paddock(owner, group.WorkspaceId, group.Name, group.Accent, group.Terminals, includeAgentsWithoutStatus));
            var loose = Paddock(owner, null, Tr.Workspaces_None, null, tree.Loose, includeAgentsWithoutStatus);
            if (loose.HasSheep)
                wanted.Add(loose);
        }

        foreach (var gone in _paddocks.Where(p => !wanted.Contains(p.Value)).Select(p => p.Key).ToList())
            _paddocks.Remove(gone);
        Paddocks.SyncTo(wanted);
        Listen(wanted.SelectMany(p => p.Sheep));
    }

    // ---- The bleat (design 20 section 3, design 23 G8): opt-in, never while the person is looking ----

    Dictionary<TerminalItemViewModel, TerminalDisplayState> _seen = [];
    DateTimeOffset _lastBleat = DateTimeOffset.MinValue;

    /// <summary>Where the bleat is played: the desktop's speakers; null on a head without (nothing is played).</summary>
    public IPastureSound? Sound { get; set; }

    /// <summary>The time, for the bleats' spacing; tests set another.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>How many times it bleated, for tests.</summary>
    internal int Bleats { get; private set; }

    /// <summary>
    /// Bleats once when a sheep came to need the person (seen happening: a sheep first seen needing you, as when the
    /// Pasture opens, is not announced), if the bleat is on, the Pasture is not quiet, no Peguwire window is active, and
    /// the last bleat was long enough ago.
    /// </summary>
    void Listen(IEnumerable<SheepViewModel> sheep)
    {
        var came = false;
        var now = new Dictionary<TerminalItemViewModel, TerminalDisplayState>();
        foreach (var one in sheep)
        {
            now[one.Item] = one.State;
            if (_seen.TryGetValue(one.Item, out var before) && before != TerminalDisplayState.NeedsYou && one.State == TerminalDisplayState.NeedsYou)
                came = true;
        }
        _seen = now;
        if (!came || !PastureLooks.Bleat || PastureLooks.Quiet || _mainActive)
            return;
        var at = Clock.GetUtcNow();
        if (at - _lastBleat < PastureBleat.Apart)
            return;
        _lastBleat = at;
        Bleats++;
        Sound?.Play(PastureBleat.Wav);
    }

    bool _mainActive = true;

    /// <summary>From the main window: whether it is active (the bleat waits while the person is looking).</summary>
    public void Watch(TerminalItemViewModel? focused, bool mainActive) => _mainActive = mainActive;

    PaddockViewModel Paddock(Connection.Machine? owner, string? workspaceId, string name, int? accent,
        IEnumerable<TerminalItemViewModel> items, bool includeAgentsWithoutStatus)
    {
        if (!_paddocks.TryGetValue((owner, workspaceId), out var paddock))
            _paddocks[(owner, workspaceId)] = paddock = new PaddockViewModel(owner, workspaceId);
        // An ended agent leaves its spot free.
        paddock.Sync(name, accent, items.Where(i => !i.IsEnded && (IsSheep(i) || includeAgentsWithoutStatus && i.Agent is not null)).ToList());
        return paddock;
    }
}
