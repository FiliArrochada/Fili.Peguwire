using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>Which way a split lays out its two sides.</summary>
public static class SplitDirections
{
    /// <summary>Side by side: <c>a</c> left, <c>b</c> right.</summary>
    public const string Row = "row";
    /// <summary>Stacked: <c>a</c> above, <c>b</c> below.</summary>
    public const string Column = "column";
}

/// <summary>Where a new pane goes next to an existing one.</summary>
public enum SplitSide { Left, Right, Top, Bottom }

/// <summary>
/// A tab's free layout (preset <c>split</c>): a leaf shows pane <see cref="Pane"/> (an index into the
/// tab's <c>panes</c>); a split divides its area between <see cref="A"/> and <see cref="B"/> at
/// <see cref="Ratio"/>. Stored as <c>{"pane":0}</c> or <c>{"dir":"row","ratio":0.5,"a":…,"b":…}</c>.
/// A build that predates it shows the tab as one pane and keeps the field as it was.
/// </summary>
public sealed record SplitNode
{
    /// <summary>Smallest share a side keeps when a divider is dragged.</summary>
    public const double MinRatio = 0.1;

    /// <summary>The pane index, for a leaf.</summary>
    public int? Pane { get; init; }

    /// <summary><see cref="SplitDirections"/> word, for a split.</summary>
    public string? Dir { get; init; }

    /// <summary>Share of the area <see cref="A"/> takes, 0 to 1.</summary>
    public double Ratio { get; init; } = DefaultRatio;

    /// <summary>A new split's ratio, and where a double-clicked divider goes back to: the middle.</summary>
    public const double DefaultRatio = 0.5;

    /// <summary>Left or top side.</summary>
    public SplitNode? A { get; init; }

    /// <summary>Right or bottom side.</summary>
    public SplitNode? B { get; init; }

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    [JsonIgnore]
    public bool IsLeaf => Pane is not null;

    /// <summary>A leaf showing pane <paramref name="index"/>.</summary>
    public static SplitNode Leaf(int index) => new() { Pane = index };

    /// <summary>A split of <paramref name="a"/> and <paramref name="b"/>.</summary>
    public static SplitNode Of(string dir, SplitNode a, SplitNode b, double ratio = 0.5) => new() { Dir = dir, A = a, B = b, Ratio = ratio };

    /// <summary>Pane indices, left to right and top to bottom.</summary>
    public IEnumerable<int> Leaves()
    {
        if (Pane is { } p)
        {
            yield return p;
            yield break;
        }

        foreach (var side in new[] { A, B })
            if (side is not null)
                foreach (var leaf in side.Leaves())
                    yield return leaf;
    }

    /// <summary>
    /// True when every split has a known direction and both sides, and the leaves are exactly
    /// 0..n-1 with n at most <paramref name="maxPanes"/>. Anything else is shown as one pane.
    /// </summary>
    public bool IsValid(int maxPanes)
    {
        if (!Shaped(this))
            return false;
        var leaves = Leaves().ToList();
        return leaves.Count <= maxPanes && leaves.Order().SequenceEqual(Enumerable.Range(0, leaves.Count));

        static bool Shaped(SplitNode n) => n.Pane is { } p
            ? p >= 0 && n.A is null && n.B is null
            : n.Dir is SplitDirections.Row or SplitDirections.Column && n.A is not null && n.B is not null && Shaped(n.A) && Shaped(n.B);
    }

    /// <summary>The node at <paramref name="path"/> (<c>a</c>/<c>b</c> steps from here; empty: this one).</summary>
    public SplitNode? At(string path)
    {
        var node = this;
        foreach (var step in path)
        {
            node = step == 'a' ? node.A : node.B;
            if (node is null)
                return null;
        }

        return node;
    }

    /// <summary>This tree with the node at <paramref name="path"/> replaced.</summary>
    public SplitNode Replace(string path, SplitNode with) => path.Length == 0
        ? with
        : path[0] == 'a'
            ? this with { A = (A ?? Leaf(0)).Replace(path[1..], with) }
            : this with { B = (B ?? Leaf(0)).Replace(path[1..], with) };

    /// <summary>The path of the leaf showing <paramref name="pane"/>, or null.</summary>
    public string? PathOf(int pane, string path = "") => Pane is { } p
        ? p == pane ? path : null
        : A?.PathOf(pane, path + "a") ?? B?.PathOf(pane, path + "b");

    /// <summary>Leaf indices renumbered by <paramref name="map"/>.</summary>
    public SplitNode Renumber(Func<int, int> map) => Pane is { } p
        ? this with { Pane = map(p) }
        : this with { A = A?.Renumber(map), B = B?.Renumber(map) };
}

/// <summary>A rectangle in the tab's area, in fractions of its width and height (0 to 1).</summary>
public readonly record struct UnitRect(double X, double Y, double W, double H)
{
    public double Right => X + W;
    public double Bottom => Y + H;
    public double CenterX => X + W / 2;
    public double CenterY => Y + H / 2;
}

/// <summary>A divider between the two sides of a split, for dragging.</summary>
/// <param name="Path">The split's path in the tree.</param>
/// <param name="Dir">Its direction: a row's divider is vertical, a column's horizontal.</param>
/// <param name="Area">The whole split's area (the divider moves within it).</param>
/// <param name="Ratio">Where the divider is now.</param>
public sealed record SplitDivider(string Path, string Dir, UnitRect Area, double Ratio)
{
    /// <summary>The divider's line: x for a row, y for a column.</summary>
    public double Position => Dir == SplitDirections.Row ? Area.X + Area.W * Ratio : Area.Y + Area.H * Ratio;

    /// <summary>The ratio that puts the divider at <paramref name="position"/> (unit coordinates), kept clear of both edges.</summary>
    public double RatioAt(double position)
    {
        var ratio = Dir == SplitDirections.Row ? (position - Area.X) / Area.W : (position - Area.Y) / Area.H;
        return Math.Clamp(ratio, SplitNode.MinRatio, 1 - SplitNode.MinRatio);
    }
}

/// <summary>Where panes and dividers are, and which pane lies in a direction: pure, for the view and the keys.</summary>
public static class SplitGeometry
{
    /// <summary>Each pane's rectangle.</summary>
    public static IReadOnlyDictionary<int, UnitRect> Rects(SplitNode tree)
    {
        var rects = new Dictionary<int, UnitRect>();
        Walk(tree, new UnitRect(0, 0, 1, 1), "", rects, null);
        return rects;
    }

    /// <summary>Every divider, outermost first.</summary>
    public static IReadOnlyList<SplitDivider> Dividers(SplitNode tree)
    {
        var dividers = new List<SplitDivider>();
        Walk(tree, new UnitRect(0, 0, 1, 1), "", new Dictionary<int, UnitRect>(), dividers);
        return dividers;
    }

    static void Walk(SplitNode node, UnitRect area, string path, Dictionary<int, UnitRect> rects, List<SplitDivider>? dividers)
    {
        if (node.Pane is { } pane)
        {
            rects[pane] = area;
            return;
        }

        var r = Math.Clamp(node.Ratio, SplitNode.MinRatio, 1 - SplitNode.MinRatio);
        dividers?.Add(new SplitDivider(path, node.Dir!, area, r));
        var (a, b) = node.Dir == SplitDirections.Row
            ? (area with { W = area.W * r }, area with { X = area.X + area.W * r, W = area.W * (1 - r) })
            : (area with { H = area.H * r }, area with { Y = area.Y + area.H * r, H = area.H * (1 - r) });
        Walk(node.A!, a, path + "a", rects, dividers);
        Walk(node.B!, b, path + "b", rects, dividers);
    }

    /// <summary>
    /// The pane next to <paramref name="from"/> in direction (<paramref name="dx"/>, <paramref name="dy"/>):
    /// one whose edge touches it on that side and that overlaps it across, the most overlapping first,
    /// then the nearest centre. Null at the edge of the tab.
    /// </summary>
    public static int? Neighbour(IReadOnlyDictionary<int, UnitRect> rects, int from, int dx, int dy)
    {
        const double eps = 1e-6;
        if (!rects.TryGetValue(from, out var me))
            return null;
        return rects
            .Where(kv => kv.Key != from)
            .Select(kv => (Pane: kv.Key, R: kv.Value))
            .Where(c => dx > 0 ? Math.Abs(c.R.X - me.Right) < eps
                : dx < 0 ? Math.Abs(c.R.Right - me.X) < eps
                : dy > 0 ? Math.Abs(c.R.Y - me.Bottom) < eps
                : Math.Abs(c.R.Bottom - me.Y) < eps)
            .Select(c => (c.Pane, c.R, Overlap: dx != 0
                ? Math.Min(c.R.Bottom, me.Bottom) - Math.Max(c.R.Y, me.Y)
                : Math.Min(c.R.Right, me.Right) - Math.Max(c.R.X, me.X)))
            .Where(c => c.Overlap > eps)
            .OrderByDescending(c => Math.Round(c.Overlap, 6))
            .ThenBy(c => Math.Abs(c.R.CenterX - me.CenterX) + Math.Abs(c.R.CenterY - me.CenterY))
            .Select(c => (int?)c.Pane)
            .FirstOrDefault();
    }

    /// <summary>
    /// Where a drop at (<paramref name="x"/>, <paramref name="y"/>), in fractions of a pane, lands:
    /// near an edge (the outer quarter) a new pane on that side, else the pane itself (null).
    /// </summary>
    public static SplitSide? DropSide(double x, double y)
    {
        const double edge = 0.25;
        var distances = new (SplitSide Side, double D)[] { (SplitSide.Left, x), (SplitSide.Right, 1 - x), (SplitSide.Top, y), (SplitSide.Bottom, 1 - y) };
        var nearest = distances.MinBy(d => d.D);
        return nearest.D < edge ? nearest.Side : null;
    }
}
