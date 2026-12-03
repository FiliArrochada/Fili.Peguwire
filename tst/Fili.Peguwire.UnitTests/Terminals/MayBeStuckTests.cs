using Fili.Peguwire.Terminals;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>An agent whose same tool call keeps failing this turn (design 27, D28).</summary>
public class MayBeStuckTests
{
    static TerminalItemViewModel Row(int? sameFails, string status = "working")
    {
        var row = new TerminalItemViewModel(T("t1", status: status) with { Name = "api" });
        row.Update(WithReport(row.Terminal, $$"""{"v":1,"agent":"claude"{{(sameFails is { } n ? $",\"sameFails\":{n}" : "")}}}"""));
        return row;
    }

    [Fact]
    public void Three_failures_of_one_call_while_working_mark_the_row_in_words()
    {
        var row = Row(4);

        Assert.True(row.MayBeStuck);
        Assert.Equal("May be stuck: the same tool call failed 4 times this turn.", row.StuckText);
        Assert.Contains(row.StuckText, row.RowTip);
        Assert.Contains(row.StuckText, row.AccessibleName);
        Assert.True(Row(AgentReport.StuckAfter).MayBeStuck); // three is enough
    }

    [Theory]
    [InlineData(null, "working")]
    [InlineData(2, "working")] // twice may be a retry
    [InlineData(5, "idle")] // the turn is over: the next prompt clears the count
    [InlineData(5, "done")]
    [InlineData(5, "blocked")] // waiting on the person, not looping
    public void Fewer_failures_or_an_agent_not_working_is_not_marked(int? sameFails, string status)
    {
        var row = Row(sameFails, status);

        Assert.False(row.MayBeStuck);
        Assert.Equal("", row.StuckText);
        Assert.DoesNotContain("stuck", row.RowTip);
    }

    [Theory]
    [InlineData("""{"v":1,"agent":"claude","sameFails":-3}""", 0)]
    [InlineData("""{"v":1,"agent":"claude","sameFails":"many"}""", 0)]
    [InlineData("""{"v":1,"agent":"claude","sameFails":3}""", 3)]
    public void A_count_that_is_not_one_is_not_read(string json, int expected) =>
        Assert.Equal(expected, AgentReport.Parse(Label(json))!.SameFails);

    [Fact]
    public void Looking_stuck_is_said_when_seen_starting_once_and_again_only_after_it_stopped()
    {
        var watch = new StuckWatch();

        Assert.Empty(watch.Started([("pc/t1", "api")])); // so when first looked at: not news
        Assert.Empty(watch.Started([]));
        Assert.Equal([("pc/t1", "api")], watch.Started([("pc/t1", "api")]));
        Assert.Empty(watch.Started([("pc/t1", "api")])); // still so: said once
        Assert.Equal([("pc/t2", "docs")], watch.Started([("pc/t1", "api"), ("pc/t2", "docs")]));
    }
}
