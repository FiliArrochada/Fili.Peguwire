using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.Companion;

/// <summary>
/// The companion's mascot (owner, 2026-12-09): the Pasture's shepherd, facing you, in the shirt picked in the
/// Shepherd's house. The person is the shepherd of the agents; the companion is the one at their side. Drawn sharp
/// at a whole number of screen pixels per art pixel, as large as fits <see cref="Layoutable.Width"/>. While
/// <see cref="Active"/> it breathes (the sheet's five standing frames) on <see cref="PixelMotion"/>'s clock, so motion
/// off rests it. Decoration: its words are on what holds it, so a screen reader skips it; in High Contrast it hides
/// itself and what holds it shows its icon instead (<see cref="PastureScene.UsesSprites"/>).
/// </summary>
public sealed class ShepherdPicture : Control, IPixelStepper
{
    public static readonly StyledProperty<bool> ActiveProperty = AvaloniaProperty.Register<ShepherdPicture, bool>(nameof(Active));

    /// <summary>The companion is listening or answering.</summary>
    public bool Active
    {
        get => GetValue(ActiveProperty);
        set => SetValue(ActiveProperty, value);
    }

    /// <summary>Clock steps per breath frame: a slow breath, well under three changes a second.</summary>
    const int StepsPerFrame = 3;

    TopLevel? _top;
    bool _registered;

    public ShepherdPicture()
    {
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        ActualThemeVariantChanged += (_, _) => Shown();
        Shown();
    }

    void Shown() => IsVisible = PastureScene.UsesSprites(this);

    /// <summary>The frame drawn now: the resting one unless active and motion is on.</summary>
    internal int Frame => Active ? (int)(PixelMotion.Tick / StepsPerFrame % PastureSprites.ShepherdWaits.Frames) : 0;

    /// <summary>
    /// The part of the cell the shepherd stands in, over all five breath frames (columns 3–12, rows 1–14 of 16): drawn
    /// alone, so the figure fills the control rather than a cell that is a third empty.
    /// </summary>
    static readonly PixelRect Figure = new(3, 1, 10, 14);

    double Unit => PastureDrawing.Unit(this, double.IsNaN(Height) ? 2 * Figure.Height : Height, Figure.Height);

    protected override Size MeasureOverride(Size availableSize) => new(Figure.Width * Unit, Figure.Height * Unit);

    public override void Render(DrawingContext context)
    {
        var unit = Unit;
        var left = Math.Floor((Bounds.Width - Figure.Width * unit) / 2);
        var top = Math.Floor((Bounds.Height - Figure.Height * unit) / 2);
        using (context.PushRenderOptions(PastureScene.Nearest))
        using (context.PushTransform(Matrix.CreateScale(unit, unit) * Matrix.CreateTranslation(left, top)))
        using (context.PushClip(new Rect(0, 0, Figure.Width, Figure.Height)))
            PastureScene.Draw(context, PastureSprites.ShepherdWaits, Frame, -Figure.X, -Figure.Y, PastureColours.Shirt);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActiveProperty)
        {
            Clock();
            InvalidateVisual();
        }
    }

    void IPixelStepper.Step()
    {
        if (!PastureScene.Hidden(this))
            InvalidateVisual();
    }

    /// <summary>On the clock only while shown and active: a resting shepherd costs no redraws.</summary>
    void Clock()
    {
        var want = Active && _top is not null;
        if (want == _registered)
            return;
        _registered = want;
        if (want)
            PixelMotion.Register(this);
        else
            PixelMotion.Unregister(this);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        PastureLooks.Changed += InvalidateVisual; // the shirt
        Shown();
        Clock();
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        PastureLooks.Changed -= InvalidateVisual;
        Clock();
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();
}
