using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What a divider's drag does to the layout: the panes follow it while it is held, its place is stored once
/// let go, and nothing is stored when it was only clicked or there is nowhere to measure.
/// </summary>
internal interface IDividerTarget
{
    /// <summary>Shows the panes as if the split at <paramref name="path"/> were at <paramref name="ratio"/>, storing nothing.</summary>
    void PreviewRatio(string path, double ratio);

    /// <summary>Puts back what the stored layout says.</summary>
    void CancelRatioPreview();

    /// <summary>Stores the split at <paramref name="path"/> at <paramref name="ratio"/>.</summary>
    Task SetRatioAsync(string path, double ratio);
}

/// <summary>
/// Dragging the dividers between split panes: each is a <see cref="Thumb"/> in <paramref name="layer"/> whose
/// <see cref="DividerViewModel"/> says which split it is. A drag previews, letting go stores, a click that moved
/// nothing (or a layer not laid out) puts the panes back, and a double-click puts the split back in the middle,
/// taken before the thumb sees the press so it starts no drag. It listens to the layer itself: made once, it
/// needs nothing more from the view.
/// </summary>
/// <param name="target">The layout, or null while there is none (the view has no view model yet).</param>
/// <param name="fire">Runs a handler's work, which Avalonia's void handlers cannot await.</param>
internal sealed class DividerDrag
{
    readonly ItemsControl _layer;
    readonly Func<IDividerTarget?> _target;
    readonly Action<Task, string> _fire;

    public DividerDrag(ItemsControl layer, Func<IDividerTarget?> target, Action<Task, string> fire)
    {
        (_layer, _target, _fire) = (layer, target, fire);
        layer.AddHandler(InputElement.PointerPressedEvent, OnDoublePressed, RoutingStrategies.Tunnel);
        layer.AddHandler(Thumb.DragDeltaEvent, OnDragDelta);
        layer.AddHandler(Thumb.DragCompletedEvent, OnDragCompleted);
    }

    /// <summary>Where a divider dragged by <paramref name="by"/> pixels would sit, in its split's terms.</summary>
    double? RatioOf(DividerViewModel divider, Vector by)
    {
        if (_layer.ItemsPanelRoot is not { } panel || panel.Bounds.Width <= 0 || panel.Bounds.Height <= 0)
            return null;
        var d = divider.Divider;
        var position = divider.IsVertical ? d.Position + by.X / panel.Bounds.Width : d.Position + by.Y / panel.Bounds.Height;
        return d.RatioAt(position);
    }

    void OnDragDelta(object? sender, VectorEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is DividerViewModel divider && _target() is { } target && RatioOf(divider, e.Vector) is { } ratio)
            target.PreviewRatio(divider.Divider.Path, ratio);
    }

    void OnDoublePressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount != 2 || !e.GetCurrentPoint(_layer).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Thumb>().FirstOrDefault()?.DataContext is not DividerViewModel divider
            || _target() is not { } target)
            return;
        e.Handled = true;
        _fire(target.SetRatioAsync(divider.Divider.Path, SplitNode.DefaultRatio), nameof(OnDoublePressed));
    }

    void OnDragCompleted(object? sender, VectorEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is not DividerViewModel divider || _target() is not { } target)
            return;
        if (Math.Abs(e.Vector.X) < 1 && Math.Abs(e.Vector.Y) < 1)
            target.CancelRatioPreview();   // a click, not a drag: nothing moved, nothing to store
        else if (RatioOf(divider, e.Vector) is { } ratio)
            _fire(target.SetRatioAsync(divider.Divider.Path, ratio), nameof(OnDragCompleted));
        else
            target.CancelRatioPreview();   // nowhere to measure: back where it was
    }
}
