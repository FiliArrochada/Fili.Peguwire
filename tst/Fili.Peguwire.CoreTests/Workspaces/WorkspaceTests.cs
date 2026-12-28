using System.Collections.ObjectModel;
using System.Text.Json;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public class WorkspaceDocumentTests
{
    [Fact]
    public void Null_is_an_empty_document()
    {
        var doc = WorkspaceDocument.Parse(JsonDocument.Parse("null").RootElement);

        Assert.Same(WorkspaceDocument.Empty, doc);
    }

    [Fact]
    public void Fields_this_build_does_not_know_survive_a_round_trip()
    {
        const string stored = """
            {"v":1,"future":{"a":1},"names":{"t7":"api"},
             "workspaces":[{"id":"w-1","name":"api","colour":"red",
               "tabs":[{"id":"t-1","preset":"columns","panes":["t7",null],"zoom":2}]}]}
            """;

        var doc = WorkspaceDocument.Parse(JsonDocument.Parse(stored).RootElement)
            .WithTab("w-1", "t-1", t => t.WithPane(1, "t9"));
        var json = doc.ToJson();

        Assert.Equal(1, json.GetProperty("future").GetProperty("a").GetInt32());
        var workspace = json.GetProperty("workspaces")[0];
        Assert.Equal("red", workspace.GetProperty("colour").GetString());
        var tab = workspace.GetProperty("tabs")[0];
        Assert.Equal(2, tab.GetProperty("zoom").GetInt32());
        Assert.Equal(["t7", "t9"], tab.GetProperty("panes").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal("api", json.GetProperty("names").GetProperty("t7").GetString());
    }

    [Fact]
    public void A_document_missing_fields_reads_with_the_defaults()
    {
        // Written by another client or by hand: no "names", a workspace without "tabs", a tab without
        // "preset" or "panes". Before the fix the source generator left these null and the first
        // refresh crashed the app.
        const string stored = """
            {"v":1,"workspaces":[{"id":"w-1","name":"api","tabs":[{"id":"t-1"},{"id":"t-2","preset":"columns","panes":["t7"]}]},
                                 {"id":"w-2"}, null]}
            """;

        var doc = WorkspaceDocument.Parse(JsonDocument.Parse(stored).RootElement);

        Assert.Empty(doc.Names);
        Assert.Null(doc.Names.GetValueOrDefault("t7"));
        Assert.Equal(2, doc.Workspaces.Count);
        var first = doc.Workspaces[0].Tabs[0];
        Assert.Equal((LayoutPresets.Single, 1), (first.Preset, first.Panes.Count));
        Assert.Equal(["t7"], doc.Workspaces[0].Tabs[1].Panes);
        Assert.Equal(("", 0), (doc.Workspaces[1].Name, doc.Workspaces[1].Tabs.Count));
        // A workspace is one layout, its first tab: t7, only in the second (from a build with tabs), is
        // read back and kept, but not shown anywhere, so opening it places it in the layout.
        Assert.Empty(doc.Locate("t7"));
    }

    [Fact]
    public void An_empty_pane_is_stored_as_null()
    {
        var json = WorkspaceDocument.Empty.AddWorkspace("w-1", "One", "t-1").WithTab("w-1", "t-1", t => t.WithPreset(LayoutPresets.Columns)).ToJson();

        var panes = json.GetProperty("workspaces")[0].GetProperty("tabs")[0].GetProperty("panes");
        Assert.Equal([JsonValueKind.Null, JsonValueKind.Null], panes.EnumerateArray().Select(p => p.ValueKind));
    }

    [Theory]
    [InlineData(LayoutPresets.Single, 1, 1)]
    [InlineData(LayoutPresets.Columns, 1, 2)]
    [InlineData(LayoutPresets.Rows, 2, 1)]
    [InlineData(LayoutPresets.Grid, 2, 2)]
    [InlineData("tiles-from-the-future", 1, 1)]
    public void Presets_have_a_shape(string preset, int rows, int columns) => Assert.Equal((rows, columns), LayoutPresets.Shape(preset));

    [Fact]
    public void Fewer_panes_keep_the_shown_terminals_first()
    {
        var tab = new WorkspaceTab { Id = "t", Preset = LayoutPresets.Grid, Panes = [null, "t3", null, "t4"] };

        var columns = tab.WithPreset(LayoutPresets.Columns);
        var grid = columns.WithPreset(LayoutPresets.Grid);

        Assert.Equal(["t3", "t4"], columns.Panes);
        Assert.Equal(["t3", "t4", null, null], grid.Panes);
    }

    [Fact]
    public void A_pane_list_written_short_is_padded_when_set()
    {
        var tab = new WorkspaceTab { Id = "t", Preset = LayoutPresets.Grid, Panes = ["t1"] };

        Assert.Equal(["t1", null, null, "t9"], tab.WithPane(3, "t9").Panes);
    }

    [Fact]
    public void Removing_a_workspace_leaves_the_others()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-1", "One", "t-1").AddWorkspace("w-2", "Two", "t-2");

        Assert.Equal(["w-2"], doc.RemoveWorkspace("w-1").Workspaces.Select(w => w.Id));
    }
}

public class LayoutPlannerTests
{
    static int _ids;
    static string Id(string prefix) => prefix + Interlocked.Increment(ref _ids);

    static readonly WorkspaceDocument Two = WorkspaceDocument.Empty
        .AddWorkspace("w-a", "api", "t-a1")
        .WithTab("w-a", "t-a1", t => t.WithPreset(LayoutPresets.Columns).WithPane(0, "t7"))
        .WithWorkspace("w-a", w => w.AddTab("t-a2"))
        .AddWorkspace("w-b", "infra", "t-b1")
        .WithTab("w-b", "t-b1", t => t.WithPane(0, "t4"));

    [Fact]
    public void Already_in_the_visible_tab_focuses_its_pane()
    {
        var p = LayoutPlanner.Place(Two, "t7", null, "w-a", 1);

        Assert.Equal(("w-a", "t-a1", 0, true), (p.Workspace, p.Tab, p.Pane, p.Change is null));
    }

    [Fact]
    public void Shown_in_another_workspace_goes_there_without_a_change()
    {
        var p = LayoutPlanner.Place(Two, "t4", null, "w-a", 0);

        Assert.Equal(("w-b", "t-b1", 0, true), (p.Workspace, p.Tab, p.Pane, p.Change is null));
    }

    [Fact]
    public void Not_shown_goes_into_the_focused_pane_of_the_visible_tab()
    {
        var p = LayoutPlanner.Place(Two, "t9", null, "w-a", 1);

        Assert.Equal(("w-a", "t-a1", 1), (p.Workspace, p.Tab, p.Pane));
        Assert.Equal(["t7", "t9"], p.Change!(Two).Find("w-a")!.FindTab("t-a1")!.Panes);
    }

    [Fact]
    public void An_empty_pane_is_filled_first_and_a_full_split_gets_a_new_pane()
    {
        var p = LayoutPlanner.Place(Two, "t9", null, "w-a", 0);

        Assert.Equal(1, p.Pane);
        var full = p.Change!(Two);

        // Full: nothing on screen is swapped out; the focused pane splits along its longer side.
        WorkspaceTab Placed(Placement placement) => placement.Change!(full).Find("w-a")!.FindTab("t-a1")!;
        var tall = LayoutPlanner.Place(full, "t5", null, "w-a", 0);   // half of a 16:9 area is 8:9, taller than wide
        var tab = Placed(tall);
        Assert.Equal(3, tab.PaneCount);
        Assert.Equal("t5", tab.Panes[tall.Pane]);
        Assert.Equal(["t5", "t7", "t9"], tab.Panes.Where(x => x is not null).Order());   // every one still shown
        var rects = SplitGeometry.Rects(tab.Tree);
        Assert.True(rects[tall.Pane].Y > rects[0].Y && rects[tall.Pane].X == rects[0].X);   // below it

        var wide = LayoutPlanner.Place(full, "t5", null, "w-a", 0, areaAspect: 3);   // an ultra-wide area: beside it
        rects = SplitGeometry.Rects(Placed(wide).Tree);
        Assert.True(rects[wide.Pane].X > rects[0].X && rects[wide.Pane].Y == rects[0].Y);
    }

    [Fact]
    public void A_split_at_its_limit_stacks_on_the_focused_pane()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "w", "t").WithTab("w", "t", x => x.WithPane(0, "a0"));
        for (var i = 1; i < LayoutPresets.MaxPanes; i++)
            doc = doc.WithTab("w", "t", x => x.SplitPane(0, SplitSide.Right, $"a{i}")!.Value.Tab);
        var before = doc.Find("w")!.FindTab("t")!.Panes[3];

        var p = LayoutPlanner.Place(doc, "new", null, "w", 3);

        Assert.Equal(3, p.Pane);
        var tab = p.Change!(doc).Find("w")!.FindTab("t")!;
        Assert.Equal(LayoutPresets.MaxPanes, tab.PaneCount);
        Assert.Equal("new", tab.Panes[3]);
        Assert.Equal([before!, "new"], tab.StackAt(3));   // the one it covers stays, as a tab
    }

    [Fact]
    public void A_labelled_terminal_opens_in_its_own_workspace()
    {
        var p = LayoutPlanner.Place(Two, "t9", "w-b", "w-a", 0);

        Assert.Equal(("w-b", "t-b1", 0), (p.Workspace, p.Tab, p.Pane)); // its only pane: replaced, t4 detaches
        Assert.Equal(["t9"], p.Change!(Two).Find("w-b")!.FindTab("t-b1")!.Panes);
    }

    [Fact]
    public void With_no_workspace_one_is_created()
    {
        var p = LayoutPlanner.Place(WorkspaceDocument.Empty, "t1", null, null, 0, Id);

        var doc = p.Change!(WorkspaceDocument.Empty);
        var workspace = Assert.Single(doc.Workspaces);
        Assert.Equal(("Workspace 1", p.Workspace, p.Tab), (workspace.Name, workspace.Id, Assert.Single(workspace.Tabs).Id));
        Assert.Equal(["t1"], workspace.Tabs[0].Panes);
    }

    [Fact]
    public void A_workspace_without_tabs_gets_one()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-a", "api", "t-1").WithWorkspace("w-a", w => w.RemoveTab("t-1"));

        var p = LayoutPlanner.Place(doc, "t1", null, "w-a", 0, Id);

        Assert.Equal(["t1"], Assert.Single(p.Change!(doc).Find("w-a")!.Tabs).Panes);
    }

    [Fact]
    public void Workspace_names_do_not_repeat()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-1", "Workspace 2", "t-1");

        Assert.Equal("Workspace 3", LayoutPlanner.NextWorkspaceName(doc));
        Assert.Equal("Espaço 2", LayoutPlanner.NextWorkspaceName(doc, "Espaço {0}"));
    }

    [Fact]
    public void A_new_workspace_takes_the_name_in_the_apps_language()
    {
        var p = LayoutPlanner.Place(WorkspaceDocument.Empty, "t1", null, null, 0, Id, workspaceName: "Espaço {0}");

        Assert.Equal("Espaço 1", Assert.Single(p.Change!(WorkspaceDocument.Empty).Workspaces).Name);
    }

    /// <summary>t5 shown in two workspaces, w-b and w-c; w-a shows something else.</summary>
    static readonly WorkspaceDocument Twice = WorkspaceDocument.Empty
        .AddWorkspace("w-a", "api", "t-a").WithTab("w-a", "t-a", t => t.WithPane(0, "t1"))
        .AddWorkspace("w-b", "infra", "t-b").WithTab("w-b", "t-b", t => t.WithPane(0, "t5"))
        .AddWorkspace("w-c", "docs", "t-c").WithTab("w-c", "t-c", t => t.WithPreset(LayoutPresets.Columns).WithPane(1, "t5"));

    [Fact]
    public void Shown_in_two_workspaces_its_own_comes_first_then_the_first_that_shows_it()
    {
        // (The current workspace's rank is never reached: shown there, it is on screen, and that comes first.)
        Assert.Equal(("w-c", 1), Where(LayoutPlanner.Place(Twice, "t5", "w-b", "w-c", 0)));     // on screen here wins over its own
        Assert.Equal(("w-c", 1), Where(LayoutPlanner.Place(Twice, "t5", "w-c", "w-a", 0)));     // its own, over the first that shows it
        Assert.Equal(("w-b", 0), Where(LayoutPlanner.Place(Twice, "t5", null, "w-a", 0)));      // else the first that shows it
        Assert.Null(LayoutPlanner.Place(Twice, "t5", "w-c", "w-a", 0).Change);

        static (string, int) Where(Placement p) => (p.Workspace, p.Pane);
    }

    [Fact]
    public void With_no_current_workspace_it_opens_in_the_first()
    {
        var p = LayoutPlanner.Place(Two, "t9", null, null, 0);

        Assert.Equal(("w-a", "t-a1", 1), (p.Workspace, p.Tab, p.Pane));   // its empty pane
    }

    [Fact]
    public void The_focused_pane_counts_only_in_the_workspace_on_screen()
    {
        var doc = Two.AddWorkspace("w-c", "docs", "t-c").WithTab("w-c", "t-c", t => t.WithPreset(LayoutPresets.Columns));

        // Opening into w-c while w-a is shown with its second pane focused: w-c's own first pane takes it.
        Assert.Equal(("w-c", 0), (LayoutPlanner.Place(doc, "t9", "w-c", "w-a", 1).Workspace, LayoutPlanner.Place(doc, "t9", "w-c", "w-a", 1).Pane));
    }

    [Fact]
    public void A_focused_pane_beyond_the_layout_is_its_last()
    {
        Assert.Equal(1, LayoutPlanner.Place(Two, "t9", null, "w-a", 5).Pane);
        Assert.Equal(1, LayoutPlanner.Place(Two, "t9", null, "w-a", -3).Pane);   // the first is full: the first empty one
        Assert.Equal(1, LayoutPlanner.PlaceAsTab(Two, "t9", null, "w-a", 5).Pane);
        Assert.Equal(0, LayoutPlanner.PlaceAsTab(Two, "t9", null, "w-a", -3).Pane);
    }

    [Fact]
    public void A_pane_as_wide_as_it_is_tall_splits_beside_itself()
    {
        var full = Two.WithTab("w-a", "t-a1", t => t.WithPane(1, "t8"));
        // Each column is half the width: at an area twice as wide as tall, a square.
        var p = LayoutPlanner.Place(full, "t5", null, "w-a", 0, areaAspect: 2);

        var rects = SplitGeometry.Rects(p.Change!(full).Find("w-a")!.FindTab("t-a1")!.Tree);
        Assert.True(rects[p.Pane].X > rects[0].X && rects[p.Pane].Y == rects[0].Y);
    }

    [Fact]
    public void Open_as_tab_with_no_workspace_on_screen_opens_as_a_terminal_would()
    {
        var p = LayoutPlanner.PlaceAsTab(Two, "t9", null, null, 0);

        Assert.Equal(("w-a", 1), (p.Workspace, p.Pane));
        Assert.Equal(["t7", "t9"], p.Change!(Two).Find("w-a")!.FindTab("t-a1")!.Panes);
    }
}

public class WorkspaceStoreTests
{
    /// <summary>Another viewer edits the layout just before this one's next write lands.</summary>
    static void WritesFirst(MemoryDocuments docs, Func<WorkspaceDocument, WorkspaceDocument> edit) =>
        docs.WritesFirst(v => edit(WorkspaceDocument.Parse(v)).ToJson());

    [Fact]
    public async Task Clear_forgets_the_document_until_the_next_core_is_read()
    {
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        await store.UpdateAsync(d => d.AddWorkspace("w-1", "One", "t-1"));
        var changed = 0;
        store.Changed += () => changed++;

        store.Clear();

        Assert.Equal((false, 0, 0UL, 1), (store.IsLoaded, store.Document.Workspaces.Count, store.Version, changed));
    }

    [Fact]
    public async Task An_update_writes_with_the_version_read()
    {
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;

        Assert.True(await store.UpdateAsync(d => d.AddWorkspace("w-1", "One", "t-1")));

        Assert.Equal((1UL, 1UL), (docs.Version, store.Version));
        Assert.Equal("One", Assert.Single(WorkspaceDocument.Parse(docs.Value).Workspaces).Name);
        Assert.True(changed >= 1);
    }

    [Fact]
    public async Task Panes_of_a_removed_terminal_are_emptied_and_nothing_is_written_when_none_shows_it()
    {
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        await store.UpdateAsync(d => d.AddWorkspace("w", "W", "t").WithTab("w", "t", x => x.WithPane(0, "t5")));
        var sets = docs.Attempts;

        await store.ForgetGoneAsync(a => a != "t9");
        Assert.Equal(sets, docs.Attempts);

        await store.ForgetGoneAsync(a => a != "t5");
        Assert.Equal([null], WorkspaceDocument.Parse(docs.Value).Find("w")!.FindTab("t")!.Panes);
    }

    [Fact]
    public async Task Panes_left_showing_a_removed_terminal_are_logged_only_when_they_could_not_be_emptied()
    {
        var log = new RecordingLogger();
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher(), log);
        await store.UpdateAsync(d => d.AddWorkspace("w", "W", "t").WithTab("w", "t", x => x.WithPane(0, "t5"))
            .AddWorkspace("v", "V", "u").WithTab("v", "u", x => x.WithPane(0, "t6")));
        const string NotEmptied = "Panes of removed terminals not emptied";

        await store.ForgetGoneAsync(a => a != "t5");
        Assert.DoesNotContain(log.Lines, l => l.Text == NotEmptied);

        docs.Away = true;
        await store.ForgetGoneAsync(a => a != "t6");
        Assert.Contains(log.Lines, l => l.Text == NotEmptied);
    }

    [Fact]
    public async Task A_document_that_is_not_a_layout_is_logged_and_replaced_by_the_next_write()
    {
        var log = new RecordingLogger();
        var docs = new MemoryDocuments();
        docs.Write("""["not","a","layout"]""");
        var store = new WorkspaceStore(docs, new InlineDispatcher(), log);

        await store.RefreshAsync();

        Assert.False(store.IsReadOnly);
        Assert.Contains(log.Lines, l => l.Level == Microsoft.Extensions.Logging.LogLevel.Warning && l.Text.Contains("is not a layout"));
        Assert.True(await store.UpdateAsync(d => d.AddWorkspace("w", "W", "t")));
        Assert.Equal("W", Assert.Single(WorkspaceDocument.Parse(docs.Value).Workspaces).Name);
    }

    [Fact]
    public async Task Clearing_forgets_the_layout_at_once_and_a_listener_that_left_hears_nothing()
    {
        var posted = new List<Action>();
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new QueuedDispatcher(posted));
        await store.UpdateAsync(d => d.AddWorkspace("w", "W", "t"));
        posted.Clear();
        var told = 0;
        void Listen() => told++;
        store.Changed += Listen;

        store.Clear();
        Assert.Equal((1, false), (told, store.IsLoaded)); // on the UI thread already: nothing posted to wait for

        store.Changed -= Listen;
        store.Clear();
        Assert.Equal(1, told);
    }

    [Fact]
    public async Task A_conflict_reads_again_and_reapplies_keeping_the_other_write()
    {
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        await store.RefreshAsync();
        WritesFirst(docs, d => d.AddWorkspace("w-other", "Theirs", "t-o"));

        Assert.True(await store.UpdateAsync(d => d.AddWorkspace("w-mine", "Mine", "t-m")));

        Assert.Equal(["w-other", "w-mine"], WorkspaceDocument.Parse(docs.Value).Workspaces.Select(w => w.Id));
        Assert.Equal(2, docs.Attempts);
    }

    [Fact]
    public async Task Gives_up_after_three_retries()
    {
        var docs = new MemoryDocuments();
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        for (var i = 0; i < 10; i++)
            WritesFirst(docs, d => d with { Names = new Dictionary<string, string>(d.Names) { [$"t{d.Names.Count}"] = "x" } });

        Assert.False(await store.UpdateAsync(d => d.AddWorkspace("w-1", "One", "t-1")));

        Assert.Equal(WorkspaceStore.ConflictRetries + 1, docs.Attempts);
    }

    [Fact]
    public async Task A_newer_layout_version_is_shown_but_never_written()
    {
        var docs = new MemoryDocuments();
        docs.Write(JsonDocument.Parse("""{"v":2,"workspaces":[{"id":"w-1","name":"One","tabs":[]}]}""").RootElement);
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        await store.RefreshAsync();

        Assert.True(store.IsReadOnly);
        Assert.False(await store.UpdateAsync(d => d.RemoveWorkspace("w-1")));
        Assert.Equal(0, docs.Attempts);
        Assert.Equal("One", Assert.Single(store.Document.Workspaces).Name);
    }

    [Fact]
    public async Task A_newer_layout_this_build_cannot_read_is_never_written_over()
    {
        var docs = new MemoryDocuments();
        var reshaped = JsonDocument.Parse("""{"v":2,"workspaces":{"w-1":{"name":"One"}}}""").RootElement;
        docs.Write(reshaped);
        var store = new WorkspaceStore(docs, new InlineDispatcher());
        await store.RefreshAsync();

        Assert.True(store.IsReadOnly);
        Assert.False(await store.UpdateAsync(d => d.AddWorkspace("w-2", "Two", "t-2")));
        Assert.Equal(0, docs.Attempts);
        Assert.Equal(reshaped.GetRawText(), docs.Value.GetRawText());
    }

    [Fact]
    public async Task A_value_that_is_not_a_layout_reads_as_empty()
    {
        var docs = new MemoryDocuments();
        docs.Write(JsonDocument.Parse("[1,2,3]").RootElement);
        var store = new WorkspaceStore(docs, new InlineDispatcher());

        await store.RefreshAsync();

        Assert.True(store.IsLoaded);
        Assert.Empty(store.Document.Workspaces);
    }
}

public class WorkspaceTreeViewModelTests
{
    static TerminalItemViewModel Row(string address, string? workspace = null) =>
        new(T(address) with
        {
            Labels = workspace is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspace },
        });

    [Fact]
    public void Terminals_group_by_label_and_the_rest_sit_beside_the_workspaces()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-a", "api", "t-1").AddWorkspace("w-b", "infra", "t-2");
        var rows = new[] { Row("t1", "w-a"), Row("t2"), Row("t3", "w-gone"), Row("t4", "w-b") };
        var tree = new WorkspaceTreeViewModel();

        tree.Sync(doc, rows, "w-a");

        Assert.Equal(["api", "infra"], tree.Groups.Select(g => g.Header));
        Assert.Equal(["t1"], tree.Groups[0].Terminals.Select(t => t.Address));
        // No "no workspace" group: those terminals are at the workspaces' level, after them, a line above the first.
        Assert.Equal(["api", "infra", "t2", "t3"], tree.Nodes.Select(n => n is WorkspaceGroupViewModel g ? g.Header : ((TerminalItemViewModel)n).Address));
        Assert.Equal([true, false], tree.Loose.Select(t => t.StartsLoose));
        Assert.False(rows[0].StartsLoose);
        Assert.True(tree.Groups[0].IsCurrent);
    }

    [Fact]
    public void A_workspace_shows_how_many_terminals_it_holds_open_or_closed()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-a", "api", "t-1").AddWorkspace("w-b", "infra", "t-2");
        var tree = new WorkspaceTreeViewModel();
        tree.Sync(doc, [Row("t1", "w-a"), Row("t2", "w-a"), Row("t3")], null);
        var (api, infra) = (tree.Groups[0], tree.Groups[1]);

        Assert.Equal((2, 0, 3), (api.TerminalCount, infra.TerminalCount, tree.TerminalCount));
        Assert.True(api.ShowsCount);
        api.IsExpanded = false;
        Assert.True(api.ShowsCount);
        Assert.False(infra.ShowsCount); // empty: no pill
        Assert.EndsWith(", " + api.CountWords, api.AccessibleName);
    }

    [Fact]
    public void Groups_are_kept_across_syncs_and_dropped_with_their_workspace()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w-a", "api", "t-1");
        var tree = new WorkspaceTreeViewModel();
        tree.Sync(doc, [], null);
        var group = tree.Groups[0];
        group.IsExpanded = false;

        tree.Sync(doc.WithWorkspace("w-a", w => w with { Name = "API" }), [], null);
        Assert.Same(group, tree.Groups[0]);
        Assert.Equal(("API", false), (group.Name, group.IsExpanded));

        tree.Sync(doc.RemoveWorkspace("w-a"), [], null);
        Assert.Empty(tree.Groups);
        Assert.Empty(tree.Nodes);
    }

    [Fact]
    public void With_no_workspace_the_terminals_are_a_plain_list()
    {
        var rows = new[] { Row("t1"), Row("t2") };
        var tree = new WorkspaceTreeViewModel();

        tree.Sync(WorkspaceDocument.Empty, rows, null);

        Assert.Equal(rows, tree.Nodes);
        Assert.All(rows, r => Assert.False(r.StartsLoose)); // no workspaces above: no line
    }

    [Fact]
    public void Collection_sync_moves_instead_of_replacing()
    {
        object a = new(), b = new(), c = new(), d = new();
        var items = new ObservableCollection<object> { a, b, c };
        var removed = 0;
        items.CollectionChanged += (_, e) => removed += e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove ? 1 : 0;

        items.SyncTo([c, a, d]);

        Assert.Equal([c, a, d], items);
        Assert.Equal(1, removed); // only b
    }
}
