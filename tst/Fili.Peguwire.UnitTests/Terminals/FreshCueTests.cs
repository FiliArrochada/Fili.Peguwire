using System.Text.Json.Nodes;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Design 22 D21 step 3: how big a fresh session is, and when the pane header offers one.</summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the GUI (its drawn cue), which the core tests do not reference.
public class FreshCueTests
{
    static JsonArray Entries(string json) => JsonNode.Parse(json)!.AsArray();

    static AgentReport Report(string json) => AgentReport.Parse(Label(json))!;

    static string WithCache(string cache) =>
        """{"v":1,"agent":"claude","ctx":{"used":60000,"size":200000,"pct":30,"cacheRead":57000},"compactions":1,"cache":""" + cache + "}";

    const string Long = """{"v":1,"agent":"claude","ctx":{"used":171000,"size":200000,"pct":85.5}}""";

    [Theory]
    // The line's head as a share of the way round: two laps of 1.5 s, then nothing.
    [InlineData(0, 0.0)]
    [InlineData(750, 0.5)]
    [InlineData(1500, 0.0)]     // the second lap begins
    [InlineData(2625, 0.75)]
    [InlineData(3000, null)]    // both laps run
    [InlineData(-100, null)]    // a clock behind the stamp: nothing
    public void The_line_runs_two_laps_then_stops(int elapsedMs, double? head) =>
        Assert.Equal(head, Fili.Peguwire.Icons.TraceOutline.Head(TimeSpan.FromMilliseconds(elapsedMs)));

    [Fact]
    public void The_outline_goes_once_round_the_rounded_edge_inside_its_box()
    {
        var box = new Avalonia.Rect(0.75, 0.75, 60, 22);
        var points = Fili.Peguwire.Icons.TraceOutline.Outline(box, 4);

        Assert.All(points, p => Assert.True(box.Inflate(0.001).Contains(p), $"{p} outside"));
        Assert.Equal(new Avalonia.Point(4.75, 0.75), points[0]);              // the top edge's start, after the corner
        Assert.Contains(points, p => Math.Abs(p.X - box.Right) < 0.001);      // reaches the right edge
        Assert.Contains(points, p => Math.Abs(p.Y - box.Bottom) < 0.001);     // and the bottom
        // Evenly spaced, so the line keeps its length all the way round: no gap more than about 2 px.
        Assert.All(points.Zip(points.Skip(1).Append(points[0])), q => Assert.InRange(Avalonia.Point.Distance(q.First, q.Second), 0.5, 2.5));
    }

}
