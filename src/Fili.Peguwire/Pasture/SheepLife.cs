namespace Fili.Peguwire.Pasture;

/// <summary>
/// A sheep's life between facts (ADR-0024, design 23 §N): where it ambles inside its own spot while nothing is
/// asked of it. Life only: it never says anything about the agent, never leaves the spot (people learn where a
/// sheep stands), and a fact sends it home at once (<see cref="GoHome"/>), where facts are drawn. Positions are
/// the sheep sprite's corner in its spot, in art pixels. One <see cref="Step"/> per tick of the life clock.
/// </summary>
/// <remarks>Deterministic for a seed, so a sheep walks the same way on every viewer and in tests.</remarks>
public sealed class SheepLife
{
    /// <summary>A spot's size in art pixels: room for the dog on its left and the gate before its nose.</summary>
    public const int SpotWidth = 48, SpotHeight = 32;

    /// <summary>Where a sheep stands for its facts: the middle of its spot, its state's picture above it.</summary>
    public const int HomeX = 16, HomeY = 12;

    /// <summary>How far life takes it: a few steps each way, clear of the spot's edges and of its picture.</summary>
    public const int MinX = 6, MaxX = 26, MinY = 10, MaxY = 14;

    readonly Random _random;
    (int X, int Y)? _target;
    int _rest, _steps;

    public SheepLife(int seed)
    {
        _random = new Random(seed);
        _rest = _random.Next(4, 40); // sheep set off at different times, not in step
    }

    public int X { get; private set; } = HomeX;

    public int Y { get; private set; } = HomeY;

    public Facing Facing { get; private set; } = Facing.Right;

    /// <summary>On its way somewhere: drawn walking, else standing.</summary>
    public bool Walking => _target is not null;

    /// <summary>The walk's frame (0–3), one every two steps; 0 while it stands.</summary>
    public int Frame => Walking ? _steps / 2 % 4 : 0;

    /// <summary>
    /// One tick: a pixel towards where it is going, or a moment's rest, or a new place to go. When its rest is over
    /// but it may not set off (<paramref name="mayStart"/> false: enough of the flock is walking already), it rests a
    /// little longer and asks again; a walk under way always finishes.
    /// </summary>
    public void Step(bool mayStart = true)
    {
        if (_target is not { } target)
        {
            if (--_rest > 0)
                return;
            if (!mayStart)
            {
                _rest = _random.Next(4, 20);
                return;
            }
            _target = (_random.Next(MinX, MaxX + 1), _random.Next(MinY, MaxY + 1));
            _steps = 0;
            return;
        }
        // Across first, then up or down; it faces the way it walks (a place where it already stands: no step).
        var (dx, dy) = (Math.Sign(target.X - X), Math.Sign(target.Y - Y));
        if (dx != 0)
        {
            X += dx;
            Facing = dx > 0 ? Facing.Right : Facing.Left;
        }
        else if (dy != 0)
        {
            Y += dy;
            Facing = dy > 0 ? Facing.Down : Facing.Up;
        }
        _steps++;
        if ((X, Y) == target)
        {
            _target = null;
            _rest = _random.Next(15, 70);
        }
    }

    /// <summary>A fact arrived: back to the middle of its spot at once, facing right, standing; no walk to wait for.</summary>
    public void GoHome()
    {
        (X, Y, Facing, _target) = (HomeX, HomeY, Facing.Right, null);
        _rest = _random.Next(4, 40);
    }

    /// <summary>A seed for a sheep from a stable name (its sheep id, else its address): the same on every run and viewer.</summary>
    public static int SeedOf(string name)
    {
        var hash = 2166136261u; // FNV-1a
        foreach (var c in name)
            hash = (hash ^ c) * 16777619u;
        return (int)hash;
    }
}
