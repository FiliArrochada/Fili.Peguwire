using System.Text.Json;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests;

/// <summary>Terminal tabs in a pane (ADR-0020): the stack edits, the stored format and the placements.</summary>
public class PaneTabsTests
{
    static WorkspaceTab One(string address) => WorkspaceTab.Create("t").WithPane(0, address);

    static WorkspaceTab Two(string left, string right) => One(left).SplitPane(0, SplitSide.Right, right)!.Value.Tab;

    [Fact]
    public void A_pane_without_tabs_is_stored_as_before()
    {
        var tab = Two("a", "b");

        Assert.Null(tab.Stacks);
        Assert.Equal(["a"], tab.StackAt(0));
        Assert.Empty(One("a").WithPane(0, null).StackAt(0));
        Assert.DoesNotContain("stacks", WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => tab).ToJson().GetRawText());
    }

    [Fact]
    public void A_terminal_started_again_takes_the_old_ones_place_shown_or_hidden()
    {
        // "a" shown in pane 0 with "b" hidden behind it; "c" in pane 1.
        var tab = Two("a", "c").AddToPane(0, "b").ShowInPane(0, "a");
        var document = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => tab).WithName("b", "logs");

        var hidden = document.Replacing("b", "b2");
        var shown = document.Replacing("a", "a2");

        Assert.Equal(["a", "b2"], hidden.Workspaces[0].Tabs[0].StackAt(0));
        Assert.Equal("a", hidden.Workspaces[0].Tabs[0].Panes[0]);
        Assert.Equal("logs", hidden.Names["b2"]);
        Assert.Equal("logs", hidden.Names["b"]); // still listed, ended, until the person removes it
        Assert.Equal(["a2", "b"], shown.Workspaces[0].Tabs[0].StackAt(0));
        Assert.Equal("a2", shown.Workspaces[0].Tabs[0].Panes[0]);
        Assert.Same(tab, tab.Replacing("nope", "x"));
    }

    [Fact]
    public void A_terminal_started_again_looks_as_the_old_one_did()
    {
        var document = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => One("a"))
            .WithLook("a", l => l with { Scheme = "Campbell" });

        var again = document.Replacing("a", "a2");

        Assert.Equal("Campbell", again.Looks!["a2"].Scheme);
    }

    [Fact]
    public void A_look_stored_as_null_is_read_as_none()
    {
        var read = WorkspaceDocument.Parse(System.Text.Json.JsonDocument.Parse("""{"looks":{"a":null,"b":{"scheme":"Campbell"}}}""").RootElement);

        Assert.Equal(["b"], read.Looks!.Keys);
    }

    [Fact]
    public void What_an_agent_ran_is_stored_only_once_known_and_goes_with_its_terminal()
    {
        var plain = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t");
        Assert.DoesNotContain("programs", plain.ToJson().GetRawText()); // older layouts stay as they were

        var claude = new TerminalProgram { Argv = ["claude"], Cwd = @"D:\work" };
        var noted = WorkspaceDocument.Parse(plain.WithProgram("t1", claude).ToJson());
        Assert.Equal(["claude"], noted.Programs!["t1"].Argv);
        Assert.Equal(@"D:\work", noted.Programs["t1"].Cwd);

        Assert.Null(noted.ForgetTerminal("t1").Programs);
        Assert.Null(noted.ForgetGone(_ => false).Programs);
        Assert.Same(noted, noted.ForgetGone(_ => true));
    }

    [Fact]
    public void A_tab_is_added_after_the_shown_one_and_shows()
    {
        var tab = One("a").AddToPane(0, "b").ShowInPane(0, "a").AddToPane(0, "c");

        Assert.Equal(["a", "c", "b"], tab.StackAt(0));
        Assert.Equal("c", tab.Panes[0]);
        Assert.Same(tab, tab.ShowInPane(0, "nope"));
    }

    [Fact]
    public void Adding_a_terminal_from_another_pane_moves_it()
    {
        var tab = Two("a", "b").AddToPane(0, "b");

        Assert.Equal(["a", "b"], tab.StackAt(0));
        Assert.Null(tab.Panes[1]);   // the pane stays, empty: nothing rearranges by itself
        Assert.Equal(2, tab.PaneCount);
    }

    [Fact]
    public void Closing_the_shown_tab_shows_the_next_then_the_one_before_then_empties()
    {
        var tab = One("a").AddToPane(0, "b").AddToPane(0, "c").ShowInPane(0, "b");

        tab = tab.CloseInPane(0, "b");
        Assert.Equal("c", tab.Panes[0]);
        Assert.Equal(["a", "c"], tab.StackAt(0));
        tab = tab.CloseInPane(0, "c");
        Assert.Equal("a", tab.Panes[0]);
        Assert.Null(tab.Stacks);
        Assert.Null(tab.CloseInPane(0, "a").Panes[0]);
    }

    [Fact]
    public void Closing_a_hidden_tab_leaves_the_shown_one()
    {
        var tab = One("a").AddToPane(0, "b").CloseInPane(0, "a");

        Assert.Equal("b", tab.Panes[0]);
        Assert.Equal(["b"], tab.StackAt(0));
    }

    [Fact]
    public void Replacing_the_shown_terminal_keeps_the_other_tabs()
    {
        var tab = One("a").AddToPane(0, "b").WithPane(0, "c");

        Assert.Equal(["a", "c"], tab.StackAt(0));
        Assert.Equal("c", tab.Panes[0]);
    }

    [Fact]
    public void Splitting_a_pane_with_tabs_moves_the_shown_one_out()
    {
        var (tab, pane) = One("a").AddToPane(0, "b").SplitOutShown(0, SplitSide.Right)!.Value;

        Assert.Equal(1, pane);
        Assert.Equal(("a", "b"), (tab.Panes[0], tab.Panes[1]));
        Assert.Null(tab.Stacks);
    }

    [Fact]
    public void Splitting_a_pane_with_one_terminal_adds_an_empty_pane()
    {
        var (tab, pane) = One("a").SplitOutShown(0, SplitSide.Bottom)!.Value;

        Assert.Equal(("a", (string?)null), (tab.Panes[0], tab.Panes[pane]));
    }

    [Fact]
    public void Stacks_follow_their_panes_when_a_pane_goes_or_a_preset_reorders()
    {
        var tab = WorkspaceTab.Create("t").WithPreset(LayoutPresets.Columns).WithPane(1, "a").AddToPane(1, "b");

        var removed = tab.RemovePane(0);
        Assert.Equal(["a", "b"], removed.StackAt(0));

        var single = tab.WithPreset(LayoutPresets.Single);   // the full pane moves to the front
        Assert.Equal(["a", "b"], single.StackAt(0));
        Assert.Empty(tab.RemovePane(1).StackAt(1));
        Assert.Empty(One("a").AddToPane(0, "b").RemovePane(0).StackAt(0));   // the last pane: emptied, every tab with it
    }

    [Fact]
    public void A_terminal_in_a_hidden_tab_is_located_and_forgotten()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => Two("a", "b").AddToPane(1, "c").ShowInPane(1, "b"));

        Assert.Equal(1, Assert.Single(doc.Locate("c")).Pane);
        var forgotten = doc.ForgetTerminal("c").Find("w")!.Tabs[0];
        Assert.Equal(["b"], forgotten.StackAt(1));
        var gone = doc.ForgetGone(a => a != "c").Find("w")!.Tabs[0];
        Assert.DoesNotContain("c", gone.StackAt(1));
    }

    [Fact]
    public void Stacks_round_trip_and_a_stale_one_is_read_as_its_pane_alone()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => One("a").AddToPane(0, "b"));

        var back = WorkspaceDocument.Parse(doc.ToJson()).Find("w")!.Tabs[0];
        Assert.Equal(["a", "b"], back.StackAt(0));

        // An older build moved another terminal into the pane and kept "stacks" as it was.
        const string stale = """{"v":1,"workspaces":[{"id":"w","name":"w","tabs":[{"id":"t","preset":"single","panes":["x"],"stacks":[["a","b"]]}]}]}""";
        var read = WorkspaceDocument.Parse(JsonDocument.Parse(stale).RootElement).Find("w")!.Tabs[0];
        Assert.Equal(["x"], read.StackAt(0));
    }

    [Fact]
    public void Opening_a_terminal_in_a_hidden_tab_shows_that_tab()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => Two("a", "b").AddToPane(1, "c").ShowInPane(1, "b"));

        var p = LayoutPlanner.Place(doc, "c", null, "w", 0);

        Assert.Equal(1, p.Pane);
        Assert.Equal("c", p.Change!(doc).Find("w")!.Tabs[0].Panes[1]);
        Assert.Null(LayoutPlanner.Place(doc, "b", null, "w", 0).Change);   // shown already: only focus
    }

    [Fact]
    public void Opening_into_a_lone_pane_with_tabs_adds_a_tab_and_replaces_none()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => One("a").AddToPane(0, "b"));

        var p = LayoutPlanner.Place(doc, "c", null, "w", 0);
        var tab = p.Change!(doc).Find("w")!.Tabs[0];

        Assert.Equal(["a", "b", "c"], tab.StackAt(0));
        Assert.Equal("c", tab.Panes[0]);
        // Without tabs a lone pane still shows the new one instead (owner, 2026-11-17).
        var lone = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => One("a"));
        Assert.Equal(["c"], LayoutPlanner.Place(lone, "c", null, "w", 0).Change!(lone).Find("w")!.Tabs[0].StackAt(0));
    }

    [Fact]
    public void Open_as_tab_stacks_on_the_focused_pane()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", _ => Two("a", "b"));

        var p = LayoutPlanner.PlaceAsTab(doc, "c", null, "w", 1);

        Assert.Equal(1, p.Pane);
        Assert.Equal(["b", "c"], p.Change!(doc).Find("w")!.Tabs[0].StackAt(1));
    }

    [Fact]
    public void A_drop_takes_a_terminal_out_of_its_hidden_tab_first()
    {
        var tab = Two("a", "b").AddToPane(1, "c").ShowInPane(1, "b");

        var (dropped, focus) = MainViewModel.Drop(tab, "c", 0, null, null);

        Assert.Equal(0, focus);
        Assert.Equal("c", dropped.Panes[0]);
        Assert.Equal(["b"], dropped.StackAt(1));
    }

    [Fact]
    public void A_tab_dragged_to_another_pane_leaves_its_own_pane_with_the_rest()
    {
        // Pane 1 shows c, with b as its other tab.
        var tab = Two("a", "b").AddToPane(1, "c");

        // To pane 0's right edge: c gets a new pane there (the next index); pane 1 keeps b.
        var (split, focus) = MainViewModel.Drop(tab, "c", 0, SplitSide.Right, 1);
        Assert.Equal(["a", "b", "c"], split.Panes);
        Assert.Equal(2, focus);
        Assert.Equal(["b"], split.StackAt(1));

        // To pane 0's middle: c joins pane 0's tabs, shown, so a stays in the layout (owner, 2026-12-14);
        // pane 1 still shows b, alone.
        var (joined, at) = MainViewModel.Drop(tab, "c", 0, null, 1);
        Assert.Equal(["c", "b"], joined.Panes);
        Assert.Equal(0, at);
        Assert.Equal(["a", "c"], joined.StackAt(0));
        Assert.Equal(["b"], joined.StackAt(1));

        // A pane's only terminal still moves the whole pane, as its title always did.
        var (moved, _) = MainViewModel.Drop(Two("a", "b"), "a", 1, SplitSide.Bottom, 0);
        Assert.Equal(["b", "a"], moved.Panes);
    }
}
