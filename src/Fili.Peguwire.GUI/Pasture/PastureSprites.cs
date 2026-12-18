using Avalonia;

namespace Fili.Peguwire.Pasture;

/// <summary>Where a sprite sheet came from. Third-party sheets are credited in <c>ASSET_CREDITS.md</c>.</summary>
public enum SpriteSource
{
    /// <summary>"Free 16x16 Mini World Sprites", Kurt Gabriel Sotelo (octoshrimpy), CC0 1.0.</summary>
    MiniWorld,

    /// <summary>Drawn for Peguwire in the Mini World style, where the pack has no such picture.</summary>
    Peguwire,

    /// <summary>Kenney's "Tiny Farm" and "Tiny Town" (kenney.nl), CC0 1.0.</summary>
    Kenney,
}

/// <summary>The way a walking sheet's row faces: the order every walker sheet here keeps.</summary>
public enum Facing
{
    Down = 0,
    Up = 1,
    Right = 2,
    Left = 3,
}

/// <summary>One PNG of 16-pixel cells under <c>Assets/Pasture</c> (an Avalonia resource).</summary>
public sealed record SpriteSheet(string Path, SpriteSource Source, int Columns, int Rows)
{
    /// <summary>Every sheet's cell, in art pixels.</summary>
    public const int Cell = 16;

    public int Width => Columns * Cell;

    public int Height => Rows * Cell;

    public Uri Uri => new($"avares://Fili.Peguwire.GUI/Assets/Pasture/{Path}");

    /// <summary>The cell at <paramref name="column"/>, <paramref name="row"/>, in the sheet's pixels.</summary>
    public PixelRect CellAt(int column, int row) => new(column * Cell, row * Cell, Cell, Cell);
}

/// <summary><paramref name="Frames"/> cells along one row, from <paramref name="Column"/>.</summary>
public sealed record SpriteAnimation(SpriteSheet Sheet, int Row, int Frames, int Column = 0)
{
    /// <summary>The cell of frame <paramref name="frame"/>, wrapping round.</summary>
    public PixelRect Frame(int frame) => Sheet.CellAt(Column + (int)((uint)frame % (uint)Frames), Row);
}

/// <summary>
/// The Pasture's sprite sheets (design 23, ADR-0024): one catalogue, so no view keeps its own
/// coordinates. Every PNG under <c>Assets/Pasture</c> is listed here, and every third-party one is
/// credited in <c>ASSET_CREDITS.md</c> (both tested). The code-drawn art (<see cref="PastureArt"/>)
/// stays the fallback where a sheet cannot follow the theme (HighContrast).
/// </summary>
public static class PastureSprites
{
    // Walkers: rows Down, Up, Right, Left (Facing); four frames, the second and fourth a step lower.
    public static readonly SpriteSheet Sheep = new("MiniWorld/Animals/Sheep.png", SpriteSource.MiniWorld, 4, 4);
    public static readonly SpriteSheet Ram = new("MiniWorld/Animals/HornedSheep.png", SpriteSource.MiniWorld, 4, 4);
    public static readonly SpriteSheet Sheepdog = new("Peguwire/Sheepdog.png", SpriteSource.Peguwire, 4, 5);

    // The shepherd: a worker of the pack, uncoloured. Rows Down, Up, Right, Left (Facing) standing, five frames of a
    // breath; then the same four walking; then the same four swinging a tool, three frames.
    public static readonly SpriteSheet Shepherd = new("MiniWorld/Characters/Workers/FarmerTemplate.png", SpriteSource.MiniWorld, 5, 12);

    // Ground and nature.
    public static readonly SpriteSheet Grass = new("MiniWorld/Ground/Grass.png", SpriteSource.MiniWorld, 5, 1);
    public static readonly SpriteSheet TexturedGrass = new("MiniWorld/Ground/TexturedGrass.png", SpriteSource.MiniWorld, 3, 2);
    public static readonly SpriteSheet DeadGrass = new("MiniWorld/Ground/DeadGrass.png", SpriteSource.MiniWorld, 3, 2);
    public static readonly SpriteSheet Winter = new("MiniWorld/Ground/Winter.png", SpriteSource.MiniWorld, 8, 1);
    public static readonly SpriteSheet Shore = new("MiniWorld/Ground/Shore.png", SpriteSource.MiniWorld, 5, 1);
    public static readonly SpriteSheet CliffWater = new("MiniWorld/Ground/Cliff-Water.png", SpriteSource.MiniWorld, 5, 6);
    public static readonly SpriteSheet Trees = new("MiniWorld/Nature/Trees.png", SpriteSource.MiniWorld, 4, 1);
    public static readonly SpriteSheet PineTrees = new("MiniWorld/Nature/PineTrees.png", SpriteSource.MiniWorld, 3, 1);
    public static readonly SpriteSheet WinterTrees = new("MiniWorld/Nature/WinterTrees.png", SpriteSource.MiniWorld, 4, 4);
    public static readonly SpriteSheet Rocks = new("MiniWorld/Nature/Rocks.png", SpriteSource.MiniWorld, 3, 4);

    // Buildings and props: huts for the Barn, houses for the Shepherd's house (G12).
    public static readonly SpriteSheet Huts = new("MiniWorld/Buildings/Wood/Huts.png", SpriteSource.MiniWorld, 5, 1);
    public static readonly SpriteSheet Houses = new("MiniWorld/Buildings/Wood/Houses.png", SpriteSource.MiniWorld, 3, 4);
    public static readonly SpriteSheet Well = new("MiniWorld/Miscellaneous/Well.png", SpriteSource.MiniWorld, 3, 2);
    public static readonly SpriteSheet Bridge = new("MiniWorld/Miscellaneous/Bridge.png", SpriteSource.MiniWorld, 5, 3);
    public static readonly SpriteSheet BridgeAcross = new("MiniWorld/Miscellaneous/BridgeAcross.png", SpriteSource.MiniWorld, 3, 2);
    public static readonly SpriteSheet BridgeBroken = new("MiniWorld/Miscellaneous/BridgeBroken.png", SpriteSource.MiniWorld, 3, 2);
    public static readonly SpriteSheet Signs = new("MiniWorld/Miscellaneous/Signs.png", SpriteSource.MiniWorld, 4, 1);
    public static readonly SpriteSheet QuestBoard = new("MiniWorld/Miscellaneous/QuestBoard.png", SpriteSource.MiniWorld, 4, 1);
    public static readonly SpriteSheet Selector = new("MiniWorld/UserInterface/BoxSelector.png", SpriteSource.MiniWorld, 2, 1);

    // Peguwire's own: fence (horizontal, vertical, post), gate (shut, open), trough (full, dry); drystone wall
    // (horizontal, vertical, end).
    public static readonly SpriteSheet Woodwork = new("Peguwire/FencesGatesTrough.png", SpriteSource.Peguwire, 7, 1);
    public static readonly SpriteSheet StoneWalls = new("Peguwire/StoneWalls.png", SpriteSource.Peguwire, 3, 1);

    // The poses Mini World's sheep has no frames for, made from its own frames (CC0 allows it): grazing right and
    // left (2 frames each, the jaw working), lying right and left, calling to the shepherd (mouth shut, open); a lamb
    // facing right and left (10 × 7 at the bottom of its cell, from x 3), in the sheep's palette.
    public static readonly SpriteSheet SheepPoses = new("Peguwire/SheepPoses.png", SpriteSource.Peguwire, 2, 5);

    // Kenney's Tiny sheets (packed, no spacing; a thicker outline than Mini World, so a scene keeps to one
    // look): farm animals, troughs, hay, the red barn; town paths, fences, signs.
    public static readonly SpriteSheet TinyFarm = new("Kenney/TinyFarm.png", SpriteSource.Kenney, 12, 11);
    public static readonly SpriteSheet TinyTown = new("Kenney/TinyTown.png", SpriteSource.Kenney, 12, 11);

    /// <summary>monogram (Vinícius Menézio, CC0): a pixel font for the Pasture's signs, family "monogram".</summary>
    public const string Font = "Fonts/monogram.ttf";

    public static Uri FontFamily => new("avares://Fili.Peguwire.GUI/Assets/Pasture/Fonts#monogram");

    public static IReadOnlyList<SpriteSheet> All { get; } =
    [
        Sheep, Ram, Sheepdog, Shepherd,
        Grass, TexturedGrass, DeadGrass, Winter, Shore, CliffWater,
        Trees, PineTrees, WinterTrees, Rocks,
        Huts, Houses, Well, Bridge, BridgeAcross, BridgeBroken, Signs, QuestBoard, Selector,
        Woodwork, StoneWalls, SheepPoses,
        TinyFarm, TinyTown,
    ];

    /// <summary>Every file under <c>Assets/Pasture</c>: the sheets and the font.</summary>
    public static IReadOnlyList<string> Files { get; } = [.. All.Select(s => s.Path), Font];

    /// <summary>A walker's four-step walk facing <paramref name="facing"/>.</summary>
    public static SpriteAnimation Walk(SpriteSheet walker, Facing facing) => new(walker, (int)facing, 4);

    /// <summary>The dog sitting by the sheep that has waited longest (design 23 §D), tongue out on frame 1.</summary>
    public static readonly SpriteAnimation DogSits = new(Sheepdog, 4, 2);
    public static readonly SpriteAnimation SheepStill = new(Sheep, (int)Facing.Down, 1);

    public static readonly SpriteAnimation FenceAcross = new(Woodwork, 0, 1, 0);
    public static readonly SpriteAnimation FenceDown = new(Woodwork, 0, 1, 1);
    public static readonly SpriteAnimation FencePost = new(Woodwork, 0, 1, 2);
    public static readonly SpriteAnimation GateShut = new(Woodwork, 0, 1, 3);
    public static readonly SpriteAnimation GateOpen = new(Woodwork, 0, 1, 4);
    public static readonly SpriteAnimation TroughFull = new(Woodwork, 0, 1, 5);
    public static readonly SpriteAnimation TroughDry = new(Woodwork, 0, 1, 6);
    public static readonly SpriteAnimation WallAcross = new(StoneWalls, 0, 1, 0);
    public static readonly SpriteAnimation WallDown = new(StoneWalls, 0, 1, 1);
    public static readonly SpriteAnimation WallEnd = new(StoneWalls, 0, 1, 2);

    // A sheep's facts (design 23 §D): working grazes, needs-you calls, done and ended lie down.
    public static readonly SpriteAnimation GrazeRight = new(SheepPoses, 0, 2);
    public static readonly SpriteAnimation GrazeLeft = new(SheepPoses, 1, 2);
    public static readonly SpriteAnimation LieRight = new(SheepPoses, 2, 1, 0);
    public static readonly SpriteAnimation LieLeft = new(SheepPoses, 2, 1, 1);
    public static readonly SpriteAnimation Calling = new(SheepPoses, 3, 2);

    // A lamb (design 23 §I): a terminal its sheep's agent started that still runs and reports nothing of its own.
    public static readonly SpriteAnimation LambRight = new(SheepPoses, 4, 1, 0);
    public static readonly SpriteAnimation LambLeft = new(SheepPoses, 4, 1, 1);

    // The ground: a plain cell then two tufts. Plain grass, and each season's (G8: a look, never a fact): spring's
    // lusher grass, summer's straw, autumn's bracken, winter's snow (one cell).
    public static readonly SpriteAnimation GrassTiles = new(TexturedGrass, 0, 3);
    public static readonly SpriteAnimation SpringTiles = new(TexturedGrass, 1, 3);
    public static readonly SpriteAnimation SummerTiles = new(DeadGrass, 1, 3);
    public static readonly SpriteAnimation AutumnTiles = new(DeadGrass, 0, 3);
    public static readonly SpriteAnimation WinterTile = new(Winter, 0, 1, 4);

    // The working buildings (G12): the Shepherd's house is a cottage with a chimney, the Barn a thatched hut.
    public static readonly SpriteAnimation ShepherdsHouse = new(Houses, 2, 1, 0);

    // The shepherd (G15) standing: facing you at the house door, facing left beside the sheep you are looking at.
    public static readonly SpriteAnimation ShepherdWaits = new(Shepherd, (int)Facing.Down, 5);
    public static readonly SpriteAnimation ShepherdWatches = new(Shepherd, (int)Facing.Left, 5);
    public static readonly SpriteAnimation BarnHut = new(Huts, 0, 1, 1);

    // The river's two banks (grass, a rocky edge, then water) and its open water.
    public static readonly SpriteAnimation BankWest = new(CliffWater, 1, 1, 2);
    public static readonly SpriteAnimation BankEast = new(CliffWater, 1, 1, 0);
    public static readonly SpriteAnimation OpenWater = new(Shore, 0, 1, 3);

    // A workspace's hut in the cutaway, its yard's fence running from wall to wall: windowed on this computer,
    // timber on another machine (ValleyCutawayView.HutFor). The thatched one is kept in the catalogue, unused since
    // 2026-12-14 (it went by a workspace's place in the list).
    public static readonly SpriteAnimation WindowHut = new(Huts, 0, 1, 0);
    public static readonly SpriteAnimation TimberHut = new(Huts, 0, 1, 2);
    public static readonly SpriteAnimation StrawHut = new(Huts, 0, 1, 3);

    // A workspace's quest board (G16): bare, one note pinned, several.
    public static readonly SpriteAnimation BoardBare = new(QuestBoard, 0, 1, 0);
    public static readonly SpriteAnimation BoardNote = new(QuestBoard, 0, 1, 1);
    public static readonly SpriteAnimation BoardNotes = new(QuestBoard, 0, 1, 2);
    public static readonly SpriteAnimation RoundTree = new(Trees, 0, 1, 1);

    // Kenney cells, one frame each (column, row in the sheet).
    public static readonly SpriteAnimation FarmSheep = new(TinyFarm, 10, 1, 0);
    public static readonly SpriteAnimation FarmCow = new(TinyFarm, 10, 1, 1);
    public static readonly SpriteAnimation FarmChicken = new(TinyFarm, 10, 1, 2);
    public static readonly SpriteAnimation HayBale = new(TinyFarm, 8, 1, 0);
    public static readonly SpriteAnimation BarnDoor = new(TinyFarm, 10, 1, 7);
    public static readonly SpriteAnimation TownFenceAcross = new(TinyTown, 6, 1, 9);
    public static readonly SpriteAnimation TownSign = new(TinyTown, 6, 1, 11);
    public static readonly SpriteAnimation Beehive = new(TinyTown, 7, 1, 10);

    /// <summary>Every named animation, for the catalogue's tests.</summary>
    public static IReadOnlyList<SpriteAnimation> Named { get; } =
    [
        DogSits, FenceAcross, FenceDown, FencePost, GateShut, GateOpen, TroughFull, TroughDry,
        WallAcross, WallDown, WallEnd,
        GrazeRight, GrazeLeft, LieRight, LieLeft, Calling, GrassTiles, SpringTiles, SummerTiles, AutumnTiles, WinterTile, ShepherdsHouse, BarnHut, WindowHut, TimberHut, StrawHut, BankWest, BankEast, OpenWater, RoundTree,
        ShepherdWaits, ShepherdWatches, LambRight, LambLeft, BoardBare, BoardNote, BoardNotes,
        FarmSheep, FarmCow, FarmChicken, HayBale, BarnDoor, TownFenceAcross, TownSign, Beehive,
    ];
}
