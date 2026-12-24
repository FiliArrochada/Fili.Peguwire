using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The sidebar's width, dragged by its right edge (wide views only; the drawer keeps its own): a press on
/// <paramref name="grip"/> takes the pointer, moving makes <paramref name="pane"/> as wide as the pointer says,
/// letting go (or losing the pointer) keeps that width through <paramref name="save"/>. A double-click puts it
/// back at <paramref name="resetTo"/>. Every width goes through <paramref name="clamp"/>. It listens to the grip
/// itself: made once, it needs nothing more from the view.
/// </summary>
/// <param name="root">What the pointer is measured against: something that does not move, so the width never drifts from the pointer.</param>
internal sealed class SidebarGripDrag
{
    readonly Control _grip;
    readonly Control _pane;
    readonly Visual _root;
    readonly Func<double, double> _clamp;
    readonly double _resetTo;
    readonly Action<double> _save;
    double _from, _width;

    public SidebarGripDrag(Control grip, Control pane, Visual root, Func<double, double> clamp, double resetTo, Action<double> save)
    {
        (_grip, _pane, _root, _clamp, _resetTo, _save) = (grip, pane, root, clamp, resetTo, save);
        grip.PointerPressed += OnPressed;
        grip.PointerMoved += OnMoved;
        grip.PointerReleased += OnReleased;
        grip.PointerCaptureLost += (_, _) => save(pane.Width);
    }

    void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed)
            return;
        if (e.ClickCount == 2)
        {
            _pane.Width = _clamp(_resetTo);
            _save(_resetTo);
            e.Handled = true;
            return;
        }
        (_from, _width) = (e.GetPosition(_root).X, _pane.Bounds.Width);
        e.Pointer.Capture(_grip);
        e.Handled = true;
    }

    void OnMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Captured != _grip)
            return;
        _pane.Width = _clamp(_width + e.GetPosition(_root).X - _from);
    }

    void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer.Captured != _grip)
            return;
        e.Pointer.Capture(null);
        _save(_pane.Width);
    }
}
