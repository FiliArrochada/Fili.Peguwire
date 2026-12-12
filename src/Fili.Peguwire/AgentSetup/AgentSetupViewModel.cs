using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.AgentSetup;

/// <summary>What the person is shown before saying yes to a setup (D9).</summary>
public sealed record SetupPreview(string Title, string Body, IReadOnlyList<DiffLine> Diff, IReadOnlyList<string> Notes);

/// <summary>
/// Settings › Agents (docs/design/22 §L step 3): every computer in the window, each of its agents
/// with how its reporting stands, *Set up…* (after the change is shown and confirmed) and *Remove*.
/// These act at once on that computer, not on Save.
/// </summary>
public sealed partial class AgentSetupViewModel(
    IEnumerable<(string Name, IComputerFiles Files)> computers, IReporterBinaries binaries, Func<SetupPreview, Task<bool>> confirm) : ObservableObject
{
    /// <summary>Deletes this device's advice log (design 28 §3); null: none is kept here, and nothing is offered.</summary>
    public Func<Task>? ClearAdvice { get; init; }

    public bool CanClearAdvice => ClearAdvice is not null;

    /// <summary>"The advice log is cleared." once it is; empty before.</summary>
    [ObservableProperty] private string _adviceMessage = "";

    [RelayCommand]
    private async Task ClearAdviceLogAsync()
    {
        if (ClearAdvice is null)
            return;
        await ClearAdvice();
        AdviceMessage = Tr.Setup_AdviceCleared;
    }

    public ObservableCollection<ComputerSetupViewModel> Computers { get; } =
        new(computers.Select(c => new ComputerSetupViewModel(c.Name, new AgentSetupService(c.Files, binaries), confirm)));

    bool _loaded;

    /// <summary>Looks at every computer, the first time the tab is shown (each asks its own core).</summary>
    public Task LoadOnceAsync()
    {
        if (_loaded)
            return Task.CompletedTask;
        _loaded = true;
        return LoadAsync();
    }

    /// <summary>Looks at every computer (in turn: each asks its own core).</summary>
    public async Task LoadAsync()
    {
        foreach (var computer in Computers)
            await computer.LoadAsync();
    }
}

/// <summary>One computer's agents.</summary>
public sealed partial class ComputerSetupViewModel(string name, AgentSetupService service, Func<SetupPreview, Task<bool>> confirm) : ObservableObject
{
    public string Name { get; } = name;

    public ObservableCollection<AgentSetupRowViewModel> Agents { get; } = [];

    /// <summary>Why no agents are listed (looking, not connected, no reporter for its system); empty when they are.</summary>
    [ObservableProperty] private string _status = Tr.Setup_Looking;

    internal AgentSetupService Service => service;
    internal Func<SetupPreview, Task<bool>> Confirm => confirm;
    internal ComputerPlaces? Places { get; private set; }

    public async Task LoadAsync()
    {
        Status = Tr.Setup_Looking;
        Agents.Clear();
        try
        {
            if (await service.PlacesAsync() is not { } places)
            {
                Status = Tr.Setup_Unknown;
                return;
            }
            Places = places;
            if (!service.CanReport(places))
            {
                Status = Fmt(Tr.Setup_NoReporter, places.Rid);
                return;
            }
            foreach (var agent in Enum.GetValues<SetupAgent>())
            {
                var row = new AgentSetupRowViewModel(this, agent);
                Agents.Add(row);
                await row.RefreshAsync();
            }
            Status = "";
        }
        catch (HerdrException)
        {
            Status = Tr.Setup_NotConnected;
        }
    }
}

/// <summary>One agent on one computer.</summary>
public sealed partial class AgentSetupRowViewModel : ObservableObject
{
    readonly ComputerSetupViewModel _computer;

    public AgentSetupRowViewModel(ComputerSetupViewModel computer, SetupAgent agent)
    {
        _computer = computer;
        Agent = agent;
        Path = computer.Places?.SettingsFile(agent) ?? "";
    }

    public SetupAgent Agent { get; }

    /// <summary>The agent's own name (a product name: the same in every language).</summary>
    public string Title => TitleOf(Agent);

    /// <summary><paramref name="agent"/>'s own name, as Settings › Agents and New terminal › Agent show it.</summary>
    public static string TitleOf(SetupAgent agent) => agent switch
    {
        SetupAgent.Claude => "Claude Code",
        SetupAgent.Codex => "Codex",
        SetupAgent.Gemini => "Gemini CLI",
        SetupAgent.OpenCode => "OpenCode",
        SetupAgent.Copilot => "Copilot CLI",
        SetupAgent.Kilo => "Kilo CLI",
        SetupAgent.Qwen => "Qwen Code",
        SetupAgent.Droid => "Droid",
        SetupAgent.Grok => "Grok Build",
        SetupAgent.Kimi => "Kimi Code",
        SetupAgent.Vibe => "Mistral Vibe",
        SetupAgent.Cursor => "Cursor CLI",
        SetupAgent.Kiro => "Kiro CLI",
        SetupAgent.Pi => "Pi",
        SetupAgent.Junie => "Junie",
        SetupAgent.Goose => "Goose",
        SetupAgent.OpenHands => "OpenHands CLI",
        SetupAgent.Cline => "Cline",
        SetupAgent.Reasonix => "Reasonix",
        SetupAgent.Antigravity => "Antigravity CLI",
        SetupAgent.Hermes => "Hermes Agent",
        _ => agent.ToString(),
    };

    /// <summary>The file setup changes, on that computer.</summary>
    public string Path { get; }

    [ObservableProperty] private SetupState _state = SetupState.NotFound;
    [ObservableProperty] private string _stateText = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _hasMessage;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _canSetUp;
    [ObservableProperty] private bool _canRemove;

    /// <summary>Set up by an older build: *Update…* adds what this one sets up (design 27, Q4).</summary>
    [ObservableProperty] private bool _canUpdate;

    /// <summary>"Claude Code, reporting" and its file: what a screen reader hears for the row.</summary>
    [ObservableProperty] private string _accessibleName = "";

    public async Task RefreshAsync()
    {
        if (_computer.Places is not { } places)
            return;
        State = await _computer.Service.StateAsync(places, Agent);
        StateText = State switch
        {
            SetupState.NotSetUp => Tr.Setup_NotSetUp,
            SetupState.SetUp => Tr.Setup_SetUp,
            SetupState.Changed => Tr.Setup_Changed,
            SetupState.Outdated => Tr.Setup_Outdated,
            _ => Tr.Setup_NotFound,
        };
        CanSetUp = State == SetupState.NotSetUp && !IsBusy;
        CanUpdate = State == SetupState.Outdated && !IsBusy;
        CanRemove = State is SetupState.SetUp or SetupState.Changed or SetupState.Outdated && !IsBusy;
        AccessibleName = $"{Title}, {StateText}";
    }

    void Say(string message)
    {
        Message = message;
        HasMessage = message.Length > 0;
    }

    [RelayCommand]
    Task SetUpAsync() => ChangeAsync(update: false);

    /// <summary>
    /// Adds what this build sets up to a setup an older one made: shown and confirmed as a setup is, the
    /// change taken from the file as it is now (<see cref="AgentSetupService.PlanUpdateAsync"/>).
    /// </summary>
    [RelayCommand]
    Task UpdateAsync() => ChangeAsync(update: true);

    async Task ChangeAsync(bool update)
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            var plan = update ? await _computer.Service.PlanUpdateAsync(places, Agent) : await _computer.Service.PlanAsync(places, Agent);
            if (plan.Change is not { } change)
            {
                Say(Problem(plan.Problem, null));
                return;
            }
            var notes = new List<string>();
            // An update keeps the first setup's backup of the person's own file, and makes none.
            if (!update)
                notes.Add(change.Before is { Length: > 0 }
                    ? Fmt(Tr.Setup_ConfirmBackup, places.Join(places.Peguwire, "backup"))
                    : Tr.Setup_ConfirmNewFile);
            if (Agent == SetupAgent.Claude && change.Before?.Contains("\"statusLine\"", StringComparison.Ordinal) == true)
                notes.Add(Tr.Setup_StatusLineKept);
            if (Agent == SetupAgent.Codex)
                notes.Add(Tr.Setup_CodexTrust);
            if (Agent == SetupAgent.Hermes)
                notes.Add(Tr.Setup_HermesConsent);
            // The second file, word for word, as the change shows the first.
            if (!update && places.CompanionFile(Agent) is { } companion && SetupPlans.Companion(Agent, places.Reporter) is { } companionText)
                notes.Add(Fmt(Tr.Setup_ConfirmCompanion, companion, companionText.TrimEnd()));
            var preview = new SetupPreview(Fmt(update ? Tr.Setup_UpdateTitle : Tr.Setup_ConfirmTitle, Title),
                Fmt(Tr.Setup_ConfirmBody, places.Reporter, Path), TextDiff.Lines(change.Before, change.After), notes);
            if (!await _computer.Confirm(preview))
                return;
            if (update)
                await _computer.Service.ApplyUpdateAsync(places, Agent, change);
            else
                await _computer.Service.ApplyAsync(places, Agent, change);
            Say(Fmt(Tr.Setup_StartAgain, Title));
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            Say(Fmt(Tr.Setup_Failed, e.Message));
        }
        finally
        {
            IsBusy = false;
            await RefreshAsync();
        }
    }

    [RelayCommand]
    async Task RemoveAsync()
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            var problem = await _computer.Service.RemoveAsync(places, Agent);
            Say(problem == SetupProblem.None ? "" : Problem(problem, await _computer.Service.BackupOfAsync(places, Agent)));
        }
        catch (HerdrException e)
        {
            Say(Fmt(Tr.Setup_Failed, e.Message));
        }
        finally
        {
            IsBusy = false;
            await RefreshAsync();
        }
    }

    static string Problem(SetupProblem problem, string? backup) => problem switch
    {
        SetupProblem.AlreadySetUp => Tr.Setup_AlreadySetUp,
        SetupProblem.HooksInAnotherShape => Tr.Setup_OtherHooks,
        SetupProblem.NotOurs => Tr.Setup_NotOurs,
        SetupProblem.NotOnThisSystem => Tr.Setup_NotOnThisSystem,
        SetupProblem.Changed => backup is { } b ? Fmt(Tr.Setup_ChangedSince, b) : Tr.Setup_ChangedSinceNoBackup,
        _ => Tr.Setup_Unreadable,
    };
}
