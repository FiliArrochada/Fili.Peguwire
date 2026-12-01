using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// How the Pasture's art is drawn: sharp (each art pixel a whole number of screen pixels, like
/// <see cref="PixelIcon"/>), each ink from the theme or the workspace's colour, so it follows Dark,
/// Light and High Contrast with no picture of its own per theme.
/// </summary>
internal static class PastureDrawing
{
    // Hard pixel edges: the art's corners land on screen pixels, so smoothing would only blur them.
    public static readonly RenderOptions Sharp = new() { EdgeMode = EdgeMode.Aliased };

    /// <summary>One art pixel in device-independent pixels, for a spot of <paramref name="spotSize"/> on a <paramref name="grid"/>.</summary>
    public static double Unit(Layoutable visual, double spotSize, int grid)
    {
        var scaling = LayoutHelper.GetLayoutScale(visual);
        return PixelIcon.PixelsPerUnit(spotSize, grid, scaling) / scaling;
    }

    /// <summary>
    /// The brush for an ink: the theme's, or the workspace's colour for its mark (none: fleece). A
    /// fleece is pale in every theme: on a light page it is the page's white inside a dark outline and
    /// face; on a dark one it is the brightest text with a quieter outline.
    /// </summary>
    public static IBrush? Ink(Control control, SpriteInk ink, int? accent)
    {
        var light = IsLight(control.ActualThemeVariant);
        return ink switch
        {
            SpriteInk.Mark when accent is { } a => IdentityPalette.Fill(a),
            SpriteInk.Outline => Resource(control, light ? "FiliTextPrimaryBrush" : "FiliTextSecondaryBrush"),
            SpriteInk.Ground => Ground(control),
            _ => Resource(control, light ? "FiliBackgroundBrush" : "FiliTextPrimaryBrush"),
        };
    }

    /// <summary>Fences and trodden ground: the theme's quiet divider, tinted by the season when the field follows them.</summary>
    static IBrush? Ground(Control control)
    {
        var plain = Resource(control, "FiliDividerBrush");
        return PastureLooks.Now is { } season && plain is ISolidColorBrush solid
            ? new SolidColorBrush(PastureLooks.Ground(solid.Color, season), solid.Opacity)
            : plain;
    }

    static bool IsLight(ThemeVariant? variant) =>
        variant is not null && (variant == ThemeVariant.Light || IsLight(variant.InheritVariant as ThemeVariant));

    /// <summary>A state's colour, the same as its picture's everywhere else.</summary>
    public static IBrush? StateBrush(TerminalDisplayState state) =>
        ShellConverters.StateBrush.Convert(state, typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;

    static IBrush? Resource(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value) ? value as IBrush : null;

    /// <summary>Draws <paramref name="sprite"/>'s frame for <paramref name="step"/>, one geometry per ink, in art pixels.</summary>
    public static void Draw(DrawingContext context, Control control, PixelSprite sprite, long step, int? accent)
    {
        foreach (var (ink, art) in sprite.Layers)
        {
            // An ink may be absent from one frame (an empty path); nothing to draw then.
            if (art.Frames[art.FrameIndexAt(step)].Length == 0 || Ink(control, ink, accent) is not { } brush)
                continue;
            context.DrawGeometry(brush, null, art.FrameAt(step));
        }
    }
}

/// <summary>
/// One sheep on its spot (24 by 30 art pixels): its state's picture above, the sheep below. Steps
/// with <see cref="PixelMotion"/> only while it grazes or calls, and rests on its first frame when
/// motion is off. Its words are on the button around it. The High Contrast Pasture (<see cref="PastureScene"/>
/// draws sprites in every other theme).
/// </summary>
public sealed class SheepView : Control, IPixelStepper
{
    public const int SpotWidth = 24, SpotHeight = 30;

    /// <summary>
    /// The size asked for a spot's width, in device-independent pixels; the drawn size is the nearest sharp
    /// one. Inherited: a paddock sets it for all its sheep and its fence.
    /// </summary>
    public static readonly AttachedProperty<double> SpotSizeProperty =
        AvaloniaProperty.RegisterAttached<SheepView, Control, double>("SpotSize", 48, inherits: true);

    public static double GetSpotSize(Control control) => control.GetValue(SpotSizeProperty);

    public static void SetSpotSize(Control control, double value) => control.SetValue(SpotSizeProperty, value);

    /// <summary>
    /// A paddock too full or too narrow for sheep (docs/design/20 §4): each spot is its state's picture
    /// alone, as the sidebar shows it, on a 16-pixel spot. A sheep with no state picture ("no status")
    /// stays a small sheep, so no agent is ever drawn as nothing. Inherited, like <see cref="SpotSizeProperty"/>.
    /// </summary>
    public static readonly AttachedProperty<bool> CompactProperty =
        AvaloniaProperty.RegisterAttached<SheepView, Control, bool>("Compact", false, inherits: true);

    public static bool GetCompact(Control control) => control.GetValue(CompactProperty);

    public static void SetCompact(Control control, bool value) => control.SetValue(CompactProperty, value);

    /// <summary>A collapsed spot's side, in art pixels.</summary>
    public const int CompactSide = 16;

    readonly SheepViewModel _sheep;
    TopLevel? _top;
    bool _moving;

    public SheepView(SheepViewModel sheep)
    {
        _sheep = sheep;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    double Unit => PastureDrawing.Unit(this, GetSpotSize(this), SpotWidth);

    protected override Size MeasureOverride(Size availableSize) => GetCompact(this)
        ? new(CompactSide * Unit, CompactSide * Unit)
        : new(SpotWidth * Unit, SpotHeight * Unit);

    public override void Render(DrawingContext context)
    {
        var step = _moving ? PixelMotion.Tick : 0;
        using (context.PushRenderOptions(PastureDrawing.Sharp))
        using (context.PushTransform(Matrix.CreateScale(Unit, Unit)))
        {
            if (GetCompact(this))
            {
                if (_sheep.Bubble is { } picture && PastureDrawing.StateBrush(_sheep.State) is { } stateBrush)
                    using (context.PushTransform(Matrix.CreateTranslation(2, 2)))
                        context.DrawGeometry(stateBrush, null, picture.FrameAt(step));
                else
                    PastureDrawing.Draw(context, this, _sheep.Pose, step, _sheep.Accent);
                return;
            }
            if (_sheep.Bubble is { } bubble && PastureDrawing.StateBrush(_sheep.State) is { } brush)
                using (context.PushTransform(Matrix.CreateTranslation(6, 0)))
                    context.DrawGeometry(brush, null, bubble.FrameAt(step));
            using (context.PushTransform(Matrix.CreateTranslation(4, 14)))
            {
                PastureDrawing.Draw(context, this, _sheep.Pose, step, _sheep.Accent);
                if (PastureLooks.Bells && PastureArt.Bell(_sheep.Pose) is { } bell)
                    PastureDrawing.Draw(context, this, bell, 0, _sheep.Accent);
            }
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SpotSizeProperty || change.Property == CompactProperty)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        _sheep.PropertyChanged += OnSheepChanged;
        PastureLooks.Changed += InvalidateVisual;
        InvalidateMeasure();
        UpdateMotion();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        _sheep.PropertyChanged -= OnSheepChanged;
        PastureLooks.Changed -= InvalidateVisual;
        UpdateMotion();
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();

    void OnSheepChanged(object? sender, PropertyChangedEventArgs e)
    {
        UpdateMotion();
        InvalidateVisual();
    }

    void UpdateMotion()
    {
        var moving = _top is not null && (_sheep.Pose.IsMoving || _sheep.Bubble is { IsMoving: true });
        if (moving == _moving)
            return;
        _moving = moving;
        if (moving)
            PixelMotion.Register(this);
        else
            PixelMotion.Unregister(this);
    }

    void IPixelStepper.Step()
    {
        if (IsEffectivelyVisible)
            InvalidateVisual();
    }
}

/// <summary>A paddock's fence: posts and rails along its width, the first post flying the workspace's colour.</summary>
public sealed class FenceView : Control
{
    readonly int? _accent;
    TopLevel? _top;

    public FenceView(int? accent, bool gate)
    {
        _accent = accent;
        Gate = gate;
        ClipToBounds = true;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>The first post is the gate, with its flag.</summary>
    public bool Gate { get; }

    double Unit => PastureDrawing.Unit(this, SheepView.GetSpotSize(this), SheepView.SpotWidth);

    protected override Size MeasureOverride(Size availableSize) => new(0, PastureArt.Fence.Grid * Unit);

    public override void Render(DrawingContext context)
    {
        var tile = PastureArt.Fence.Grid;
        var count = (int)Math.Ceiling(Bounds.Width / (tile * Unit));
        using (context.PushRenderOptions(PastureDrawing.Sharp))
        using (context.PushTransform(Matrix.CreateScale(Unit, Unit)))
            for (var i = 0; i < count; i++)
                using (context.PushTransform(Matrix.CreateTranslation(i * tile, 0)))
                    PastureDrawing.Draw(context, this, i == 0 && Gate ? PastureArt.GateFlag : PastureArt.Fence, 0, _accent);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SheepView.SpotSizeProperty)
            InvalidateMeasure();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        PastureLooks.Changed += InvalidateVisual;
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        PastureLooks.Changed -= InvalidateVisual;
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();
}
