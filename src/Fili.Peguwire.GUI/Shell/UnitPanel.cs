using Avalonia;
using Avalonia.Controls;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Places each child by <see cref="RectProperty"/>, a rectangle in fractions of the panel's size: the
/// panes of a split layout, and the dividers between them (a zero-wide or zero-high rectangle gets
/// <see cref="Grip"/> pixels to be grabbed by). Changing a rectangle moves the child without
/// re-creating it, so a terminal view never changes parent when the layout changes.
/// </summary>
public sealed class UnitPanel : Panel
{
    /// <summary>The child's place, in fractions of the panel (set from the item's <c>Rect</c>).</summary>
    public static readonly AttachedProperty<UnitRect> RectProperty =
        AvaloniaProperty.RegisterAttached<UnitPanel, Control, UnitRect>("Rect", new UnitRect(0, 0, 1, 1));

    /// <summary>Width, in pixels, of a divider's grab area.</summary>
    public static readonly StyledProperty<double> GripProperty = AvaloniaProperty.Register<UnitPanel, double>(nameof(Grip), 6);

    static UnitPanel()
    {
        AffectsParentArrange<UnitPanel>(RectProperty);
        AffectsParentMeasure<UnitPanel>(RectProperty);
    }

    public static UnitRect GetRect(Control control) => control.GetValue(RectProperty);

    public static void SetRect(Control control, UnitRect value) => control.SetValue(RectProperty, value);

    public double Grip
    {
        get => GetValue(GripProperty);
        set => SetValue(GripProperty, value);
    }

    /// <summary>A child's rectangle in this panel's pixels for a panel of <paramref name="size"/>.</summary>
    public Rect PixelRect(UnitRect r, Size size)
    {
        // Edges are rounded on their own so neighbours share a pixel line and nothing gaps or overlaps.
        double X(double f) => Math.Round(f * size.Width);
        double Y(double f) => Math.Round(f * size.Height);
        var rect = new Rect(X(r.X), Y(r.Y), X(r.Right) - X(r.X), Y(r.Bottom) - Y(r.Y));
        if (r.W == 0)
            rect = new Rect(rect.X - Grip / 2, rect.Y, Grip, rect.Height);
        if (r.H == 0)
            rect = new Rect(rect.X, rect.Y - Grip / 2, rect.Width, Grip);
        return rect;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);
        foreach (var child in Children)
            child.Measure(PixelRect(GetRect(child), size).Size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
            child.Arrange(PixelRect(GetRect(child), finalSize));
        return finalSize;
    }
}
