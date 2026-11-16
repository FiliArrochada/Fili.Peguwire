namespace Fili.Peguwire.Icons;

/// <summary>
/// A terminal's state as Peguwire's own pixel art, on a 12-pixel grid so it sits in a row of text. Each
/// state has a shape of its own, so neither colour nor motion is the only cue, and the word is always in
/// the tooltip and the accessible name. Only what is happening moves: working circles, needs-you hops
/// now and then; done, idle and ended stand still.
/// </summary>
public static class StateArt
{
    private const int Grid = 12;

    // Working: three lit blocks chasing round eight places, one place a step (a turn in about a second).
    // The first frame, the one shown when motion is off, has its head one place past the corner, so it
    // stands as a turn (an L) and never as three dots in a line: that is the "more actions" glyph.
    private static readonly (int X, int Y)[] Ring = [(1, 1), (5, 1), (9, 1), (9, 5), (9, 9), (5, 9), (1, 9), (1, 5)];

    public static PixelArt Working { get; } = new(Grid,
        [.. Enumerable.Range(1, Ring.Length).Select(head => Enumerable.Range(0, 3)
            .Select(back => Ring[(head - back + Ring.Length) % Ring.Length])
            .Select(p => new PixelCell(p.X, p.Y, 2, 2)).ToArray())]);

    // Needs you: an exclamation mark that rests, then hops twice (about every three seconds).
    private static readonly PixelCell[] Bang = [new(5, 2, 2, 7), new(5, 10, 2, 2)];

    public static PixelArt NeedsYou { get; } = new(Grid,
        [Bang, PixelArt.Shift(Bang, 0, -2)],
        [.. Enumerable.Repeat(0, 18), 1, 0, 1, 0]);

    // Done: a check mark two pixels thick.
    public static PixelArt Done { get; } = new(Grid,
        [[new(1, 5, 1, 2), new(2, 6, 1, 2), new(3, 7, 1, 2), new(4, 8, 1, 2), new(5, 7, 1, 2),
          new(6, 6, 1, 2), new(7, 5, 1, 2), new(8, 4, 1, 2), new(9, 3, 1, 2), new(10, 2, 1, 2)]]);

    // Idle: an empty square, standing; ended: the same square filled, a stop.
    public static PixelArt Idle { get; } = new(Grid,
        [[new(3, 3, 6, 1), new(3, 8, 6, 1), new(3, 4, 1, 4), new(8, 4, 1, 4)]]);

    public static PixelArt Ended { get; } = new(Grid, [[new(3, 3, 6, 6)]]);
}
