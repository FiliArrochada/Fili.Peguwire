using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fili.Peguwire.Icons;

/// <summary>
/// A short line running round a control's rounded outline, laid over it, to say "this just appeared"
/// (the *Start fresh* offer, owner 2026-12-04): <see cref="Laps"/> laps from <see cref="Since"/>, then
/// nothing. It steps with <see cref="PixelMotion"/> and draws nothing while motion is off, so it never
/// moves for someone who turned motion off. A line moving round an edge, not a flash: nothing alternates
/// light and dark. Decoration only: no words of its own, not hit-testable.
/// </summary>
public sealed class TraceOutline : Control, IPixelStepper
{
    /// <summary>When what it outlines first appeared; null, or longer ago than its laps take, draws nothing.</summary>
    public static readonly StyledProperty<DateTimeOffset?> SinceProperty =
        AvaloniaProperty.Register<TraceOutline, DateTimeOffset?>(nameof(Since));

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<TraceOutline, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
        AvaloniaProperty.Register<TraceOutline, CornerRadius>(nameof(CornerRadius));

    /// <summary>How many times the line goes round.</summary>
    public const int Laps = 2;

    /// <summary>One lap: about eleven of <see cref="PixelMotion"/>'s steps.</summary>
    public static readonly TimeSpan Lap = TimeSpan.FromSeconds(1.5);

    /// <summary>How much of the outline the line covers.</summary>
    public const double Length = 0.25;

    const double Thickness = 1.5;

    static TraceOutline()
    {
        AffectsRender<TraceOutline>(SinceProperty, StrokeProperty, CornerRadiusProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<TraceOutline>(false);
    }

    bool _moving;

    public DateTimeOffset? Since
    {
        get => GetValue(SinceProperty);
        set => SetValue(SinceProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>
    /// Where the line's head is, as a share of the way round from the top-left corner, <paramref name="elapsed"/>
    /// after it appeared; null before that and once its <see cref="Laps"/> are run.
    /// </summary>
    public static double? Head(TimeSpan elapsed) =>
        elapsed >= TimeSpan.Zero && elapsed < Lap * Laps ? elapsed.TotalMilliseconds % Lap.TotalMilliseconds / Lap.TotalMilliseconds : null;

    /// <summary>The share it shows now: only while motion is on.</summary>
    double? HeadNow() => PixelMotion.Enabled && Since is { } since ? Head(DateTimeOffset.UtcNow - since) : null;

    public override void Render(DrawingContext context)
    {
        if (HeadNow() is not { } head || Stroke is not { } stroke || Bounds.Width <= Thickness || Bounds.Height <= Thickness)
            return;
        var points = Outline(new Rect(Bounds.Size).Deflate(Thickness / 2), Math.Max(0, CornerRadius.TopLeft - Thickness / 2));
        var count = points.Count;
        var first = (int)(head * count);
        var span = Math.Max(2, (int)(Length * count));
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[first % count], false);
            for (var i = 1; i <= span; i++)
                g.LineTo(points[(first + i) % count]);
            g.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(stroke, Thickness, lineCap: PenLineCap.Round), geometry);
    }

    /// <summary>Points evenly round a rounded rectangle, clockwise from the top edge's start, about 2 px apart.</summary>
    internal static IReadOnlyList<Point> Outline(Rect r, double radius)
    {
        radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
        var points = new List<Point>();
        void Edge(Point from, Point to)
        {
            var n = Math.Max(1, (int)(Point.Distance(from, to) / 2));
            for (var i = 0; i < n; i++)
                points.Add(from + (to - from) * ((double)i / n));
        }
        void Corner(Point centre, double startDegrees)
        {
            var n = Math.Max(1, (int)(radius * Math.PI / 2 / 2));
            for (var i = 0; i < n; i++)
            {
                var a = (startDegrees + 90.0 * i / n) * Math.PI / 180;
                points.Add(new Point(centre.X + radius * Math.Cos(a), centre.Y + radius * Math.Sin(a)));
            }
        }
        Edge(new(r.Left + radius, r.Top), new(r.Right - radius, r.Top));
        if (radius > 0) Corner(new(r.Right - radius, r.Top + radius), -90);
        Edge(new(r.Right, r.Top + radius), new(r.Right, r.Bottom - radius));
        if (radius > 0) Corner(new(r.Right - radius, r.Bottom - radius), 0);
        Edge(new(r.Right - radius, r.Bottom), new(r.Left + radius, r.Bottom));
        if (radius > 0) Corner(new(r.Left + radius, r.Bottom - radius), 90);
        Edge(new(r.Left, r.Bottom - radius), new(r.Left, r.Top + radius));
        if (radius > 0) Corner(new(r.Left + radius, r.Top + radius), 180);
        return points;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateMotion();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SinceProperty)
            UpdateMotion();
    }

    /// <summary>On the clock only while its laps are still to run.</summary>
    void UpdateMotion()
    {
        var run = VisualRoot is not null && Since is { } since && Head(DateTimeOffset.UtcNow - since) is not null;
        if (run && !_moving)
        {
            _moving = true;
            PixelMotion.Register(this);
        }
        else if (!run)
            Stop();
    }

    void Stop()
    {
        if (!_moving)
            return;
        _moving = false;
        PixelMotion.Unregister(this);
        InvalidateVisual();
    }

    /// <summary>The next step: redraw, and leave the clock once the laps are run (the last redraw then draws nothing).</summary>
    void IPixelStepper.Step()
    {
        if (Since is not { } since || Head(DateTimeOffset.UtcNow - since) is null)
        {
            Stop();
            return;
        }
        if (IsEffectivelyVisible)
            InvalidateVisual();
    }
}
