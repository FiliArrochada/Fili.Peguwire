using Fili.Peguwire.Pasture;
using PenSheep = Fili.Peguwire.Pasture.ValleyCutawayView.PenSheep;

namespace Fili.Peguwire.UnitTests;

/// <summary>A sheep in the cutaway's yard: what it does for each state, and how a waiting one paces its two tiles.</summary>
public class PenSheepTests
{
    [Theory]
    [InlineData("Working", "Graze")]
    [InlineData("Question", "Pace")]
    [InlineData("Permission", "Pace")]
    [InlineData("Blocked", "Pace")]
    [InlineData("Idle", "Still")]
    [InlineData("Done", "Hop")]
    [InlineData("Error", "Still")]
    [InlineData("Ended", "Still")]
    public void Working_grazes_waiting_paces_done_hops_and_the_rest_stand(string activity, string pose) =>
        Assert.Equal(Enum.Parse<PenSheep.Poses>(pose), PenSheep.Of(Enum.Parse<ValleyActivity>(activity), live: true));

    [Fact]
    public void On_a_farm_out_of_reach_every_sheep_stands_still()
    {
        Assert.Equal(PenSheep.Poses.Still, PenSheep.Of(ValleyActivity.Working, live: false));
        Assert.Equal(PenSheep.Poses.Still, PenSheep.Of(ValleyActivity.Question, live: false));
        Assert.Equal(PenSheep.Poses.Still, PenSheep.Of(ValleyActivity.Done, live: false));
    }

    [Fact]
    public void A_done_sheep_hops_three_times_at_once_then_stands_about_five_seconds_and_again()
    {
        var lifts = Enumerable.Range(0, 400).Select(t => PenSheep.HopAt(t)).ToArray();
        Assert.Equal(0, lifts[0]);                                                // it starts from the ground
        Assert.True(lifts[1] < 0, "the first hop starts at once");
        Assert.All(lifts, l => Assert.InRange(l, -PenSheep.HopHeight, 0));       // never off its own tile
        // Each burst: the hops (a take-off from the ground), and the still steps after it until the next take-off.
        var takeOffs = Enumerable.Range(1, lifts.Length - 1).Where(t => lifts[t - 1] == 0 && lifts[t] < 0).ToArray();
        var bursts = new List<int>();
        for (var i = 0; i < takeOffs.Length; i++)
            if (i == 0 || takeOffs[i] - takeOffs[i - 1] > 10)
                bursts.Add(takeOffs[i]);
        Assert.True(bursts.Count >= 3, "it keeps hopping");
        for (var b = 0; b + 1 < bursts.Count; b++)
        {
            Assert.Equal(3, takeOffs.Count(t => t >= bursts[b] && t < bursts[b + 1]));    // three hops a burst
            var lastLanding = Enumerable.Range(bursts[b], bursts[b + 1] - bursts[b]).Last(t => lifts[t] < 0) + 1;
            var rest = TimeSpan.FromMilliseconds(140 * (bursts[b + 1] - lastLanding));
            Assert.InRange(rest.TotalSeconds, 4.8, 5.2);                                  // then about five seconds still
        }
    }

    [Fact]
    public void A_pacing_sheep_takes_two_steps_each_way_on_its_own_tile_facing_the_way_it_walks()
    {
        Assert.Equal((0, true), PenSheep.PaceAt(0));                            // resting in the middle while motion is off
        // Where it stands each time it moves, over a few rounds.
        var moves = Enumerable.Range(0, 64).Select(t => PenSheep.PaceAt(t))
            .Aggregate(new List<(int X, bool Right)>(), (seen, s) => { if (seen.Count == 0 || seen[^1].X != s.X) seen.Add(s); return seen; });
        Assert.True(moves.Count > 8, "it keeps pacing");
        Assert.All(moves, s => Assert.InRange(s.X, -2, 2));                     // the art's empty edge: never off its tile
        var (run, longest) = (1, 1);
        for (var i = 1; i < moves.Count; i++)
        {
            Assert.Equal(2, Math.Abs(moves[i].X - moves[i - 1].X));             // one step at a time, never a jump
            var right = moves[i].X > moves[i - 1].X;
            Assert.Equal(right, moves[i].Right);                                 // facing the way it walks
            run = i > 1 && right == moves[i - 1].X > moves[i - 2].X ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }
        Assert.Equal(2, longest);                                                // two steps one way, then back
    }
}
