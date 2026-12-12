using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.NewTerminal;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Templates;

/// <summary>
/// Makes a saved template, or edits one (design 33 §4.5): its name, description, agent, options and instructions,
/// kept on every connected computer (<see cref="SavedTemplatesSync"/>). No folder and no computer: a template is
/// reused anywhere, the folder chosen when it starts.
/// </summary>
/// <param name="save">Saves it everywhere; false when no computer took it.</param>
/// <param name="delete">Deletes it everywhere, by id; false when no computer took it.</param>
/// <param name="existing">The templates there are now (a new one's name must not be one of theirs).</param>
/// <param name="editing">The template to edit; null for a new one.</param>
/// <param name="startAgent">A new one's agent, as New terminal has it chosen; null for the first.</param>
/// <param name="startOptions">A new one's options, as New terminal has them typed.</param>
public sealed partial class TemplateEditorViewModel(Func<SavedTemplate, Task<bool>> save, Func<string, Task<bool>> delete,
    IReadOnlyList<SavedTemplate> existing, SavedTemplate? editing = null, string? startAgent = null, string? startOptions = null) : ObservableObject
{
    /// <summary>A new template, not one being edited.</summary>
    public bool IsNew => editing is null;

    public string Title => IsNew ? Tr.Template_New : Tr.Template_Edit;

    /// <summary>Every agent Peguwire can start; one a saved template names that this build does not know is kept as it is.</summary>
    public IReadOnlyList<AgentTemplate> Agents { get; } = AgentStart.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name = editing?.Name ?? "";

    [ObservableProperty] private string _description = editing?.Description ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstructionsError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private AgentTemplate _agent = AgentStart.All.FirstOrDefault(a => a.Row.Agent == (editing is null ? startAgent : editing.Agent)) ?? AgentStart.All[0];

    [ObservableProperty] private string _options = (editing is null ? startOptions : editing.Options) ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstructionsError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _instructions = editing?.Instructions ?? "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DeleteCommand))]
    private bool _isSaving;

    [ObservableProperty] private string _error = "";

    /// <summary>Raised once: with the template when saved, null on Cancel or Delete.</summary>
    public event Action<SavedTemplate?>? Closed;

    bool _closed;

    void Close(SavedTemplate? saved)
    {
        if (_closed)
            return;
        _closed = true;
        Closed?.Invoke(saved);
    }

    /// <summary>Why the name can't be used: another template has it. Empty when it can, or is still empty.</summary>
    public string NameError =>
        Name.Trim() is { Length: > 0 } name
        && existing.Any(t => t.Id != editing?.Id && string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase))
            ? Fmt(Tr.Template_NameTaken, name) : "";

    /// <summary>Instructions for an agent that takes no task as it starts would never reach it.</summary>
    public string InstructionsError =>
        Instructions.Trim().Length > 0 && !Agent.TakesTask ? Fmt(Tr.Template_NoInstructions, Agent.Title) : "";

    /// <summary>The template as it would be saved; null while something is missing or invalid.</summary>
    public SavedTemplate? Build()
    {
        var name = OneLine(Name);
        if (name.Length == 0 || NameError.Length > 0 || InstructionsError.Length > 0)
            return null;
        // Kept: the id, and fields a newer build added.
        return (editing ?? new SavedTemplate { Id = SavedTemplate.NewId() }) with
        {
            Name = name,
            Description = OneLine(Description) is { Length: > 0 } d ? d : null,
            // An agent this build does not know stays the one it was until another is chosen.
            Agent = editing is { } e && AgentStart.All.All(a => a.Row.Agent != e.Agent) && Agent == AgentStart.All[0] ? e.Agent : Agent.Row.Agent,
            Options = OneLine(Options) is { Length: > 0 } o ? o : null,
            Instructions = Instructions.Trim() is { Length: > 0 } i ? i : null,
        };
    }

    static string OneLine(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    bool CanSave() => !IsSaving && Build() is not null;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (Build() is not { } template)
            return;
        IsSaving = true;
        Error = "";
        try
        {
            if (await save(template))
                Close(template);
            else
                Error = Tr.Template_NotSaved;
        }
        finally
        {
            IsSaving = false;
        }
    }

    bool CanDelete() => !IsNew && !IsSaving;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        if (editing is null)
            return;
        IsSaving = true;
        Error = "";
        try
        {
            if (await delete(editing.Id))
                Close(null);
            else
                Error = Tr.Template_NotSaved;
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Cancel() => Close(null);
}
