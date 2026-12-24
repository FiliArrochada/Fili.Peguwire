using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The sidebar's folds (its tree's and its agents' headings): a folded section keeps its heading only. While both
/// are open the tree fills and the agents take up to half the sidebar; with the tree folded the agents take all the
/// room it gave up, so on a short screen either can have it. A fold the person changes is kept through
/// <paramref name="save"/>; one put back by <see cref="Restore"/> is not. It listens to its controls itself: made
/// once, it needs nothing more from the view.
/// </summary>
/// <param name="sections">The grid of heading, tree and agents: row 1 the tree, row 2 the agents.</param>
/// <param name="sidebar">What the agents' share is measured against.</param>
internal sealed class SidebarFolds
{
    readonly ToggleButton _treeFold, _agentsFold;
    readonly Control _treeHost, _agentsScroll, _sidebar;
    readonly Grid _sections;
    readonly Action<bool, bool> _save;
    bool _restoring;

    public SidebarFolds(ToggleButton treeFold, ToggleButton agentsFold, Control treeHost, Control agentsScroll, Grid sections,
        Control sidebar, Action<bool, bool> save)
    {
        (_treeFold, _agentsFold, _treeHost, _agentsScroll, _sections, _sidebar, _save) =
            (treeFold, agentsFold, treeHost, agentsScroll, sections, sidebar, save);
        sidebar.SizeChanged += (_, _) => Apply();
        treeFold.IsCheckedChanged += (_, _) => Changed();
        agentsFold.IsCheckedChanged += (_, _) => Changed();
    }

    /// <summary>The folds as this device kept them (settings, per device); nothing is saved while they are put back.</summary>
    public void Restore(bool treeFolded, bool agentsFolded)
    {
        _restoring = true;
        try
        {
            _treeFold.IsChecked = treeFolded;
            _agentsFold.IsChecked = agentsFolded;
        }
        finally
        {
            _restoring = false;
        }
        Apply();
    }

    void Changed()
    {
        Apply();
        if (!_restoring)
            _save(_treeFold.IsChecked == true, _agentsFold.IsChecked == true);
    }

    void Apply()
    {
        var treeOpen = _treeFold.IsChecked != true;
        var agentsOpen = _agentsFold.IsChecked != true;
        _treeHost.IsVisible = treeOpen;
        _agentsScroll.IsVisible = agentsOpen;
        var rows = _sections.RowDefinitions;
        rows[1].Height = treeOpen ? GridLength.Star : GridLength.Auto;
        rows[2].Height = treeOpen || !agentsOpen ? GridLength.Auto : GridLength.Star;
        _agentsScroll.MaxHeight = treeOpen ? Math.Max(120, _sidebar.Bounds.Height / 2 - 40) : double.PositiveInfinity;
    }
}
