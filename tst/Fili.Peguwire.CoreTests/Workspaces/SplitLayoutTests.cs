using System.Text.Json;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests;

public class SplitLayoutTests
{
    static WorkspaceTab Tab(string preset = LayoutPresets.Single, params string?[] panes) =>
        new() { Id = "t", Preset = preset, Panes = panes.Length == 0 ? [null] : panes };

    [Fact]
    public void Presets_are_trees_with_the_same_panes_in_the_same_places()
    {
        var rects = SplitGeometry.Rects(LayoutPresets.Tree(LayoutPresets.Grid));
        Assert.Equal(new UnitRect(0, 0, 0.5, 0.5), rects[0]);
        Assert.Equal(new UnitRect(0.5, 0, 0.5, 0.5), rects[1]);
        Assert.Equal(new UnitRect(0, 0.5, 0.5, 0.5), rects[2]);
        Assert.Equal(new UnitRect(0.5, 0.5, 0.5, 0.5), rects[3]);
        Assert.Equal(1, Tab("something-newer").PaneCount); // an unknown preset is one pane
    }

    [Fact]
    public void Splitting_adds_a_pane_on_the_side_and_shares_the_area()
    {
        var (tab, added) = Tab(LayoutPresets.Single, "t1").SplitPane(0, SplitSide.Right, "t2")!.Value;
        Assert.Equal(1, added);
        Assert.Equal(LayoutPresets.Split, tab.Preset);
        Assert.Equal(["t1", "t2"], tab.Panes);
        Assert.Equal(new UnitRect(0.5, 0, 0.5, 1), SplitGeometry.Rects(tab.Tree)[1]);

        var (above, top) = tab.SplitPane(1, SplitSide.Top, null)!.Value; // new pane above t2, on the right half
        Assert.Equal(2, top);
        var rects = SplitGeometry.Rects(above.Tree);
        Assert.Equal(new UnitRect(0.5, 0, 0.5, 0.5), rects[2]);
        Assert.Equal(new UnitRect(0.5, 0.5, 0.5, 0.5), rects[1]);
    }

    [Fact]
    public void A_tab_holds_at_most_the_maximum()
    {
        var tab = Tab();
        for (var i = 1; i < LayoutPresets.MaxPanes; i++)
            tab = tab.SplitPane(i - 1, SplitSide.Right, $"t{i}")!.Value.Tab;
        Assert.Equal(LayoutPresets.MaxPanes, tab.PaneCount);
        Assert.Null(tab.SplitPane(0, SplitSide.Bottom, "more"));
    }

    [Fact]
    public void Removing_a_pane_gives_its_room_to_the_neighbour_and_renumbers_the_rest()
    {
        var grid = Tab(LayoutPresets.Grid, "a", "b", "c", "d");
        var tab = grid.RemovePane(1); // b goes: a takes the top row
        Assert.Equal(["a", "c", "d"], tab.Panes);
        var rects = SplitGeometry.Rects(tab.Tree);
        Assert.Equal(new UnitRect(0, 0, 1, 0.5), rects[0]);
        Assert.Equal(new UnitRect(0, 0.5, 0.5, 0.5), rects[1]); // c, now pane 1
        Assert.Equal(new UnitRect(0.5, 0.5, 0.5, 0.5), rects[2]); // d, now pane 2

        var last = Tab(LayoutPresets.Single, "a").RemovePane(0); // the last pane is only emptied
        Assert.Equal([null], last.Panes);
        Assert.Equal(1, last.PaneCount);
    }

    [Fact]
    public void Dividers_move_within_bounds_and_are_stored()
    {
        var tab = Tab(LayoutPresets.Columns, "a", "b").WithRatio("", 0.7);
        Assert.Equal(new UnitRect(0, 0, 0.7, 1), SplitGeometry.Rects(tab.Tree)[0], new RectComparer());
        Assert.Equal(SplitNode.MinRatio, tab.WithRatio("", 0.01).Tree.Ratio, 6);
        var divider = Assert.Single(SplitGeometry.Dividers(tab.Tree));
        Assert.Equal(("", SplitDirections.Row), (divider.Path, divider.Dir));
        Assert.Equal(0.25, divider.RatioAt(0.25), 6);
        Assert.Equal(1 - SplitNode.MinRatio, divider.RatioAt(0.99), 6);
    }

    [Fact]
    public void Rows_stack_two_panes_and_every_preset_is_offered_in_menu_order()
    {
        var rects = SplitGeometry.Rects(LayoutPresets.Tree(LayoutPresets.Rows));

        Assert.Equal(new UnitRect(0, 0, 1, 0.5), rects[0]);
        Assert.Equal(new UnitRect(0, 0.5, 1, 0.5), rects[1]);
        Assert.Equal([LayoutPresets.Single, LayoutPresets.Columns, LayoutPresets.Rows, LayoutPresets.Grid], LayoutPresets.All);
    }

    [Fact]
    public void A_dividers_line_is_across_for_columns_and_down_for_rows()
    {
        // a | (b over c): the line between a and the right half is across at x 0.7; the one between b and c,
        // in the right half only, is down at y 0.4.
        var tab = Tab(LayoutPresets.Columns, "a", "b").WithRatio("", 0.7).SplitPane(1, SplitSide.Bottom, "c")!.Value.Tab;
        var dividers = SplitGeometry.Dividers(tab.Tree);
        var across = Assert.Single(dividers, d => d.Dir == SplitDirections.Row);
        var down = Assert.Single(dividers, d => d.Dir == SplitDirections.Column);
        down = down with { Ratio = 0.4 };

        Assert.Equal(0.7, across.Position, 6);
        Assert.Equal(0.4, down.Position, 6);
    }

    [Fact]
    public void An_edit_of_a_pane_or_divider_that_is_not_there_changes_nothing()
    {
        var tab = Tab(LayoutPresets.Columns, "a", "b");

        Assert.Same(tab, tab.WithRatio("a", 0.3));                       // a pane, not a divider
        Assert.Same(tab, tab.GrowPane(5, SplitDirections.Row, 0.1));
        Assert.Same(tab, tab.RemovePane(5));
        Assert.Same(tab, tab.WithPane(5, "c"));
        Assert.Null(tab.Tree.At("aa"));                                 // past a pane
        Assert.Null(SplitGeometry.Neighbour(SplitGeometry.Rects(tab.Tree), 5, 1, 0));
    }

    [Fact]
    public void Focus_moves_to_the_pane_beside_it_on_screen()
    {
        // a | b over c: from c, up is a (more overlap than b); from b, left is a; from a, down is c.
        var tree = SplitNode.Of(SplitDirections.Column,
            SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(1), 0.3),
            SplitNode.Leaf(2));
        var rects = SplitGeometry.Rects(tree);
        Assert.Equal(1, SplitGeometry.Neighbour(rects, 2, 0, -1));
        Assert.Equal(0, SplitGeometry.Neighbour(rects, 1, -1, 0));
        Assert.Equal(2, SplitGeometry.Neighbour(rects, 0, 0, 1));
        Assert.Null(SplitGeometry.Neighbour(rects, 0, -1, 0)); // the edge of the tab
    }

    [Theory]
    [InlineData(0.1, 0.5, SplitSide.Left)]
    [InlineData(0.9, 0.5, SplitSide.Right)]
    [InlineData(0.5, 0.05, SplitSide.Top)]
    [InlineData(0.5, 0.8, SplitSide.Bottom)]
    [InlineData(0.5, 0.5, null)]
    [InlineData(0.3, 0.3, null)]
    public void A_drop_near_an_edge_splits_and_in_the_middle_replaces(double x, double y, SplitSide? side) =>
        Assert.Equal(side, SplitGeometry.DropSide(x, y));

    [Fact]
    public void Bad_trees_from_the_document_show_as_one_pane()
    {
        var duplicate = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(0));
        var gap = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(2));
        var unknownDir = new SplitNode { Dir = "diagonal", A = SplitNode.Leaf(0), B = SplitNode.Leaf(1) };
        foreach (var bad in new[] { duplicate, gap, unknownDir })
            Assert.Equal(1, new WorkspaceTab { Id = "t", Preset = LayoutPresets.Split, Split = bad, Panes = ["a", "b"] }.PaneCount);
    }

    [Fact]
    public void The_free_layout_round_trips_and_an_older_build_keeps_it()
    {
        var tab = Tab(LayoutPresets.Single, "a").SplitPane(0, SplitSide.Bottom, "b")!.Value.Tab.WithRatio("", 0.3);
        var document = WorkspaceDocument.Empty with { Workspaces = [new Workspace { Id = "w", Name = "W", Tabs = [tab] }] };

        var json = document.ToJson();
        var again = WorkspaceDocument.Parse(json).Workspaces[0].Tabs[0];
        Assert.Equal(0.3, again.Tree.Ratio, 6);
        Assert.Equal(SplitDirections.Column, again.Tree.Dir);
        Assert.Equal(["a", "b"], again.Panes);

        // A build without "split" reads it into Extra and writes it back untouched.
        var raw = json.GetProperty("workspaces")[0].GetProperty("tabs")[0];
        Assert.Equal("split", raw.GetProperty("preset").GetString());
        Assert.Equal(JsonValueKind.Object, raw.GetProperty("split").ValueKind);
    }

    [Fact]
    public void Dropping_on_an_edge_splits_and_dragging_a_pane_moves_it()
    {
        var two = Tab(LayoutPresets.Columns, "a", "b");

        // From the sidebar, on b's bottom edge: a new pane under b.
        var (split, focus) = MainViewModel.Drop(two, "c", 1, SplitSide.Bottom, null);
        Assert.Equal(["a", "b", "c"], split.Panes);
        Assert.Equal(2, focus);

        // a's pane dragged onto b's middle: they swap.
        var (swapped, at) = MainViewModel.Drop(two, "a", 1, null, 0);
        Assert.Equal(["b", "a"], swapped.Panes);
        Assert.Equal(1, at);

        // a's pane dragged onto b's bottom edge: a leaves its place and goes under b.
        var (moved, under) = MainViewModel.Drop(two, "a", 1, SplitSide.Bottom, 0);
        Assert.Equal(["b", "a"], moved.Panes);
        Assert.Equal(new UnitRect(0, 0.5, 1, 0.5), SplitGeometry.Rects(moved.Tree)[under]);
    }

    [Fact]
    public void Growing_a_pane_moves_the_nearest_divider_on_its_axis()
    {
        var grid = Tab(LayoutPresets.Grid, "a", "b", "c", "d");
        Assert.Equal(0.6, grid.GrowPane(0, SplitDirections.Row, 0.1).Tree.At("a")!.Ratio, 6);    // a wider: its row's divider right
        Assert.Equal(0.4, grid.GrowPane(1, SplitDirections.Row, 0.1).Tree.At("a")!.Ratio, 6);    // b wider: the same divider left
        Assert.Equal(0.4, grid.GrowPane(3, SplitDirections.Column, 0.1).Tree.Ratio, 6);           // d taller: the middle line up
        var single = Tab(LayoutPresets.Single, "a");
        Assert.Same(single, single.GrowPane(0, SplitDirections.Row, 0.1));                         // nothing to move
    }

    [Fact]
    public void A_workspace_keeps_its_terminal_colours_in_the_document()
    {
        var document = WorkspaceDocument.Empty.AddWorkspace("w", "W", "t").WithWorkspace("w", w => w with { Scheme = "Solarized Dark" });
        Assert.Equal("Solarized Dark", WorkspaceDocument.Parse(document.ToJson()).Find("w")!.Scheme);
        Assert.False(WorkspaceDocument.Empty.AddWorkspace("x", "X", "t").ToJson().GetProperty("workspaces")[0].TryGetProperty("scheme", out _)); // default: not written
    }

    [Fact]
    public void An_opened_terminal_takes_the_first_empty_pane_as_read_on_screen()
    {
        // a, then an empty pane right of it (index 1), then one left of it (index 2): on screen 2 | a | 1.
        var tab = Tab(LayoutPresets.Single, "a").SplitPane(0, SplitSide.Right, null)!.Value.Tab
            .SplitPane(0, SplitSide.Left, null)!.Value.Tab;
        Assert.Equal([2, 0, 1], tab.Tree.Leaves());
        var document = WorkspaceDocument.Empty with { Workspaces = [new Workspace { Id = "w", Name = "W", Tabs = [tab with { Id = "t" }] }] };

        var placement = LayoutPlanner.Place(document, "b", null, "w", focusedPane: 0);
        Assert.Equal(2, placement.Pane); // the leftmost empty pane, not index 1
    }

    [Fact]
    public void Only_a_whole_tree_of_known_splits_and_panes_0_to_n_within_the_limit_is_valid()
    {
        var three = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(1), SplitNode.Leaf(2)));
        Assert.True(three.IsValid(3));
        Assert.False(three.IsValid(2));                                             // over the limit
        Assert.True(SplitNode.Leaf(0).IsValid(1));
        Assert.False(SplitNode.Leaf(-1).IsValid(1));
        Assert.False(new SplitNode { Pane = 0, A = SplitNode.Leaf(1) }.IsValid(2));       // a pane with a side
        Assert.False(new SplitNode { Pane = 0, B = SplitNode.Leaf(1) }.IsValid(2));
        Assert.False(new SplitNode { Dir = SplitDirections.Row, A = SplitNode.Leaf(0) }.IsValid(2));   // a split missing a side
        Assert.False(new SplitNode { Dir = SplitDirections.Column, B = SplitNode.Leaf(0) }.IsValid(2));
        Assert.False(SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0),
            new SplitNode { Dir = "diagonal", A = SplitNode.Leaf(1), B = SplitNode.Leaf(2) }).IsValid(3));   // deeper down too
    }

    [Fact]
    public void A_tree_is_walked_and_edited_by_its_a_and_b_paths()
    {
        var tree = SplitNode.Of(SplitDirections.Row, SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(2), SplitNode.Leaf(0)), SplitNode.Leaf(1), 0.3);

        Assert.Equal([2, 0, 1], tree.Leaves());                                    // a before b, all the way down
        Assert.Equal(("aa", "ab", "b"), (tree.PathOf(2), tree.PathOf(0), tree.PathOf(1)));
        Assert.Null(tree.PathOf(5));
        Assert.Equal(0, tree.At("ab")!.Pane);
        Assert.Same(tree, tree.At(""));

        var edited = tree.Replace("ab", SplitNode.Leaf(7));
        Assert.Equal([2, 7, 1], edited.Leaves());
        Assert.Equal(0.3, edited.Ratio);
        Assert.Equal([9, 0, 1], tree.Replace("aa", SplitNode.Leaf(9)).Leaves());
        Assert.Equal([2, 0, 9], tree.Replace("b", SplitNode.Leaf(9)).Leaves());
        Assert.Equal(4, tree.Replace("", SplitNode.Leaf(4)).Pane);

        var renumbered = tree.Renumber(i => i + 10);
        Assert.Equal([12, 10, 11], renumbered.Leaves());
        Assert.Equal((SplitDirections.Row, 0.3, SplitDirections.Column), (renumbered.Dir, renumbered.Ratio, renumbered.A!.Dir));
    }

    [Fact]
    public void A_divider_inside_part_of_the_tab_is_placed_and_dragged_within_that_part()
    {
        // a | (b | c): the inner divider lives in the right half.
        var row = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(1), SplitNode.Leaf(2)));
        var inner = Assert.Single(SplitGeometry.Dividers(row), d => d.Path == "b");
        Assert.Equal(new UnitRect(0.5, 0, 0.5, 1), inner.Area);
        Assert.Equal(0.75, inner.Position, 6);
        Assert.Equal(0.2, inner.RatioAt(0.6), 6);
        Assert.Equal(new UnitRect(0.75, 0, 0.25, 1), SplitGeometry.Rects(row)[2], new RectComparer());

        // a over (b over c): the inner divider lives in the bottom half.
        var column = SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(0), SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(1), SplitNode.Leaf(2)));
        var lower = Assert.Single(SplitGeometry.Dividers(column), d => d.Path == "b");
        Assert.Equal(0.75, lower.Position, 6);
        Assert.Equal(0.2, lower.RatioAt(0.6), 6);
        Assert.Equal(SplitNode.MinRatio, lower.RatioAt(0.1), 6);
        Assert.Equal(new UnitRect(0, 0.75, 1, 0.25), SplitGeometry.Rects(column)[2], new RectComparer());
        Assert.Equal(["", "b"], SplitGeometry.Dividers(column).Select(d => d.Path));   // outermost first
    }

    [Fact]
    public void A_stored_ratio_at_an_edge_still_leaves_both_sides_their_share()
    {
        var none = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(1), 0);
        var all = SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(0), SplitNode.Leaf(1), 1);

        Assert.Equal(SplitNode.MinRatio, SplitGeometry.Rects(none)[0].W, 6);
        Assert.Equal(SplitNode.MinRatio, Assert.Single(SplitGeometry.Dividers(none)).Ratio, 6);
        Assert.Equal(SplitNode.MinRatio, SplitGeometry.Rects(all)[1].H, 6);
    }

    [Fact]
    public void Among_panes_beside_it_equally_focus_goes_to_the_one_across_from_its_middle()
    {
        // a | (b over c over d), thirds: from a, right is c, level with a's middle; b and d touch it as much.
        var tree = SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0),
            SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(1), SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(2), SplitNode.Leaf(3)), 1.0 / 3));
        var rects = SplitGeometry.Rects(tree);

        Assert.Equal(2, SplitGeometry.Neighbour(rects, 0, 1, 0));
        Assert.Equal(1, SplitGeometry.Neighbour(rects, 2, 0, -1));
        Assert.Equal(3, SplitGeometry.Neighbour(rects, 2, 0, 1));
        Assert.Equal(0, SplitGeometry.Neighbour(rects, 3, -1, 0));
        Assert.Null(SplitGeometry.Neighbour(rects, 3, 0, 1));
        Assert.Null(SplitGeometry.Neighbour(rects, 1, 1, 0));
    }

    [Theory]
    [InlineData(0.25, 0.5, null)]                  // the quarter line itself is the pane
    [InlineData(0.2499, 0.5, SplitSide.Left)]
    [InlineData(0.75, 0.5, null)]
    [InlineData(0.5, 0.75, null)]
    [InlineData(0.5, 0.7501, SplitSide.Bottom)]
    [InlineData(0.5, 0.2, SplitSide.Top)]
    public void A_drop_splits_only_inside_the_outer_quarter(double x, double y, SplitSide? side) =>
        Assert.Equal(side, SplitGeometry.DropSide(x, y));

    [Fact]
    public void A_rectangle_knows_its_far_edges_and_middle()
    {
        var r = new UnitRect(0.2, 0.4, 0.6, 0.2);

        Assert.Equal((0.8, 0.6, 0.5, 0.5), (Math.Round(r.Right, 9), Math.Round(r.Bottom, 9), Math.Round(r.CenterX, 9), Math.Round(r.CenterY, 9)));
    }

    sealed class RectComparer : IEqualityComparer<UnitRect>
    {
        public bool Equals(UnitRect a, UnitRect b) =>
            Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9 && Math.Abs(a.W - b.W) < 1e-9 && Math.Abs(a.H - b.H) < 1e-9;
        public int GetHashCode(UnitRect r) => 0;
    }
}
