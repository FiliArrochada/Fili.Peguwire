using Fili.Peguwire.Icons;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// The Pasture's sheep (docs/design/20, ADR-0021): one 16-pixel sheep per terminal, side-on and facing
/// right, its pose its state. The pose is never the only cue: the state's own picture (<see cref="StateArt"/>)
/// rides above it, and the word is in its name. Only grazing (working) and calling (needs you) move, on
/// the same steps as their state pictures, so a sheep and its picture change together.
/// </summary>
/// <remarks>
/// Head down is working, head up is a call: the one sheep that needs the shepherd breaks the line of
/// grazing heads by its shape before colour or motion. No pose sleeps: a sheep that reported nothing
/// stands, as "no status" is never "idle". An ended terminal's sheep is gone, never shown dead.
/// Silhouette passes are logged in docs/design/14.
/// </remarks>
public static class PastureArt
{
    public const int Grid = 16;

    // The body, eight rows; its mark is the workspace's colour, as a farmer marks a flock.
    private static readonly string[] Body =
    [
        "....#######.....",
        "...#wwwwwww#....",
        "..#wwwwwwwww#...",
        "..#wmmwwwwwww#..",
        "..#wmmwwwwwww#..",
        "..#wwwwwwwwww#..",
        "...#wwwwwwww#...",
        "....########....",
    ];

    private static readonly string[] Legs =
    [
        "....#.#..#.#....",
        "....#.#..#.#....",
    ];

    private static readonly string[] FoldedLegs = ["....##....##...."];

    // The head side-on: an ear, a dark face, one open eye.
    private static readonly string[] Head =
    [
        ".............##.",
        "............####",
        "............#w##",
        ".............###",
    ];

    // The head raised and turned to the shepherd: both ears, both eyes; the second frame opens its mouth.
    private static readonly string[] HeadUp =
    [
        "...........#...#",
        "...........#####",
        "...........#w#w#",
        "...........#####",
        "............###.",
        "............##..",
    ];

    private static readonly string[] HeadUpCalling =
    [
        "...........#...#",
        "...........#####",
        "...........#w#w#",
        "...........##w##",
        "............###.",
        "............##..",
    ];

    private static string[] Frame(params (int Row, string[] Rows)[] parts) => PixelSprite.Compose(Grid, parts);

    /// <summary>Standing, head level: it reported something calm (idle), or nothing at all.</summary>
    public static PixelSprite Standing { get; } = new(Grid, [Frame((5, Body), (13, Legs), (6, Head))]);

    /// <summary>Working: head down grazing, the jaw working, on <see cref="StateArt.Working"/>'s beat.</summary>
    public static PixelSprite Grazing { get; } = new(Grid,
        [
            Frame((5, Body), (13, Legs), (10, Head), (14, [".............#.."])),
            Frame((5, Body), (13, Legs), (10, Head), (14, ["..............#."])),
        ],
        [0, 0, 0, 0, 1, 1, 1, 1]);

    /// <summary>Needs you: head up, facing the shepherd, calling, on <see cref="StateArt.NeedsYou"/>'s beat.</summary>
    public static PixelSprite Calling { get; } = new(Grid,
        [Frame((5, Body), (13, Legs), (1, HeadUp)), Frame((5, Body), (13, Legs), (1, HeadUpCalling))],
        StateArt.NeedsYou.Sequence);

    /// <summary>Done: lying down, legs folded, eyes open: a turn finished and not yet looked at.</summary>
    public static PixelSprite LyingDown { get; } = new(Grid, [Frame((7, Body), (15, FoldedLegs), (8, Head))]);

    /// <summary>Ended: the sheep has gone; trodden ground where it stood.</summary>
    public static PixelSprite Gone { get; } = new(Grid,
        [Frame((14, ["...g.gg..g.g.g..", "..gg.g.gg.gg.g.."]))]);

    /// <summary>A length of fence, repeated along a paddock's top and bottom: a post and two rails, in ground ink.</summary>
    public static PixelSprite Fence { get; } = new(8,
        [[
            "g.......",
            "gggggggg",
            "g.......",
            "g.......",
            "gggggggg",
            "g.......",
            "g.......",
            "g.......",
        ]]);

    /// <summary>The gate post at a paddock's corner, flying the workspace's colour.</summary>
    public static PixelSprite GateFlag { get; } = new(8,
        [[
            "gmmmmm..",
            "gmmmmmm.",
            "gmmmmm..",
            "g.......",
            "g.......",
            "g.......",
            "g.......",
            "g.......",
        ]]);

    // A bell (Settings › Pasture): a dark hook, the bell in the workspace's colour, a dark rim, so it
    // shows on any fleece. It hangs at the neck, which each pose holds somewhere else.
    static PixelSprite BellAt(int row, int col)
    {
        static string Line(int col, string cells) => (new string('.', col) + cells).PadRight(Grid, '.');
        return new(Grid, [Frame((row, [Line(col, "#"), Line(col, "mm"), Line(col, "##")]))]);
    }

    // Hung below the chin, clear of the fleece and the dark face, so it reads as a bell and not a spot;
    // the grazing sheep's hangs below its lowered neck, beside the front leg.
    static readonly Dictionary<PixelSprite, PixelSprite> Bells = new()
    {
        [Standing] = BellAt(10, 14),
        [Grazing] = BellAt(13, 11),
        [Calling] = BellAt(6, 14),
        [LyingDown] = BellAt(12, 14),
    };

    /// <summary>The bell for a pose, hung at its neck; null where there is no sheep (<see cref="Gone"/>).</summary>
    public static PixelSprite? Bell(PixelSprite pose) => Bells.GetValueOrDefault(pose);

    /// <summary>The sheep for a terminal's state.</summary>
    public static PixelSprite Sheep(TerminalDisplayState state) => state switch
    {
        TerminalDisplayState.Working => Grazing,
        TerminalDisplayState.NeedsYou => Calling,
        TerminalDisplayState.Done => LyingDown,
        TerminalDisplayState.Ended => Gone,
        _ => Standing, // Idle and NoStatus: the picture above (or none) tells them apart
    };
}
