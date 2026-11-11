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

    internal TerminalListViewModel(IUiDispatcher ui) => _ui = ui;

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

    void OnChanged(MirrorChange change) => RequestSync();

    /// <summary>
    /// Forgets every terminal now (UI thread): the core they belong to is no longer the one in use (a
    /// phone switched computers, or forgot the last one). A loss keeps them, greyed; this does not.
    /// </summary>
    public void Clear()
    {
        Follow(null);
        Sync(new Dictionary<string, Terminal>());
    }

    void RequestSync()
    {
        if (Interlocked.Exchange(ref _syncPosted, 1) == 0)
            _ui.Post(() =>
            {
                Volatile.Write(ref _syncPosted, 0);
                if (_mirror is { } m)
                    Sync(m.Terminals);
            });
    }

    /// <summary>Makes <see cref="Items"/> match <paramref name="terminals"/>: updates rows in place, adds, removes, sorts.</summary>
    internal void Sync(IReadOnlyDictionary<string, Terminal> terminals)
    {
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!terminals.ContainsKey(Items[i].Address))
                Items.RemoveAt(i);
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
                Items.Add(new TerminalItemViewModel(terminal) { Owner = Owner });
            }
        }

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

        Synced?.Invoke();
    }

    /// <summary>The computer these terminals are on (docs/design/16); set by <see cref="Connection.Machine"/>, null in tests.</summary>
    public Connection.Machine? Owner { get; set; }

    /// <summary>The row for <paramref name="address"/>, if listed.</summary>
    public TerminalItemViewModel? Find(string address) => Items.FirstOrDefault(i => i.Address == address);
}
