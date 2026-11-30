using System.Text.Json.Nodes;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Design 22 D21 step 3: how big a fresh session is, and when the pane header offers one.</summary>
public class FreshCueTests
{
    static JsonArray Entries(string json) => JsonNode.Parse(json)!.AsArray();

    static AgentReport Report(string json) => AgentReport.Parse(Label(json))!;

    [Fact]
    public void A_fresh_size_is_the_median_of_the_latest_five_measured_first_turns_per_agent()
    {
        var sizes = FreshSizes.Measure(Entries("""
            [{"agent":"claude","firstCtx":900000},
             {"agent":"claude","firstCtx":48000},{"agent":"claude","firstCtx":52000},{"agent":"claude"},
             {"agent":"claude","firstCtx":51000},{"agent":"claude","firstCtx":55000},{"agent":"claude","firstCtx":50000},
             {"agent":"codex","firstCtx":20000},{"agent":"codex","firstCtx":30000},
             {"agent":"gemini","firstCtx":0},{"firstCtx":40000},{"agent":"opencode","firstCtx":"big"}]
            """));

        // claude: the oldest (900k) is past the five latest, the entry without a size is left out → 48, 52, 51, 55, 50.
        Assert.Equal(51000, sizes["claude"]);
        Assert.Equal(25000, sizes["codex"]); // two: the mean of the middle two
        Assert.Equal(["claude", "codex"], sizes.Keys.Order());
    }

    [Fact]
    public void Sizes_are_kept_per_computer_and_said_when_they_change()
    {
        var fresh = new FreshSizes();
        var changes = 0;
        fresh.Changed += () => changes++;

        fresh.Set("core-a", Entries("""[{"agent":"claude","firstCtx":52000}]"""));
        fresh.Set("core-a", Entries("""[{"agent":"claude","firstCtx":52000}]""")); // the same: nothing to say
        fresh.Set("core-b", Entries("""[{"agent":"claude","firstCtx":80000}]"""));

        Assert.Equal(2, changes);
        Assert.Equal((52000L, 80000L), (fresh.Of("core-a", "claude")!.Value, fresh.Of("core-b", "claude")!.Value));
        Assert.Null(fresh.Of("core-a", "codex"));
        Assert.Null(fresh.Of(null, "claude")); // a computer not reached yet
    }

    [Theory]
    // Due from the owner's yellow band (50%) or once compacted; with a measured size, only when it saves.
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":98000,"size":200000,"pct":49}}""", 51500L, "")]
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":100000,"size":200000,"pct":50}}""", 51500L, "≈ 51.5k")]
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":60000,"size":200000,"pct":30},"compactions":1}""", 51500L, "≈ 51.5k")]
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":171000,"size":200000,"pct":85.5}}""", 180000L, "")]
    [InlineData("""{"v":1,"agent":"claude","ctx":{"used":171000,"size":200000,"pct":85.5}}""", null, "start fresh")]
    public void The_cue_comes_from_half_the_context_or_a_compaction_and_only_with_a_saving(string json, long? fresh, string cue) =>
        Assert.Equal(cue, AgentTexts.FreshCue(Report(json), fresh).Cue);

    [Fact]
    public void The_cue_explains_itself()
    {
        var measured = AgentTexts.FreshCue(Report("""{"v":1,"agent":"claude","ctx":{"used":171000,"pct":85.5}}"""), 51500);
        var unmeasured = AgentTexts.FreshCue(Report("""{"v":1,"agent":"claude","ctx":{"pct":62}}"""), null);
        var compactedOnly = AgentTexts.FreshCue(Report("""{"v":1,"agent":"gemini","compactions":2}"""), null);

        Assert.Equal("Start fresh with handoff: every request sends 171k tokens now; fresh, about 51.5k tokens.", measured.Tip);
        Assert.Equal("Start fresh with handoff: every request sends the whole conversation again (context 62%); a fresh session begins with only the handoff.", unmeasured.Tip);
        Assert.Equal("Start fresh with handoff: every request sends the whole conversation again (compacted 2 times); a fresh session begins with only the handoff.", compactedOnly.Tip);
    }

    const string Long = """{"v":1,"agent":"claude","ctx":{"used":171000,"size":200000,"pct":85.5}}""";

    [Fact]
    public void The_confirmation_names_the_saving_only_when_the_cue_offers_one()
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "done"), Long));
        Assert.Equal("", row.FreshSaving); // unmeasured: the body already says what a fresh start does

        row.SetFreshSize(51500);
        Assert.Equal("Every request now sends 171k tokens; fresh, about 51.5k.", row.FreshSaving);

        row.SetFreshSize(180000); // no saving, no cue: nothing to name
        Assert.Equal("", row.FreshSaving);

        row.SetFreshSize(51500);
        row.Update(WithReport(T(status: "working"), Long)); // mid-turn: not offered
        Assert.Equal("", row.FreshSaving);
    }

    [Theory]
    [InlineData("done", true)]
    [InlineData("idle", true)]
    [InlineData("working", false)] // a request typed now would land mid-turn
    [InlineData("blocked", false)] // the agent is asking the person
    public void A_row_offers_it_only_between_turns(string status, bool offered)
    {
        var row = new TerminalItemViewModel(WithReport(T(status: status), Long));
        row.SetFreshSize(51500);

        Assert.Equal(offered, row.HasFreshCue);
        Assert.Equal(offered ? "≈ 51.5k" : "", row.FreshCue);
    }

    [Fact]
    public void A_row_follows_its_size_and_its_agent()
    {
        var row = new TerminalItemViewModel(WithReport(T(status: "done"), Long));
        Assert.Equal("start fresh", row.FreshCue);

        row.SetFreshSize(51500);
        Assert.Equal("≈ 51.5k", row.FreshCue);

        row.Update(WithReport(T(status: "working"), Long)); // a new turn began
        Assert.False(row.HasFreshCue);
    }

    [Fact]
    public void The_list_gives_each_row_its_computers_size()
    {
        var fresh = new FreshSizes();
        var list = new TerminalListViewModel(new InlineDispatcher(), fresh) { CoreId = "core-a" };
        list.Sync(new Dictionary<string, HerdrNet.Model.Terminal>
        {
            ["t1"] = WithReport(T("t1", status: "done"), Long),
            ["t2"] = WithReport(T("t2", status: "done"), """{"v":1,"agent":"codex","ctx":{"used":171000,"pct":85.5}}"""),
        });
        Assert.Equal("start fresh", list.Find("t1")!.FreshCue);

        fresh.Set("core-b", Entries("""[{"agent":"claude","firstCtx":20000}]""")); // another computer's
        Assert.Equal("start fresh", list.Find("t1")!.FreshCue);

        fresh.Set("core-a", Entries("""[{"agent":"claude","firstCtx":51500}]"""));
        Assert.Equal("≈ 51.5k", list.Find("t1")!.FreshCue);
        Assert.Equal("start fresh", list.Find("t2")!.FreshCue); // codex: none measured
    }
}
