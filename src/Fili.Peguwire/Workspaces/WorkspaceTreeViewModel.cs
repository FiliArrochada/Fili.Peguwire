using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Workspaces;

/// <summary>One sidebar group: a workspace, or the terminals no workspace claims.</summary>
public sealed partial class WorkspaceGroupViewModel : ObservableObject
{
    internal WorkspaceGroupViewModel(string? workspaceId, Connection.Machine? owner = null) => (WorkspaceId, Owner) = (workspaceId, owner);

    /// <summary>The computer whose layout holds it (docs/design/16); null in tests.</summary>
    public Connection.Machine? Owner { get; }

    /// <summary>The workspace's id; null for <i>Unassigned</i>.</summary>
    public string? WorkspaceId { get; }

    /// <summary>True for the <i>Unassigned</i> group.</summary>
    public bool IsUnassigned => WorkspaceId is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Initial))]
    private string _name = "";

    /// <summary>The workspace tile's letter: the name's first letter or digit, upper case.</summary>
    public string Initial => Name.FirstOrDefault(char.IsLetterOrDigit) is var c and not '\0'
        ? char.ToUpperInvariant(c).ToString() : "·";

    /// <summary>
    /// The tile's colour, 0–5, from the workspace id: stable across renames and runs (a fixed hash,
    /// never <see cref="string.GetHashCode()"/>, which changes per process).
    /// </summary>
    public int Accent => WorkspaceId is null ? 0 : (int)(Fnv(WorkspaceId) % 6);

    static uint Fnv(string s)
    {
        var h = 2166136261u;
        foreach (var ch in s)
            h = (h ^ ch) * 16777619u;
        return h;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    private string _header = "";

    /// <summary>What a screen reader says for the group: its header (name and count).</summary>
    public string AccessibleName => Header;
    [ObservableProperty] private bool _isExpanded = true;
    [ObservableProperty] private bool _isCurrent;

    /// <summary>Its terminals, in list order.</summary>
    public ObservableCollection<TerminalItemViewModel> Terminals { get; } = [];
}

/// <summary>
/// The sidebar tree (P2): one group per workspace in document order, then <i>Unassigned</i>. A terminal
/// belongs to the workspace its <c>peguwire.workspace</c> label names; no label, or a workspace the
/// document no longer has, is unassigned. Rows are the list's own view models, regrouped on each sync.
/// </summary>
public sealed class WorkspaceTreeViewModel
{
    readonly Dictionary<string, WorkspaceGroupViewModel> _groups = [];
    readonly Connection.Machine? _owner;

    public WorkspaceTreeViewModel(Connection.Machine? owner = null)
    {
        _owner = owner;
        Unassigned = new(null, owner) { Name = Tr.Workspaces_Unassigned };
    }

    /// <summary>Terminals started elsewhere, or whose workspace was removed. Always present.</summary>
    public WorkspaceGroupViewModel Unassigned { get; }

    /// <summary>The groups shown.</summary>
    public ObservableCollection<WorkspaceGroupViewModel> Groups { get; } = [];

    /// <summary>The workspace group with <paramref name="id"/>, if shown.</summary>
    public WorkspaceGroupViewModel? Find(string? id) => id is not null && _groups.TryGetValue(id, out var g) ? g : null;

    /// <summary>The workspace id <paramref name="item"/>'s label names, if the document has it.</summary>
    public static string? MembershipOf(TerminalItemViewModel item, WorkspaceDocument document) =>
        item.Terminal.Labels.TryGetValue(WorkspaceDocument.WorkspaceLabel, out var id) && document.Find(id) is not null ? id : null;

    /// <summary>Regroups <paramref name="terminals"/> (already sorted) under <paramref name="document"/>'s workspaces.</summary>
    /// <param name="emptyUnassigned">
    /// False to leave <i>Unassigned</i> out while it is empty (a computer that is away: "(0)" says
    /// nothing about it).
    /// </param>
    public void Sync(WorkspaceDocument document, IReadOnlyList<TerminalItemViewModel> terminals, string? current, bool emptyUnassigned = true)
    {
        var wanted = new List<WorkspaceGroupViewModel>();
        var members = new Dictionary<WorkspaceGroupViewModel, List<TerminalItemViewModel>>();
        foreach (var workspace in document.Workspaces)
        {
            if (!_groups.TryGetValue(workspace.Id, out var group))
                _groups[workspace.Id] = group = new WorkspaceGroupViewModel(workspace.Id, _owner);
            group.Name = workspace.Name;
            wanted.Add(group);
            members[group] = [];
        }

        foreach (var gone in _groups.Keys.Where(id => document.Find(id) is null).ToList())
            _groups.Remove(gone);

        wanted.Add(Unassigned);
        members[Unassigned] = [];
        foreach (var item in terminals)
            members[Find(MembershipOf(item, document)) ?? Unassigned].Add(item);
        if (!emptyUnassigned && members[Unassigned].Count == 0)
        {
            wanted.Remove(Unassigned);
            Unassigned.Terminals.Clear();
        }

        foreach (var group in wanted)
        {
            group.Terminals.SyncTo(members[group]);
            if (group.IsUnassigned)
                group.Name = Tr.Workspaces_Unassigned; // the current language's word, after a change too
            group.Header = group.IsUnassigned ? $"{group.Name} ({group.Terminals.Count})" : group.Name;
            group.IsCurrent = group.WorkspaceId is not null && group.WorkspaceId == current;
        }

        Groups.SyncTo(wanted);
    }
}
