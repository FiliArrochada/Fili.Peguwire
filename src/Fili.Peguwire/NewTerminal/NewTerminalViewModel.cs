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
    /// <summary>A line run by the machine's shell.</summary>
    Command,
    /// <summary>An agent from its built-in template (design 33): a line built from its options and task.</summary>
    Agent,
}

/// <summary>
/// An agent the dialog offers, and whether the chosen computer has it: true, false (listed last, said so) or
/// null while that is being looked for.
/// </summary>
public sealed record AgentChoice(AgentTemplate Template, bool? Found)
{
    /// <summary>Its name, and that the computer lacks it when it does.</summary>
    public string Label => Found == false ? Fmt(Tr.NewTerminal_AgentNotFound, Template.Title) : Template.Title;

    /// <inheritdoc />
    public override string ToString() => Label;
}

/// <summary>A saved template the dialog offers (design 33 §4.5); a null one is none.</summary>
public sealed record SavedTemplateChoice(Templates.SavedTemplate? Template)
{
    public string Label => Template?.Name ?? Tr.NewTerminal_NoTemplate;

    /// <summary>Its description; empty for none.</summary>
    public string Description => Template?.Description ?? "";

    /// <inheritdoc />
    public override string ToString() => Label;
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

/// <summary>
/// A companion's plan the dialog opened with (FR-4, FR-32): what it fills in, and how Start is checked.
/// <paramref name="Confirm"/> takes whether the request is still the plan's (folder, command, computer) and
/// returns null to start, or why not; <paramref name="Withdraw"/> runs on Cancel. <paramref name="WhenWithdrawn"/>
/// calls back once if the plan is withdrawn while shown (the stop, its time running out), so the dialog closes.
/// </summary>
public sealed record ProposedStart(string ComputerKey, string Folder, string CommandLine, string Agent, string Task,
    Func<bool, string?> Confirm, Action Withdraw, Func<Action, IDisposable>? WhenWithdrawn = null);

/// <summary>
/// An agent to start on a piece of work (design 40 §4): its task filled in, and its folder when one is known. Only fills
/// the dialog: the person picks the agent, sees the line and starts it.
/// </summary>
public sealed record AgentTaskStart(string Task, string? Folder);

/// <summary>What the dialog asks for: the run options, and where to show the terminal.</summary>
/// <param name="Options">For <c>terminal.run</c>.</param>
/// <param name="Workspace">The workspace it joins (also its label), null for none.</param>
/// <param name="Computer">The computer it starts on (a <c>Machine</c> key); null: the one the dialog opened for.</param>
/// <param name="AsAdministrator">The shell becomes an administrator's, through <c>sudo</c> typed into it.</param>
/// <param name="File">Written into the folder first, through the core (an agent's long task, design 33 §4.3); nothing starts if that fails.</param>
public sealed record NewTerminalRequest(TerminalRunOptions Options, string? Workspace, string? Computer = null, bool AsAdministrator = false,
    TaskFile? File = null);

/// <summary>
/// The new-terminal dialog (P5): program (shell, an agent with its options and task, or command), folder, name,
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
    public NewTerminalViewModel(IReadOnlyList<WorkspaceChoice> workspaces, Func<NewTerminalRequest, Task<string?>> start,
        bool remote = false, IReadOnlyList<ComputerChoice>? computers = null, string? computer = null, TimeProvider? clock = null)
    {
        _start = start;
        // A task file is named once, when the dialog opens: what the dialog shows is what Start writes.
        _opened = (clock ?? TimeProvider.System).GetLocalNow();
        _agents = AgentStart.All.Select(a => new AgentChoice(a, null)).ToList();
        _agent = _agents[0];
        _savedTemplates = [new SavedTemplateChoice(null)];
        _savedTemplate = _savedTemplates[0];
        Computers = computers is { Count: > 1 } ? computers : [];
        _computer = Computers.FirstOrDefault(c => c.Key == computer) ?? Computers.FirstOrDefault();
        _isLocal = _computer is { } c ? !c.Remote : !remote;
        _folder = _isLocal ? Home : "";
        _workspaces = WithNone(workspaces);
        // No workspace unless one is chosen (owner, 2026-11-19): such a terminal is listed beside the workspaces
        // and opens in no split until it is opened or dropped into one.
        _workspace = _workspaces[^1];
    }

    static IReadOnlyList<WorkspaceChoice> WithNone(IReadOnlyList<WorkspaceChoice> workspaces) =>
        [.. workspaces, new WorkspaceChoice(null, Tr.Workspaces_None)];

    /// <summary>
    /// The chosen computer's workspaces (<see cref="ComputerChanged"/>): a terminal joins a workspace of the
    /// computer it starts on. The one chosen stays chosen when that computer has it (by id), else none.
    /// </summary>
    public void SetWorkspaces(IReadOnlyList<WorkspaceChoice> workspaces)
    {
        var chosen = Workspace.Id;
        Workspaces = WithNone(workspaces);
        Workspace = Workspaces.FirstOrDefault(w => w.Id == chosen) ?? Workspaces[^1];
    }

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>The computers to choose from; empty when there is only one (the section hides).</summary>
    public IReadOnlyList<ComputerChoice> Computers { get; }

    /// <summary>The dialog asks which computer.</summary>
    public bool ChoosesComputer => Computers.Count > 1;

    /// <summary>The computer it starts on (null without a choice).</summary>
    [ObservableProperty] private ComputerChoice? _computer;

    /// <summary>Another computer was chosen: its workspaces and agents are looked for again.</summary>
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
        // Which agents it has, and how its shell quotes, are looked for again (SetAgents).
        var chosenAgent = Agent.Template.Row.Agent;
        Agents = AgentStart.All.Select(a => new AgentChoice(a, null)).ToList();
        Agent = Agents.First(a => a.Template.Row.Agent == chosenAgent);
        AgentWindows = null;
        AgentNoAnswer = false;
        ComputerChanged?.Invoke(value);
    }

    /// <summary>The core runs on this machine: its folders can be picked here.</summary>
    [ObservableProperty] private bool _isLocal;

    /// <summary>Raised with true after the terminal started, false on Cancel.</summary>
    public event Action<bool>? Closed;

    /// <summary>The workspaces of the computer it starts on, then none.</summary>
    [ObservableProperty] private IReadOnlyList<WorkspaceChoice> _workspaces;

    /// <summary>The person's saved templates (design 33 §4.5), none first.</summary>
    [ObservableProperty] private IReadOnlyList<SavedTemplateChoice> _savedTemplates;

    /// <summary>The saved template chosen; its <see cref="SavedTemplateChoice.Template"/> is null for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedTemplateNote))]
    [NotifyCanExecuteChangedFor(nameof(EditTemplateCommand))]
    private SavedTemplateChoice _savedTemplate;

    /// <summary>What the chosen template is for; empty for none.</summary>
    public string SavedTemplateNote => SavedTemplate.Description;

    /// <summary>A template chosen fills in its agent and options; its instructions go before the task (<see cref="TaskSent"/>).</summary>
    partial void OnSavedTemplateChanged(SavedTemplateChoice value)
    {
        if (!_refreshing && value.Template is { } template)
        {
            if (Agents.FirstOrDefault(a => a.Template.Row.Agent == template.Agent) is { } agent)
                Agent = agent;
            AgentOptions = template.Options ?? "";
        }
        AgentPlanChanged();
    }

    /// <summary>
    /// The saved templates there are now: the one chosen stays chosen (by id); <paramref name="select"/> chooses that
    /// one (a template just saved), and Agent.
    /// </summary>
    public void SetSavedTemplates(IReadOnlyList<Templates.SavedTemplate> templates, string? select = null)
    {
        var chosen = select ?? SavedTemplate.Template?.Id;
        SavedTemplates = new[] { new SavedTemplateChoice(null) }.Concat(templates.Select(t => new SavedTemplateChoice(t))).ToList();
        var next = SavedTemplates.FirstOrDefault(c => c.Template is { } t && t.Id == chosen) ?? SavedTemplates[0];
        // The same template, its list merely set again (another device saved one): what the person changed stays.
        // One just saved is chosen anew, so its agent and options are filled in again.
        _refreshing = select is null && next.Template is { } same && same.Id == SavedTemplate.Template?.Id;
        try
        {
            SavedTemplate = next;
        }
        finally
        {
            _refreshing = false;
        }
        if (select is not null && next.Template is not null)
            Program = NewTerminalProgram.Agent;
    }

    bool _refreshing;

    /// <summary>The chosen template's instructions; null for none, or none given.</summary>
    string? Instructions => SavedTemplate.Template?.Instructions?.Trim() is { Length: > 0 } i ? i : null;

    /// <summary>What reaches the agent as its first message: the template's instructions, then the task.</summary>
    string TaskSent
    {
        get
        {
            var task = AgentTakesTask ? AgentTask : "";
            return Instructions is { } i ? (task.Trim() is { Length: > 0 } t ? i + "\n\n" + t : i) : task;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShell), nameof(IsCommand), nameof(IsAgent), nameof(CanBeAdministrator))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private NewTerminalProgram _program;

    // ---- an agent from its template (design 33 §4) ----

    readonly DateTimeOffset _opened;

    /// <summary>Every agent with a template, those the computer has first once that is known.</summary>
    [ObservableProperty] private IReadOnlyList<AgentChoice> _agents;

    /// <summary>The agent chosen.</summary>
    [ObservableProperty] private AgentChoice _agent;

    /// <summary>Options added after its program, as the person types them.</summary>
    [ObservableProperty] private string _agentOptions = "";

    /// <summary>Its first message, on its command line or in a task file.</summary>
    [ObservableProperty] private string _agentTask = "";

    /// <summary>The computer's shell is Windows' (cmd), as it answered; null until it has.</summary>
    [ObservableProperty] private bool? _agentWindows;

    partial void OnAgentChanged(AgentChoice value) => AgentPlanChanged();
    partial void OnAgentOptionsChanged(string value) => AgentPlanChanged();
    partial void OnAgentTaskChanged(string value) => AgentPlanChanged();
    partial void OnAgentWindowsChanged(bool? value) => AgentPlanChanged();
    partial void OnAgentNoAnswerChanged(bool value) => AgentPlanChanged();

    /// <summary>The computer did not say which system it runs: no line can be quoted for its shell.</summary>
    [ObservableProperty] private bool _agentNoAnswer;
    partial void OnFolderChanged(string value) => AgentPlanChanged();

    void AgentPlanChanged()
    {
        OnPropertyChanged(nameof(AgentLine));
        OnPropertyChanged(nameof(AgentFileNote));
        OnPropertyChanged(nameof(AgentProblem));
        OnPropertyChanged(nameof(AgentTakesTask));
        OnPropertyChanged(nameof(AgentNoTaskNote));
        OnPropertyChanged(nameof(AgentChecking));
        StartCommand.NotifyCanExecuteChanged();
        EditAsCommandCommand.NotifyCanExecuteChanged();
    }

    public bool IsAgent { get => Program == NewTerminalProgram.Agent; set { if (value) Program = NewTerminalProgram.Agent; } }

    /// <summary>The computer has not said yet which agents it has and which shell it runs a line in.</summary>
    public bool AgentChecking => AgentWindows is null && !AgentNoAnswer;

    /// <summary>The chosen agent takes a task as it starts (proved live, design 33 §5.1).</summary>
    public bool AgentTakesTask => Agent.Template.TakesTask;

    /// <summary>Why the task box is off for the chosen agent; empty when it is on.</summary>
    public string AgentNoTaskNote => AgentTakesTask ? "" : Fmt(Tr.NewTerminal_AgentNoTask, Agent.Template.Title);

    (AgentStartPlan? Plan, string? Error) PlanAgent() => AgentWindows is { } windows
        ? AgentStart.Plan(Agent.Template, AgentOptions, TaskSent, windows, Folder.Trim().Length > 0, _opened)
        : (null, null);

    /// <summary>The line its computer's shell will run, word for word (design 33 §4.2); empty while there is none.</summary>
    public string AgentLine => PlanAgent().Plan?.Line ?? "";

    /// <summary>Where the task is written first, when it is (§4.3); empty when it goes on the line.</summary>
    public string AgentFileNote => PlanAgent().Plan?.File is { } file ? Fmt(Tr.NewTerminal_AgentTaskFile, file.Path) : "";

    /// <summary>Why it cannot start as it stands (options on several lines, a long task with no folder).</summary>
    public string AgentProblem => AgentNoAnswer ? Tr.NewTerminal_AgentNoAnswer : PlanAgent().Error ?? "";

    bool CanEditAsCommand() => PlanAgent().Plan is { File: null };

    /// <summary>The agent's line becomes a command to change by hand (a line with a task file is not: the file goes with it).</summary>
    [RelayCommand(CanExecute = nameof(CanEditAsCommand))]
    private void EditAsCommand()
    {
        if (PlanAgent().Plan is { File: null } plan)
        {
            CommandLine = plan.Line;
            Program = NewTerminalProgram.Command;
        }
    }

    /// <summary>Raised after an agent started from its template: what to remember for that computer (§4.4).</summary>
    public event Action<Settings.AgentStartMemory>? AgentStarted;

    /// <summary>What this start is remembered as: the agent, its options and folder (never the task).</summary>
    public Settings.AgentStartMemory Remembered =>
        new(Agent.Template.Row.Agent, AgentOptions.Trim() is { Length: > 0 } o ? o : null, Folder.Trim() is { Length: > 0 } f ? f : null);

    /// <summary>
    /// The last agent started on the chosen computer from this device, filled in again (§4.4): the agent, its
    /// options, its folder. <paramref name="choose"/>: the dialog opens on Agent, as it was used last there.
    /// </summary>
    public void Recall(Settings.AgentStartMemory? memory, bool choose)
    {
        if (memory is null || Agents.FirstOrDefault(a => a.Template.Row.Agent == memory.Agent) is not { } agent)
            return;
        Agent = agent;
        AgentOptions = memory.Options ?? "";
        if (memory.Folder is { Length: > 0 } folder)
            Folder = folder;
        if (choose)
            Program = NewTerminalProgram.Agent;
    }

    /// <summary>The dialog on Agent with <paramref name="start"/>'s task, and its folder when it has one (design 40 §4).</summary>
    public void StartOn(AgentTaskStart start)
    {
        Program = NewTerminalProgram.Agent;
        AgentTask = start.Task;
        if (start.Folder is { Length: > 0 } folder)
            Folder = folder;
    }

    /// <summary>
    /// The chosen computer answered: which agents it has (by Settings › Agents' finding; null when it could not
    /// say) and whether its shell is Windows'. Those it has come first; the one chosen stays chosen.
    /// </summary>
    public void SetAgents(IReadOnlySet<string>? found, bool windows)
    {
        var chosen = Agent.Template.Row.Agent;
        Agents = AgentStart.All
            .Select(a => new AgentChoice(a, found?.Contains(a.Row.Agent)))
            .OrderBy(a => a.Found == false)
            .ToList();
        Agent = Agents.First(a => a.Template.Row.Agent == chosen);
        AgentWindows = windows;
    }

    /// <summary>
    /// The person asked to make a saved template (null) or edit the chosen one; the list is set again after
    /// (<see cref="SetSavedTemplates"/>, selecting it).
    /// </summary>
    public event Action<Templates.SavedTemplate?>? TemplateEditRequested;

    [RelayCommand]
    private void NewTemplate() => TemplateEditRequested?.Invoke(null);

    bool CanEditTemplate() => SavedTemplate.Template is not null;

    [RelayCommand(CanExecute = nameof(CanEditTemplate))]
    private void EditTemplate()
    {
        if (SavedTemplate.Template is { } t)
            TemplateEditRequested?.Invoke(t);
    }

    /// <summary>A line for the shell to run, typed under Shell; empty, the shell itself starts.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private string _commandLine = "";

    // Under Shell, a line typed makes it a command and an emptied one the shell again; an agent stays an agent.
    partial void OnCommandLineChanged(string value)
    {
        if (Program != NewTerminalProgram.Agent)
            Program = value.Trim().Length > 0 ? NewTerminalProgram.Command : NewTerminalProgram.Shell;
    }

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

    /// <summary>Start the shell as an administrator (<c>sudo</c>, typed into it once it runs).</summary>
    [ObservableProperty] private bool _asAdministrator;

    /// <summary>Only the shell with no command can: an agent or a command is the core's to start as it says.</summary>
    public bool CanBeAdministrator => Program == NewTerminalProgram.Shell;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _isStarting;

    /// <summary>Shell is chosen, with or without a command line under it.</summary>
    public bool IsShell
    {
        get => Program != NewTerminalProgram.Agent;
        set { if (value) Program = CommandLine.Trim().Length > 0 ? NewTerminalProgram.Command : NewTerminalProgram.Shell; }
    }

    /// <summary>A command line runs: Shell is chosen and a line typed under it.</summary>
    public bool IsCommand { get => Program == NewTerminalProgram.Command; set { if (value) Program = NewTerminalProgram.Command; } }

    /// <summary>Why the name can't be used; empty when it can (or is left empty).</summary>
    public string NameError => Name.Trim() is { Length: > 0 } n && !NamePattern.IsMatch(n) ? Tr.NewTerminal_NameError : "";

    /// <summary>The request, or null while something is missing or invalid.</summary>
    public NewTerminalRequest? Build()
    {
        if (NameError.Length > 0)
            return null;
        IReadOnlyList<string>? argv = null;
        string? line = null;
        TaskFile? file = null;
        switch (Program)
        {
            case NewTerminalProgram.Agent when PlanAgent().Plan is { } plan:
                (line, file) = (plan.Line, plan.File);
                break;
            case NewTerminalProgram.Agent:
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
        return new NewTerminalRequest(options, Workspace.Id, Computer?.Key, AsAdministrator && CanBeAdministrator, file);
    }

    /// <summary>The companion's plan this dialog shows, until it is confirmed, changed or gone.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartsOnEnter), nameof(IsProposed), nameof(ProposalNote), nameof(ProposalTask))]
    private ProposedStart? _proposed;

    /// <summary>Enter starts the terminal, except for a companion's plan: only the button does (FR-32, no default button).</summary>
    public bool StartsOnEnter => Proposed is null;

    public bool IsProposed => Proposed is not null;

    public string ProposalNote => Proposed is { } p ? Fmt(Tr.Companion_ProposedStart, p.Agent) : "";

    /// <summary>The plan's task, shown whole (it is also inside the command line).</summary>
    public string ProposalTask => Proposed?.Task ?? "";

    /// <summary>
    /// Fills the dialog from a companion's plan: a command, its folder and computer. Nothing starts until Start;
    /// the plan is confirmed then, if what Start would run is still the plan, else it is the person's own.
    /// </summary>
    public void Propose(ProposedStart plan)
    {
        if (Computers.FirstOrDefault(c => c.Key == plan.ComputerKey) is { } computer)
            Computer = computer;
        Program = NewTerminalProgram.Command;
        CommandLine = plan.CommandLine;
        Folder = plan.Folder;
        Proposed = plan;
        _listening = plan.WhenWithdrawn?.Invoke(() =>
        {
            if (Proposed != plan)
                return;
            Forget();
            Closed?.Invoke(false);
        });
    }

    IDisposable? _listening;

    /// <summary>The plan is no longer this dialog's: it stops listening for its withdrawal.</summary>
    void Forget()
    {
        _listening?.Dispose();
        _listening = null;
        Proposed = null;
    }

    bool StillThePlan(NewTerminalRequest request, ProposedStart plan) =>
        request.Options.Line == plan.CommandLine && request.Options.Cwd == plan.Folder
        && (request.Computer is null || request.Computer == plan.ComputerKey);

    bool CanStart() => !IsStarting && Build() is not null;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (Build() is not { } request)
            return;
        if (Proposed is { } plan)
        {
            // The press is the confirmation (D36): the plan's own, used once; a changed request is the person's own.
            Forget();
            if (plan.Confirm(StillThePlan(request, plan)) is { } refused)
            {
                // The plan's command goes with it: a second press must not run it as the person's own.
                CommandLine = "";
                // Not the shell either: an empty command runs nothing until the person types or chooses again.
                Program = NewTerminalProgram.Command;
                Error = refused;
                return;
            }
        }
        IsStarting = true;
        Error = "";
        try
        {
            if (await _start(request) is { } error)
                Error = error;
            else
            {
                if (IsAgent)
                    AgentStarted?.Invoke(Remembered);
                Closed?.Invoke(true);
            }
        }
        finally
        {
            IsStarting = false;
            StartCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        var plan = Proposed;
        Forget();
        plan?.Withdraw();
        Closed?.Invoke(false);
    }
}
