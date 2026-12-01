namespace Fili.Peguwire.Pasture;

/// <summary>
/// A sheep's fleece grows with its agent's context (design 23 §D: "fleece grows", never "tired"): three looks, as
/// drawn, fuller and fullest, made from the sheet's own pixels. The wool is pushed out one pixel round the body,
/// then one more row along the back; never below the belly (the legs stay seen) and never next to the face, whose
/// outline, eyes and nose are left as drawn. Pure over RGBA bytes in 16-pixel cells, so it is tested without a
/// renderer; <see cref="PastureScene"/> grows a sheet once per look and keeps it.
/// </summary>
public static class PastureWool
{
    /// <summary>The looks: 0 as drawn, 1 fuller, 2 fullest.</summary>
    public const int Fullest = 2;

    /// <summary>
    /// The look for a context <paramref name="percent"/> full: as drawn under half or with nothing reported (never a
    /// "zero" look for a missing record), fuller from half, fullest from four fifths.
    /// </summary>
    public static int StageFor(double? percent) => percent switch
    {
        >= 80 => 2,
        >= 50 => 1,
        _ => 0,
    };

    const int Cell = SpriteSheet.Cell;
    const int Outline = 0x0F0F0F, White = 0xFFFFFF;

    /// <summary>Mini World's wool: white, cream and the two greys of its shading (its darkest grey is legs and mouth).</summary>
    static readonly HashSet<int> Wool = [0xFFFFFF, 0xFFFFEF, 0xD4D4D4, 0xBCBDB8];

    /// <summary>Grows the wool of every cell of an RGBA sheet <paramref name="width"/> pixels wide to look <paramref name="stage"/>, in place.</summary>
    public static void Grow(byte[] rgba, int width, int stage)
    {
        if (stage <= 0)
            return;
        var sheet = new Pixels(rgba, width);
        for (var cy = 0; cy + Cell <= sheet.Height; cy += Cell)
            for (var cx = 0; cx + Cell <= width; cx += Cell)
            {
                Fuller(sheet, cx, cy);
                if (stage >= Fullest)
                    Back(sheet, cx, cy);
            }
    }

    /// <summary>
    /// A curly breed: every fourth pixel of the wool's whites (along a slant) takes the wool's own light grey, so the
    /// fleece reads as curls and a dye still finds every pixel of it.
    /// </summary>
    public static void Curl(byte[] rgba, int width)
    {
        var sheet = new Pixels(rgba, width);
        for (var y = 0; y < sheet.Height; y++)
            for (var x = 0; x < width; x++)
                if (sheet.Opaque(x, y) && sheet.Rgb(x, y) is White or 0xFFFFEF && (x + 2 * y) % 4 == 0)
                    sheet.Set(x, y, 0xD4D4D4);
    }

    /// <summary>The wool one pixel further out all round (a round reach: diagonals count), outlined afresh.</summary>
    static void Fuller(Pixels sheet, int cx, int cy)
    {
        var before = sheet.Copy();
        var wool = new List<(int X, int Y)>();
        var face = new List<(int X, int Y)>();
        var bottom = -1;
        for (var y = cy; y < cy + Cell; y++)
            for (var x = cx; x < cx + Cell; x++)
            {
                if (!before.Opaque(x, y))
                    continue;
                var rgb = before.Rgb(x, y);
                if (Wool.Contains(rgb))
                {
                    wool.Add((x, y));
                    bottom = Math.Max(bottom, y);
                }
                else if (rgb != Outline)
                    face.Add((x, y));
            }
        if (wool.Count == 0)
            return;

        var grown = new Dictionary<(int X, int Y), int>();
        for (var y = cy; y < bottom; y++)
            for (var x = cx; x < cx + Cell; x++)
            {
                // Nothing grows beside the face, its outline included, so eyes and nose keep their frame.
                if (face.Any(f => Near(f, x, y, 1)))
                    continue;
                var opaque = before.Opaque(x, y);
                if (opaque && before.Rgb(x, y) != Outline)
                    continue;
                var nearest = wool.Where(w => Near(w, x, y, 2)).OrderBy(w => Distance(w, x, y)).Cast<(int X, int Y)?>().FirstOrDefault();
                if (nearest is { } from)
                    grown[(x, y)] = opaque ? before.Rgb(from.X, from.Y) : White;
            }
        foreach (var ((x, y), rgb) in grown)
            sheet.Set(x, y, rgb);
        foreach (var (x, y) in grown.Keys)
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y - 1), (x, y + 1) })
                if (Inside(cx, cy, nx, ny) && !grown.ContainsKey((nx, ny)) && !before.Opaque(nx, ny))
                    sheet.Set(nx, ny, Outline);
    }

    /// <summary>One more row along the back: a top outline pixel with wool under it moves up, where a neighbour does too.</summary>
    static void Back(Pixels sheet, int cx, int cy)
    {
        var before = sheet.Copy();
        var rise = new HashSet<(int X, int Y)>();
        for (var y = cy + 1; y < cy + Cell - 1; y++)
            for (var x = cx; x < cx + Cell; x++)
                if (before.Opaque(x, y) && before.Rgb(x, y) == Outline && !before.Opaque(x, y - 1)
                    && before.Opaque(x, y + 1) && Wool.Contains(before.Rgb(x, y + 1)))
                    rise.Add((x, y));
        var risen = rise.Where(p => rise.Contains((p.X - 1, p.Y)) || rise.Contains((p.X + 1, p.Y))).ToList();
        foreach (var (x, y) in risen)
        {
            sheet.Set(x, y, White);
            sheet.Set(x, y - 1, Outline);
        }
        // The row's ends closed where they meet the air.
        foreach (var (x, y) in risen)
            foreach (var side in new[] { x - 1, x + 1 })
                if (Inside(cx, cy, side, y) && !sheet.Opaque(side, y))
                    sheet.Set(side, y, Outline);
    }

    static bool Inside(int cx, int cy, int x, int y) => x >= cx && x < cx + Cell && y >= cy && y < cy + Cell;

    static int Distance((int X, int Y) p, int x, int y) => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);

    static bool Near((int X, int Y) p, int x, int y, int squared) => Distance(p, x, y) <= squared;

    /// <summary>An RGBA sheet's pixels; every sheet here is opaque or clear, never half-seen.</summary>
    sealed class Pixels(byte[] rgba, int width)
    {
        public int Height => rgba.Length / 4 / width;

        public bool Opaque(int x, int y) => rgba[(y * width + x) * 4 + 3] == 255;

        public int Rgb(int x, int y)
        {
            var i = (y * width + x) * 4;
            return rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2];
        }

        public void Set(int x, int y, int rgb)
        {
            var i = (y * width + x) * 4;
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        public Pixels Copy() => new((byte[])rgba.Clone(), width);
    }
}
