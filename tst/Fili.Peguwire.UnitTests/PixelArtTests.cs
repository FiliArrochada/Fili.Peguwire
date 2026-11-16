using Fili.Peguwire.Icons;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>The state pictures, their motion and the rule that keeps pixel art sharp.</summary>
public class PixelArtTests
{
    static IEnumerable<TerminalDisplayState> States() =>
        Enum.GetValues<TerminalDisplayState>().Where(s => s != TerminalDisplayState.NoStatus);

    static string Shape(PixelArt art, int frame) =>
        string.Join(";", art.Frames[frame].OrderBy(c => (c.Y, c.X)).Select(c => $"{c.X},{c.Y},{c.W},{c.H}"));

    [Fact]
    public void Every_state_but_no_status_has_a_resting_picture_of_its_own()
    {
        var arts = States().Select(ShellConverters.StatePixelArt).ToList();

        Assert.All(arts, a => Assert.NotNull(a));
        var resting = arts.Select(a => Shape(a!, a!.FrameIndexAt(0))).ToList();
        Assert.Equal(resting.Count, resting.Distinct().Count()); // shape, not colour or motion, tells them apart
        Assert.Null(ShellConverters.StatePixelArt(TerminalDisplayState.NoStatus));
    }

    [Fact]
    public void Only_working_and_needs_you_move()
    {
        var moving = States().Where(s => ShellConverters.StatePixelArt(s)!.IsMoving).ToHashSet();

        Assert.Equal([TerminalDisplayState.Working, TerminalDisplayState.NeedsYou], moving.Order());
    }

    [Fact]
    public void Working_steps_one_place_round_and_comes_back()
    {
        var art = StateArt.Working;

        Assert.Equal(8, art.Sequence.Count);
        Assert.All(Enumerable.Range(0, 8), i => Assert.Equal(3, art.Frames[i].Length));
        Assert.Equal(Shape(art, art.FrameIndexAt(0)), Shape(art, art.FrameIndexAt(8)));
        Assert.NotEqual(Shape(art, art.FrameIndexAt(0)), Shape(art, art.FrameIndexAt(1)));
    }

    [Fact]
    public void Working_at_rest_is_a_turn_never_three_dots_in_a_line()
    {
        // Three blocks in a row or column at rest read as the ⋮ "more actions" button beside them.
        var resting = StateArt.Working.Frames[StateArt.Working.FrameIndexAt(0)];

        Assert.True(resting.Select(c => c.X).Distinct().Count() > 1 && resting.Select(c => c.Y).Distinct().Count() > 1);
    }

    [Fact]
    public void Needs_you_rests_most_of_the_time_and_starts_at_rest()
    {
        var art = StateArt.NeedsYou;
        var resting = art.Sequence.Count(i => i == art.Sequence[0]);

        Assert.Equal(0, art.FrameIndexAt(0));
        Assert.True(resting >= art.Sequence.Count * 3 / 4);
        // Never more than three light-dark changes a second (WCAG 2.3.1) at the clock's pace.
        var changes = art.Sequence.Zip(art.Sequence.Skip(1)).Count(p => p.First != p.Second);
        var seconds = art.Sequence.Count * PixelMotion.Interval.TotalSeconds;
        Assert.True(changes / seconds <= 3, $"{changes} changes in {seconds:0.0} s");
    }

    [Fact]
    public void A_cell_outside_the_grid_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new PixelArt(12, [[new PixelCell(11, 0, 2, 1)]]));
        Assert.Throws<ArgumentException>(() => new PixelArt(12, [[new PixelCell(0, 0, 1, 1)]], [1]));
    }

    [Theory]
    [InlineData(12, 12, 1.0, 1)]   // a 12-pixel picture at 100 %: one screen pixel each
    [InlineData(12, 12, 1.25, 1)]  // at 125 % it stays 12 screen pixels rather than a blurred 15
    [InlineData(12, 12, 2.0, 2)]   // at 200 %, two
    [InlineData(24, 24, 1.5, 1)]
    [InlineData(4, 12, 1.0, 1)]    // never under one
    public void Each_art_pixel_is_a_whole_number_of_screen_pixels(double size, int grid, double scaling, int expected) =>
        Assert.Equal(expected, PixelIcon.PixelsPerUnit(size, grid, scaling));

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void Motion_follows_the_system_unless_set(bool? setting, bool system, bool expected) =>
        Assert.Equal(expected, new AppSettings { Motion = setting }.MotionAllowed(() => system));
}
