using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The sidebar tree's own handling: Esc goes back to the pane, a right press never selects (selecting a row opens
/// it, and the menu alone must not move panes), a right click, long press or menu key opens the row's menu, as its
/// ⋮ does under the button, a computer's or workspace's icon opens or closes its row, and that open state is bound
/// to the row's view model at every level. It listens to the tree itself: made once, before any other tunnel press
/// handler on the tree (a right press must be handled first), it needs nothing more from the view.
/// </summary>
/// <param name="menuFor">A row's menu, or null for a row with nothing to offer.</param>
/// <param name="open">Opens a menu at a control.</param>
/// <param name="menuOpened">Told before a menu opens: a long press that became one is not a tap or a drag.</param>
/// <param name="escape">Esc on the tree, with no modifier; false when there is nowhere to go back to.</param>
internal sealed class SidebarTreeRows
{
    readonly Func<object, ContextMenu?> _menuFor;
    readonly Action<ContextMenu, Control?> _open;
    readonly Action _menuOpened;
    readonly Func<bool> _escape;

    public SidebarTreeRows(TreeView tree, Func<object, ContextMenu?> menuFor, Action<ContextMenu, Control?> open, Action menuOpened, Func<bool> escape)
    {
        (_menuFor, _open, _menuOpened, _escape) = (menuFor, open, menuOpened, escape);
        tree.AddHandler(InputElement.PointerPressedEvent, IgnoreRightPress, RoutingStrategies.Tunnel);
        tree.ContextRequested += OnContextRequested;
        tree.KeyDown += OnKeyDown;
        tree.AddHandler(Button.ClickEvent, OnMenuClick);
        tree.AddHandler(Button.ClickEvent, OnToggleClick);
        // Computers and workspaces open by default and remember it, and their icons read it from the view model.
        tree.ContainerPrepared += BindExpanded;
    }

    void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && _escape())
            e.Handled = true;
    }

    static void IgnoreRightPress(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Visual v && e.GetCurrentPoint(v).Properties.IsRightButtonPressed)
            e.Handled = true;
    }

    void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        _menuOpened();
        if ((e.Source as Control)?.DataContext is not { } node || _menuFor(node) is not { } menu)
            return;
        _open(menu, e.Source as Control);
        e.Handled = true;
    }

    /// <summary>A row's ⋮: the same menu as a right click, under the button.</summary>
    void OnMenuClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { Classes: var c } button || !c.Contains("rowMenu") || button.DataContext is not { } node)
            return;
        e.Handled = true;
        if (_menuFor(node) is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.BottomEdgeAlignedRight;
            _open(menu, button);
        }
    }

    /// <summary>
    /// A computer's or a workspace's icon: opens or closes its own row (the tree shows no expand arrow). The row's
    /// IsExpanded is bound to its view model's, so the choice is kept as the arrow's was.
    /// </summary>
    static void OnToggleClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { Classes: var c } button || !c.Contains("rowToggle")
            || button.FindAncestorOfType<TreeViewItem>() is not { } row)
            return;
        e.Handled = true;
        row.IsExpanded = !row.IsExpanded;
    }

    /// <summary>
    /// Ties a computer's or a workspace's row open state to its view model, two ways, at every level: with
    /// several computers a workspace is a computer's child, prepared by that row and not by the tree, so a
    /// handler on the tree alone left it unbound (its icon never showed it closed, nor was that kept).
    /// </summary>
    static void BindExpanded(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not TreeViewItem item)
            return;
        if (item.DataContext is Workspaces.WorkspaceGroupViewModel or Connection.ComputerNodeViewModel)
            item.Bind(TreeViewItem.IsExpandedProperty, new Binding(nameof(Workspaces.WorkspaceGroupViewModel.IsExpanded)) { Mode = BindingMode.TwoWay });
        else
            item.ClearValue(TreeViewItem.IsExpandedProperty); // a container reused for a terminal row keeps no binding to a property it lacks
        // Its own children (a computer's workspaces): once per container, however often it is prepared.
        item.ContainerPrepared -= BindExpanded;
        item.ContainerPrepared += BindExpanded;
    }
}
