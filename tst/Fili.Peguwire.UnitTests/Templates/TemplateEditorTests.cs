using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Templates;

public sealed class TemplateDocumentTests
{
    [Fact]
    public void A_template_is_written_as_the_core_reads_it()
    {
        var template = new TemplateDocument("reviewer", "Reviews a diff", "claude --model opus", "Read only.\r\nReport findings.\n\n");

        Assert.Equal("---\nname: reviewer\ndescription: Reviews a diff\ncommand: claude --model opus\n---\nRead only.\nReport findings.\n", template.Render());
    }

    [Fact]
    public void Reading_keeps_the_core_settings_it_does_not_edit()
    {
        var text = "---\r\nname: reviewer\r\ndescription: Reviews: diffs\r\nsubmit: enter\r\ncommand: claude\r\n---\r\nRead only.\r\n";

        var template = TemplateDocument.Parse(text, "reviewer")!;

        Assert.Equal("Reviews: diffs", template.Description);       // split at the first colon only
        Assert.Equal("claude", template.Command);
        Assert.Equal("Read only.", template.Instructions);
        Assert.Equal(["submit: enter"], template.OtherLines);
        Assert.Equal("---\nname: reviewer\ndescription: Reviews: diffs\ncommand: claude\nsubmit: enter\n---\nRead only.\n", template.Render());
    }

    [Theory]
    [InlineData("name: x\n")]                       // no frontmatter
    [InlineData("---\nname: x\ncommand: y\n")]       // never closed
    public void A_file_the_core_cannot_read_is_not_edited(string text) =>
        Assert.Null(TemplateDocument.Parse(text, "x"));

    [Fact]
    public void A_file_without_a_name_is_named_by_its_file() =>
        Assert.Equal("fixer", TemplateDocument.Parse("---\ncommand: pi\n---\n", "fixer")!.Name);

    [Theory]
    [InlineData("reviewer", true)]
    [InlineData("impl-2.fast_x", true)]
    [InlineData("Reviewer", false)]
    [InlineData(".hidden", false)]
    [InlineData("../x", false)]
    [InlineData("a b", false)]
    [InlineData("", false)]
    public void A_name_is_a_plain_file_name(string name, bool valid) =>
        Assert.Equal(valid, TemplateDocument.IsValidName(name));
}

public sealed class TemplateFolderTests
{
    [Fact]
    public void Windows_keeps_templates_under_app_data()
    {
        Assert.Equal(@"C:\Users\ana\AppData\Roaming\herdr-core\templates", TemplateFolder.FromWindows("C:\\Users\\ana\\AppData\\Roaming\r\n"));
        Assert.Equal(@"C:\Users\ana\AppData\Roaming\herdr-core\templates\reviewer.md",
            TemplateFolder.FileOf(@"C:\Users\ana\AppData\Roaming\herdr-core\templates", "reviewer"));
    }

    [Fact]
    public void Elsewhere_under_the_config_folder()
    {
        Assert.Null(TemplateFolder.FromWindows("%APPDATA%\n"));   // sh echoes it as it is
        Assert.Equal("/home/ana/.config/herdr-core/templates", TemplateFolder.FromUnix("/home/ana/.config"));
        Assert.Equal("/home/ana/.config/herdr-core/templates/reviewer.md", TemplateFolder.FileOf("/home/ana/.config/herdr-core/templates", "reviewer"));
        Assert.Null(TemplateFolder.FromUnix(""));
    }
}

public sealed class TemplateEditorTests
{
    [Fact]
    public async Task A_new_template_needs_a_free_name_a_description_and_a_command()
    {
        var core = new TemplateCore { Templates = [new TemplateInfo { Name = "reviewer", Description = "d", Command = "c" }] };
        var editor = new TemplateEditorViewModel(core);
        await editor.LoadAsync();
        string? closed = "not yet";
        editor.Closed += name => closed = name;

        Assert.False(editor.SaveCommand.CanExecute(null));
        editor.Name = "reviewer";
        Assert.NotEqual("", editor.NameError);                  // taken
        editor.Name = "fixer";
        editor.Description = "Fixes a bug";
        editor.Command = "claude\n--model opus";                // one line in the file
        editor.Instructions = "Fix only what the task names.";
        Assert.Equal("", editor.NameError);
        Assert.EndsWith("fixer.md", editor.SavedAs.Split(' ').First(p => p.EndsWith(".md")));

        await editor.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(core.Saved);
        Assert.Equal(("fixer", "claude --model opus"), (saved.Name, saved.Command));
        Assert.Equal("fixer", closed);
    }

    [Fact]
    public async Task Editing_reads_the_file_and_keeps_its_other_settings()
    {
        var core = new TemplateCore { Files = { ["reviewer"] = new TemplateDocument("reviewer", "Reviews", "claude", "Read only.") { OtherLines = ["stop: esc"] } } };
        var editor = new TemplateEditorViewModel(core, "reviewer");
        await editor.LoadAsync();

        Assert.False(editor.IsNew);
        Assert.Equal(("Reviews", "claude", "Read only."), (editor.Description, editor.Command, editor.Instructions));
        editor.Command = "claude --model opus";
        await editor.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(core.Saved);
        Assert.Equal("claude --model opus", saved.Command);
        Assert.Equal(["stop: esc"], saved.OtherLines);
    }

    [Fact]
    public async Task Without_its_folder_nothing_can_be_saved()
    {
        var core = new TemplateCore { Folder = null };
        var editor = new TemplateEditorViewModel(core);
        await editor.LoadAsync();
        (editor.Name, editor.Description, editor.Command) = ("x", "y", "z");

        Assert.True(editor.Failed);
        Assert.NotEqual("", editor.Error);
        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_failed_save_stays_in_the_editor()
    {
        var core = new TemplateCore { SaveError = "io: denied" };
        var editor = new TemplateEditorViewModel(core);
        await editor.LoadAsync();
        (editor.Name, editor.Description, editor.Command) = ("x", "y", "z");
        var closed = false;
        editor.Closed += _ => closed = true;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal("io: denied", editor.Error);
        Assert.False(closed);
    }

    [Fact]
    public void A_saved_template_is_chosen_in_the_new_terminal_dialog()
    {
        var dialog = new NewTerminalViewModel([], _ => Task.FromResult<string?>(null));
        dialog.SetTemplates([new TemplateInfo { Name = "reviewer" }]);
        string? asked = "none";
        dialog.TemplateEditRequested += name => asked = name;

        Assert.False(dialog.IsTemplate);
        dialog.NewTemplateCommand.Execute(null);
        Assert.Null(asked);                                     // a new one
        dialog.EditTemplateCommand.Execute(null);
        Assert.Equal("reviewer", asked);

        dialog.SetTemplates([new TemplateInfo { Name = "fixer" }, new TemplateInfo { Name = "reviewer" }], select: "fixer");

        Assert.Equal("fixer", dialog.Template!.Name);
        Assert.Equal(NewTerminalViewModel.TemplatesOffered, dialog.IsTemplate);   // a template only while templates are offered
    }

    /// <summary>A core with a templates folder, its files and what was saved.</summary>
    sealed class TemplateCore : ITerminalActions
    {
        public string? Folder { get; init; } = "/home/ana/.config/herdr-core/templates";
        public IReadOnlyList<TemplateInfo> Templates { get; init; } = [];
        public Dictionary<string, TemplateDocument> Files { get; } = [];
        public List<TemplateDocument> Saved { get; } = [];
        public string? SaveError { get; init; }

        public Task<(string? Folder, string? Error)> TemplateFolderAsync() => Task.FromResult<(string?, string?)>((Folder, Folder is null ? "no folder" : null));

        public Task<(TemplateDocument? Template, string? Error)> ReadTemplateAsync(string name) =>
            Task.FromResult<(TemplateDocument?, string?)>(Files.TryGetValue(name, out var t) ? (t, null) : (null, "not_found"));

        public Task<string?> SaveTemplateAsync(TemplateDocument template)
        {
            if (SaveError is null)
                Saved.Add(template);
            return Task.FromResult(SaveError);
        }

        public Task<IReadOnlyList<TemplateInfo>> TemplatesAsync() => Task.FromResult(Templates);
        public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels) => Task.FromResult<string?>(null);
        public Task<string?> KeepAsync(string address, bool keep) => Task.FromResult<string?>(null);
        public Task<string?> EndAsync(string address) => Task.FromResult<string?>(null);
        public Task<string?> RemoveAsync(string address) => Task.FromResult<string?>(null);
        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options) => Task.FromResult<(string?, string?)>((null, "no"));
        public Task<string?> SendAsync(string address, string line) => Task.FromResult<string?>(null);
    }
}
