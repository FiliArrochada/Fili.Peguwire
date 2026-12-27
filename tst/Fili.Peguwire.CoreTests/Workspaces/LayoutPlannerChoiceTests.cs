using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests;

/// <summary>Which workspace and which pane a terminal opened from the sidebar goes to, where the choice is close.</summary>
public class LayoutPlannerChoiceTests
{
    static string Id(string prefix) => prefix + "x";

    static WorkspaceDocument Columns(string workspace, string tab, params (int Pane, string Address)[] panes)
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace(workspace, workspace, tab).WithTab(workspace, tab, t => t.WithPreset(LayoutPresets.Columns));
        foreach (var (pane, address) in panes)
            doc = doc.WithTab(workspace, tab, t => t.WithPane(pane, address));
        return doc;
    }

    static WorkspaceTab Tab(WorkspaceDocument doc, string workspace) => doc.Find(workspace)!.Tabs[0];

    [Fact]
    public void A_new_workspace_and_its_layout_take_the_ids_given()
    {
        var p = LayoutPlanner.Place(WorkspaceDocument.Empty, "t1", null, null, 0, Id);

        Assert.Equal(("w-x", "t-x"), (p.Workspace, p.Tab));
    }

    [Fact]
    public void A_workspace_without_a_layout_gets_one_with_the_id_given()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-a", "api", "t-1").WithWorkspace("w-a", w => w.RemoveTab("t-1"));

        var p = LayoutPlanner.Place(doc, "t1", null, "w-a", 0, Id);

        Assert.Equal(("w-a", "t-x"), (p.Workspace, p.Tab));
        Assert.Equal("t-x", Assert.Single(p.Change!(doc).Find("w-a")!.Tabs).Id);
    }

    [Fact]
    public void Shown_in_two_workspaces_it_goes_to_its_own_even_when_another_comes_first()
    {
        var doc = WorkspaceDocument.Empty
            .AddWorkspace("w-x", "x", "t-x").WithTab("w-x", "t-x", t => t.WithPane(0, "t1"))
            .AddWorkspace("w-m", "m", "t-m").WithTab("w-m", "t-m", t => t.WithPane(0, "t1"));

        Assert.Equal("w-m", LayoutPlanner.Place(doc, "t1", "w-m", null, 0).Workspace);
        Assert.Equal("w-x", LayoutPlanner.Place(doc, "t1", null, null, 0).Workspace); // no workspace of its own: the first
    }

    [Fact]
    public void Not_shown_and_of_no_workspace_it_opens_in_the_current_one_not_the_first()
    {
        var doc = Columns("w-a", "t-a").AddWorkspace("w-b", "b", "t-b");

        var p = LayoutPlanner.Place(doc, "t9", null, "w-b", 0);

        Assert.Equal(("w-b", "t-b"), (p.Workspace, p.Tab));
    }

    [Fact]
    public void An_empty_focused_pane_takes_it_before_an_earlier_empty_one()
    {
        var doc = Columns("w", "t");

        var p = LayoutPlanner.Place(doc, "t9", null, "w", 1);

        Assert.Equal(1, p.Pane);
        Assert.Equal([null, "t9"], Tab(p.Change!(doc), "w").Panes);
    }

    [Fact]
    public void With_the_focused_pane_full_an_earlier_empty_one_takes_it()
    {
        var doc = Columns("w", "t", (1, "b"));

        var p = LayoutPlanner.Place(doc, "t9", null, "w", 1);

        Assert.Equal(0, p.Pane);
        Assert.Equal(["t9", "b"], Tab(p.Change!(doc), "w").Panes);
    }

    [Fact]
    public void A_full_split_whose_focused_pane_holds_tabs_gets_a_new_pane_not_one_more_tab()
    {
        var doc = Columns("w", "t", (0, "a"), (1, "b")).WithTab("w", "t", x => x.AddToPane(0, "c"));
        Assert.Equal(2, Tab(doc, "w").StackAt(0).Count);

        var p = LayoutPlanner.Place(doc, "t9", null, "w", 0);

        var tab = Tab(p.Change!(doc), "w");
        Assert.Equal(3, tab.PaneCount);
        Assert.Equal("t9", tab.Panes[p.Pane]);
        Assert.Equal(2, tab.StackAt(0).Count); // the stack is as it was
    }

    [Fact]
    public void A_lone_full_pane_with_one_terminal_shows_the_new_one_instead()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", x => x.WithPane(0, "a"));

        var p = LayoutPlanner.Place(doc, "t9", null, "w", 0);

        var tab = Tab(p.Change!(doc), "w");
        Assert.Equal(["t9"], tab.Panes);
        Assert.True(tab.StackAt(0).Count <= 1);
    }

    [Fact]
    public void A_pane_past_the_stored_list_holds_nothing()
    {
        var tab = WorkspaceTab.Create("t").WithPane(0, "a");

        Assert.Null(LayoutPlanner.PaneAt(tab, tab.Panes.Count));
        Assert.Equal("a", LayoutPlanner.PaneAt(tab, 0));
    }
}
