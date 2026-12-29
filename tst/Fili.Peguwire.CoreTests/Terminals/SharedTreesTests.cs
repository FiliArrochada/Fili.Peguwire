using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Live agents whose edits land in one working tree (design 26, D27).</summary>
public class SharedTreesTests
{
    const string Repo = "aaaa000011112222", Other = "bbbb000011112222";

    static Dictionary<string, Terminal> Of(params Terminal[] terminals) => terminals.ToDictionary(t => t.Address);

    /// <summary>An agent's terminal: its name, state and where its reporter says it works.</summary>
    static Terminal Agent(string address, string name, string agent = "claude", string? tree = Repo, string? project = null, string status = "idle") =>
        WithReport(T(address, status: status) with { Name = name },
            $$"""{"v":1,"agent":"{{agent}}"{{(tree is null ? "" : $",\"tree\":\"{tree}\"")}}{{(project is null ? "" : $",\"project\":\"{project}\"")}}}""");

    [Fact]
    public void Two_live_agents_in_one_working_tree_each_name_the_other_and_one_elsewhere_names_nobody()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(Agent("t1", "api"), Agent("t2", "api 2", "codex"), Agent("t3", "docs", tree: Other)));

        var api = list.Find("t1")!;
        Assert.True(api.SharesTree);
        Assert.False(api.SharesTreeWorking); // neither is working: the quiet mark
        Assert.Equal("Shares its working tree with api 2 (codex): their edits can overwrite each other.", api.SharedTreeText);
        Assert.DoesNotContain(api.SharedTreeText, api.RowTip); // the folder mark's own tooltip says it
        Assert.DoesNotContain("working tree", api.RowTip);
        Assert.Contains(api.SharedTreeText, api.AccessibleName);
        Assert.Contains("api (claude)", list.Find("t2")!.SharedTreeText);
        Assert.False(list.Find("t3")!.SharesTree);
        Assert.Equal("", list.Find("t3")!.SharedTreeText);
    }

    [Fact]
    public void Only_while_both_work_at_once_is_it_the_louder_mark()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(Agent("t1", "api", status: "working"), Agent("t2", "api 2", status: "idle")));
        Assert.False(list.Find("t1")!.SharesTreeWorking);

        list.Sync(Of(Agent("t1", "api", status: "working"), Agent("t2", "api 2", status: "working")));
        Assert.True(list.Find("t1")!.SharesTreeWorking);
        Assert.StartsWith("Working at the same time as api 2", list.Find("t1")!.SharedTreeText);
    }

    [Fact]
    public void Working_at_the_same_time_names_only_those_working_and_a_quiet_sharer_names_them_all()
    {
        // Seen live (2026-12-29): two agents done in the tree were named as "working at the same time" too.
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(Agent("t1", "api", status: "working"), Agent("t2", "api 2", status: "working"), Agent("t3", "done one", status: "done")));

        Assert.Equal("Working at the same time as api 2 (claude), in the same working tree: their edits can overwrite each other.",
            list.Find("t1")!.SharedTreeText);
        Assert.Equal("Shares its working tree with api (claude), api 2 (claude): their edits can overwrite each other.",
            list.Find("t3")!.SharedTreeText);
    }

    [Fact]
    public void An_older_reporter_is_matched_by_its_folder_which_a_tree_s_root_shares()
    {
        // Both are the same HMAC of a folder: an old reporter at the repo's root and a new one in it agree.
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(Agent("t1", "old", tree: null, project: Repo), Agent("t2", "new", tree: Repo, project: Other)));

        Assert.True(list.Find("t1")!.SharesTree);
        Assert.True(list.Find("t2")!.SharesTree);
    }

    [Fact]
    public void An_ended_terminal_or_one_that_said_no_place_shares_nothing_and_a_mark_goes_when_its_pair_does()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(Agent("t1", "api"), Agent("t2", "gone") with { State = TerminalStates.Finished }, Agent("t3", "bare", tree: null)));
        Assert.False(list.Find("t1")!.SharesTree);

        list.Sync(Of(Agent("t1", "api"), Agent("t4", "api 2")));
        Assert.True(list.Find("t1")!.SharesTree);
        list.Sync(Of(Agent("t1", "api")));
        Assert.False(list.Find("t1")!.SharesTree);
        Assert.DoesNotContain("working tree", list.Find("t1")!.RowTip);
    }

    [Fact]
    public void A_report_whose_place_is_not_an_id_is_not_compared()
    {
        Assert.Null(AgentReport.Parse(Label("""{"v":1,"agent":"claude","tree":"C:\\src\\app"}"""))!.Workplace);
        Assert.Equal(Repo, AgentReport.Parse(Label($$"""{"v":1,"agent":"claude","tree":"not-an-id","project":"{{Repo}}"}"""))!.Workplace);
    }

    static SharedTrees.Member M(string key, string computer = "pc", string where = Repo, bool working = true) =>
        new(key, key, "claude", computer, where, working);

    [Fact]
    public void Other_computers_never_share_a_tree_whatever_their_ids()
    {
        var shares = SharedTrees.Of([M("a", "pc"), M("b", "vm")]);

        Assert.Empty(shares);
    }

    [Fact]
    public void Working_at_once_is_said_when_seen_starting_once_and_again_only_after_it_stopped()
    {
        var watch = new SharedTreeWatch();

        Assert.Empty(watch.Started([M("a"), M("b")])); // so when first looked at: not news
        Assert.Empty(watch.Started([M("a"), M("b", working: false)]));
        var started = Assert.Single(watch.Started([M("a"), M("b")]));
        Assert.Equal(["a", "b"], started.Select(m => m.Title));
        Assert.Empty(watch.Started([M("a"), M("b")])); // still so: said once
        Assert.Empty(watch.Started([M("a"), M("c", where: Other)])); // apart: nothing to say
    }
}
