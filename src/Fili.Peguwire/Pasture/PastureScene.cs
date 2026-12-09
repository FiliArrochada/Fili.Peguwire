using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// The Pasture as a sprite scene (design 23, ADR-0024): Mini World's sheets (<see cref="PastureSprites"/>) drawn
/// sharp, each art pixel a whole number of screen pixels, nearest-neighbour. Every theme but High Contrast, which
/// keeps the code-drawn Pasture (<see cref="SheepView"/>): accessibility outranks the look. A state's own picture
/// (<see cref="StateArt"/>) rides above each sheep in both, so a state looks the same as in the sidebar.
/// </summary>
public static class PastureScene
{
    /// <summary>One art pixel to one screen block, no smoothing: a sheet's pixels stay square.</summary>
    public static readonly RenderOptions Nearest = new() { BitmapInterpolationMode = BitmapInterpolationMode.None, EdgeMode = EdgeMode.Aliased };

    static readonly Dictionary<SpriteSheet, Bitmap> Sheets = [];

    /// <summary>A sheet's bitmap, loaded once from the app's resources. UI thread.</summary>
    public static Bitmap Sheet(SpriteSheet sheet)
    {
        if (!Sheets.TryGetValue(sheet, out var bitmap))
            Sheets[sheet] = bitmap = new Bitmap(AssetLoader.Open(sheet.Uri));
        return bitmap;
    }

    static readonly Dictionary<(SpriteSheet, SpriteDye?, int, bool), Bitmap> Made = [];

    /// <summary>
    /// A sheet with its wool grown to look <paramref name="wool"/> (<see cref="PastureWool"/>) and then
    /// <paramref name="dye"/>'s colours swapped in, made once and kept (UI thread); the sheet itself with neither.
    /// </summary>
    public static Bitmap Sheet(SpriteSheet sheet, SpriteDye? dye, int wool = 0, bool curly = false)
    {
        if (dye is null && wool <= 0 && !curly)
            return Sheet(sheet);
        if (Made.TryGetValue((sheet, dye, wool, curly), out var done))
            return done;
        using var stream = AssetLoader.Open(sheet.Uri);
        var bitmap = WriteableBitmap.Decode(stream);
        using (var frame = bitmap.Lock())
        {
            // The sheets are opaque or clear, never half-seen, so premultiplied or not, a pixel's colour is its bytes.
            var bgra = frame.Format != PixelFormats.Rgba8888;
            var (width, height) = (frame.Size.Width, frame.Size.Height);
            var rgba = new byte[width * height * 4];
            for (var y = 0; y < height; y++)
                System.Runtime.InteropServices.Marshal.Copy(frame.Address + y * frame.RowBytes, rgba, y * width * 4, width * 4);
            if (bgra)
                SwapRedBlue(rgba);
            PastureWool.Grow(rgba, width, wool);
            if (curly)
                PastureWool.Curl(rgba, width);
            if (dye is not null)
                PastureDyes.Apply(rgba, dye);
            if (bgra)
                SwapRedBlue(rgba);
            for (var y = 0; y < height; y++)
                System.Runtime.InteropServices.Marshal.Copy(rgba, y * width * 4, frame.Address + y * frame.RowBytes, width * 4);
        }
        Made[(sheet, dye, wool, curly)] = bitmap;
        return bitmap;

        static void SwapRedBlue(byte[] pixels)
        {
            for (var i = 0; i < pixels.Length; i += 4)
                (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }
    }

    /// <summary>Draws frame <paramref name="frame"/> of <paramref name="animation"/> with its corner at (<paramref name="x"/>, <paramref name="y"/>) art pixels, its wool grown and dyed when asked.</summary>
    public static void Draw(DrawingContext context, SpriteAnimation animation, int frame, double x, double y, SpriteDye? dye = null, int wool = 0, bool curly = false)
    {
        var cell = animation.Frame(frame);
        context.DrawImage(Sheet(animation.Sheet, dye, wool, curly), new Rect(cell.X, cell.Y, cell.Width, cell.Height), new Rect(x, y, cell.Width, cell.Height));
    }

    /// <summary>Whether <paramref name="control"/> draws sprites: in every theme but High Contrast.</summary>
    public static bool UsesSprites(Control control) => !IsHighContrast(control.ActualThemeVariant);

    static bool IsHighContrast(ThemeVariant? variant) =>
        variant is not null && (variant == Fili.Theme.MudAvalonia.FiliThemeVariants.HighContrast || IsHighContrast(variant.InheritVariant as ThemeVariant));

    /// <summary>
    /// One art pixel in device-independent pixels: the paddock's spot size (<see cref="SheepView.SpotSizeProperty"/>)
    /// sets the scale for both Pastures, so a sprite spot is as many screen pixels per art pixel as a drawn one.
    /// </summary>
    public static double Unit(Control control) => PastureDrawing.Unit(control, SheepView.GetSpotSize(control), SheepView.SpotWidth);

    /// <summary>The sheets' own outline ink (Mini World's near-black), for the few pixels drawn over a sprite.</summary>
    public static readonly IBrush Outline = new SolidColorBrush(Color.FromRgb(15, 15, 15));

    /// <summary>A bell's brass where the sheep has no workspace colour (the hillside).</summary>
    public static readonly IBrush Brass = new SolidColorBrush(Color.FromRgb(0xD9, 0xA4, 0x41));

    /// <summary>The window is minimised: nothing in it is seen, so life rests and nothing redraws for it.</summary>
    public static bool Hidden(Control control) =>
        !control.IsEffectivelyVisible || TopLevel.GetTopLevel(control) is Window { WindowState: WindowState.Minimized };
}

/// <summary>
/// One sheep on its spot as a sprite (<see cref="SheepLife.SpotWidth"/> by <see cref="SheepLife.SpotHeight"/> art
/// pixels): its state's picture above it, its workspace's mark on its fleece, the sheepdog on its left and the gate
/// before its nose when they are there. Facts are drawn at home and change at once: working grazes, needs-you calls,
/// done and ended lie down. With no fact to show (idle, no status) it ambles about its spot (<see cref="SheepLife"/>),
/// never in a fact's pose. Fact poses step with <see cref="PixelMotion"/> on their state picture's beat; life steps on
/// the same clock, so motion off stops both and a minimised window draws nothing. Its words are on its button.
/// </summary>
public sealed class SpriteSheepView : Control, IPixelStepper
{
    readonly SheepViewModel _sheep;
    readonly SheepLife _life;
    TopLevel? _top;
    bool _registered;

    public SpriteSheepView(SheepViewModel sheep)
    {
        _sheep = sheep;
        _life = new SheepLife(SheepLife.SeedOf(FlockDocument.SheepIdOf(sheep.Item.Terminal) ?? sheep.Item.Address));
        _shearingsSeen = sheep.Shearings;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    int _shearingsSeen;
    long _shornUntil = -1;

    /// <summary>How many steps the shorn frame shows when its agent's context was compacted (under a second).</summary>
    internal const int ShornSteps = 6;

    /// <summary>It shows its shorn frame now: its compactions just rose, and motion is on (off, the fleece just follows).</summary>
    internal bool Shorn => PixelMotion.Enabled && PixelMotion.Tick < _shornUntil;

    /// <summary>Its life, for tests: where it stands in its spot.</summary>
    internal SheepLife Life => _life;

    /// <summary>
    /// It has nothing to show but itself (idle, or no status), so it may amble about; not while the shepherd stands by
    /// it, where it waits at home, beside you.
    /// </summary>
    internal bool Ambles => !PastureLooks.Quiet && !_sheep.Item.IsEnded && !_sheep.HasShepherd && !_sheep.RateLimited && _sheep.State is TerminalDisplayState.Idle or TerminalDisplayState.NoStatus;

    double Unit => PastureScene.Unit(this);

    protected override Size MeasureOverride(Size availableSize) => SheepView.GetCompact(this)
        ? new(SheepView.CompactSide * Unit, SheepView.CompactSide * Unit)
        : new(SheepLife.SpotWidth * Unit, SheepLife.SpotHeight * Unit);

    public override void Render(DrawingContext context)
    {
        var step = PixelMotion.Tick;
        using (context.PushRenderOptions(PastureScene.Nearest))
        using (context.PushTransform(Matrix.CreateScale(Unit, Unit)))
        {
            if (SheepView.GetCompact(this))
            {
                // Too many to draw: the state's picture alone, as the sidebar shows it; no picture, a small sheep.
                if (_sheep.Bubble is { } picture && PastureDrawing.StateBrush(_sheep.State) is { } stateBrush)
                    using (context.PushTransform(Matrix.CreateTranslation(2, 2)))
                        context.DrawGeometry(stateBrush, null, picture.FrameAt(step));
                else
                    PastureScene.Draw(context, PastureSprites.Walk(PastureSprites.Sheep, Facing.Right), 0, 0, 0, Dye, curly: Curly);
                return;
            }

            var (x, y) = Ambles ? (_life.X, _life.Y) : (SheepLife.HomeX, SheepLife.HomeY);
            var (pose, frame, mark, bell) = Pose(step);
            // Stopped on a usage limit: a dry trough beside it, behind it, before its nose unless the gate is there.
            if (_sheep.RateLimited)
                PastureScene.Draw(context, PastureSprites.TroughDry, 0, _sheep.AtGate ? x - 14 : x + 14, y + 2);
            if (_sheep.HasDog)
                PastureScene.Draw(context, PastureSprites.DogSits, (int)(step / 6 % 2), x - 14, y);
            // Its fleece grown with its context, or for a moment shorn when that context was compacted.
            if (Shorn)
                PastureScene.Draw(context, pose, frame, x, y, PastureDyes.Shorn);
            else
                PastureScene.Draw(context, pose, frame, x, y, Dye, _sheep.Wool, Curly);
            DrawLambs(context, x, y);
            if (_sheep.Accent is { } accent)
                context.FillRectangle(IdentityPalette.Fill(accent), new Rect(x + mark.X, y + mark.Y, 2, 2));
            if (PastureLooks.Bells)
            {
                context.FillRectangle(PastureScene.Outline, new Rect(x + bell.X, y + bell.Y, 2, 1));
                context.FillRectangle(_sheep.Accent is { } a ? IdentityPalette.Fill(a) : PastureScene.Brass, new Rect(x + bell.X, y + bell.Y + 1, 2, 1));
            }
            // The shepherd faces the sheep from before its nose; at a gate, it leans on it from behind.
            if (_sheep.HasShepherd)
                PastureScene.Draw(context, PastureSprites.ShepherdWatches, 0, _sheep.AtGate ? x + 16 : x + 14, _sheep.AtGate ? y - 7 : y - 2, PastureLooks.Shirt);
            if (_sheep.AtGate)
                PastureScene.Draw(context, PastureSprites.GateShut, 0, x + 14, y);
            if (_sheep.Bubble is { } bubble && PastureDrawing.StateBrush(_sheep.State) is { } brush)
            {
                Plate(context, x + 1, y - 10);
                using (context.PushTransform(Matrix.CreateTranslation(x + 2, y - 9)))
                    context.DrawGeometry(brush, null, bubble.FrameAt(step));
            }
        }
    }

    /// <summary>Its looks as picked on its card: its fleece's dye and, for a black-faced breed, the face's.</summary>
    SpriteDye? Dye => PastureDyes.Both(PastureDyes.FleeceOf(_sheep.Fleece), _sheep.Breed == PastureDyes.BlackFaced ? PastureDyes.BlackFace : null);

    bool Curly => _sheep.Breed == PastureDyes.Curly;

    /// <summary>The most lambs drawn at a sheep's feet; its words count every one.</summary>
    internal const int MostLambsDrawn = 2;

    /// <summary>
    /// Its lambs at its feet, facing its way, kept inside the spot: they follow it while it ambles and stand still with
    /// it, so they cost no step of their own.
    /// </summary>
    void DrawLambs(DrawingContext context, int x, int y)
    {
        var lambs = Math.Min(_sheep.Lambs, MostLambsDrawn);
        if (lambs == 0)
            return;
        var lamb = Ambles && _life.Facing == Facing.Left ? PastureSprites.LambLeft : PastureSprites.LambRight;
        var top = Math.Min(y + 4, SheepLife.SpotHeight - SpriteSheet.Cell);
        for (var i = 0; i < lambs; i++)
            PastureScene.Draw(context, lamb, 0, x - 3 + i * 10, top);
    }

    /// <summary>
    /// A speech bubble under the state's picture: the theme's own background inside the sheets' outline, with a tail
    /// to the sheep, so the picture keeps the contrast it has in the sidebar whatever grass it stands on.
    /// </summary>
    void Plate(DrawingContext context, int left, int top)
    {
        const int Side = 14;
        var page = this.TryFindResource("FiliBackgroundBrush", ActualThemeVariant, out var found) ? found as IBrush : null;
        context.FillRectangle(PastureScene.Outline, new Rect(left + 1, top, Side - 2, Side));
        context.FillRectangle(PastureScene.Outline, new Rect(left, top + 1, Side, Side - 2));
        context.FillRectangle(PastureScene.Outline, new Rect(left + 5, top + Side, 3, 1)); // the tail
        if (page is not null)
        {
            context.FillRectangle(page, new Rect(left + 1, top + 1, Side - 2, Side - 2));
            context.FillRectangle(page, new Rect(left + 6, top + Side - 1, 1, 1));
        }
    }

    /// <summary>
    /// The picture for now, with where its fleece takes the mark and its neck the bell (from the sprite's corner).
    /// Facts first; life only when there is none.
    /// </summary>
    (SpriteAnimation Pose, int Frame, (int X, int Y) Mark, (int X, int Y) Bell) Pose(long step)
    {
        if (_sheep.Item.IsEnded || _sheep.State == TerminalDisplayState.Done)
            return (PastureSprites.LieRight, 0, (6, 8), (11, 12));
        switch (_sheep.State)
        {
            case TerminalDisplayState.Working:
                return (PastureSprites.GrazeRight, PastureArt.Grazing.FrameIndexAt(step), (6, 7), (10, 12));
            case TerminalDisplayState.NeedsYou:
                return (PastureSprites.Calling, PastureArt.Calling.FrameIndexAt(step), (5, 7), (7, 12));
        }
        var walk = PastureSprites.Walk(PastureSprites.Sheep, _life.Facing);
        var frame = Ambles ? _life.Frame : 0;
        var facing = Ambles ? _life.Facing : Facing.Right;
        return facing switch
        {
            Facing.Left => (walk, frame, (8, 7), (3, 11)),
            Facing.Down => (walk, frame, (5, 7), (7, 12)),
            Facing.Up => (walk, frame, (7, 6), (7, 12)),
            _ => (walk, frame, (6, 7), (11, 11)),
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SheepView.SpotSizeProperty || change.Property == SheepView.CompactProperty)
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
        PastureLooks.Changed += OnLooksChanged;
        InvalidateMeasure();
        UpdateClock();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        CountWalking();
        _sheep.PropertyChanged -= OnSheepChanged;
        PastureLooks.Changed -= OnLooksChanged;
        UpdateClock();
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();

    /// <summary>The looks changed: redrawn, and when the Pasture went quiet a walker goes home and the clock lets it go.</summary>
    void OnLooksChanged()
    {
        if (!Ambles)
            _life.GoHome();
        CountWalking();
        UpdateClock();
        _drawn = default;
        InvalidateVisual();
    }

    void OnSheepChanged(object? sender, PropertyChangedEventArgs e)
    {
        // A fact came: it goes home at once, where facts are drawn; nothing waits for a walk.
        if (!Ambles)
            _life.GoHome();
        if (_sheep.Shearings != _shearingsSeen)
        {
            _shearingsSeen = _sheep.Shearings;
            if (PixelMotion.Enabled)
                _shornUntil = PixelMotion.Tick + ShornSteps;
        }
        CountWalking();
        UpdateClock();
        _drawn = default;
        InvalidateVisual();
    }

    /// <summary>On the clock while it ambles, grazes, calls or has the dog by it, and is on screen.</summary>
    void UpdateClock()
    {
        var wanted = _top is not null && (Ambles || Shorn || _sheep.HasDog || _sheep.State is TerminalDisplayState.Working or TerminalDisplayState.NeedsYou);
        if (wanted == _registered)
            return;
        _registered = wanted;
        if (wanted)
            PixelMotion.Register(this);
        else
            PixelMotion.Unregister(this);
    }

    /// <summary>
    /// The most sheep walking at once in the whole Pasture: each walker is redrawn on every step, so the flock's cost
    /// stops growing with its size (design 23 §Q, live benchmark). The rest stand a little longer and take turns.
    /// </summary>
    internal const int MostWalking = 6;

    static readonly HashSet<SpriteSheepView> Walkers = [];

    /// <summary>How many sheep are walking now, for tests.</summary>
    internal static int WalkingNow => Walkers.Count;

    void CountWalking()
    {
        if (_life.Walking && _top is not null)
            Walkers.Add(this);
        else
            Walkers.Remove(this);
    }

    void IPixelStepper.Step()
    {
        if (PastureScene.Hidden(this))
            return;
        if (Ambles && PixelMotion.Enabled && !SheepView.GetCompact(this))
        {
            _life.Step(mayStart: Walkers.Count < MostWalking);
            CountWalking();
        }
        else if (Ambles && SheepView.GetCompact(this) && _life.Walking)
        {
            // Too many to draw as sheep: no walk is seen, so none holds a turn.
            _life.GoHome();
            CountWalking();
        }
        // Redrawn only when its picture changes: a sheep standing still between walks costs nothing.
        var look = Look();
        if (look == _drawn)
            return;
        // The shorn frame just ended: off the clock if nothing else keeps it there (not while the clock walks its list).
        if (_drawn.Shorn && !look.Shorn)
            Avalonia.Threading.Dispatcher.UIThread.Post(UpdateClock, Avalonia.Threading.DispatcherPriority.Background);
        _drawn = look;
        InvalidateVisual();
    }

    (int X, int Y, Facing Facing, int Frame, long Pose, long Dog, long Bubble, bool Shorn) _drawn;

    /// <summary>Everything that changes its picture from one step to the next.</summary>
    (int X, int Y, Facing Facing, int Frame, long Pose, long Dog, long Bubble, bool Shorn) Look()
    {
        var step = PixelMotion.Tick;
        return (_life.X, _life.Y, _life.Facing, _life.Frame, Pose(step).Frame, _sheep.HasDog ? step / 6 % 2 : 0, _sheep.Bubble?.FrameIndexAt(step) ?? 0, Shorn);
    }
}

/// <summary>
/// A paddock's ground as sprites: Mini World grass (the season's, when the field follows them), and round a
/// workspace's paddock a fence with a gate in the middle of its lower side, the gate's post flying the workspace's
/// colour. The hillside is open grass. Its child (the sheep) sits inside the fence. Decoration: nothing here moves
/// or means a state, so a screen reader skips it.
/// </summary>
public sealed class PaddockField : Decorator
{
    /// <summary>The fence's thickness: one sheet cell.</summary>
    public const int Fence = SpriteSheet.Cell;

    readonly PaddockViewModel _paddock;
    TopLevel? _top;

    public PaddockField(PaddockViewModel paddock)
    {
        _paddock = paddock;
        ClipToBounds = true;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
    }

    double Unit => PastureScene.Unit(this);

    void Pad() => Padding = new Thickness((_paddock.IsHillside ? 4 : Fence) * Unit);

    protected override Size MeasureOverride(Size availableSize)
    {
        Pad();
        return base.MeasureOverride(availableSize);
    }

    public override void Render(DrawingContext context)
    {
        var unit = Unit;
        var (w, h) = ((int)Math.Floor(Bounds.Width / unit), (int)Math.Floor(Bounds.Height / unit));
        if (w <= 0 || h <= 0)
            return;
        using (context.PushRenderOptions(PastureScene.Nearest))
        using (context.PushTransform(Matrix.CreateScale(unit, unit)))
        {
            // A paddock collapsed to state pictures (too many sheep) keeps the plain page under them, as the sidebar does.
            if (!SheepView.GetCompact(this))
                DrawGround(context, w, h);
            if (!_paddock.IsHillside)
                DrawFence(context, w, h);
            Light(context, w, h);
        }
    }

    /// <summary>A workspace's fence round the paddock, its gate mid-way along the bottom, in art pixels.</summary>
    void DrawFence(DrawingContext context, int w, int h)
    {
        // Rails along the top and bottom, corners included (each cell's post in its middle, where the sides meet
        // them), the last cell pulled in to end on the corner; the gate takes one cell of the bottom, mid-way.
        var (right, bottom) = (w - Fence, h - Fence);
        var gate = Math.Max(Fence, w / 2 / Fence * Fence);
        foreach (var x in Cells(right))
        {
            PastureScene.Draw(context, PastureSprites.FenceAcross, 0, x, 0);
            if (x != gate)
                PastureScene.Draw(context, PastureSprites.FenceAcross, 0, x, bottom);
        }
        foreach (var y in Cells(bottom).Where(y => y > 0 && y < bottom))
        {
            PastureScene.Draw(context, PastureSprites.FenceDown, 0, 0, y);
            PastureScene.Draw(context, PastureSprites.FenceDown, 0, right, y);
        }
        // The gate's post flies the workspace's colour.
        if (gate < right)
        {
            PastureScene.Draw(context, PastureSprites.GateShut, 0, gate, bottom);
            if (_paddock.Accent is { } accent)
                context.FillRectangle(IdentityPalette.Fill(accent), new Rect(gate + Fence - 6, bottom + 1, 4, 3));
        }
    }

    /// <summary>The hour's light over the ground and fence, when the field follows the clock; the sheep are drawn over it.</summary>
    void Light(DrawingContext context, int w, int h)
    {
        if (!SheepView.GetCompact(this) && PastureLooks.Wash(PastureLooks.Light) is { } wash)
            context.FillRectangle(new SolidColorBrush(wash), new Rect(0, 0, w, h));
    }

    /// <summary>Whole cells from 0 to <paramref name="last"/>, the last one placed at <paramref name="last"/> itself so a line ends exactly there.</summary>
    internal static IEnumerable<int> Cells(int last)
    {
        for (var at = 0; at < last; at += Fence)
            yield return at;
        if (last >= 0)
            yield return last;
    }

    /// <summary>The ground it lays now: plain grass, or the season's when the field follows them (Settings › Pasture).</summary>
    public static SpriteAnimation Ground => PastureLooks.Now switch
    {
        Season.Spring => PastureSprites.SpringTiles,
        Season.Summer => PastureSprites.SummerTiles,
        Season.Autumn => PastureSprites.AutumnTiles,
        Season.Winter => PastureSprites.WinterTile,
        _ => PastureSprites.GrassTiles,
    };

    internal static void DrawGround(DrawingContext context, double width, double height)
    {
        var tiles = Ground;
        for (var ty = 0; ty * Fence < height; ty++)
            for (var tx = 0; tx * Fence < width; tx++)
                PastureScene.Draw(context, tiles, Tuft(tx, ty, tiles.Frames), tx * Fence, ty * Fence);
    }

    /// <summary>Which ground cell a tile takes: mostly plain, a tuft here and there, the same every time.</summary>
    static int Tuft(int x, int y, int kinds)
    {
        if (kinds == 1)
            return 0;
        var hash = (uint)(x * 73856093 ^ y * 19349663);
        return (int)(hash % 7) switch { 0 => 1, 1 => 2, _ => 0 };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        _paddock.PropertyChanged += OnPaddockChanged;
        PastureLooks.Changed += InvalidateVisual;
        PastureLooks.FollowClock();
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
        _paddock.PropertyChanged -= OnPaddockChanged;
        PastureLooks.Changed -= InvalidateVisual;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SheepView.SpotSizeProperty || change.Property == SheepView.CompactProperty)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();

    void OnPaddockChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}

/// <summary>
/// A building's picture (the barn's hut, the house), with a tree beside it: sprites drawn sharp at two screen
/// pixels to an art pixel's share. Decoration for the eye: its words are on what holds it, so a screen reader skips
/// it, and High Contrast shows the words alone. The house keeps a cell by its door for the shepherd, so the picture's
/// size never changes when the shepherd comes home or leaves.
/// </summary>
public sealed class BuildingPicture : Control
{
    SpriteAnimation _building;
    readonly bool _roomForShepherd, _tree;
    bool _showsShepherd;
    TopLevel? _top;

    public BuildingPicture(SpriteAnimation building, bool roomForShepherd = false, bool tree = true)
    {
        _building = building;
        _roomForShepherd = roomForShepherd;
        _tree = tree;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        ActualThemeVariantChanged += (_, _) => Shown();
        Shown();
    }

    void Shown() => IsVisible = PastureScene.UsesSprites(this);

    /// <summary>The shepherd waits at the door (only where there is room for one).</summary>
    public bool ShowsShepherd
    {
        get => _showsShepherd && _roomForShepherd;
        set
        {
            if (_showsShepherd == value)
                return;
            _showsShepherd = value;
            InvalidateVisual();
        }
    }

    /// <summary>What it shows; changed, it redraws (a quest board's notes).</summary>
    public SpriteAnimation Building
    {
        get => _building;
        set
        {
            if (_building == value)
                return;
            _building = value;
            InvalidateVisual();
        }
    }

    int Cells => 1 + (_roomForShepherd ? 1 : 0) + (_tree ? 1 : 0);

    double Unit => PastureDrawing.Unit(this, 2 * SpriteSheet.Cell, SpriteSheet.Cell);

    protected override Size MeasureOverride(Size availableSize) => new(Cells * SpriteSheet.Cell * Unit, SpriteSheet.Cell * Unit);

    public override void Render(DrawingContext context)
    {
        using (context.PushRenderOptions(PastureScene.Nearest))
        using (context.PushTransform(Matrix.CreateScale(Unit, Unit)))
        {
            PastureScene.Draw(context, _building, 0, 0, 0);
            if (ShowsShepherd)
                PastureScene.Draw(context, PastureSprites.ShepherdWaits, 0, SpriteSheet.Cell, 0, PastureLooks.Shirt);
            if (_tree)
                PastureScene.Draw(context, PastureSprites.RoundTree, 0, (Cells - 1) * SpriteSheet.Cell, 0);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        PastureLooks.Changed += InvalidateVisual; // the shepherd's shirt
        Shown();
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
