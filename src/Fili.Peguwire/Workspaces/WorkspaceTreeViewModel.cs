using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Workspaces;

/// <summary>A workspace in the sidebar, with its terminals under it.</summary>
public sealed partial class WorkspaceGroupViewModel : ObservableObject
{
    internal WorkspaceGroupViewModel(string workspaceId, Connection.Machine? owner = null) => (WorkspaceId, Owner) = (workspaceId, owner);

    /// <summary>The computer whose layout holds it (docs/design/16); null in tests.</summary>
    public Connection.Machine? Owner { get; }

    /// <summary>The workspace's id.</summary>
    public string WorkspaceId { get; }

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
    public int Accent => (int)(Fnv(WorkspaceId) % 6);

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

    /// <summary>
    /// What a screen reader says for the group: its name, and "shown" for the one on screen, which the
    /// sidebar marks only in bold.
    /// </summary>
    public string AccessibleName => (IsCurrent ? Fmt(Tr.Workspaces_Shown, Header) : Header) + (ShowsCount ? ", " + CountWords : "");

    [ObservableProperty] private bool _isExpanded = true;

    /// <summary>How many terminals it holds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCount), nameof(CountWords), nameof(AccessibleName))]
    private int _terminalCount;

    /// <summary>It says how many terminals it holds, open or closed (owner, 2026-11-19); an empty one shows no count.</summary>
    public bool ShowsCount => TerminalCount > 0;

    /// <summary>The count in words, for the tooltip and a screen reader.</summary>
    public string CountWords => Count(TerminalCount, Tr.Summary_TerminalsOne, Tr.Summary_TerminalsMany);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    private bool _isCurrent;

    /// <summary>Its terminals, in list order.</summary>
    public ObservableCollection<TerminalItemViewModel> Terminals { get; } = [];
}

/// <summary>
/// The sidebar tree (P2): one group per workspace in document order, then the terminals no workspace
/// holds, at the same level (owner, 2026-11-16: "no workspace" was a group that showed nothing when
/// chosen). A terminal belongs to the workspace its <c>peguwire.workspace</c> label names; no label, or a
/// workspace the document no longer has, leaves it loose. Rows are the list's own view models,
/// regrouped on each sync.
/// </summary>
public sealed partial class WorkspaceTreeViewModel : ObservableObject
{
    /// <summary>Every terminal of its computer, in a workspace or not.</summary>
    [ObservableProperty] private int _terminalCount;

    readonly Dictionary<string, WorkspaceGroupViewModel> _groups = [];
    readonly Connection.Machine? _owner;

    public WorkspaceTreeViewModel(Connection.Machine? owner = null) => _owner = owner;

    /// <summary>The workspaces, in document order.</summary>
    public ObservableCollection<WorkspaceGroupViewModel> Groups { get; } = [];

    /// <summary>The terminals in no workspace, in list order.</summary>
    public ObservableCollection<TerminalItemViewModel> Loose { get; } = [];

    /// <summary>What the tree shows at this level: <see cref="Groups"/>, then <see cref="Loose"/>.</summary>
    public ObservableCollection<object> Nodes { get; } = [];

    /// <summary>The workspace group with <paramref name="id"/>, if shown.</summary>
    public WorkspaceGroupViewModel? Find(string? id) => id is not null && _groups.TryGetValue(id, out var g) ? g : null;

    /// <summary>The workspace id <paramref name="item"/>'s label names, if the document has it.</summary>
    public static string? MembershipOf(TerminalItemViewModel item, WorkspaceDocument document) =>
        item.Terminal.Labels.TryGetValue(WorkspaceDocument.WorkspaceLabel, out var id) && document.Find(id) is not null ? id : null;

    /// <summary>Regroups <paramref name="terminals"/> (already sorted) under <paramref name="document"/>'s workspaces.</summary>
    public void Sync(WorkspaceDocument document, IReadOnlyList<TerminalItemViewModel> terminals, string? current)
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

        var loose = new List<TerminalItemViewModel>();
        foreach (var item in terminals)
        {
            if (Find(MembershipOf(item, document)) is { } group)
                members[group].Add(item);
            else
                loose.Add(item);
        }

        foreach (var group in wanted)
        {
            group.Terminals.SyncTo(members[group]);
            group.TerminalCount = members[group].Count;
            group.Header = group.Name;
            group.IsCurrent = group.WorkspaceId == current;
        }

        MarkLoose(terminals, loose, afterGroups: wanted.Count > 0);
        Groups.SyncTo(wanted);
        Loose.SyncTo(loose);
        Nodes.SyncTo([.. wanted, .. loose]);
        TerminalCount = terminals.Count;
    }

    /// <summary>The first of <paramref name="loose"/> starts below a line when workspaces come before it; no other row does.</summary>
    internal static void MarkLoose(IEnumerable<TerminalItemViewModel> all, IReadOnlyList<TerminalItemViewModel> loose, bool afterGroups)
    {
        foreach (var item in all)
            item.StartsLoose = false;
        if (afterGroups && loose.Count > 0)
            loose[0].StartsLoose = true;
    }
}
