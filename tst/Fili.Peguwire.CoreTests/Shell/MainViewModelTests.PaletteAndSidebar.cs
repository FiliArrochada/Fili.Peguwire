using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>The command palette's entries as the window stands, a pane's tabs from the keyboard, and the sidebar's own settings.</summary>
public sealed partial class MainViewModelTests
{
    List<string> PaletteTitles()
    {
        _vm.OpenPalette();
        var titles = _vm.Palette.Items.Select(i => i.Title).ToList();
        _vm.Palette.Close();
        return titles;
    }

    Task RunFromPaletteAsync(string title)
    {
        _vm.OpenPalette();
        var item = _vm.Palette.Items.Single(i => i.Title == title);
        _vm.Palette.Close();
        return item.Run();
    }

    string SettingsFile => Path.Combine(_dir.Path, "settings.json");

    /// <summary>Whether <paramref name="act"/> wrote the settings file.</summary>
    bool Writes(Action act)
    {
        if (!File.Exists(SettingsFile))
            _settings.Update(s => s with { });
        var old = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(SettingsFile, old);
        act();
        return File.GetLastWriteTimeUtc(SettingsFile) != old;
    }

    [Fact]
    public async Task A_split_workspace_offers_its_layout_edits_and_each_does_what_it_says()
    {
        var w = await InWorkspace("t1", "t2");
        _vm.SelectedNode = Row("t1");
        await RunFromPaletteAsync(Tr.Main_SplitRight);
        Assert.Equal(2, _vm.Slots.Count);

        var titles = PaletteTitles();
        foreach (var edit in new[] { Tr.Main_SplitDown, Tr.Main_ClosePaneTip, Tr.Palette_Wider, Tr.Palette_Narrower, Tr.Palette_Taller, Tr.Palette_Shorter })
            Assert.Contains(edit, titles);
        Assert.DoesNotContain(Tr.Main_NextPane, titles); // one pane at a time only

        // Wider, then narrower: the divider moves and comes back.
        var tree = _store.Document.Find(w)!.Tabs[0].Tree;
        await RunFromPaletteAsync(Tr.Palette_Wider);
        Assert.NotEqual(tree, _store.Document.Find(w)!.Tabs[0].Tree);
        await RunFromPaletteAsync(Tr.Palette_Narrower);
        Assert.Equal(tree, _store.Document.Find(w)!.Tabs[0].Tree);

        await RunFromPaletteAsync(Fmt(Tr.Palette_Layout, Tr.Main_TwoByTwo));
        Assert.Equal(4, _store.Document.Find(w)!.Tabs[0].PaneCount);
    }

    [Fact]
    public async Task The_palette_starts_a_terminal_only_where_one_can_start()
    {
        await InWorkspace("t1");
        Assert.DoesNotContain(Tr.Palette_NewTerminal, PaletteTitles()); // not connected

        _vm.Connection.IsConnected = true;

        Assert.Equal(Tr.Palette_NewTerminal, PaletteTitles()[0]); // what Enter runs
    }

    [Fact]
    public async Task The_palette_goes_to_live_terminals_pins_the_focused_one_and_offers_the_other_colours()
    {
        var w = await InWorkspace("t1", "t2");
        _terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = Row("t1").Terminal, ["t2"] = Row("t2").Terminal with { State = TerminalStates.Finished },
        });
        _vm.SelectedNode = Row("t1");

        var titles = PaletteTitles();

        Assert.Contains(Fmt(Tr.Palette_GoTo, Row("t1").Title, "t1"), titles);
        Assert.DoesNotContain(Fmt(Tr.Palette_GoTo, Row("t2").Title, "t2"), titles); // ended
        Assert.Contains(Fmt(Tr.Palette_Pin, Row("t1").Title), titles);
        var current = _vm.SchemeOf(w);
        Assert.Equal(TerminalSchemes.All.Where(s => s != current).Select(s => Fmt(Tr.Palette_Colours, s)),
            titles.Where(t => TerminalSchemes.All.Any(s => t == Fmt(Tr.Palette_Colours, s))));

        var other = TerminalSchemes.All.First(s => s != current);
        await RunFromPaletteAsync(Fmt(Tr.Palette_Colours, other));
        Assert.Equal(other, _vm.SchemeOf(w));
        await RunFromPaletteAsync(Fmt(Tr.Palette_Pin, Row("t1").Title));
        Assert.Equal(("t1", "1"), (_actions.Labelled[^1].Address, _actions.Labelled[^1].Labels[TerminalDisplayRules.PinnedLabel]));
    }

    [Fact]
    public async Task A_pane_with_tabs_steps_through_them_wrapping_round_and_a_number_past_its_last_does_nothing()
    {
        await InWorkspace("t1", "t2", "t3");
        _vm.SelectedNode = Row("t1");
        await _vm.OpenAsTabCommand.ExecuteAsync(Row("t2"));
        await _vm.OpenAsTabCommand.ExecuteAsync(Row("t3"));
        string Shown() => _vm.Slots.Single().Tabs.Single(t => t.IsShown).Ref;
        Assert.Equal(3, _vm.FocusedTabCount);
        Assert.Equal("t3", Shown());
        var titles = PaletteTitles();
        Assert.Contains(Tr.Chord_NextTab, titles);
        Assert.Contains(Tr.Chord_PreviousTab, titles);

        await RunFromPaletteAsync(Tr.Chord_NextTab);
        Assert.Equal("t1", Shown()); // past the last: the first
        await RunFromPaletteAsync(Tr.Chord_PreviousTab);
        Assert.Equal("t3", Shown()); // before the first: the last
        await _vm.ShowNextTabAsync(-1);
        Assert.Equal("t2", Shown());

        await _vm.ShowTabNumberAsync(1);
        Assert.Equal("t1", Shown());
        var document = _store.Document;
        await _vm.ShowTabNumberAsync(4);
        await _vm.ShowTabNumberAsync(0);
        await _vm.ShowTabNumberAsync(1); // shown already: only focused
        Assert.Same(document, _store.Document);
    }

    [Fact]
    public async Task A_lone_pane_offers_no_tab_steps()
    {
        await InWorkspace("t1");
        _vm.SelectedNode = Row("t1");

        Assert.DoesNotContain(Tr.Chord_NextTab, PaletteTitles());
        var document = _store.Document;
        await _vm.ShowNextTabAsync(1);
        Assert.Same(document, _store.Document);

        // An empty pane, focused after a split: nothing to step through.
        await _vm.SplitFocusedAsync(SplitSide.Right);
        Assert.Equal(0, _vm.FocusedTabCount);
        document = _store.Document;
        await _vm.ShowNextTabAsync(1);
        await _vm.ShowNextTabAsync(-1);
        Assert.Same(document, _store.Document);
    }

    [Fact]
    public async Task At_the_most_panes_a_split_says_so_and_changes_nothing()
    {
        await InWorkspace("t1");
        _vm.SelectedNode = Row("t1");
        for (var i = 1; i < LayoutPresets.MaxPanes; i++)
            await _vm.SplitFocusedAsync(SplitSide.Right);
        Assert.Equal(LayoutPresets.MaxPanes, _vm.Slots.Count);
        var document = _store.Document;

        await _vm.SplitFocusedAsync(SplitSide.Bottom);

        Assert.Same(document, _store.Document);
        Assert.Equal(Fmt(Tr.Notice_MaxPanes, LayoutPresets.MaxPanes), _vm.Notices.Notice);
    }

    [Fact]
    public void The_sidebar_width_is_kept_rounded_and_within_its_bounds_and_written_only_when_it_changes()
    {
        Assert.Equal(SidebarWidths.Default, _vm.SidebarWidth);

        _vm.SaveSidebarWidth(SidebarWidths.Max + 500);
        Assert.Equal(SidebarWidths.Max, Stored.SidebarWidth);
        _vm.SaveSidebarWidth(SidebarWidths.Min - 50);
        Assert.Equal(SidebarWidths.Min, Stored.SidebarWidth);
        _vm.SaveSidebarWidth(301.6);
        Assert.Equal(302, Stored.SidebarWidth);
        Assert.Equal(302, _vm.SidebarWidth);

        Assert.False(Writes(() => _vm.SaveSidebarWidth(302.2))); // the same width once rounded
        Assert.True(Writes(() => _vm.SaveSidebarWidth(310)));

        _settings.Update(s => s with { SidebarWidth = 5000 }); // a hand-edited file
        Assert.Equal(SidebarWidths.Max, _vm.SidebarWidth);
    }

    [Fact]
    public void Hiding_and_folding_the_sidebar_are_kept_only_when_on_and_written_only_when_changed()
    {
        Assert.False(_vm.SidebarHidden);

        _vm.SaveSidebarHidden(true);
        Assert.True(Stored.SidebarHidden);
        Assert.True(_vm.SidebarHidden);
        Assert.False(Writes(() => _vm.SaveSidebarHidden(true)));
        _vm.SaveSidebarHidden(false);
        Assert.Null(Stored.SidebarHidden); // off is the default: not written as false

        _vm.SaveSidebarFolds(treeFolded: true, agentsFolded: false);
        Assert.Equal((true, null), (Stored.SidebarTreeFolded, Stored.SidebarAgentsFolded));
        Assert.Equal((true, false), (_vm.SidebarTreeFolded, _vm.SidebarAgentsFolded));
        Assert.False(Writes(() => _vm.SaveSidebarFolds(true, false)));
        Assert.True(Writes(() => _vm.SaveSidebarFolds(true, true)));
        Assert.Equal((true, true), (_vm.SidebarTreeFolded, _vm.SidebarAgentsFolded));
        _vm.SaveSidebarFolds(false, false);
        Assert.Equal((null, null), (Stored.SidebarTreeFolded, Stored.SidebarAgentsFolded));
    }
}
