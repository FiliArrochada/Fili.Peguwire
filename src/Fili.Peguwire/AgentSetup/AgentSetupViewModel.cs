using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.AgentSetup;

/// <summary>What the person is shown before saying yes to a setup (D9).</summary>
public sealed record SetupPreview(string Title, string Body, IReadOnlyList<DiffLine> Diff, IReadOnlyList<string> Notes)
{
    /// <summary>The confirming button's words; null: *Set up*.</summary>
    public string? Action { get; init; }
}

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
        UpdateCanTeachAll();
    }

    /// <summary>Some agent here could be taught: *Teach all…* is offered (design 21 §10.5 Q3).</summary>
    [ObservableProperty] private bool _canTeachAll;

    internal void UpdateCanTeachAll() => CanTeachAll = Agents.Any(a => a.CanTeach);

    /// <summary>"Taught" or why not, after *Teach all…*; empty before.</summary>
    [ObservableProperty] private string _teachAllMessage = "";

    /// <summary>
    /// Teaches every agent here not yet taught, under one confirmation listing every file it writes. A skill
    /// changed by the person, or one already there, is left out.
    /// </summary>
    [RelayCommand]
    private async Task TeachAllAsync()
    {
        if (Places is not { } places)
            return;
        TeachAllMessage = "";
        var rows = Agents.Where(a => a.CanTeach).ToList();
        var changes = new List<SkillChange>();
        try
        {
            foreach (var row in rows)
                if ((await service.PlanTeachAsync(places, row.Agent)).Change is { } change)
                    changes.Add(change);
            if (changes.Count == 0)
                return;
            var preview = new SetupPreview(Tr.Teach_AllTitle, Fmt(Tr.Teach_AllBody, places.Reporter),
                TextDiff.Lines(null, service.SkillText), changes.Select(c => Fmt(Tr.Teach_Writes, c.Path)).ToList()) { Action = Tr.Teach_Go };
            if (!await confirm(preview))
                return;
            foreach (var change in changes)
                await service.TeachAsync(places, change);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            TeachAllMessage = Fmt(Tr.Setup_Failed, e.Message);
        }
        finally
        {
            foreach (var row in rows)
                await row.RefreshAsync();
            UpdateCanTeachAll();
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
    public static string TitleOf(SetupAgent agent) => SetupPlans.Kind(agent).Title;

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

        if (HasMcp)
            await RefreshMcpAsync(places);
        if (!HasSkill)
            return;
        Teach = await _computer.Service.TeachStateAsync(places, Agent);
        TeachText = Teach switch
        {
            TeachState.NotTaught => Tr.Teach_NotTaught,
            TeachState.Taught => Fmt(Tr.Teach_Taught, (await _computer.Service.TaughtVersionAsync(places, Agent))?.ToString(3) ?? "?"),
            TeachState.Outdated => Tr.Teach_Outdated,
            TeachState.Changed => Tr.Teach_Changed,
            _ => Tr.Setup_NotFound,
        };
        ShowsSkill = Teach != TeachState.NotFound;
        CanTeach = Teach == TeachState.NotTaught && !IsBusy;
        CanUpdateSkill = Teach == TeachState.Outdated && !IsBusy;
        CanRemoveSkill = Teach is TeachState.Taught or TeachState.Outdated or TeachState.Changed && !IsBusy;
        SkillAccessibleName = $"{Title}, {Tr.Teach_Skill}, {TeachText}";
    }

    // ---- Teach agents Peguwire (design 21 §10) ----------------------------------------------------

    /// <summary>The agent reads skills: the row has a skill line.</summary>
    public bool HasSkill => SkillPath.Length > 0;

    /// <summary>Where its skill goes, on that computer; empty when it reads none.</summary>
    public string SkillPath => _computer.Places?.SkillFile(Agent) ?? "";

    /// <summary>The skill line shows: the agent reads skills and is on that computer (its row says when it is not).</summary>
    [ObservableProperty] private bool _showsSkill;

    [ObservableProperty] private TeachState _teach = TeachState.NotFound;
    [ObservableProperty] private string _teachText = "";
    [ObservableProperty] private bool _canTeach;
    [ObservableProperty] private bool _canUpdateSkill;
    [ObservableProperty] private bool _canRemoveSkill;
    [ObservableProperty] private string _skillAccessibleName = "";

    /// <summary>Teaches this agent, or updates its skill: the file shown first, then written on yes.</summary>
    [RelayCommand]
    async Task TeachSkillAsync()
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            var (change, problem) = await _computer.Service.PlanTeachAsync(places, Agent);
            if (change is null)
            {
                Say(problem == SetupProblem.NotOurs ? Tr.Teach_NotOurs : problem == SetupProblem.Changed ? Fmt(Tr.Teach_ChangedSince, SkillPath) : "");
                return;
            }
            var preview = new SetupPreview(Fmt(Tr.Teach_Title, Title), Fmt(Tr.Teach_Body, Title, places.Reporter),
                TextDiff.Lines(change.Before, change.After), [Fmt(Tr.Teach_Writes, change.Path)]) { Action = Tr.Teach_Go };
            if (!await _computer.Confirm(preview))
                return;
            await _computer.Service.TeachAsync(places, change);
            Say(Fmt(Tr.Teach_Done, Title));
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            Say(Fmt(Tr.Setup_Failed, e.Message));
        }
        finally
        {
            IsBusy = false;
            await RefreshAsync();
            _computer.UpdateCanTeachAll();
        }
    }

    [RelayCommand]
    async Task RemoveSkillAsync()
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            if (await _computer.Service.UnteachAsync(places, Agent) == SetupProblem.Changed)
                Say(Fmt(Tr.Teach_ChangedSince, SkillPath));
        }
        catch (HerdrException e)
        {
            Say(Fmt(Tr.Setup_Failed, e.Message));
        }
        finally
        {
            IsBusy = false;
            await RefreshAsync();
            _computer.UpdateCanTeachAll();
        }
    }

    // ---- Peguwire's tools: its MCP server in the agent's settings (D104) ---------------------------

    /// <summary>Settings â€º Agents offers the server for this agent: the row has a tools line.</summary>
    public bool HasMcp => McpPath.Length > 0;

    /// <summary>The file the server is added to, on that computer; empty where it is not offered.</summary>
    public string McpPath => _computer.Places?.McpFile(Agent) ?? "";

    /// <summary>The tools line shows: offered, and the agent's settings file is there.</summary>
    [ObservableProperty] private bool _showsMcp;

    [ObservableProperty] private McpState _mcp = McpState.NotFound;
    [ObservableProperty] private string _mcpText = "";
    [ObservableProperty] private bool _canAddMcp;
    [ObservableProperty] private bool _canRemoveMcp;
    [ObservableProperty] private string _mcpAccessibleName = "";

    async Task RefreshMcpAsync(ComputerPlaces places)
    {
        Mcp = await _computer.Service.McpStateAsync(places, Agent);
        McpText = Mcp switch
        {
            McpState.NotAdded => Tr.Mcp_NotAdded,
            McpState.Added => Tr.Mcp_Added,
            McpState.Changed => Tr.Mcp_Changed,
            McpState.Theirs => Tr.Mcp_Theirs,
            _ => Tr.Setup_NotFound,
        };
        ShowsMcp = Mcp != McpState.NotFound;
        CanAddMcp = Mcp == McpState.NotAdded && !IsBusy;
        CanRemoveMcp = Mcp is McpState.Added or McpState.Changed && !IsBusy;
        McpAccessibleName = $"{Title}, {Tr.Mcp_Line}, {McpText}";
    }

    /// <summary>Adds Peguwire's MCP server: the change shown first, then made on yes.</summary>
    [RelayCommand]
    async Task AddMcpAsync()
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            var (change, problem) = await _computer.Service.PlanMcpAsync(places, Agent);
            if (change is null)
            {
                Say(problem switch
                {
                    SetupProblem.NotOurs or SetupProblem.AlreadySetUp => Tr.Mcp_NotOurs,
                    SetupProblem.Unreadable when await _computer.Service.McpStateAsync(places, Agent) == McpState.NotFound => Fmt(Tr.Mcp_NoFile, Title),
                    _ => Problem(problem, null),
                });
                return;
            }
            var preview = new SetupPreview(Fmt(Tr.Mcp_Title, Title), Fmt(Tr.Mcp_Body, Title, places.Reporter, McpPath),
                TextDiff.Lines(change.Change.Before, change.Change.After), []) { Action = Tr.Mcp_Go };
            if (!await _computer.Confirm(preview))
                return;
            await _computer.Service.AddMcpAsync(places, change);
            Say(Fmt(Tr.Mcp_Done, Title));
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
    async Task RemoveMcpAsync()
    {
        if (_computer.Places is not { } places || IsBusy)
            return;
        IsBusy = true;
        Say("");
        try
        {
            if (await _computer.Service.RemoveMcpAsync(places, Agent) == SetupProblem.Changed)
                Say(Fmt(Tr.Mcp_ChangedSince, McpPath));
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
