using System.Text.Json;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>A sidebar row's menu (P13): what each entry offers, when it is on, which one is checked, and what it does.</summary>
public sealed partial class MainViewModelTests
{
    void Show(params Terminal[] terminals) => _terminals.Sync(terminals.ToDictionary(t => t.Address));

    async Task LayoutFromANewerBuildAsync()
    {
        _documents.Write(JsonDocument.Parse("""{"v":2}""").RootElement);
        await _store.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(_vm.IsLayoutReadOnly);
    }

    [Fact]
    public async Task A_plain_live_terminals_menu_offers_what_it_can_do_and_checks_its_workspaces_look()
    {
        await InWorkspace("t1");

        var menu = _vm.RowMenu(Row("t1"))!;

        Assert.True(Entry(menu, Tr.Menu_OpenAsTab).Enabled);
        Assert.False(Entry(menu, Tr.Palette_MarkRead).Enabled); // nothing unread
        Assert.Equal(MenuGlyph.PinOutline, Entry(menu, Tr.Menu_Pin).Glyph);
        Assert.True(Entry(menu, Tr.Menu_Rename).Enabled);
        Assert.True(Entry(menu, Tr.Role_Menu).Enabled);
        var keep = Entry(menu, Tr.Menu_Keep);
        Assert.Equal((true, MenuGlyph.ShieldOutline), (keep.Enabled, keep.Glyph));
        var colours = Entry(menu, Tr.Menu_TerminalColours);
        Assert.True(colours.Enabled);
        Assert.Equal(new[] { Tr.Menu_AsItsWorkspace }.Concat(TerminalSchemes.All), colours.Children!.Select(c => c.Header));
        Assert.Equal([MenuGlyph.Check], colours.Children!.Where(c => c.Glyph == MenuGlyph.Check).Select(c => c.Glyph));
        Assert.Equal(MenuGlyph.Check, colours.Children![0].Glyph);
        var sizes = Entry(menu, Tr.Settings_FontSize);
        Assert.True(sizes.Enabled);
        Assert.Equal(MenuGlyph.Check, sizes.Children![0].Glyph);
        Assert.Equal(MainViewModel.FontSizes.Count + 1, sizes.Children!.Count);
        Assert.Single(sizes.Children!, c => c.Glyph == MenuGlyph.Check);
        // Live: not started again, and no reason given for it.
        var again = Entry(menu, Tr.Menu_StartAgain);
        Assert.Equal((false, null), (again.Enabled, again.DisabledWhy));
        // No reporting agent: nothing about one.
        Assert.DoesNotContain(menu, e => e.Header == Tr.Agent_Details);
        Assert.DoesNotContain(menu, e => e.Header == Tr.Handoff_Menu);
    }

    [Fact]
    public async Task An_unread_pinned_kept_terminal_offers_to_read_unpin_and_stop_keeping_and_each_does_it()
    {
        Show(T("t1", turn: 3, pinned: true) with { Keep = true });

        var menu = _vm.RowMenu(Row("t1"))!;

        Assert.True(Entry(menu, Tr.Palette_MarkRead).Enabled);
        Assert.Equal(MenuGlyph.PinOffOutline, Entry(menu, Tr.Menu_Unpin).Glyph);
        Assert.Equal(MenuGlyph.ShieldOffOutline, Entry(menu, Tr.Menu_StopKeeping).Glyph);

        await Entry(menu, Tr.Palette_MarkRead).Run!();
        await Entry(menu, Tr.Menu_Unpin).Run!();
        await Entry(menu, Tr.Menu_StopKeeping).Run!();

        Assert.Equal([("t1", TerminalDisplayRules.SeenLabel, "3"), ("t1", TerminalDisplayRules.PinnedLabel, "")],
            _actions.Labelled.Select(l => (l.Address, l.Labels.Single().Key, l.Labels.Single().Value)));
        Assert.Equal([("t1", false)], _actions.Kept);
    }

    [Fact]
    public async Task A_role_is_asked_starting_from_the_one_it_has_and_given_as_a_label()
    {
        Show(T("t1") with { Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } }, T("t2"));
        Answering("builder", "lead2");

        await Entry(_vm.RowMenu(Row("t1"))!, Tr.Role_Menu).Run!();
        await Entry(_vm.RowMenu(Row("t2"))!, Tr.Role_Menu).Run!();

        Assert.Equal([(Tr.Role_Title, "lead"), (Tr.Role_Title, "")], _view.Prompted);
        Assert.Equal([("t1", "builder"), ("t2", "lead2")],
            _actions.Labelled.Select(l => (l.Address, l.Labels[TerminalRoles.Label])));
    }

    [Fact]
    public async Task A_rename_is_asked_starting_from_the_name_shown()
    {
        await InWorkspace("t1");
        // No answer queued: the question is cancelled.

        await Entry(_vm.RowMenu(Row("t1"))!, Tr.Menu_Rename).Run!();

        Assert.Equal([(Tr.Menu_RenameTerminal, Row("t1").Title)], _view.Prompted);
    }

    [Fact]
    public void An_ended_terminal_takes_no_role_and_cannot_be_kept()
    {
        Show(T("t1", state: TerminalStates.Finished));

        var menu = _vm.RowMenu(Row("t1"))!;

        Assert.False(Entry(menu, Tr.Role_Menu).Enabled);
        Assert.False(Entry(menu, Tr.Menu_Keep).Enabled);
    }

    [Fact]
    public async Task A_terminals_own_look_is_the_one_checked()
    {
        await InWorkspace("t1");
        var scheme = TerminalSchemes.All[^1];

        await Entry(_vm.RowMenu(Row("t1"))!, Tr.Menu_TerminalColours).Children!.Single(c => c.Header == scheme).Run!();
        await Entry(_vm.RowMenu(Row("t1"))!, Tr.Settings_FontSize).Children!.Single(c => c.Header == 12.0.ToString(System.Globalization.CultureInfo.CurrentCulture)).Run!();

        var menu = _vm.RowMenu(Row("t1"))!;
        var colours = Entry(menu, Tr.Menu_TerminalColours).Children!;
        Assert.Equal([scheme], colours.Where(c => c.Glyph == MenuGlyph.Check).Select(c => c.Header));
        var sizes = Entry(menu, Tr.Settings_FontSize).Children!;
        Assert.Equal(["12"], sizes.Where(c => c.Glyph == MenuGlyph.Check).Select(c => c.Header));

        // Back to its workspace's: that one is checked again.
        await colours[0].Run!();
        await sizes[0].Run!();
        Assert.Null(_vm.LookOf(Row("t1"))?.Scheme);
        Assert.Null(_vm.LookOf(Row("t1"))?.FontSize);
    }

    [Fact]
    public async Task With_a_layout_from_a_newer_build_nothing_in_the_layout_is_offered_and_a_workspace_has_no_menu()
    {
        var w = await InWorkspace("t1");
        await LayoutFromANewerBuildAsync();

        var menu = _vm.RowMenu(Row("t1"))!;

        Assert.False(Entry(menu, Tr.Menu_OpenAsTab).Enabled);
        Assert.False(Entry(menu, Tr.Menu_Rename).Enabled);
        Assert.False(Entry(menu, Tr.Menu_TerminalColours).Enabled);
        Assert.False(Entry(menu, Tr.Settings_FontSize).Enabled);
        Assert.True(Entry(menu, Tr.Role_Menu).Enabled); // a label, not the layout's
        Assert.Null(_vm.RowMenu(new WorkspaceGroupViewModel(w)));
    }

    [Fact]
    public async Task A_reporting_agent_between_turns_offers_its_details_and_a_fresh_start_through_the_view()
    {
        // It reported, and no session it could resume is recorded: ended, Start again would say why not.
        Show(T("t1", reported: true) with
        {
            Labels = new Dictionary<string, string> { [AgentRecord.Label] = new AgentRecord { Agent = "claude", Seq = 1 }.ToLabel() },
        });
        Assert.NotNull(_vm.NotResumable(Row("t1")));

        var menu = _vm.RowMenu(Row("t1"))!;
        Assert.Null(Entry(menu, Tr.Menu_StartAgain).DisabledWhy); // live: Start again is simply not offered, with no reason
        await Entry(menu, Tr.Agent_Details).Run!();
        await Entry(menu, Tr.Handoff_Menu).Run!();

        Assert.Equal(["details:t1", "fresh:t1"], _view.Did);
    }

    [Fact]
    public async Task A_workspaces_menu_renames_from_its_name_checks_its_colours_and_starts_again_only_what_ended()
    {
        var w = await InWorkspace("t1");
        var group = new WorkspaceGroupViewModel(w) { Name = _store.Document.Find(w)!.Name };
        group.Terminals.Add(Row("t1"));
        var scheme = TerminalSchemes.All[^1];
        await _vm.SetSchemeAsync(w, scheme);
        Answering("Nightly");

        var menu = _vm.RowMenu(group)!;

        Assert.Equal([scheme], Entry(menu, Tr.Menu_TerminalColours).Children!.Where(c => c.Glyph == MenuGlyph.Check).Select(c => c.Header));
        Assert.False(Entry(menu, Tr.Menu_StartAllAgain).Enabled); // nothing ended
        await Entry(menu, Tr.Menu_Rename).Run!();
        Assert.Equal([(Tr.Menu_RenameWorkspace, group.Name)], _view.Prompted);
        Assert.Equal("Nightly", _store.Document.Find(w)!.Name);

        await Entry(menu, Tr.Menu_TerminalColours).Children![0].Run!();
        Assert.Equal(TerminalSchemes.All[0], _vm.SchemeOf(w));

        Show(T("t1", state: TerminalStates.Finished));
        group.Terminals.Clear();
        group.Terminals.Add(Row("t1"));
        Assert.True(Entry(_vm.RowMenu(group)!, Tr.Menu_StartAllAgain).Enabled);

        await Entry(menu, Tr.Menu_RemoveWorkspace).Run!();
        Assert.Null(_store.Document.Find(w));
    }
}
