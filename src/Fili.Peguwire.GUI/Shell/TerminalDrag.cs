using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Dragging a terminal (M9): from a sidebar row, a pane's title or a tab of it, onto a pane (a split, a tab, or its
/// place) or onto the sidebar (into a workspace or out of one), with the outline of where it would go, the list
/// scrolling under a drag held at its edge, and a touch press that never drags. <see cref="MainView"/> registers
/// the handlers and hands each event here.
/// </summary>
/// <param name="view">The view dragged over: its sidebar, panes and drop layer.</param>
internal sealed class TerminalDrag(MainView view)
{
    MainViewModel? ViewModel => view.ViewModel;
    TreeView Tree => view.Tree;
    ItemsControl PaneGrid => view.PaneGrid;
    Border DropHighlight => view.DropHighlight;
    Border DropPreview => view.DropPreview;
    Canvas DropLayer => view.DropLayer;
    Dispatcher Dispatcher => view.Dispatcher;
    void Fire(Task work, string what) => view.Fire(work, what);
    void CloseDrawer() => view.CloseDrawer();
    static PaneSlotViewModel? SlotOf(object? source) => MainView.SlotOf(source);

    /// <summary>A long press opened a row's menu: no drag, and its release opens nothing.</summary>
    internal void MenuOpened()
    {
        // A long press that became a menu is not a tap: the row must not open as well when the finger lifts.
        _heldTouch = _pending is { IsTouch: true };
        _pending = null;
    }

    /// <summary>What a dragged terminal carries: its pane value, a line break, then the pane it left (empty when none). The Pasture's sheep carry it too.</summary>
    internal static readonly DataFormat<string> TerminalFormat = DataFormat.CreateStringApplicationFormat("peguwire-terminal");
    const double DragThreshold = 6;

    /// <summary>A left press that may become a drag: what it would carry, and where it started.</summary>
    /// A row of a computer whose core was never reached has nothing to carry (<see cref="MainViewModel.PaneRefOf"/>): it only opens.
    /// A touch press never drags: moving the finger scrolls the list, and only a tap opens the row; a
    /// finger held still is a long press (the row's menu), never a tap, whichever comes first.
    sealed record PendingDrag(PointerPressedEventArgs Press, Point Start, string? Address, int? FromPane, TerminalItemViewModel? Row, bool IsTouch = false,
        long PressedAt = 0);

    /// <summary>A finger held at least this long (ms) is a long press, not a tap.</summary>
    const int LongPressMs = 450;

    PendingDrag? _pending;

    /// <summary>A finger's long press opened a row's menu: its release is swallowed.</summary>
    bool _heldTouch;

    /// <summary>
    /// A left press on a terminal row is held back from the tree: selecting opens the terminal, which
    /// a drag must not do first. Let go without moving, and it opens as a click always did.
    /// </summary>
    internal void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Tree).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Button>().Any() == true
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<TerminalItemViewModel>().FirstOrDefault() is not { } row)
            return;
        _pending = new PendingDrag(e, e.GetPosition(view), ViewModel?.PaneRefOf(row), null, row, e.Pointer.Type == PointerType.Touch, Environment.TickCount64);
        e.Handled = true;
    }

    internal void OnPaneTitlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PaneGrid).Properties.IsLeftButtonPressed || e.Pointer.Type == PointerType.Touch || e.Source is not Visual source)
            return;
        // A tab may become a drag to another pane (ADR-0020); let go without moving, its button clicks as
        // always (the press is not taken from it). Its × is a button of its own and never drags.
        if (source.GetSelfAndVisualAncestors().OfType<Button>().FirstOrDefault() is { DataContext: PaneTabViewModel paneTab } pressed
            && pressed.Command == ViewModel?.ShowTabCommand)
        {
            _pending = new PendingDrag(e, e.GetPosition(view), paneTab.Ref, paneTab.Slot.Index, null);
            return;
        }
        if (source.GetSelfAndVisualAncestors().OfType<Button>().Any()
            || !source.GetSelfAndVisualAncestors().OfType<Control>().Any(c => c.Classes.Contains("paneTitle"))
            || SlotOf(source) is not { Ref: { } address } slot)
            return;
        _pending = new PendingDrag(e, e.GetPosition(view), address, slot.Index, null);
    }

    internal void OnDragPointerMoved(object? sender, PointerEventArgs e) => Fire(OnDragPointerMovedAsync(sender, e), nameof(OnDragPointerMoved));

    async Task OnDragPointerMovedAsync(object? sender, PointerEventArgs e)
    {
        if (_pending is not { } pending)
            return;
        if (!e.GetCurrentPoint(view).Properties.IsLeftButtonPressed)
        {
            _pending = null;
            return;
        }

        var moved = e.GetPosition(view) - pending.Start;
        if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            return;
        // A finger that moves is scrolling: no drag, and no open when it lifts.
        if (pending.IsTouch)
        {
            _pending = null;
            return;
        }

        if (pending.Address is null)
            return;
        _pending = null;
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(TerminalFormat, $"{pending.Address}\n{pending.FromPane?.ToString() ?? ""}"));
        try
        {
            await DragDrop.DoDragDropAsync(pending.Press, data, DragDropEffects.Move);
        }
        finally
        {
            DropPreview.IsVisible = false;
            ClearSidebarDrop();
            StopDragScroll();
        }
    }

    /// <summary>
    /// The row under a drag over the sidebar (null where there is no row), and where dropping there would
    /// put the terminal (<see cref="MainViewModel.SidebarDropTarget"/>: a workspace id, "" for none, null
    /// for nowhere).
    /// </summary>
    (TreeViewItem? Row, string? Target) SidebarDrop(DragEventArgs e)
    {
        // Hit-tested where the pointer is, not the event's source: the list may have scrolled under a still
        // pointer since the last move (ScrollWhileDragging), and the source is the row that was there then.
        var row = (Tree.InputHitTest(e.GetPosition(Tree)) as Visual)?.GetSelfAndVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        var target = ViewModel is { } vm && Dragged(e) is { } dragged ? vm.SidebarDropTarget(dragged.Address, row?.DataContext) : null;
        return (row, target);
    }

    internal void ClearSidebarDrop() => DropHighlight.IsVisible = false;

    /// <summary>
    /// Outlines the whole place a drop would go, never one row: the order inside it is the list's own
    /// (pinned, live, then by number), wherever the terminal is let go. A workspace: its row and every
    /// terminal under it. No workspace: from the first terminal in none to the last, and on to the list's
    /// end when they are last (the empty area below is that place too). Placed again on every move, so it
    /// follows a scroll.
    /// </summary>
    void LightSidebarDrop(string pane, string target)
    {
        if (ViewModel is not { } vm || DropHighlight.Parent is not Visual area)
        {
            ClearSidebarDrop();
            return;
        }

        var rows = Tree.GetVisualDescendants().OfType<TreeViewItem>().Where(r => r.IsEffectivelyVisible).ToList();
        double Top(Visual v) => v.TranslatePoint(default, area)?.Y ?? 0;
        double top, bottom;
        if (target.Length > 0)
        {
            if (rows.FirstOrDefault(r => r.DataContext is WorkspaceGroupViewModel g && g.WorkspaceId == target
                                         && vm.SidebarDropTarget(pane, g) == target) is not { } group)
            {
                ClearSidebarDrop();
                return;
            }
            (top, bottom) = (Top(group), Top(group) + group.Bounds.Height);
        }
        else
        {
            var loose = rows.Where(r => r.DataContext is TerminalItemViewModel && vm.SidebarDropTarget(pane, r.DataContext) == "").ToList();
            var last = rows.Count > 0 ? Top(rows[^1]) + rows[^1].Bounds.Height : 0;
            top = loose.Count > 0 ? Top(loose[0]) : last;
            bottom = loose.Count > 0 && loose[^1] != rows[^1] && !rows[^1].GetVisualAncestors().Contains(loose[^1])
                ? Top(loose[^1]) + loose[^1].Bounds.Height
                : area.Bounds.Height;
        }

        (top, bottom) = (Math.Max(0, top), Math.Min(area.Bounds.Height, bottom));
        if (bottom - top < 4)
        {
            ClearSidebarDrop();
            return;
        }
        DropHighlight.Margin = new Thickness(0, top, 0, 0);
        DropHighlight.Height = bottom - top;
        DropHighlight.IsVisible = true;
    }

    internal void OnSidebarDragOver(object? sender, DragEventArgs e)
    {
        var (_, target) = SidebarDrop(e);
        e.DragEffects = target is null ? DragDropEffects.None : DragDropEffects.Move;
        if (target is not null && Dragged(e) is { } dragged)
            LightSidebarDrop(dragged.Address, target);
        else
            ClearSidebarDrop();
        if (Dragged(e) is { } carried && TreeScroller() is { } viewer)
            ScrollWhileDragging(carried.Address, e.GetPosition(viewer));
        e.Handled = true;
    }

    // ---- Scrolling the sidebar while a terminal is dragged over it ----------------------------------

    /// <summary>How near the list's top or bottom edge (px) a drag scrolls it, and how fast at the very edge (px per second).</summary>
    const double DragScrollEdge = 40, DragScrollMaxSpeed = 900;

    double _dragScrollStep;
    bool _dragScrolling;
    Point _dragAt;
    string? _dragPane;

    ScrollViewer? TreeScroller() => Tree.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    /// <summary>
    /// A drag held near the list's top or bottom edge scrolls it, faster the nearer the edge, so a small
    /// screen can still reach a workspace out of sight. A timer keeps it going while the pointer rests
    /// there (a drag reports only moves), and the outline follows whatever comes under the pointer.
    /// </summary>
    void ScrollWhileDragging(string pane, Point inViewer) => Fire(ScrollWhileDraggingAsync(pane, inViewer), nameof(ScrollWhileDragging));

    async Task ScrollWhileDraggingAsync(string pane, Point inViewer)
    {
        (_dragPane, _dragAt) = (pane, inViewer);
        var height = TreeScroller()?.Bounds.Height ?? 0;
        // A speed (px per second, signed), deeper into the edge band faster.
        _dragScrollStep = inViewer.Y < DragScrollEdge ? -DragScrollMaxSpeed * (DragScrollEdge - Math.Max(0, inViewer.Y)) / DragScrollEdge
            : inViewer.Y > height - DragScrollEdge ? DragScrollMaxSpeed * (Math.Min(height, inViewer.Y) - (height - DragScrollEdge)) / DragScrollEdge
            : 0;
        if (_dragScrollStep == 0 || _dragScrolling)
            return;
        _dragScrolling = true;
        try
        {
            // Steps as often as the system's timer allows while the pointer stays at the edge, each as far as
            // the time since the last one at that speed (the steps' own work included, so a busy machine
            // scrolls as fast as an idle one, in bigger steps); a move away or the drop ends it.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (_dragScrollStep != 0 && view.IsAttachedToVisualTree())
            {
                await Task.Delay(16);
                var seconds = clock.Elapsed.TotalSeconds;
                clock.Restart();
                DragScrollStep(_dragScrollStep * seconds);
            }
        }
        finally
        {
            _dragScrolling = false;
        }
    }

    internal void StopDragScroll() => _dragScrollStep = 0;

    void DragScrollStep(double by)
    {
        if (TreeScroller() is not { } viewer || _dragPane is not { } pane || ViewModel is not { } vm)
        {
            StopDragScroll();
            return;
        }
        var y = Math.Clamp(viewer.Offset.Y + by, 0, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height));
        if (Math.Abs(y - viewer.Offset.Y) >= 0.5)
        {
            viewer.Offset = viewer.Offset.WithY(y);
            viewer.UpdateLayout();
        }
        // The rows moved under a pointer that did not: what it is over now decides the outline. Asked on
        // every tick, at the end of the list too: the hit test reads the drawn scene, which can be a step
        // behind the layout, so the step that reached the end may have seen the rows before it.
        var row = (viewer.InputHitTest(_dragAt) as Visual)?.GetSelfAndVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        if (vm.SidebarDropTarget(pane, row?.DataContext) is { } target)
            LightSidebarDrop(pane, target);
        else
            ClearSidebarDrop();
    }

    internal void OnSidebarDrop(object? sender, DragEventArgs e) => Fire(OnSidebarDropAsync(sender, e), nameof(OnSidebarDrop));

    async Task OnSidebarDropAsync(object? sender, DragEventArgs e)
    {
        StopDragScroll();
        var (row, target) = SidebarDrop(e);
        ClearSidebarDrop();
        if (target is null || ViewModel is not { } vm || Dragged(e) is not { } dragged || vm.ItemOf(dragged.Address) is not { } item)
            return;
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
        await vm.DropOnSidebarAsync(dragged.Address, row?.DataContext);
        await RevealMovedAsync(item, target);
    }

    /// <summary>How long a moved terminal stays marked in the sidebar (ms).</summary>
    const int MovedMarkMs = 1500;

    /// <summary>
    /// Shows where a dropped terminal went: once the core has its new workspace (the tree regroups on the
    /// next list), its group opens, its row scrolls into view and is marked for a moment. It is not
    /// selected: selecting a row opens it in a pane, which a move must not do.
    /// </summary>
    async Task RevealMovedAsync(TerminalItemViewModel item, string target)
    {
        for (var waited = 0; waited < 3000 && (item.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) ?? "") != target; waited += 100)
            await Task.Delay(100);
        if ((item.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) ?? "") != target || !view.IsAttachedToVisualTree())
            return;
        if (target.Length > 0
            && Tree.GetVisualDescendants().OfType<TreeViewItem>().Select(r => r.DataContext).OfType<WorkspaceGroupViewModel>()
                .FirstOrDefault(g => g.WorkspaceId == target && g.Terminals.Contains(item)) is { IsExpanded: false } group)
            group.IsExpanded = true;
        await Dispatcher.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background); // laid out first
        if (Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(r => r.DataContext == item) is not { } row)
            return;
        row.BringIntoView();
        row.Classes.Add("justMoved");
        await Task.Delay(MovedMarkMs);
        row.Classes.Remove("justMoved");
    }

    internal void OnDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        // A finger held still was a long press (its menu): nothing opens, and the tree must not select (and so
        // open) the row on this release either.
        if (_heldTouch || _pending is { IsTouch: true, Row: not null } held && Environment.TickCount64 - held.PressedAt >= LongPressMs)
        {
            _heldTouch = false;
            _pending = null;
            e.Handled = true;
            return;
        }
        // Pressed and let go on a row without dragging: the click the tree did not get.
        if (_pending is { Row: { } row } && ViewModel is { } vm)
        {
            vm.SelectedNode = row;
            CloseDrawer();
        }
        _pending = null;
    }

    /// <summary>The card's margin and its header's height: the band at a pane's top where a drop makes a tab.</summary>
    const double HeaderBand = 4 + 30 + 1;

    /// <summary>
    /// The pane under the pointer, its pixel rectangle, and where in it the drop would land: on its header,
    /// a tab of it (ADR-0020); else an edge (a new pane) or the middle (it takes the pane).
    /// </summary>
    (PaneSlotViewModel Slot, Rect Rect, SplitSide? Side, bool AsTab)? DropTarget(DragEventArgs e)
    {
        if (ViewModel is not { } vm || PaneGrid.ItemsPanelRoot is not UnitPanel panel)
            return null;
        var p = e.GetPosition(panel);
        foreach (var slot in vm.Slots.Where(s => s.IsShown))
        {
            var rect = panel.PixelRect(slot.ShownRect, panel.Bounds.Size);
            if (rect.Width <= 0 || rect.Height <= 0 || !rect.Contains(p))
                continue;
            if (slot.ShowsHeader && !slot.IsEmpty && p.Y - rect.Y < HeaderBand)
                return (slot, rect, null, true);
            return (slot, rect, SplitGeometry.DropSide((p.X - rect.X) / rect.Width, (p.Y - rect.Y) / rect.Height), false);
        }

        return null;
    }

    static (string Address, int? From)? Dragged(DragEventArgs e) =>
        e.DataTransfer.TryGetValue(TerminalFormat) is { } text && text.Split('\n') is [var address, var from]
            ? (address, int.TryParse(from, out var i) ? i : null)
            : null;

    internal void OnPaneDragOver(object? sender, DragEventArgs e)
    {
        // Not a terminal (a file over the terminal control, say): what the control said stands.
        if (Dragged(e) is null && e.Handled)
        {
            DropPreview.IsVisible = false;
            return;
        }
        if (Dragged(e) is null || DropTarget(e) is not { } target || PaneGrid.ItemsPanelRoot is not { } panel)
        {
            e.DragEffects = DragDropEffects.None;
            DropPreview.IsVisible = false;
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
        var r = target.Rect;
        var preview = target.AsTab ? r.WithHeight(HeaderBand) : target.Side switch
        {
            SplitSide.Left => r.WithWidth(r.Width / 2),
            SplitSide.Right => new Rect(r.X + r.Width / 2, r.Y, r.Width / 2, r.Height),
            SplitSide.Top => r.WithHeight(r.Height / 2),
            SplitSide.Bottom => new Rect(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2),
            _ => r,
        };
        ShowPreview(panel, preview);
    }

    internal void OnPaneDrop(object? sender, DragEventArgs e) => Fire(OnPaneDropAsync(sender, e), nameof(OnPaneDrop));

    async Task OnPaneDropAsync(object? sender, DragEventArgs e)
    {
        DropPreview.IsVisible = false;
        if (ViewModel is not { } vm || Dragged(e) is not { } dragged || DropTarget(e) is not { } target)
            return;
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
        await vm.DropAsync(dragged.Address, target.Slot.Index, target.Side, dragged.From, target.AsTab);
    }

    void ShowPreview(Visual from, Rect rect)
    {
        var origin = from.TranslatePoint(rect.Position, DropLayer) ?? rect.Position;
        Canvas.SetLeft(DropPreview, origin.X);
        Canvas.SetTop(DropPreview, origin.Y);
        (DropPreview.Width, DropPreview.Height) = (Math.Max(2, rect.Width), Math.Max(2, rect.Height));
        DropPreview.IsVisible = true;
    }
}
