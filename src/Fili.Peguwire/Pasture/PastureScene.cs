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

    /// <summary>
    /// Draws only <paramref name="part"/> of a frame (in its own pixels, from its corner), with that part's corner at
    /// (<paramref name="x"/>, <paramref name="y"/>): a fence's corner is pieces of its rail and post tiles.
    /// </summary>
    public static void DrawPart(DrawingContext context, SpriteAnimation animation, PixelRect part, double x, double y)
    {
        var cell = animation.Frame(0);
        context.DrawImage(Sheet(animation.Sheet, null, 0, false),
            new Rect(cell.X + part.X, cell.Y + part.Y, part.Width, part.Height), new Rect(x, y, part.Width, part.Height));
    }

    /// <summary>Whether <paramref name="control"/> draws sprites: in every theme but High Contrast.</summary>
    public static bool UsesSprites(Control control) => !IsHighContrast(control.ActualThemeVariant);

    static bool IsHighContrast(ThemeVariant? variant) =>
        variant is not null && (variant == Fili.Theme.MudAvalonia.FiliThemeVariants.HighContrast || IsHighContrast(variant.InheritVariant as ThemeVariant));

    /// <summary>The sheets' own outline ink (Mini World's near-black), for the few pixels drawn over a sprite.</summary>
    public static readonly IBrush Outline = new SolidColorBrush(Color.FromRgb(15, 15, 15));

    /// <summary>The window is minimised: nothing in it is seen, so life rests and nothing redraws for it.</summary>
    public static bool Hidden(Control control) =>
        !control.IsEffectivelyVisible || TopLevel.GetTopLevel(control) is Window { WindowState: WindowState.Minimized };

    /// <summary>The ground's tiles and a fence's thickness: one sheet cell.</summary>
    public const int Fence = SpriteSheet.Cell;

    /// <summary>Whole cells from 0 to <paramref name="last"/>, the last one placed at <paramref name="last"/> itself so a line ends exactly there.</summary>
    internal static IEnumerable<int> Cells(int last)
    {
        for (var at = 0; at < last; at += Fence)
            yield return at;
        if (last >= 0)
            yield return last;
    }

    /// <summary>The ground it lays now: plain grass, or the season's when the field follows them (Settings â€º Pasture).</summary>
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
                Draw(context, tiles, Tuft(tx, ty, tiles.Frames), tx * Fence, ty * Fence);
    }

    /// <summary>Which ground cell a tile takes: mostly plain, a tuft here and there, the same every time.</summary>
    static int Tuft(int x, int y, int kinds)
    {
        if (kinds == 1)
            return 0;
        var hash = (uint)(x * 73856093 ^ y * 19349663);
        return (int)(hash % 7) switch { 0 => 1, 1 => 2, _ => 0 };
    }
}

/// <summary>
/// One sprite's picture, with a tree beside it when asked: drawn sharp at two screen pixels to an art pixel's share.
/// Decoration for the eye: its words are on what holds it, so a screen reader skips it, and High Contrast shows the
/// words alone.
/// </summary>
public sealed class BuildingPicture : Control
{
    readonly SpriteAnimation _building;
    readonly bool _tree;
    TopLevel? _top;

    public BuildingPicture(SpriteAnimation building, bool tree = true)
    {
        _building = building;
        _tree = tree;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        ActualThemeVariantChanged += (_, _) => Shown();
        Shown();
    }

    void Shown() => IsVisible = PastureScene.UsesSprites(this);

    int Cells => _tree ? 2 : 1;

    double Unit => PastureDrawing.Unit(this, 2 * SpriteSheet.Cell, SpriteSheet.Cell);

    protected override Size MeasureOverride(Size availableSize) => new(Cells * SpriteSheet.Cell * Unit, SpriteSheet.Cell * Unit);

    public override void Render(DrawingContext context)
    {
        using (context.PushRenderOptions(PastureScene.Nearest))
        using (context.PushTransform(Matrix.CreateScale(Unit, Unit)))
        {
            PastureScene.Draw(context, _building, 0, 0, 0);
            if (_tree)
                PastureScene.Draw(context, PastureSprites.RoundTree, 0, SpriteSheet.Cell, 0);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
            _top.ScalingChanged += OnScalingChanged;
        Shown();
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
            _top.ScalingChanged -= OnScalingChanged;
        _top = null;
    }

    void OnScalingChanged(object? sender, EventArgs e) => InvalidateMeasure();
}
