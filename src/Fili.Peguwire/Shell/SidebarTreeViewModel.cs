using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The sidebar's tree (docs/design/16): with one computer, its workspace groups; with several, one node per
/// connected computer with its workspaces under it, or one list of every computer's workspaces when the person
/// chose it. A computer that is not connected leaves the tree (D99); <see cref="Sync"/> says which, for the
/// Machines pane. <see cref="MainViewModel"/> composes it; what is selected stays there, with the panes.
/// </summary>
public sealed partial class SidebarTreeViewModel(MachineRegistry computers, SettingsStore settings) : ObservableObject
{
    readonly Dictionary<Machine, ComputerNodeViewModel> _nodes = [];

    /// <summary>The tree's top level: workspace groups, computer nodes, then loose terminals.</summary>
    public ObservableCollection<object> TreeRoots { get; } = [];

    /// <summary>The person chose one list of workspaces over a node per computer (Settings, docs/design/16).</summary>
    public bool IsOneList => computers.ShowsComputers && settings.Current.Sidebar == SidebarLooks.OneList;

    /// <summary>The sidebar's top level is the computers (its header says so, + adds one).</summary>
    [ObservableProperty] private bool _showsComputerNodes;

    /// <summary>The saved settings changed: the sidebar's look may have.</summary>
    public void SettingsChanged() => OnPropertyChanged(nameof(IsOneList));

    /// <summary>Forgets the node of a computer no longer in the window.</summary>
    public void Keep(IReadOnlyCollection<Machine> machines)
    {
        foreach (var gone in _nodes.Keys.Where(m => !machines.Contains(m)).ToList())
            _nodes.Remove(gone);
    }

    /// <summary>
    /// Each computer's tree from its own layout, then the top level. <paramref name="shown"/> gives a computer's
    /// terminals as the window lists them. Returns the computers that are not connected, in order, and the core
    /// ids they are known by; none when the tree has no computer level.
    /// </summary>
    public (IReadOnlyList<ComputerRowViewModel> Away, IReadOnlyCollection<string> AwayCores) Sync(
        Machine current, string? currentWorkspace, Func<Machine, IReadOnlyList<TerminalItemViewModel>> shown)
    {
        foreach (var machine in computers.All)
            machine.Tree.Sync(machine.Store.Document, shown(machine), machine == current ? currentWorkspace : null);

        // A phone or a one-computer run: no computer level. A window showing every computer always has
        // it (its + adds a computer, each node's + a workspace there), unless the person chose one list.
        ShowsComputerNodes = computers.ShowsComputers && !IsOneList;
        if (!computers.ShowsComputers && computers.All.Count == 1)
        {
            TreeRoots.SyncTo(computers.Primary.Tree.Nodes.ToList());
            return ([], []);
        }

        var roots = new List<object>();
        var loose = new List<TerminalItemViewModel>();
        var away = new List<ComputerRowViewModel>();
        var awayCores = new HashSet<string>(StringComparer.Ordinal);
        foreach (var machine in computers.All)
        {
            if (!_nodes.TryGetValue(machine, out var node))
                _nodes[machine] = node = new ComputerNodeViewModel(machine, computers);
            node.IsCurrent = machine == current;
            // A computer that is not connected leaves the tree, in either look, for the Machines pane,
            // where its Reconnect is (owner, D99): never a row among the connected ones.
            if (!machine.Connection.IsConnected)
            {
                away.Add(node.Row);
                if (machine.KnownCoreId is { Length: > 0 } core)
                    awayCores.Add(core);
            }
            // One list: every connected computer's workspaces side by side, each with its badge, then all
            // their loose terminals.
            else if (IsOneList)
            {
                roots.AddRange(machine.Tree.Groups);
                loose.AddRange(machine.Tree.Loose);
            }
            else
            {
                roots.Add(node);
            }
        }

        if (IsOneList)
            WorkspaceTreeViewModel.MarkLoose(loose, loose, afterGroups: roots.Count > 0);
        MarkComputerLines(roots.OfType<ComputerNodeViewModel>().ToList());
        TreeRoots.SyncTo(roots.Concat(loose).ToList());
        return (away, awayCores);
    }

    /// <summary>
    /// Several computers in the tree: a line above each but the first, and none above a computer's loose
    /// terminals (below them comes the next computer, so that line made them look like its own). One
    /// computer keeps the line between its workspaces and its loose terminals.
    /// </summary>
    internal static void MarkComputerLines(IReadOnlyList<ComputerNodeViewModel> nodes)
    {
        var several = nodes.Count > 1;
        for (var i = 0; i < nodes.Count; i++)
        {
            nodes[i].StartsAfterAnother = several && i > 0;
            if (several)
                WorkspaceTreeViewModel.MarkLoose(nodes[i].Machine.Tree.Loose, [], afterGroups: false);
        }
    }
}
