using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// One agent in the Pasture (docs/design/20): a sidebar row seen as a sheep, posed by its state, on a
/// spot of its own in its paddock. Nothing here is new information: pose, picture and name all come
/// from <see cref="Item"/>.
/// </summary>
public sealed partial class SheepViewModel(TerminalItemViewModel item) : ObservableObject
{
    /// <summary>The sidebar's row, which opens the terminal as a sidebar click does.</summary>
    public TerminalItemViewModel Item { get; } = item;

    /// <summary>Where it stands in its paddock, from 0, left to right then down; it keeps it while it stays there.</summary>
    [ObservableProperty] private int _spot;

    /// <summary>Its pose: the sheep for its state.</summary>
    [ObservableProperty] private PixelSprite _pose = PastureArt.Standing;

    /// <summary>The state's own picture above it; null for "no status", which shows none.</summary>
    [ObservableProperty] private PixelArt? _bubble;

    /// <summary>The state, for the bubble's colour.</summary>
    [ObservableProperty] private TerminalDisplayState _state;

    /// <summary>What a screen reader says: the row's own words, then the paddock it stands in.</summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>The tooltip: name, state word (and how long), then the address, program and its message.</summary>
    [ObservableProperty] private string _tip = "";

    /// <summary>Its paddock's colour for its mark; null on the hillside (unmarked).</summary>
    [ObservableProperty] private int? _accent;

    internal void Sync(string paddock, int? accent)
    {
        Accent = accent;
        Tip = string.Join("\n", new[]
        {
            Item.Title, Item.Age.Length > 0 ? $"{Item.StateText} · {Item.Age}" : Item.StateText, Item.Detail,
        }.Where(s => s.Length > 0));
        State = Item.State;
        Pose = PastureArt.Sheep(Item.State);
        Bubble = ShellConverters.StatePixelArt(Item.State);
        AccessibleName = $"{Item.AccessibleName}, {paddock}";
    }
}

/// <summary>
/// A paddock: one workspace's sheep, or the open hillside for agents in no workspace. The sign
/// carries the workspace's name and colour, and how many sheep need the shepherd, in words.
/// </summary>
public sealed partial class PaddockViewModel : ObservableObject
{
    readonly Dictionary<TerminalItemViewModel, SheepViewModel> _sheep = [];

    internal PaddockViewModel(Connection.Machine? owner, string? workspaceId) => (Owner, WorkspaceId) = (owner, workspaceId);

    /// <summary>The computer whose core holds the workspace; its badge goes on the sign. Null in tests.</summary>
    public Connection.Machine? Owner { get; }

    /// <summary>The workspace; null for the hillside.</summary>
    public string? WorkspaceId { get; }

    /// <summary>No fence: the agents in no workspace.</summary>
    public bool IsHillside => WorkspaceId is null;

    [ObservableProperty] private string _name = "";

    /// <summary>The workspace's colour, 0–5 (<c>IdentityPalette</c>); null on the hillside, which marks no sheep.</summary>
    [ObservableProperty] private int? _accent;

    /// <summary>Its sheep, in spot order.</summary>
    public ObservableCollection<SheepViewModel> Sheep { get; } = [];

    [ObservableProperty] private bool _hasSheep;

    /// <summary>How many of its sheep need the shepherd.</summary>
    [ObservableProperty] private int _needsYouCount;

    /// <summary>The sign: the name, and "2 need you" when any do.</summary>
    [ObservableProperty] private string _header = "";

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

        // With several computers shown, the sign carries its computer's badge, and the words its name.
        var where = Owner is { Badge.IsVisible: true } computer ? $"{name}, {computer.Name}" : name;
        foreach (var sheep in _sheep.Values)
            sheep.Sync(where, accent);
        Sheep.SyncTo([.. _sheep.Values.OrderBy(s => s.Spot)]);
        HasSheep = Sheep.Count > 0;
        NeedsYouCount = Sheep.Count(s => s.State == TerminalDisplayState.NeedsYou);
        var needs = NeedsYouCount > 0 ? $" — {Count(NeedsYouCount, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}" : "";
        Header = name + needs;
        AccessibleName = where + needs;
    }

    /// <summary>What a screen reader says for the paddock: the sign's words, and its computer's name when the badge shows.</summary>
    [ObservableProperty] private string _accessibleName = "";
}

/// <summary>
/// The Pasture (docs/design/20, ADR-0021): every computer's agents as a flock, a paddock per workspace
/// in the sidebar's order, then the hillside. Built from the sidebar's own tree after each refresh, so
/// it never disagrees with it. UI thread.
/// </summary>
public sealed partial class PastureViewModel : ObservableObject
{
    readonly Dictionary<(Connection.Machine?, string?), PaddockViewModel> _paddocks = [];

    /// <summary>The paddocks: each computer's workspaces in document order, then its hillside when it has agents.</summary>
    public ObservableCollection<PaddockViewModel> Paddocks { get; } = [];

    /// <summary>How many sheep need the shepherd, across every paddock: the window's title says it.</summary>
    [ObservableProperty] private int _needsYouCount;

    /// <summary>Whether any agent is out at all; an empty Pasture says so in words.</summary>
    [ObservableProperty] private bool _hasSheep;

    /// <summary>
    /// A sheep is a terminal whose program has reported a status at least once (OSC 7501): an agent.
    /// A plain shell is not one (ADR-0007), and stays only in the sidebar.
    /// </summary>
    public static bool IsSheep(TerminalItemViewModel item) => item.Terminal.Reported;

    /// <summary>Rebuilds the paddocks from each computer's sidebar tree, already synced.</summary>
    public void Sync(IEnumerable<(Connection.Machine? Owner, WorkspaceTreeViewModel Tree)> computers)
    {
        var wanted = new List<PaddockViewModel>();
        foreach (var (owner, tree) in computers)
        {
            foreach (var group in tree.Groups)
                wanted.Add(Paddock(owner, group.WorkspaceId, group.Name, group.Accent, group.Terminals));
            var hillside = Paddock(owner, null, Tr.Workspaces_None, null, tree.Loose);
            if (hillside.HasSheep)
                wanted.Add(hillside);
        }

        foreach (var gone in _paddocks.Where(p => !wanted.Contains(p.Value)).Select(p => p.Key).ToList())
            _paddocks.Remove(gone);
        Paddocks.SyncTo(wanted);
        NeedsYouCount = wanted.Sum(p => p.NeedsYouCount);
        HasSheep = wanted.Any(p => p.HasSheep);
    }

    PaddockViewModel Paddock(Connection.Machine? owner, string? workspaceId, string name, int? accent, IEnumerable<TerminalItemViewModel> items)
    {
        if (!_paddocks.TryGetValue((owner, workspaceId), out var paddock))
            _paddocks[(owner, workspaceId)] = paddock = new PaddockViewModel(owner, workspaceId);
        paddock.Sync(name, accent, [.. items.Where(IsSheep)]);
        return paddock;
    }
}
