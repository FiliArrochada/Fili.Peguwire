using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>A fleece grown from the sheet's own pixels: fuller, never over the face or the legs, always outlined.</summary>
public class PastureWoolTests
{
    // A sheep in Mini World's colours, facing right: o outline, w white wool, c cream, g grey wool, t tan face, e eye,
    // p pink nose. Its legs are the outline under its belly.
    static readonly string[] Sheep =
    [
        "................",
        "................",
        "................",
        "................",
        ".........oo.....",
        ".....oooottoo...",
        "...oowwwwtttto..",
        "..owwwwwwttteto.",
        "..owcwwwwwtttpo.",
        "...owgggwwooo...",
        "...oooooooo.....",
        "....o..o........",
        "................",
        "................",
        "................",
        "................",
    ];

    static readonly Dictionary<char, (byte R, byte G, byte B)> Ink = new()
    {
        ['o'] = (15, 15, 15), ['w'] = (255, 255, 255), ['c'] = (255, 255, 239), ['g'] = (212, 212, 212),
        ['t'] = (235, 204, 162), ['e'] = (14, 19, 0), ['p'] = (255, 165, 169),
    };

    static byte[] Draw()
    {
        var rgba = new byte[16 * 16 * 4];
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
                if (Ink.TryGetValue(Sheep[y][x], out var c))
                    (rgba[(y * 16 + x) * 4], rgba[(y * 16 + x) * 4 + 1], rgba[(y * 16 + x) * 4 + 2], rgba[(y * 16 + x) * 4 + 3]) = (c.R, c.G, c.B, 255);
        return rgba;
    }

    static bool Opaque(byte[] rgba, int x, int y) => x is >= 0 and < 16 && y is >= 0 and < 16 && rgba[(y * 16 + x) * 4 + 3] == 255;

    static (byte, byte, byte, byte) At(byte[] rgba, int x, int y)
    {
        var i = (y * 16 + x) * 4;
        return (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]);
    }

    static int Count(byte[] rgba) => Enumerable.Range(0, 256).Count(i => rgba[i * 4 + 3] == 255);

    [Fact]
    public void Each_look_is_fuller_than_the_last_and_the_first_is_the_sheet_as_drawn()
    {
        var drawn = Draw();
        var (asDrawn, fuller, fullest) = (Draw(), Draw(), Draw());

        PastureWool.Grow(asDrawn, 16, 0);
        PastureWool.Grow(fuller, 16, 1);
        PastureWool.Grow(fullest, 16, 2);

        Assert.Equal(drawn, asDrawn);
        Assert.True(Count(fuller) > Count(drawn), $"{Count(fuller)} against {Count(drawn)}");
        Assert.True(Count(fullest) > Count(fuller), $"{Count(fullest)} against {Count(fuller)}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_face_the_legs_and_the_outline_round_the_face_stay_as_drawn(int stage)
    {
        var drawn = Draw();
        var grown = Draw();

        PastureWool.Grow(grown, 16, stage);

        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
            {
                var face = Sheep[y][x] is 't' or 'e' or 'p';
                var byFace = Sheep[y][x] == 'o' && new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) }
                    .Any(p => p.Item1 is >= 0 and < 16 && p.Item2 is >= 0 and < 16 && Sheep[p.Item2][p.Item1] is 't' or 'e' or 'p');
                if (face || byFace || y >= 10) // the legs, under the wool's lowest row (9)
                    Assert.True(At(drawn, x, y) == At(grown, x, y), $"look {stage} changed ({x}, {y})");
                else if (y == 9 && At(drawn, x, y) != At(grown, x, y)) // the lowest row only closes the outline, it grows no wool
                    Assert.Equal(((byte)15, (byte)15, (byte)15, (byte)255), At(grown, x, y));
            }
    }

    [Fact]
    public void Curls_take_some_of_the_wools_whites_to_its_own_grey_and_touch_nothing_else()
    {
        var drawn = Draw();
        var curly = Draw();

        PastureWool.Curl(curly, 16);

        var curled = 0;
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
            {
                if (At(drawn, x, y) == At(curly, x, y))
                    continue;
                Assert.True(Sheep[y][x] is 'w' or 'c', $"({x}, {y}) is not white wool");
                Assert.Equal(((byte)212, (byte)212, (byte)212, (byte)255), At(curly, x, y));
                curled++;
            }
        Assert.InRange(curled, 3, 12); // some curls, never the whole fleece
    }

    [Fact]
    public void A_black_face_and_a_fleece_combine_once_and_the_face_dye_spares_wool_eyes_and_nose()
    {
        var brown = PastureDyes.FleeceOf("brown");

        var both = PastureDyes.Both(brown, PastureDyes.BlackFace);

        Assert.Same(both, PastureDyes.Both(brown, PastureDyes.BlackFace)); // one sheet made for the pair, not one a frame
        Assert.Equal(brown!.Swaps.Count + PastureDyes.BlackFace.Swaps.Count, both!.Swaps.Count);
        Assert.Same(brown, PastureDyes.Both(brown, null));
        Avalonia.Media.Color[] spared = [Avalonia.Media.Color.FromRgb(15, 15, 15), Avalonia.Media.Color.FromRgb(14, 19, 0), Avalonia.Media.Color.FromRgb(255, 165, 169), Avalonia.Media.Color.FromRgb(255, 255, 255)];
        Assert.DoesNotContain(PastureDyes.BlackFace.Swaps.Keys, spared.Contains);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Grown_wool_is_always_closed_by_the_outline(int stage)
    {
        var grown = Draw();

        PastureWool.Grow(grown, 16, stage);

        // No wool pixel touches the air: the outline goes all the way round.
        (byte, byte, byte)[] wool = [(255, 255, 255), (255, 255, 239), (212, 212, 212)];
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
            {
                var (r, g, b, a) = At(grown, x, y);
                if (a == 255 && wool.Contains((r, g, b)))
                    Assert.All(new[] { (x + 1, y), (x - 1, y), (x, y - 1), (x, y + 1) }, p => Assert.True(Opaque(grown, p.Item1, p.Item2), $"look {stage}: ({x}, {y}) is open to the air"));
            }
    }
}
