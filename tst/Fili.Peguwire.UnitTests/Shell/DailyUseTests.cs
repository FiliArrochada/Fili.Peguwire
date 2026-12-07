using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public class SeenTrackerTests
{
    readonly InlineDispatcher _ui = new();
    readonly HashSet<string> _unread = ["t1", "t2"];
    readonly List<string> _marked = [];
    readonly SeenTracker _tracker;

    public SeenTrackerTests() => _tracker = new SeenTracker(_ui.PostAfter, a => _unread.Contains(a), a =>
    {
        _marked.Add(a);
        _unread.Remove(a);
    });

    [Fact]
    public void Focus_held_for_a_second_marks_read()
    {
        _tracker.Focused("t1");

        Assert.Equal(SeenTracker.Dwell, Assert.Single(_ui.Due).Delay);
        _ui.FireDue();
        Assert.Equal(["t1"], _marked);
    }

    [Fact]
    public void Focus_that_moves_on_marks_nothing()
    {
        _tracker.Focused("t1");
        _tracker.Focused(null); // to the sidebar

        _ui.FireDue();
        Assert.Empty(_marked);
    }

    [Fact]
    public void A_window_in_the_background_marks_nothing()
    {
        _tracker.Focused("t1");
        _tracker.WindowActive(false);
        _ui.FireDue();
        Assert.Empty(_marked);

        _tracker.WindowActive(true);
        _ui.FireDue();
        Assert.Equal(["t1"], _marked);
    }

    [Fact]
    public void A_read_terminal_schedules_nothing_until_a_new_turn_ends()
    {
        _tracker.Focused("t3");
        Assert.Empty(_ui.Due);

        _unread.Add("t3"); // a turn ended while the person looks at it
        _tracker.TerminalsChanged();
        _ui.FireDue();
        Assert.Equal(["t3"], _marked);
    }

    [Fact]
    public void Marks_once_while_the_label_is_on_its_way()
    {
        var slow = new SeenTracker(_ui.PostAfter, a => _unread.Contains(a), _marked.Add); // label not back yet
        slow.Focused("t1");
        _ui.FireDue();

        slow.TerminalsChanged(); // another event before the label
        _ui.FireDue();

        Assert.Equal(["t1"], _marked);
    }

    [Fact]
    public void The_seen_label_is_the_turn()
    {
        Assert.Equal("12", TerminalLabels.Seen(T(turn: 12))[TerminalDisplayRules.SeenLabel]);
        Assert.Equal(("1", ""), (TerminalLabels.Pinned(true)[TerminalDisplayRules.PinnedLabel], TerminalLabels.Pinned(false)[TerminalDisplayRules.PinnedLabel]));
    }
}

public class NewTerminalViewModelTests
{
    static NewTerminalViewModel Dialog(Func<NewTerminalRequest, Task<string?>>? start = null) =>
        new([new("w-a", "api")], start ?? (_ => Task.FromResult<string?>(null)));

    [Fact]
    public void With_one_computer_the_dialog_does_not_ask_which()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null), computers: [new("local", "This computer", false)], computer: "local");

        Assert.False(dialog.ChoosesComputer);
        Assert.Null(dialog.Build()!.Computer);
    }

    [Fact]
    public void Choosing_another_computer_drops_this_ones_folder_and_its_templates()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false), new("profile:box", "box", true)], computer: "local");
        dialog.SetTemplates([new TemplateInfo { Name = "claude" }]);
        var asked = new List<string>();
        dialog.ComputerChanged += c => asked.Add(c.Key);
        Assert.True(dialog.ChoosesComputer && dialog.IsLocal && dialog.Folder.Length > 0);

        dialog.Computer = dialog.Computers[1];

        Assert.Equal(["profile:box"], asked);                    // its own templates are asked for
        Assert.Empty(dialog.Templates);
        Assert.False(dialog.IsLocal);
        Assert.Equal("", dialog.Folder);                         // a home folder here means nothing there
        Assert.Equal("profile:box", dialog.Build()!.Computer);

        dialog.Computer = dialog.Computers[0];
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), dialog.Folder);
    }

    [Fact]
    public void A_shell_in_no_workspace_by_default_and_in_one_when_chosen()
    {
        // No workspace unless one is chosen (owner, 2026-11-19), even with workspaces there.
        var dialog = Dialog();
        var request = dialog.Build()!;

        Assert.Null(request.Options.Argv);
        Assert.Null(request.Options.Line);
        Assert.Null(request.Options.Labels);
        Assert.Null(request.Workspace);

        dialog.Workspace = dialog.Workspaces.Single(w => w.Id == "w-a");
        var chosen = dialog.Build()!;

        Assert.Equal("w-a", chosen.Options.Labels![WorkspaceDocument.WorkspaceLabel]);
        Assert.Equal("w-a", chosen.Workspace);
    }

    [Fact]
    public void Templates_are_not_offered_while_herdr_core_cannot_start_one_on_windows()
    {
        // herdrdev/herdr-core#245: every template needs sh, which Windows lacks. Turned back on with its fix.
        var dialog = Dialog();
        dialog.SetTemplates([new TemplateInfo { Name = "claude" }]);

        dialog.IsTemplate = true;                                // the radio button, were it shown

        Assert.False(dialog.OffersTemplates);
        Assert.True(dialog.IsShell);
        Assert.Null(dialog.Build()!.Options.Argv);               // the shell, never a template
    }

    [Fact]
    public void A_template_runs_by_its_name_and_broken_ones_are_hidden()
    {
        var dialog = Dialog();
        dialog.SetTemplates([new TemplateInfo { Name = "broken", Error = "bad file" }, new TemplateInfo { Name = "claude" }]);
        dialog.Program = NewTerminalProgram.Template;

        Assert.Equal(["claude"], dialog.Templates.Select(t => t.Name));
        Assert.Equal(["claude"], dialog.Build()!.Options.Argv!);
    }

    [Fact]
    public void A_templates_task_follows_its_name()
    {
        // terminal.run: argv[0] names the template, the rest is its task, sent with its instructions.
        var dialog = Dialog();
        dialog.SetTemplates([new TemplateInfo { Name = "reviewer" }]);
        dialog.Program = NewTerminalProgram.Template;
        Assert.True(dialog.ShowsTemplateNote);

        dialog.TaskText = "  review src/x.rs ";
        Assert.Equal(["reviewer", "review src/x.rs"], dialog.Build()!.Options.Argv!);

        dialog.TaskText = "   ";
        Assert.Equal(["reviewer"], dialog.Build()!.Options.Argv!);
    }

    [Fact]
    public void No_templates_is_said_only_once_the_computer_answered()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null),
            computers: [new("local", "This computer", false), new("profile:box", "box", true)], computer: "local");
        Assert.False(dialog.NoTemplates);                       // still asking: no "none" yet

        dialog.SetTemplates([new TemplateInfo { Name = "broken", Error = "bad file" }]);
        Assert.True(dialog.NoTemplates);                        // only a broken one: none to use

        dialog.Computer = dialog.Computers[1];
        Assert.False(dialog.NoTemplates);                       // asking the other computer again

        dialog.SetTemplates([new TemplateInfo { Name = "reviewer" }]);
        Assert.False(dialog.NoTemplates);
        Assert.False(dialog.ShowsTemplateNote);                 // the shell is chosen
    }

    [Fact]
    public void A_command_needs_a_line()
    {
        var dialog = Dialog();
        dialog.Program = NewTerminalProgram.Command;
        Assert.Null(dialog.Build());
        Assert.False(dialog.StartCommand.CanExecute(null));

        dialog.CommandLine = "  npm run watch ";
        Assert.Equal("npm run watch", dialog.Build()!.Options.Line);
    }

    [Theory]
    [InlineData("api-agent", true)]
    [InlineData("", true)]
    [InlineData("Api", false)]
    [InlineData("has space", false)]
    [InlineData("a23456789012345678901234567890123", false)]
    public void Names_follow_the_core_rule(string name, bool ok)
    {
        var dialog = Dialog();
        dialog.Name = name;

        Assert.Equal(ok, dialog.Build() is not null);
        Assert.Equal(ok, dialog.NameError.Length == 0);
    }

    [Fact]
    public void Unassigned_sets_no_label()
    {
        var dialog = Dialog();
        dialog.Workspace = dialog.Workspaces[^1];

        var request = dialog.Build()!;
        Assert.Equal((null, null), (request.Workspace, request.Options.Labels));
    }

    [Fact]
    public async Task An_error_from_the_core_keeps_the_dialog_open()
    {
        var closed = new List<bool>();
        var dialog = Dialog(_ => Task.FromResult<string?>("name_taken (a live terminal has that name)"));
        dialog.Closed += closed.Add;

        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Empty(closed);
        Assert.StartsWith("name_taken", dialog.Error);
    }
}

public class CommandPaletteTests
{
    static PaletteCommand C(string title) => new(title, null, () => Task.CompletedTask);

    [Fact]
    public void Every_word_must_match_in_any_order_and_case()
    {
        var palette = new CommandPaletteViewModel();
        palette.Open([C("New terminal…"), C("Go to api-agent · t7"), C("Go to web · t9")]);

        palette.Query = "T7 go";

        Assert.Equal(["Go to api-agent · t7"], palette.Items.Select(i => i.Title));
        Assert.Same(palette.Items[0], palette.Selected);
    }

    [Fact]
    public void A_terminal_entry_is_found_by_its_state_though_the_title_leaves_it_to_the_tag()
    {
        var blocked = new Fili.Peguwire.Terminals.TerminalItemViewModel(TerminalDisplayRulesTests.T("t9", status: "blocked"));
        var palette = new CommandPaletteViewModel();
        palette.Open([C("New terminal…"), new("Go to web · t9", null, () => Task.CompletedTask, blocked)]);

        palette.Query = "needs";

        Assert.Equal(["Go to web · t9"], palette.Items.Select(i => i.Title));
    }

    [Fact]
    public async Task Enter_closes_and_runs_the_selection_and_arrows_wrap()
    {
        var ran = "";
        var palette = new CommandPaletteViewModel();
        palette.Open([new("a", null, () => { ran = "a"; return Task.CompletedTask; }), new("b", null, () => { ran = "b"; return Task.CompletedTask; })]);

        palette.Move(-1);
        await palette.RunSelectedAsync();

        Assert.Equal(("b", false), (ran, palette.IsOpen));
    }
}

public class PaneNoteTests
{
    static bool Shows(params object?[] values) =>
        ShellConverters.PaneNoteVisible.Convert(values, typeof(bool), null, System.Globalization.CultureInfo.InvariantCulture) is true;

    [Fact]
    public void The_waiting_note_gives_way_to_the_away_card()
    {
        Assert.True(Shows(true, false, false, false));   // waiting, this computer
        Assert.False(Shows(true, true, true, false));    // at the foot under the banner
        Assert.False(Shows(true, false, false, true));   // the pane's computer is away: its card says so
    }
}

public class ForgetTerminalTests
{
    [Fact]
    public void A_removed_terminal_leaves_every_pane_and_its_name()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "W", "t")
            .WithTab("w", "t", t => t.WithPreset(LayoutPresets.Columns).WithPane(0, "t3").WithPane(1, "t4"))
            with { Names = new Dictionary<string, string> { ["t3"] = "old", ["t4"] = "keep" } };

        var after = doc.ForgetTerminal("t3");

        Assert.Equal([null, "t4"], after.Find("w")!.FindTab("t")!.Panes);
        Assert.Equal(["t4"], after.Names.Keys);
    }

    [Fact]
    public void A_terminal_the_core_dropped_leaves_its_panes_so_a_new_one_given_its_address_does_not_inherit_them()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "W", "t")
            .WithTab("w", "t", t => t.WithPreset(LayoutPresets.Columns).WithPane(0, "t5").WithPane(1, "@other:t5"))
            with { Names = new Dictionary<string, string> { ["t5"] = "old shell", ["t9"] = "gone too" } };

        var after = doc.ForgetGone(_ => false);

        // Another computer's t5 is not this core's to judge.
        Assert.Equal([null, "@other:t5"], after.Find("w")!.FindTab("t")!.Panes);
        Assert.Empty(after.Names);
    }

    [Fact]
    public void Nothing_gone_is_the_same_document_so_nothing_is_written()
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", "W", "t").WithTab("w", "t", t => t.WithPane(0, "t5"));

        Assert.Same(doc, doc.ForgetGone(a => a == "t5"));
    }
}
