using Fili.Peguwire.Icons;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's sheep: a pose per state, moving only with their state picture.</summary>
public class PastureArtTests
{
    static readonly TerminalDisplayState[] States = Enum.GetValues<TerminalDisplayState>();

    static string Shape(PixelSprite sprite, int frame) =>
        string.Join(";", sprite.Silhouette(frame).OrderBy(p => (p.Y, p.X)).Select(p => $"{p.X},{p.Y}"));

    static IEnumerable<int> Frames(PixelSprite sprite) => sprite.Sequence.Distinct();

    [Fact]
    public void Working_needs_you_done_ended_and_the_rest_each_have_a_shape_of_their_own()
    {
        TerminalDisplayState[] distinct =
            [TerminalDisplayState.Working, TerminalDisplayState.NeedsYou, TerminalDisplayState.Done, TerminalDisplayState.Ended, TerminalDisplayState.Idle];

        var resting = distinct.Select(s => PastureArt.Sheep(s)).Select(s => Shape(s, s.FrameIndexAt(0))).ToList();

        Assert.Equal(resting.Count, resting.Distinct().Count()); // shape, not colour or motion
    }

    [Fact]
    public void A_sheep_that_reported_nothing_stands_as_a_calm_one_does_never_lying_down()
    {
        // "No status" is never drawn as idle or asleep: the picture above, or none, tells them apart.
        Assert.Same(PastureArt.Standing, PastureArt.Sheep(TerminalDisplayState.NoStatus));
        Assert.Same(PastureArt.Standing, PastureArt.Sheep(TerminalDisplayState.Idle));
        Assert.NotSame(PastureArt.LyingDown, PastureArt.Sheep(TerminalDisplayState.NoStatus));
    }

    [Fact]
    public void Only_grazing_and_calling_move()
    {
        var moving = States.Where(s => PastureArt.Sheep(s).IsMoving).ToHashSet();

        Assert.Equal([TerminalDisplayState.Working, TerminalDisplayState.NeedsYou], moving.Order());
    }

    [Theory]
    [InlineData(TerminalDisplayState.Working)]
    [InlineData(TerminalDisplayState.NeedsYou)]
    public void A_sheep_changes_only_when_its_state_picture_does(TerminalDisplayState state)
    {
        // One beat for both: a moving sheep never adds changes of its own to its picture's.
        var sheep = PastureArt.Sheep(state);
        var picture = ShellConverters.StatePixelArt(state)!;
        var span = sheep.Sequence.Count * picture.Sequence.Count;

        for (var step = 1; step <= span; step++)
            if (sheep.FrameIndexAt(step) != sheep.FrameIndexAt(step - 1))
                Assert.NotEqual(picture.FrameIndexAt(step - 1), picture.FrameIndexAt(step));
    }

    [Fact]
    public void Every_sheep_rests_on_its_first_frame_and_stays_under_the_flash_limit()
    {
        foreach (var sheep in States.Select(PastureArt.Sheep))
        {
            Assert.Equal(0, sheep.FrameIndexAt(0));
            var changes = sheep.Sequence.Zip(sheep.Sequence.Skip(1).Append(sheep.Sequence[0])).Count(p => p.First != p.Second)
                / (sheep.Sequence.Count * PixelMotion.Interval.TotalSeconds);
            Assert.True(changes <= 3, $"{changes:0.0} changes a second");
        }
    }

    [Fact]
    public void The_calling_sheep_holds_its_head_above_every_other()
    {
        static int Top(PixelSprite s) => Frames(s).Min(f => s.Silhouette(f).Min(p => p.Y));

        var calling = Top(PastureArt.Calling);
        Assert.All(new[] { PastureArt.Standing, PastureArt.Grazing, PastureArt.LyingDown, PastureArt.Gone },
            other => Assert.True(calling < Top(other)));
    }

    [Fact]
    public void Every_sheep_wears_its_workspace_mark_and_a_gone_one_leaves_only_ground()
    {
        foreach (var sheep in new[] { PastureArt.Standing, PastureArt.Grazing, PastureArt.Calling, PastureArt.LyingDown })
            Assert.All(Frames(sheep), f => Assert.NotEmpty(sheep.Layers.Single(l => l.Ink == SpriteInk.Mark).Art.Frames[f]));

        Assert.Equal([SpriteInk.Ground], PastureArt.Gone.Layers.Select(l => l.Ink));
    }

    [Fact]
    public void A_sprite_of_the_wrong_size_or_with_an_unknown_ink_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new PixelSprite(2, [["..", "..."]]));
        Assert.Throws<ArgumentException>(() => new PixelSprite(2, [["..", ".x"]]));
        Assert.Throws<ArgumentException>(() => new PixelSprite(2, []));
    }

    [Fact]
    public void Runs_of_one_ink_become_one_cell_each()
    {
        var sprite = new PixelSprite(4, [["##ww", "....", "m..m", "gggg"]]);

        Assert.Equal([new PixelCell(0, 0, 2, 1)], sprite.Layers.Single(l => l.Ink == SpriteInk.Outline).Art.Frames[0]);
        Assert.Equal([new PixelCell(2, 0, 2, 1)], sprite.Layers.Single(l => l.Ink == SpriteInk.Fleece).Art.Frames[0]);
        Assert.Equal(2, sprite.Layers.Single(l => l.Ink == SpriteInk.Mark).Art.Frames[0].Length);
        Assert.Equal([new PixelCell(0, 3, 4, 1)], sprite.Layers.Single(l => l.Ink == SpriteInk.Ground).Art.Frames[0]);
    }

    [Fact]
    public void Composed_parts_lie_over_earlier_ones_and_dots_let_them_show()
    {
        var frame = PixelSprite.Compose(3, (0, ["www", "www"]), (1, [".#.", "m.."]));

        Assert.Equal(["www", "w#w", "m.."], frame);
    }
}
