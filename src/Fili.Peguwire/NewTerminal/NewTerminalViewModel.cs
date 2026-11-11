using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.NewTerminal;

/// <summary>What a new terminal runs.</summary>
public enum NewTerminalProgram
{
    /// <summary>The machine's shell.</summary>
    Shell,
    /// <summary>A core template, by name.</summary>
    Template,
    /// <summary>A line run by the machine's shell.</summary>
    Command,
}

/// <summary>A workspace the new terminal can join; a null id is none (unassigned).</summary>
public sealed record WorkspaceChoice(string? Id, string Name)
{
    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>A computer the new terminal can start on (docs/design/16): its key, name, and whether it is another machine.</summary>
public sealed record ComputerChoice(string Key, string Name, bool Remote)
{
    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>What the dialog asks for: the run options, and where to show the terminal.</summary>
/// <param name="Options">For <c>terminal.run</c>.</param>
/// <param name="Workspace">The workspace it joins (also its label), null for none.</param>
/// <param name="NewTab">Show it in a new tab instead of the focused pane.</param>
/// <param name="Computer">The computer it starts on (a <c>Machine</c> key); null: the one the dialog opened for.</param>
public sealed record NewTerminalRequest(TerminalRunOptions Options, string? Workspace, bool NewTab, string? Computer = null);

/// <summary>
/// The new-terminal dialog (P5, `06` §4.2): program (shell, template or command), folder, name,
/// workspace and where to open it. Start runs it through the given callback; an error from the core
/// (a name already taken, a folder that doesn't exist) stays in the dialog.
/// </summary>
public sealed partial class NewTerminalViewModel : ObservableObject
{
    static readonly Regex NamePattern = new("^[a-z0-9._-]{1,32}$", RegexOptions.CultureInvariant);

    readonly Func<NewTerminalRequest, Task<string?>> _start;

    /// <param name="remote">
    /// The core is on another machine: this machine's folders mean nothing there, so the folder starts
    /// empty (the core then uses the folder its <c>hc connect</c> runs in, the login's home over SSH) and
    /// there is no local folder picker.
    /// </param>
    /// <param name="computers">
    /// The connected computers it may start on, when there is more than one (docs/design/16); the
    /// dialog then asks, starting at <paramref name="computer"/>.
    /// </param>
    public NewTerminalViewModel(IReadOnlyList<WorkspaceChoice> workspaces, string? currentWorkspace, Func<NewTerminalRequest, Task<string?>> start,
        bool remote = false, IReadOnlyList<ComputerChoice>? computers = null, string? computer = null)
    {
        _start = start;
        Computers = computers is { Count: > 1 } ? computers : [];
        _computer = Computers.FirstOrDefault(c => c.Key == computer) ?? Computers.FirstOrDefault();
        _isLocal = _computer is { } c ? !c.Remote : !remote;
        _folder = _isLocal ? Home : "";
        Workspaces = [.. workspaces, new WorkspaceChoice(null, Tr.Workspaces_Unassigned)];
        _workspace = Workspaces.FirstOrDefault(w => w.Id == currentWorkspace) ?? Workspaces[0];
    }

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>The computers to choose from; empty when there is only one (the section hides).</summary>
    public IReadOnlyList<ComputerChoice> Computers { get; }

    /// <summary>The dialog asks which computer.</summary>
    public bool ChoosesComputer => Computers.Count > 1;

    /// <summary>The computer it starts on (null without a choice).</summary>
    [ObservableProperty] private ComputerChoice? _computer;

    /// <summary>Another computer was chosen: its templates are loaded again (<see cref="SetTemplates"/>).</summary>
    public event Action<ComputerChoice>? ComputerChanged;

    partial void OnComputerChanged(ComputerChoice? value)
    {
        if (value is null)
            return;
        // This machine's folders mean nothing on another: the home folder goes, or comes back.
        var wasDefault = Folder.Trim().Length == 0 || Folder == Home;
        IsLocal = !value.Remote;
        if (wasDefault)
            Folder = IsLocal ? Home : "";
        Template = null;
        Templates = [];
        ComputerChanged?.Invoke(value);
    }

    /// <summary>The core runs on this machine: its folders can be picked here.</summary>
    [ObservableProperty] private bool _isLocal;

    /// <summary>Raised with true after the terminal started, false on Cancel.</summary>
    public event Action<bool>? Closed;

    public IReadOnlyList<WorkspaceChoice> Workspaces { get; }

    /// <summary>Templates the core offers (those it can use).</summary>
    [ObservableProperty] private IReadOnlyList<TemplateInfo> _templates = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShell), nameof(IsTemplate), nameof(IsCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private NewTerminalProgram _program;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private TemplateInfo? _template;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private string _commandLine = "";

    /// <summary>
    /// On this machine, starts at the person's home folder: left empty, the core uses the folder of
    /// whatever connected to it (the app's own folder, through <c>hc connect</c>), which is never what
    /// anyone wants. On another machine it starts empty (see the constructor).
    /// </summary>
    [ObservableProperty] private string _folder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameError))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private string _name = "";

    [ObservableProperty] private WorkspaceChoice _workspace;
    [ObservableProperty] private bool _newTab;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _isStarting;

    public bool IsShell { get => Program == NewTerminalProgram.Shell; set { if (value) Program = NewTerminalProgram.Shell; } }
    public bool IsTemplate { get => Program == NewTerminalProgram.Template; set { if (value) Program = NewTerminalProgram.Template; } }
    public bool IsCommand { get => Program == NewTerminalProgram.Command; set { if (value) Program = NewTerminalProgram.Command; } }

    /// <summary>Why the name can't be used; empty when it can (or is left empty).</summary>
    public string NameError => Name.Trim() is { Length: > 0 } n && !NamePattern.IsMatch(n) ? Tr.NewTerminal_NameError : "";

    /// <summary>Loads the templates and drops those the core says are broken.</summary>
    public void SetTemplates(IReadOnlyList<TemplateInfo> templates)
    {
        Templates = [.. templates.Where(t => t.Error is null)];
        Template ??= Templates.FirstOrDefault();
    }

    /// <summary>The request, or null while something is missing or invalid.</summary>
    public NewTerminalRequest? Build()
    {
        if (NameError.Length > 0)
            return null;
        IReadOnlyList<string>? argv = null;
        string? line = null;
        switch (Program)
        {
            case NewTerminalProgram.Template when Template is { } t:
                argv = [t.Name];
                break;
            case NewTerminalProgram.Template:
                return null;
            case NewTerminalProgram.Command when CommandLine.Trim() is { Length: > 0 } l:
                line = l;
                break;
            case NewTerminalProgram.Command:
                return null;
        }

        var options = new TerminalRunOptions
        {
            Argv = argv,
            Line = line,
            Name = Name.Trim() is { Length: > 0 } n ? n : null,
            Cwd = Folder.Trim() is { Length: > 0 } f ? f : null,
            Labels = Workspace.Id is { } id ? new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = id } : null,
        };
        return new NewTerminalRequest(options, Workspace.Id, NewTab, Computer?.Key);
    }

    bool CanStart() => !IsStarting && Build() is not null;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (Build() is not { } request)
            return;
        IsStarting = true;
        Error = "";
        try
        {
            if (await _start(request) is { } error)
                Error = error;
            else
                Closed?.Invoke(true);
        }
        finally
        {
            IsStarting = false;
            StartCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(false);
}
