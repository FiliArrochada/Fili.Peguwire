using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Fili.Peguwire.Icons;

/// <summary>
/// Pixel art drawn sharp: each of the art's pixels covers a whole number of screen pixels, at any
/// display scale. A <see cref="PixelArt"/> is one picture or several frames; a moving one steps with
/// <see cref="PixelMotion"/> and rests on its first frame when motion is off.
/// </summary>
/// <remarks>
/// A vector icon may be any size; pixel art may not. Its size follows the screen: the art's grid
/// (12 or 24) times the largest whole number of screen pixels per art pixel that keeps it near
/// <see cref="Size"/>, never under one. At 125 % a 12-pixel picture is 12 screen pixels (9.6 here),
/// not a blurred 12. Like any icon it never stands alone: the control around it carries the words
/// (<c>ToolTip.Tip</c>, <c>AutomationProperties.Name</c>).
/// </remarks>
public sealed class PixelIcon : Control, IPixelStepper
{
    public static readonly StyledProperty<PixelArt?> ArtProperty =
        AvaloniaProperty.Register<PixelIcon, PixelArt?>(nameof(Art));

    /// <summary>The size asked for, in device-independent pixels; the drawn size is the nearest sharp one.</summary>
    public static readonly StyledProperty<double> SizeProperty =
        AvaloniaProperty.Register<PixelIcon, double>(nameof(Size), 12);

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<PixelIcon>();

    static PixelIcon()
    {
        AffectsMeasure<PixelIcon>(ArtProperty, SizeProperty);
        AffectsRender<PixelIcon>(ArtProperty, ForegroundProperty);
    }

    // Hard pixel edges: the art's corners land on screen pixels, so smoothing would only blur them.
    private static readonly RenderOptions Sharp = new() { EdgeMode = EdgeMode.Aliased };

    private TopLevel? _top;
    private bool _moving;

    public PixelArt? Art
    {
        get => GetValue(ArtProperty);
        set => SetValue(ArtProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Screen pixels per art pixel for a requested size, grid and display scale: at least one.</summary>
    public static int PixelsPerUnit(double size, int grid, double scaling) =>
        Math.Max(1, (int)Math.Floor(size * scaling / grid + 0.25));

    // The screen's scale where it is shown; 1 until it is attached somewhere.
    private double Scaling => Avalonia.Layout.LayoutHelper.GetLayoutScale(this);

    private double Side(PixelArt art) => PixelsPerUnit(Size, art.Grid, Scaling) * art.Grid / Scaling;

    protected override Size MeasureOverride(Size availableSize) =>
        Art is { } art ? new Size(Side(art), Side(art)) : default;

    public override void Render(DrawingContext context)
    {
        if (Art is not { } art || Foreground is not { } brush)
            return;
        var scale = Side(art) / art.Grid;
        using (context.PushRenderOptions(Sharp))
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
            context.DrawGeometry(brush, null, art.FrameAt(_moving ? PixelMotion.Tick : 0));
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        // A template can measure it before it joins a window, at scale 1: measure again at the real one.
        InvalidateMeasure();
        UpdateMotion();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ArtProperty)
            UpdateMotion();
    }

    private void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();

    private void UpdateMotion()
    {
        Stop();
        if (_top is null || Art is not { IsMoving: true })
            return;
        _moving = true;
        PixelMotion.Register(this);
    }

    private void Stop()
    {
        if (!_moving)
            return;
        _moving = false;
        PixelMotion.Unregister(this);
        InvalidateVisual();
    }

    /// <summary>The next step of the shared clock: redraw if this one shows (a collapsed row does not).</summary>
    void IPixelStepper.Step()
    {
        if (IsEffectivelyVisible)
            InvalidateVisual();
    }
}
