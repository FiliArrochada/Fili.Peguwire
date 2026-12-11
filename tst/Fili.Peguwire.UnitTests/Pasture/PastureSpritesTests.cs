using System.Buffers.Binary;
using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The Pasture's sprite catalogue against the files: every sheet is there at the size it claims, no
/// file ships uncatalogued, and every third-party one is credited.
/// </summary>
public class PastureSpritesTests
{
    static readonly string Repo = RepoRoot();
    static readonly string Assets = Path.Combine(Repo, "src", "Fili.Peguwire", "Assets", "Pasture");

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    static (int Width, int Height) PngSize(string file)
    {
        Span<byte> header = stackalloc byte[24];
        using var stream = File.OpenRead(file);
        stream.ReadExactly(header);
        Assert.True(header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }), $"{file} is not a PNG");
        return (BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }

    public static TheoryData<string> Sheets() => new(PastureSprites.All.Select(s => s.Path));

    [Theory]
    [InlineData(48)]
    [InlineData(100)]
    [InlineData(115)]
    [InlineData(200)]
    public void A_cutaway_yards_top_rail_runs_from_each_corner_to_the_huts_walls(int width)
    {
        const int cell = PaddockField.Fence;
        var hut = ValleyCutawayView.HutYard.HutAt(width);
        var rail = ValleyCutawayView.HutYard.TopRail(width).ToList();

        Assert.InRange(hut + cell, cell, width - cell);
        Assert.DoesNotContain(rail, x => x < hut + cell && x + cell > hut);
        Assert.Equal(hut, rail.Where(x => x < hut).Max() + cell);
        Assert.Equal(hut + cell, rail.Where(x => x > hut).Min());
        Assert.Equal(0, rail.Min());
        Assert.Equal(width - cell, rail.Max());
    }

    [Theory]
    [MemberData(nameof(Sheets))]
    public void Each_sheet_is_there_at_the_size_it_claims(string path)
    {
        var sheet = PastureSprites.All.Single(s => s.Path == path);
        var file = Path.Combine(Assets, path);
        Assert.True(File.Exists(file), $"{path} is missing");
        Assert.Equal((sheet.Width, sheet.Height), PngSize(file));
    }

    [Fact]
    public void No_file_ships_uncatalogued()
    {
        var catalogued = PastureSprites.Files.ToHashSet();
        var onDisk = Directory.EnumerateFiles(Assets, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Assets, f).Replace('\\', '/'));
        Assert.Empty(onDisk.Where(f => !catalogued.Contains(f)));
    }

    [Fact]
    public void Every_third_party_file_is_credited()
    {
        var credits = File.ReadAllText(Path.Combine(Repo, "ASSET_CREDITS.md"));
        var thirdParty = PastureSprites.All.Where(s => s.Source != SpriteSource.Peguwire).Select(s => s.Path)
            .Append(PastureSprites.Font);
        var uncredited = thirdParty.Where(p => !credits.Contains($"`{p}`", StringComparison.Ordinal));
        Assert.Empty(uncredited);
    }

    [Fact]
    public void Every_animation_stays_inside_its_sheet()
    {
        var walkers = new[] { PastureSprites.Sheep, PastureSprites.Ram, PastureSprites.Sheepdog };
        var all = PastureSprites.Named.Concat(walkers.SelectMany(w => Enum.GetValues<Facing>().Select(f => PastureSprites.Walk(w, f))));
        foreach (var animation in all)
            for (var frame = 0; frame < animation.Frames; frame++)
            {
                var cell = animation.Frame(frame);
                Assert.True(cell.Right <= animation.Sheet.Width && cell.Bottom <= animation.Sheet.Height,
                    $"{animation.Sheet.Path} row {animation.Row} frame {frame} is outside the sheet");
            }
    }

    [Fact]
    public void A_frame_wraps_round_its_animation()
    {
        var walk = PastureSprites.Walk(PastureSprites.Sheep, Facing.Right);
        Assert.Equal(walk.Frame(0), walk.Frame(4));
        Assert.Equal(new Avalonia.PixelRect(16, 32, 16, 16), walk.Frame(5));
    }
}
