namespace Fili.Peguwire.Icons;

/// <summary>
/// The role a pixel of a <see cref="PixelSprite"/> plays; the canvas that draws it picks the brush, so
/// the picture follows the theme and a workspace's colour.
/// </summary>
public enum SpriteInk
{
    /// <summary>Outlines, faces and legs: the theme's foreground. Written <c>#</c>.</summary>
    Outline,
    /// <summary>A fleece, and an eye in a dark face: the theme's secondary text. Written <c>w</c>.</summary>
    Fleece,
    /// <summary>The workspace's colour (<c>IdentityPalette</c>), never a status colour. Written <c>m</c>.</summary>
    Mark,
    /// <summary>Trodden earth and grass: a low-contrast surface. Written <c>g</c>.</summary>
    Ground,
}

/// <summary>
/// Pixel art in several inks: one <see cref="PixelArt"/> per ink, all sharing one frame sequence, so a
/// sprite moves as one picture on <see cref="PixelMotion"/>'s clock. Frames are written as rows of
/// characters, one per art pixel: <c>.</c> is empty, the rest name an ink (<see cref="SpriteInk"/>).
/// </summary>
public sealed class PixelSprite
{
    private readonly int[] _sequence;

    public PixelSprite(int grid, IReadOnlyList<string[]> frames, IReadOnlyList<int>? sequence = null)
    {
        if (frames.Count == 0)
            throw new ArgumentException("At least one frame.", nameof(frames));
        if (frames.Any(f => f.Length != grid || f.Any(row => row.Length != grid)))
            throw new ArgumentException($"Every frame is {grid} rows of {grid} characters.", nameof(frames));
        Grid = grid;
        _sequence = sequence is { Count: > 0 } ? [.. sequence] : [.. Enumerable.Range(0, frames.Count)];

        var cells = frames.Select(Cells).ToList();
        Layers = [.. Enum.GetValues<SpriteInk>()
            .Where(ink => cells.Any(frame => frame[ink].Count > 0))
            .Select(ink => (ink, new PixelArt(grid, [.. cells.Select(frame => frame[ink].ToArray())], _sequence)))];
    }

    /// <summary>The sprite's width and height in its own pixels.</summary>
    public int Grid { get; }

    /// <summary>Which frame each step shows; the first is the resting one.</summary>
    public IReadOnlyList<int> Sequence => _sequence;

    /// <summary>Each ink the sprite uses, with its cells in every frame (an ink may be empty in some).</summary>
    public IReadOnlyList<(SpriteInk Ink, PixelArt Art)> Layers { get; }

    /// <summary>More than one picture in the sequence: it moves while motion is on.</summary>
    public bool IsMoving => _sequence.Distinct().Count() > 1;

    /// <summary>The frame a step of the clock shows (any number: it wraps).</summary>
    public int FrameIndexAt(long step) => _sequence[(int)(step % _sequence.Length)];

    /// <summary>Every filled pixel of a frame, whatever its ink: the sprite's silhouette.</summary>
    public IReadOnlySet<(int X, int Y)> Silhouette(int frame) =>
        Layers.SelectMany(l => l.Art.Frames[frame])
            .SelectMany(c => Enumerable.Range(c.X, c.W).SelectMany(x => Enumerable.Range(c.Y, c.H).Select(y => (x, y))))
            .ToHashSet();

    /// <summary>The ink a character names; null for an empty pixel.</summary>
    public static SpriteInk? InkOf(char c) => c switch
    {
        '.' => null,
        '#' => SpriteInk.Outline,
        'w' => SpriteInk.Fleece,
        'm' => SpriteInk.Mark,
        'g' => SpriteInk.Ground,
        _ => throw new ArgumentException($"'{c}' names no ink."),
    };

    // One frame's cells by ink: each horizontal run of one ink is one cell.
    private static Dictionary<SpriteInk, List<PixelCell>> Cells(string[] rows)
    {
        var byInk = Enum.GetValues<SpriteInk>().ToDictionary(i => i, _ => new List<PixelCell>());
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            for (var x = 0; x < row.Length;)
            {
                if (InkOf(row[x]) is not { } ink)
                {
                    x++;
                    continue;
                }
                var start = x;
                while (x < row.Length && row[x] == row[start])
                    x++;
                byInk[ink].Add(new PixelCell(start, y, x - start, 1));
            }
        }
        return byInk;
    }

    /// <summary>
    /// A frame made by laying parts over an empty grid, later parts over earlier ones; each part's rows
    /// start at its own row, and its <c>.</c> leaves what is under it.
    /// </summary>
    public static string[] Compose(int grid, params (int Row, string[] Rows)[] parts)
    {
        var canvas = Enumerable.Range(0, grid).Select(_ => new string('.', grid).ToCharArray()).ToArray();
        foreach (var (top, rows) in parts)
            for (var r = 0; r < rows.Length; r++)
                for (var x = 0; x < rows[r].Length; x++)
                    if (rows[r][x] != '.')
                        canvas[top + r][x] = rows[r][x];
        return [.. canvas.Select(r => new string(r))];
    }
}
