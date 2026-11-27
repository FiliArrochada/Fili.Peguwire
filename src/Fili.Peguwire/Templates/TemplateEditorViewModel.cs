using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Templates;

/// <summary>
/// Makes a Herdr Core template, or edits one, on the computer <paramref name="actions"/> reach: its
/// name, description, command and instructions, written as <c>&lt;name&gt;.md</c> in that core's templates
/// folder. A template is edited under its own name (another name would be another file). Other
/// frontmatter lines the file has are kept.
/// </summary>
/// <param name="actions">That computer's core.</param>
/// <param name="editing">The template to edit; null for a new one.</param>
public sealed partial class TemplateEditorViewModel(ITerminalActions actions, string? editing = null) : ObservableObject
{
    IReadOnlyList<string> _taken = [];
    IReadOnlyList<string> _otherLines = [];

    /// <summary>A new template, not one read from its file.</summary>
    public bool IsNew => editing is null;

    public string Title => IsNew ? Tr.Template_New : Tr.Template_Edit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name = editing ?? "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _description = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _command = "";

    [ObservableProperty] private string _instructions = "";

    /// <summary>Where it is saved, on that computer; empty until found.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedAs))]
    private string _folder = "";

    public string SavedAs => Folder.Length > 0 ? Fmt(Tr.Template_SavedAs, TemplateFolder.FileOf(Folder, Name.Trim() is { Length: > 0 } n ? n : "…")) : "";

    /// <summary>Reading the folder or the file; nothing can be saved until it is done.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isSaving;

    /// <summary>The folder or the file could not be read: nothing can be saved.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _failed;

    [ObservableProperty] private string _error = "";

    /// <summary>Raised once: with the template's name when saved, null on Cancel.</summary>
    public event Action<string?>? Closed;

    bool _closed;

    void Close(string? saved)
    {
        if (_closed)
            return;
        _closed = true;
        Closed?.Invoke(saved);
    }

    /// <summary>Why the name can't be used; empty when it can, or is still empty.</summary>
    public string NameError
    {
        get
        {
            var name = Name.Trim();
            if (name.Length == 0)
                return "";
            if (!TemplateDocument.IsValidName(name))
                return Tr.Template_NameError;
            return IsNew && _taken.Contains(name, StringComparer.Ordinal) ? Fmt(Tr.Template_NameTaken, name) : "";
        }
    }

    partial void OnNameChanged(string value) => OnPropertyChanged(nameof(SavedAs));

    /// <summary>Finds the folder, the names taken (a new one) or the file (an edit).</summary>
    public async Task LoadAsync()
    {
        try
        {
            var (folder, error) = await actions.TemplateFolderAsync();
            if (folder is null)
            {
                Fail(error);
                return;
            }
            Folder = folder;
            if (editing is null)
            {
                _taken = [.. (await actions.TemplatesAsync()).Select(t => t.Name)];
                OnPropertyChanged(nameof(NameError));
                return;
            }
            var (template, readError) = await actions.ReadTemplateAsync(editing);
            if (template is null)
            {
                Fail(readError);
                return;
            }
            (Description, Command, Instructions, _otherLines) = (template.Description, template.Command, template.Instructions, template.OtherLines);
        }
        finally
        {
            IsLoading = false;
        }
    }

    void Fail(string? error)
    {
        Failed = true;
        Error = error ?? Tr.Template_NoFolder;
    }

    /// <summary>The template as it would be saved; null while something is missing or invalid.</summary>
    public TemplateDocument? Build()
    {
        var name = Name.Trim();
        // One line each: a line break would end the frontmatter value and start another key.
        var description = OneLine(Description);
        var command = OneLine(Command);
        if (name.Length == 0 || NameError.Length > 0 || description.Length == 0 || command.Length == 0)
            return null;
        return new TemplateDocument(name, description, command, Instructions) { OtherLines = _otherLines };
    }

    static string OneLine(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();

    bool CanSave() => !IsLoading && !IsSaving && !Failed && Build() is not null;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (Build() is not { } template)
            return;
        IsSaving = true;
        Error = "";
        try
        {
            if (await actions.SaveTemplateAsync(template) is { } error)
                Error = error;
            else
                Close(template.Name);
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Cancel() => Close(null);
}
