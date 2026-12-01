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

    /// <summary>
    /// The sheepdog sits beside it (design 23 §D): of every sheep that needs you, it has waited longest.
    /// One dog for the whole Pasture; set by <see cref="PastureViewModel"/> after every paddock synced.
    /// </summary>
    [ObservableProperty] private bool _hasDog;

    /// <summary>
    /// The shepherd stands beside it (design 23 G15): its card is open, or its terminal is in the focused pane, in a
    /// Peguwire window that is active. A fact about the person, not the agent; set by <see cref="PastureViewModel"/>.
    /// </summary>
    [ObservableProperty] private bool _hasShepherd;

    /// <summary>It waits at the gate: it needs you to allow something (blocked, kind <c>permission</c>).</summary>
    [ObservableProperty] private bool _atGate;

    /// <summary>
    /// How many lambs run at its side (design 23 §I): terminals its agent started through <c>hc run</c> that still run
    /// and report nothing themselves. Not kept anywhere: they come and go with their terminals.
    /// </summary>
    [ObservableProperty] private int _lambs;

    /// <summary>
    /// How full its fleece is (<see cref="PastureWool.StageFor"/>): from its agent's own report of its context, 0 as drawn
    /// when nothing is reported. Its words say the share ("context 78 % full"), never "tired".
    /// </summary>
    [ObservableProperty] private int _wool;

    /// <summary>Its agent stopped on a usage limit that has not reset: a dry trough beside it, the time in its words.</summary>
    [ObservableProperty] private bool _rateLimited;

    /// <summary>
    /// Rises by one each time its agent's compactions were seen to rise: its picture shows one shorn frame. Not raised
    /// for compactions it already had when first seen (opening the Pasture shears nobody).
    /// </summary>
    [ObservableProperty] private int _shearings;

    int? _compactions;

    /// <summary>What a program says it is blocked on when it asks to be allowed something: the gate's.</summary>
    public const string PermissionKind = "permission";

    string _name = "", _tipText = "";

    /// <summary>Puts the dog beside it, or takes it away, and says so in its name and tooltip.</summary>
    internal void SetDog(bool hasDog)
    {
        HasDog = hasDog;
        AccessibleName = hasDog ? $"{_name}, {Tr.Pasture_DogBeside}" : _name;
        Tip = hasDog ? $"{_tipText}\n{Tr.Pasture_DogBeside}" : _tipText;
    }

    /// <summary>The name the person gave the sheep (its flock, <c>peguwire.flock</c>); null: it goes by its terminal's.</summary>
    [ObservableProperty] private string? _sheepName;

    /// <summary>Its fleece as picked on its card (a word of <see cref="PastureDyes.Fleeces"/>); null is white. A look only.</summary>
    [ObservableProperty] private string? _fleece;

    /// <summary>Its breed as picked on its card (<see cref="PastureDyes.Breeds"/>); null is plain. A look only.</summary>
    [ObservableProperty] private string? _breed;

    /// <summary>The words of the open quest the person gave it (G16); null when it has none.</summary>
    [ObservableProperty] private string? _quest;

    /// <summary>What the card is headed with: the sheep's own name, else its terminal's.</summary>
    public string DisplayName => SheepName ?? Item.Title;

    /// <summary>The paddock it stands in, in words (with its computer's name while several are shown).</summary>
    public string Paddock { get; private set; } = "";

    internal void Sync(string paddock, int? accent)
    {
        Accent = accent;
        Paddock = paddock;
        // Facts from its agent's own report (design 23 §D step 4): fleece by context, a shearing when compactions rose,
        // a dry trough while rate limited. Nothing reported: as drawn, no trough.
        var report = Item.IsEnded ? null : Item.Agent;
        Wool = PastureWool.StageFor(report?.ContextPercent);
        RateLimited = report?.IsRateLimited(DateTimeOffset.Now) == true;
        if (report?.Compactions is { } compactions)
        {
            if (_compactions is { } seen && compactions > seen)
                Shearings++;
            _compactions = compactions;
        }
        var kept = Item.Owner?.Flock?.SheepOf(Item.Terminal)?.Sheep;
        SheepName = kept?.Name;
        Fleece = kept?.Look;
        Breed = kept?.Breed;
        Quest = !Item.IsEnded && FlockDocument.SheepIdOf(Item.Terminal) is { } sheepId ? Item.Owner?.Flock?.Document.QuestOfSheep(sheepId)?.Quest.Text : null;
        var questWords = Quest is { } quest ? Fmt(Tr.Pasture_OnQuest, quest) : "";
        OnPropertyChanged(nameof(DisplayName));
        // Its lambs: the terminals its agent started that still run and report nothing of their own (one that reports
        // is a sheep in its own right, with its own facts). Only Herdr Core's parent says so, never a guess.
        var lambs = Item.IsEnded ? [] : Item.Started.Where(c => !c.IsEnded && !PastureViewModel.IsSheep(c)).ToList();
        Lambs = lambs.Count;
        var lambWords = lambs.Count > 0
            ? Fmt(lambs.Count == 1 ? Tr.Pasture_LambOne : Tr.Pasture_LambMany, lambs.Count, string.Join(", ", lambs.Select(l => l.Title)))
            : "";
        // A named sheep is said by its name first, then by everything its row says (its terminal's name among it).
        var prefix = SheepName is { } own ? $"{own}, " : "";
        _tipText = string.Join("\n", new[]
        {
            SheepName is { } named ? $"{named} ({Item.Title})" : Item.Title,
            Item.Age.Length > 0 ? $"{Item.StateText} · {Item.Age}" : Item.StateText, Item.Detail, Item.RateLimitedText, lambWords, questWords,
        }.Where(s => s.Length > 0));
        State = Item.State;
        // An ended terminal's sheep rests in the barn, lying down, until it is started again (G12).
        Pose = Item.IsEnded ? PastureArt.LyingDown : PastureArt.Sheep(Item.State);
        Bubble = ShellConverters.StatePixelArt(Item.State);
        AtGate = Item.State == TerminalDisplayState.NeedsYou && Item.Terminal.Status?.Kind == PermissionKind;
        _name = string.Join(", ", new[] { $"{prefix}{Item.AccessibleName}", lambWords, questWords, paddock }.Where(s => s.Length > 0));
        SetDog(HasDog);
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

    /// <summary>How many of its quests (the person's own list, G16) are open; the hillside has none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QuestsWords))]
    private int _openQuests;

    /// <summary>The quest board's words: "2 quests open", or "Quests" when none is.</summary>
    public string QuestsWords => OpenQuests + TrackerOpen is var open and > 0 ? Count(open, Tr.Pasture_QuestsOne, Tr.Pasture_QuestsMany) : Tr.Pasture_Quests;

    /// <summary>How many keepsakes its workspace has (G10): cosmetic, from merged pull requests of its followed repository.</summary>
    [ObservableProperty] private int _keepsakes;

    /// <summary>The followed tracker's open quests, as last read on the board's card (G13); kept only while the Pasture is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QuestsWords))]
    private int _trackerOpen;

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
        OpenQuests = WorkspaceId is { } workspace && Owner?.Flock?.Document is { } flock ? flock.QuestsOf(workspace).Count(q => q.Quest.Done is null) : 0;
        Keepsakes = WorkspaceId is { } ws && Owner?.Flock?.Document is { } kept ? kept.KeepsakesOf(ws) : 0;
        NeedsYouCount = Sheep.Count(s => s.State == TerminalDisplayState.NeedsYou);
        var needs = NeedsYouCount > 0 ? $" — {Count(NeedsYouCount, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}" : "";
        Header = name + needs;
        AccessibleName = where + needs;
    }

    /// <summary>What a screen reader says for the paddock: the sign's words, and its computer's name when the badge shows.</summary>
    [ObservableProperty] private string _accessibleName = "";
}

/// <summary>
/// A computer's barn (design 23 §D, G12): the sheep of its ended terminals, whatever paddock they stood in,
/// resting until started again from their card. Its sign says how many, in words.
/// </summary>
public sealed partial class BarnViewModel : ObservableObject
{
    readonly Dictionary<TerminalItemViewModel, SheepViewModel> _sheep = [];

    internal BarnViewModel(Connection.Machine? owner) => Owner = owner;

    /// <summary>The computer whose terminals ended; its badge goes on the sign. Null in tests.</summary>
    public Connection.Machine? Owner { get; }

    /// <summary>Its sheep, in the sidebar's order.</summary>
    public ObservableCollection<SheepViewModel> Sheep { get; } = [];

    [ObservableProperty] private bool _hasSheep;

    /// <summary>The sign: "Barn — 2 ended".</summary>
    [ObservableProperty] private string _header = "";

    /// <summary>What a screen reader says for it: the sign, and its computer's name when the badge shows.</summary>
    [ObservableProperty] private string _accessibleName = "";

    internal void Sync(IReadOnlyList<TerminalItemViewModel> items)
    {
        foreach (var gone in _sheep.Keys.Except(items).ToList())
            _sheep.Remove(gone);
        foreach (var item in items.Where(i => !_sheep.ContainsKey(i)))
            _sheep[item] = new SheepViewModel(item);

        var where = Owner is { Badge.IsVisible: true } computer ? $"{Tr.Pasture_Barn}, {computer.Name}" : Tr.Pasture_Barn;
        foreach (var sheep in _sheep.Values)
            sheep.Sync(where, null);
        Sheep.SyncTo([.. items.Select(i => _sheep[i])]);
        HasSheep = Sheep.Count > 0;
        var count = HasSheep ? $" — {Count(Sheep.Count, Tr.Pasture_BarnOne, Tr.Pasture_BarnMany)}" : "";
        Header = Tr.Pasture_Barn + count;
        AccessibleName = where + count;
    }
}

/// <summary>
/// The Pasture (docs/design/20, ADR-0021): every computer's agents as a flock, a paddock per workspace
/// in the sidebar's order, then the hillside. Built from the sidebar's own tree after each refresh, so
/// it never disagrees with it. UI thread.
/// </summary>
public sealed partial class PastureViewModel : ObservableObject
{
    readonly Dictionary<(Connection.Machine?, string?), PaddockViewModel> _paddocks = [];
    readonly Dictionary<object, BarnViewModel> _barns = []; // by computer; NoOwner where none is named (tests)
    static readonly object NoOwner = new();

    /// <summary>A barn per computer shown, after the paddocks, in the same order: each holds that computer's ended agents.</summary>
    public ObservableCollection<BarnViewModel> Barns { get; } = [];

    /// <summary>The paddocks: each computer's workspaces in document order, then its hillside when it has agents.</summary>
    public ObservableCollection<PaddockViewModel> Paddocks { get; } = [];

    /// <summary>How many sheep need the shepherd, across every paddock: the window's title says it.</summary>
    [ObservableProperty] private int _needsYouCount;

    /// <summary>Whether any agent is out at all; an empty Pasture says so in words.</summary>
    [ObservableProperty] private bool _hasSheep;

    /// <summary>The sheep the sheepdog sits beside: the one that has needed you longest; null when none does.</summary>
    [ObservableProperty] private SheepViewModel? _dogBeside;

    /// <summary>
    /// A sheep is a terminal whose program has reported a status at least once (OSC 7501): an agent.
    /// A plain shell is not one (ADR-0007), and stays only in the sidebar.
    /// </summary>
    public static bool IsSheep(TerminalItemViewModel item) => item.Terminal.Reported;

    /// <summary>Rebuilds the paddocks from each computer's sidebar tree, already synced.</summary>
    public void Sync(IEnumerable<(Connection.Machine? Owner, WorkspaceTreeViewModel Tree)> computers)
    {
        var wanted = new List<PaddockViewModel>();
        var barns = new List<BarnViewModel>();
        foreach (var (owner, tree) in computers)
        {
            foreach (var group in tree.Groups)
                wanted.Add(Paddock(owner, group.WorkspaceId, group.Name, group.Accent, group.Terminals));
            var hillside = Paddock(owner, null, Tr.Workspaces_None, null, tree.Loose);
            if (hillside.HasSheep)
                wanted.Add(hillside);

            if (!_barns.TryGetValue(owner ?? NoOwner, out var barn))
                _barns[owner ?? NoOwner] = barn = new BarnViewModel(owner);
            barn.Sync([.. tree.Groups.SelectMany(g => g.Terminals).Concat(tree.Loose).Where(i => IsSheep(i) && i.IsEnded)]);
            barns.Add(barn);
        }

        foreach (var gone in _paddocks.Where(p => !wanted.Contains(p.Value)).Select(p => p.Key).ToList())
            _paddocks.Remove(gone);
        foreach (var gone in _barns.Where(b => !barns.Contains(b.Value)).Select(b => b.Key).ToList())
            _barns.Remove(gone);
        Paddocks.SyncTo(wanted);
        Barns.SyncTo(barns);
        NeedsYouCount = wanted.Sum(p => p.NeedsYouCount);
        HasSheep = wanted.Any(p => p.HasSheep) || barns.Any(b => b.HasSheep);

        // The dog: the sheep that has needed you longest, in the order Next needing you keeps (NeedsYouOrder);
        // ties keep the paddocks' and spots' order, so the dog never hops.
        var sheep = wanted.SelectMany(p => p.Sheep).ToList();
        DogBeside = NeedsYouOrder.LongestWaitFirst(sheep, s => s.Item).FirstOrDefault();
        foreach (var one in sheep)
            one.SetDog(one == DogBeside);
        PlaceShepherd();
        Listen(sheep);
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
        if (!came || !PastureLooks.Bleat || PastureLooks.Quiet || _mainActive || _pastureActive)
            return;
        var at = Clock.GetUtcNow();
        if (at - _lastBleat < PastureBleat.Apart)
            return;
        _lastBleat = at;
        Bleats++;
        Sound?.Play(PastureBleat.Wav);
    }

    // ---- The shepherd (design 23 G15): where the person is, never steered, never walking for its own sake ----

    TerminalItemViewModel? _focused;
    bool _mainActive = true, _pastureActive;
    SheepViewModel? _card;

    /// <summary>The sheep the shepherd stands beside; null while it waits at the house.</summary>
    [ObservableProperty] private SheepViewModel? _shepherdBeside;

    /// <summary>The shepherd waits at the house: no Peguwire window is active, or the person looks at no sheep.</summary>
    [ObservableProperty] private bool _shepherdHome = true;

    /// <summary>From the main window: the terminal in its focused pane, and whether that window is active.</summary>
    public void Watch(TerminalItemViewModel? focused, bool mainActive)
    {
        (_focused, _mainActive) = (focused, mainActive);
        PlaceShepherd();
    }

    /// <summary>The Pasture's own window became active or inactive.</summary>
    public void PastureWindowActive(bool active)
    {
        _pastureActive = active;
        PlaceShepherd();
    }

    /// <summary>A sheep's card opened or closed: while open, the shepherd stands by that sheep.</summary>
    public void ShowingCard(SheepViewModel sheep, bool open)
    {
        if (open)
            _card = sheep;
        else if (_card == sheep)
            _card = null;
        PlaceShepherd();
    }

    /// <summary>
    /// Beside the sheep whose card is open, else the one whose terminal is in the focused pane; at the house while no
    /// Peguwire window is active, or neither is a sheep in the Pasture (a plain shell, an empty pane).
    /// </summary>
    void PlaceShepherd()
    {
        var all = Paddocks.SelectMany(p => p.Sheep).Concat(Barns.SelectMany(b => b.Sheep)).ToList();
        var beside = !(_mainActive || _pastureActive) ? null
            : _card is { } card && all.Contains(card) ? card
            : all.FirstOrDefault(s => s.Item == _focused);
        foreach (var one in all)
            one.HasShepherd = one == beside;
        ShepherdBeside = beside;
        ShepherdHome = beside is null;
    }

    PaddockViewModel Paddock(Connection.Machine? owner, string? workspaceId, string name, int? accent, IEnumerable<TerminalItemViewModel> items)
    {
        if (!_paddocks.TryGetValue((owner, workspaceId), out var paddock))
            _paddocks[(owner, workspaceId)] = paddock = new PaddockViewModel(owner, workspaceId);
        // An ended agent's sheep is in the barn, and leaves its spot free.
        paddock.Sync(name, accent, [.. items.Where(i => IsSheep(i) && !i.IsEnded)]);
        return paddock;
    }
}
