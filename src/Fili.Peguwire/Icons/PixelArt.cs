using System.Globalization;
using System.Text;
using Avalonia.Media;

namespace Fili.Peguwire.Icons;

/// <summary>One filled rectangle of a picture, in art pixels.</summary>
public readonly record struct PixelCell(int X, int Y, int W, int H);

/// <summary>
/// A picture on a square pixel grid: one frame, or several shown in turn. <see cref="Sequence"/> says
/// which frame each step of <see cref="PixelMotion"/> shows, so a frame can be held (a hop that rests
/// for seconds is one frame repeated). The first step is the resting picture, shown when motion is off.
/// </summary>
/// <remarks>Frames are kept as cells and drawn as geometry only when first shown.</remarks>
public sealed class PixelArt
{
    private readonly PixelCell[][] _frames;
    private readonly string[] _paths;
    private readonly int[] _sequence;
    private readonly Geometry?[] _drawn;

    public PixelArt(int grid, IReadOnlyList<PixelCell[]> frames, IReadOnlyList<int>? sequence = null)
    {
        if (frames.Count == 0)
            throw new ArgumentException("At least one frame.", nameof(frames));
        Grid = grid;
        _frames = [.. frames];
        _paths = [.. _frames.Select(PathOf)];
        _drawn = new Geometry?[_frames.Length];
        _sequence = sequence is { Count: > 0 } ? [.. sequence] : [.. Enumerable.Range(0, frames.Count)];
        if (_sequence.Any(i => i < 0 || i >= _frames.Length))
            throw new ArgumentException("A step names a frame that does not exist.", nameof(sequence));
        if (_frames.SelectMany(f => f).Any(c => c.X < 0 || c.Y < 0 || c.W <= 0 || c.H <= 0 || c.X + c.W > grid || c.Y + c.H > grid))
            throw new ArgumentException("A cell lies outside the grid.", nameof(frames));
    }

    /// <summary>A still picture from SVG path data on the grid (an icon set's: straight lines on whole pixels).</summary>
    public PixelArt(int grid, string path)
    {
        Grid = grid;
        _frames = [[]];
        _paths = [path];
        _drawn = new Geometry?[1];
        _sequence = [0];
    }

    /// <summary>The art's width and height in its own pixels.</summary>
    public int Grid { get; }

    /// <summary>Which frame each step shows; the first is the resting one.</summary>
    public IReadOnlyList<int> Sequence => _sequence;

    /// <summary>The frames' cells (empty for art made from path data).</summary>
    public IReadOnlyList<PixelCell[]> Frames => _frames;

    /// <summary>More than one picture in the sequence: it moves while motion is on.</summary>
    public bool IsMoving => _sequence.Distinct().Count() > 1;

    /// <summary>The frame a step of the clock shows (any number: it wraps).</summary>
    public int FrameIndexAt(long step) => _sequence[(int)(step % _sequence.Length)];

    /// <summary>The picture for a step of the clock.</summary>
    public Geometry FrameAt(long step)
    {
        var i = FrameIndexAt(step);
        return _drawn[i] ??= Geometry.Parse(_paths[i]);
    }

    private static string PathOf(PixelCell[] cells)
    {
        var path = new StringBuilder();
        foreach (var c in cells)
            path.Append(CultureInfo.InvariantCulture, $"M{c.X},{c.Y}h{c.W}v{c.H}h{-c.W}z");
        return path.ToString();
    }

    /// <summary>The same cells moved by whole art pixels.</summary>
    public static PixelCell[] Shift(PixelCell[] cells, int dx, int dy) =>
        [.. cells.Select(c => c with { X = c.X + dx, Y = c.Y + dy })];
}
