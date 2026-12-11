using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// The sidebar list, over the supervisor's <see cref="TerminalMirror"/>. Mirror changes arrive on the
/// mirror's task; they only mark the list dirty, and one sync per UI turn copies the mirror's snapshot
/// into the collection (D5), so a burst of events costs one update.
/// </summary>
public sealed partial class TerminalListViewModel : ObservableObject
{
    readonly IUiDispatcher _ui;
    TerminalMirror? _mirror;
    TerminalMirror? _syncedMirror;
    int _syncPosted;

    public TerminalListViewModel(ConnectionSupervisor supervisor, IUiDispatcher ui)
        : this(ui)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
        };
        // Built after the host started: the supervisor may have connected already.
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal TerminalListViewModel(IUiDispatcher ui, Sessions.FreshSizes? fresh = null)
    {
        _ui = ui;
        _fresh = fresh ?? Sessions.FreshSizes.Shared;
        // Sizes arrive from the archive off the UI thread; the rows hear of them on it.
        _fresh.Changed += () => _ui.Post(SayFresh);
    }

    readonly Sessions.FreshSizes _fresh;

    /// <summary>Tells every row how big a fresh session of its agent is on this computer (design 22 D21).</summary>
    void SayFresh()
    {
        foreach (var row in Items)
            row.SetFreshSize(_fresh.Of(CoreId, row.Agent?.Agent));
    }

    /// <summary>The core these terminals are on: <see cref="Owner"/>'s, or one a test names.</summary>
    internal string? CoreId
    {
        get => _coreId ?? Owner?.KnownCoreId;
        set => _coreId = value;
    }

    string? _coreId;

    /// <summary>Every terminal, pinned first, then live, then by number.</summary>
    public ObservableCollection<TerminalItemViewModel> Items { get; } = [];

    /// <summary>Raised on the UI thread after a sync changed the list.</summary>
    public event Action? Synced;

    /// <summary>Follows a new connection's mirror (the previous one has ended with its connection).</summary>
    internal void Follow(TerminalMirror? mirror)
    {
        if (_mirror is not null)
            _mirror.Changed -= OnChanged;
        _mirror = mirror;
        if (mirror is null)
            return;
        mirror.Changed += OnChanged;
        RequestSync();
    }

    /// <summary>Whether the UI has consumed a snapshot from this connection, not its predecessor.</summary>
    internal bool HasSnapshot(TerminalMirror? current) => current is not null && ReferenceEquals(current, _syncedMirror);

    void OnChanged(MirrorChange change) => RequestSync();

    /// <summary>
    /// Forgets every terminal now (UI thread): the core they belong to is no longer the one in use (a
    /// phone switched computers, or forgot the last one). A loss keeps them, greyed; this does not.
    /// </summary>
    public void Clear()
    {
        Follow(null);
        _syncedMirror = null;
        Sync(new Dictionary<string, Terminal>(), announceGone: false);
    }

    /// <summary>
    /// Raised on the UI thread with the terminals a sync took off the list: the core removed them, or a new
    /// connection's list no longer has them. Not for <see cref="Clear"/>, which removes nothing from a core.
    /// </summary>
    public event Action<IReadOnlyList<Terminal>>? Gone;

    void RequestSync()
    {
        if (Interlocked.Exchange(ref _syncPosted, 1) == 0)
            _ui.Post(() =>
            {
                Volatile.Write(ref _syncPosted, 0);
                if (_mirror is { } m)
                    Sync(m.Terminals, m);
            });
    }

    /// <summary>Makes <see cref="Items"/> match <paramref name="terminals"/>: updates rows in place, adds, removes, sorts.</summary>
    internal void Sync(IReadOnlyDictionary<string, Terminal> terminals, TerminalMirror? from = null, bool announceGone = true)
    {
        var gone = new List<Terminal>();
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!terminals.ContainsKey(Items[i].Address))
            {
                gone.Add(Items[i].Terminal);
                Items.RemoveAt(i);
            }
        }

        var known = Items.ToDictionary(i => i.Address);
        foreach (var (address, terminal) in terminals)
        {
            if (known.TryGetValue(address, out var item))
            {
                if (!ReferenceEquals(item.Terminal, terminal))
                    item.Update(terminal);
            }
            else
            {
                var added = new TerminalItemViewModel(terminal) { Owner = Owner };
                // A name given in Peguwire arrives after the sync: the rows that name this one follow it.
                added.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(TerminalItemViewModel.Title) && _lineage.ContainsKey(added.Address))
                        SayLineage();
                    if (e.PropertyName == nameof(TerminalItemViewModel.Title) && added.SharesTree)
                        SayShared();
                };
                Items.Add(added);
            }
        }

        _lineage = TerminalLineage.Of(terminals);
        SayLineage();
        SayShared();
        SayFresh();

        // Insertion sort by moves: the list is nearly sorted after an update, and Move keeps
        // the selected row selected where Clear/Add would not.
        for (var i = 1; i < Items.Count; i++)
        {
            var j = i;
            while (j > 0 && Items[j - 1].SortKey.CompareTo(Items[i].SortKey) > 0)
                j--;
            if (j != i)
                Items.Move(i, j);
        }

        _syncedMirror = from;
        if (announceGone && gone.Count > 0)
            Gone?.Invoke(gone);
        Synced?.Invoke();
    }

    IReadOnlyDictionary<string, TerminalLineage.Place> _lineage = new Dictionary<string, TerminalLineage.Place>();

    /// <summary>Tells every row which terminal started it and which it started, by their titles now.</summary>
    void SayLineage()
    {
        var byAddress = Items.ToDictionary(i => i.Address);
        string Title(string address) => byAddress.TryGetValue(address, out var row) ? row.Title : address;
        foreach (var row in Items)
        {
            var place = _lineage.GetValueOrDefault(row.Address);
            row.SetLineage(place?.Parent is { } parent ? Title(parent) : null, place is null ? [] : [.. place.Children.Select(Title)]);
            row.Started = place is null ? [] : [.. place.Children.Select(byAddress.GetValueOrDefault).OfType<TerminalItemViewModel>()];
        }
    }

    /// <summary>Tells every row whose agent shares its working tree with another here (design 26); the rest, nobody.</summary>
    void SayShared()
    {
        var shares = SharedTrees.Of(Items.Select(i => SharedTrees.MemberOf(i, "")).OfType<SharedTrees.Member>());
        foreach (var row in Items)
            row.SetSharedTree(shares.GetValueOrDefault($"/{row.Address}"));
    }

    /// <summary>The computer these terminals are on (docs/design/16); set by <see cref="Connection.Machine"/>, null in tests.</summary>
    public Connection.Machine? Owner { get; set; }

    /// <summary>The row for <paramref name="address"/>, if listed.</summary>
    public TerminalItemViewModel? Find(string address) => Items.FirstOrDefault(i => i.Address == address);
}
