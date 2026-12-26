using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Templates;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The template editor on saved templates (design 33 §4.5): name, description, agent, options and instructions, saved
/// on every connected computer; and choosing a saved template in New terminal › Agent.
/// </summary>
public sealed class TemplateEditorTests
{
    readonly List<SavedTemplate> _saved = [];
    readonly List<string> _deleted = [];
    bool _takes = true;

    TemplateEditorViewModel Editor(SavedTemplate? editing = null, params SavedTemplate[] existing) =>
        new(t => { if (_takes) _saved.Add(t); return Task.FromResult(_takes); },
            id => { if (_takes) _deleted.Add(id); return Task.FromResult(_takes); },
            existing, editing);

    static SavedTemplate Reviewer => new()
    {
        Id = "r1", Name = "Reviewer", Description = "Reviews a diff", Agent = "codex", Options = "-c a=b", Instructions = "Read only.", Updated = 5,
    };

    [Fact]
    public void A_new_template_starts_from_the_agent_and_options_chosen_in_New_terminal_an_edit_from_its_own()
    {
        TemplateEditorViewModel Started(SavedTemplate? editing) =>
            new(_ => Task.FromResult(true), _ => Task.FromResult(true), [], editing, "grok", "--model x");

        var fresh = Started(null);
        Assert.Equal("grok", fresh.Agent.Row.Agent);
        Assert.Equal("--model x", fresh.Options);

        var edit = Started(Reviewer with { Options = null });
        Assert.Equal("codex", edit.Agent.Row.Agent);
        Assert.Equal("", edit.Options);
    }

    [Fact]
    public async Task A_new_template_is_saved_with_a_new_id_and_its_fields_on_one_line()
    {
        var editor = Editor();
        editor.Name = " Reviewer\n";
        editor.Description = "Reviews\r\na diff";
        editor.Agent = AgentStart.All.Single(a => a.Row.Agent == "gemini");
        editor.Options = " --model\n pro ";
        editor.Instructions = "Read only.\nBe brief.\n";
        SavedTemplate? closed = null;
        editor.Closed += t => closed = t;

        await editor.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(_saved);
        Assert.Equal(("Reviewer", "Reviews a diff", "gemini", "--model pro", "Read only.\nBe brief."),
            (saved.Name, saved.Description, saved.Agent, saved.Options, saved.Instructions));
        Assert.Equal(32, saved.Id.Length);
        Assert.Same(saved, closed);
    }

    [Fact]
    public async Task An_edit_keeps_its_id_and_what_a_newer_build_added()
    {
        var extra = new Dictionary<string, System.Text.Json.JsonElement> { ["icon"] = System.Text.Json.JsonDocument.Parse("\"eye\"").RootElement };
        var editor = Editor(Reviewer with { Extra = extra }, Reviewer);
        Assert.Equal(("Reviewer", "codex", "-c a=b", "Read only."), (editor.Name, editor.Agent.Row.Agent, editor.Options, editor.Instructions));

        editor.Options = "";
        await editor.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(_saved);
        Assert.Equal("r1", saved.Id);
        Assert.Null(saved.Options);
        Assert.Same(extra, saved.Extra);
    }

    [Fact]
    public void A_name_another_template_has_is_refused_but_its_own_is_not()
    {
        var other = new SavedTemplate { Id = "t2", Name = "Tester", Agent = "claude" };

        var fresh = Editor(null, Reviewer, other);
        fresh.Name = "reviewer";
        Assert.Equal(Fmt(Tr.Template_NameTaken, "reviewer"), fresh.NameError);
        Assert.False(fresh.SaveCommand.CanExecute(null));

        var editing = Editor(Reviewer, Reviewer, other);
        Assert.Equal("", editing.NameError);
        Assert.True(editing.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Instructions_are_refused_for_an_agent_that_takes_no_task_as_it_starts()
    {
        var editor = Editor();
        editor.Name = "Kimi helper";
        editor.Agent = AgentStart.All.Single(a => a.Row.Agent == "kimi");
        Assert.True(editor.SaveCommand.CanExecute(null));

        editor.Instructions = "Be careful.";

        Assert.Equal(Fmt(Tr.Template_NoInstructions, "Kimi Code"), editor.InstructionsError);
        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Where_no_computer_keeps_it_the_editor_says_so_and_stays_open()
    {
        _takes = false;
        var editor = Editor();
        editor.Name = "Reviewer";
        var closed = false;
        editor.Closed += _ => closed = true;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Tr.Template_NotSaved, editor.Error);
        Assert.False(closed);
    }

    [Fact]
    public async Task Delete_is_for_a_template_being_edited()
    {
        Assert.False(Editor().DeleteCommand.CanExecute(null));
        var editor = Editor(Reviewer, Reviewer);

        await editor.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(["r1"], _deleted);
    }

    // ---- in New terminal › Agent ----

    static NewTerminalViewModel Dialog()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null)) { IsAgent = true, Folder = "/w" };
        dialog.SetAgents(null, windows: false);
        return dialog;
    }

    [Fact]
    public void Choosing_a_template_fills_in_its_agent_and_options_and_its_instructions_go_before_the_task()
    {
        var dialog = Dialog();
        dialog.SetSavedTemplates([Reviewer]);
        Assert.Null(dialog.SavedTemplate.Template);                       // none until chosen

        dialog.SavedTemplate = dialog.SavedTemplates[1];
        dialog.AgentTask = "check x.cs";

        Assert.Equal(("codex", "-c a=b"), (dialog.Agent.Template.Row.Agent, dialog.AgentOptions));
        var request = dialog.Build()!;
        Assert.Equal("Read only.\n\ncheck x.cs\n", request.File!.Text); // two paragraphs: a line break, so a task file
        Assert.Equal("Reviews a diff", dialog.SavedTemplateNote);
    }

    [Fact]
    public void A_template_whose_agent_takes_no_task_cannot_start_with_its_instructions()
    {
        var dialog = Dialog();
        dialog.SetSavedTemplates([new SavedTemplate { Id = "d", Name = "D", Agent = "kimi", Instructions = "Be careful." }]);

        dialog.SavedTemplate = dialog.SavedTemplates[1];

        Assert.Null(dialog.Build());
        Assert.Equal(Fmt(Tr.NewTerminal_AgentNoTask, "Kimi Code"), dialog.AgentProblem);
    }

    [Fact]
    public void The_list_set_again_keeps_the_choice_and_what_the_person_changed_and_one_just_saved_is_chosen()
    {
        var dialog = Dialog();
        dialog.SetSavedTemplates([Reviewer]);
        dialog.SavedTemplate = dialog.SavedTemplates[1];
        dialog.AgentOptions = "-c a=c";

        // Another device saved a template, and edited this one: the list follows, the person's options stay.
        var tester = new SavedTemplate { Id = "t2", Name = "Tester", Agent = "gemini" };
        dialog.SetSavedTemplates([Reviewer with { Description = "Reviews a diff, strictly", Updated = 9 }, tester]);
        Assert.Equal(("r1", "-c a=c"), (dialog.SavedTemplate.Template!.Id, dialog.AgentOptions));

        // One just made in the editor is chosen, its agent filled in.
        dialog.IsShell = true;
        dialog.SetSavedTemplates([Reviewer, tester], select: "t2");
        Assert.True(dialog.IsAgent);
        Assert.Equal("gemini", dialog.Agent.Template.Row.Agent);
    }

    [Fact]
    public void Plus_makes_one_and_the_pencil_edits_the_one_chosen()
    {
        var dialog = Dialog();
        var asked = new List<SavedTemplate?>();
        dialog.TemplateEditRequested += asked.Add;
        dialog.SetSavedTemplates([Reviewer]);
        Assert.False(dialog.EditTemplateCommand.CanExecute(null));

        dialog.NewTemplateCommand.Execute(null);
        dialog.SavedTemplate = dialog.SavedTemplates[1];
        dialog.EditTemplateCommand.Execute(null);

        Assert.Equal([null, "r1"], asked.Select(t => t?.Id));
    }
}
