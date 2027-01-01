using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Common;
using HerdrNet;
using static Fili.Peguwire.Common.ShellCommand;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The new-terminal dialog (P5): what it offers on each computer (its workspaces, the agents found there, the
/// saved templates), what this device remembers of the last agent started, and a shell started as an
/// administrator's. Where the terminal shows is the window's (<paramref name="start"/>). UI thread.
/// </summary>
/// <param name="start">Starts a request on a computer and shows it; an error to say, or null.</param>
/// <param name="showDialog">The view opens the dialog.</param>
/// <param name="showEditor">The view opens the template editor.</param>
public sealed class NewTerminalFlow(MachineRegistry computers, SettingsStore settings, IUiDispatcher ui, SavedTemplatesSync templates,
    Func<NewTerminalRequest, Machine, Task<string?>> start, Action<NewTerminalViewModel> showDialog,
    Action<TemplateEditorViewModel> showEditor, Action<string> showNotice)
{
    /// <summary>
    /// The new-terminal dialog on <paramref name="on"/>, filled from a companion's plan when there is one, or on Agent with
    /// a piece of work's task (<paramref name="work"/>, design 40 §4) after the last agent used there is recalled.
    /// </summary>
    public async Task OpenAsync(Machine on, ProposedStart? proposal, AgentTaskStart? work = null)
    {
        // Every connected computer may run it (it shows here either way); the focused terminal's first.
        var choices = computers.All.Where(m => m.Connection.IsConnected)
            .Select(m => new ComputerChoice(m.Key, m.Name, m.Active.IsRemote)).ToList();
        var dialog = new NewTerminalViewModel(WorkspaceChoices(on),
            request => start(request, computers.Find(request.Computer ?? "") ?? on), remote: on.Active.IsRemote,
            computers: choices, computer: on.Key);
        dialog.ComputerChanged += async choice =>
        {
            if (computers.Find(choice.Key) is not { } machine)
                return;
            // A terminal joins a workspace of the computer it starts on: that computer's are offered.
            dialog.SetWorkspaces(WorkspaceChoices(machine));
            dialog.Recall(settings.Current.AgentStarts?.GetValueOrDefault(machine.Key), choose: false);
            _ = FindAgentsAsync(dialog, choice, machine);
        };
        // Saved templates are every computer's: the list follows them while the dialog is open.
        dialog.SetSavedTemplates(templates.Shown);
        void TemplatesChanged() => ui.Post(() => dialog.SetSavedTemplates(templates.Shown));
        templates.Changed += TemplatesChanged;
        dialog.Closed += _ => templates.Changed -= TemplatesChanged;
        // A template is made or edited, kept on every connected computer; the list is set again after, choosing it.
        dialog.TemplateEditRequested += async editing =>
        {
            var editor = new TemplateEditorViewModel(templates.SaveAsync, templates.DeleteAsync, templates.Shown, editing,
                dialog.Agent?.Template.Row.Agent, dialog.AgentOptions);
            var closed = new TaskCompletionSource<SavedTemplate?>();
            editor.Closed += closed.SetResult;
            showEditor(editor);
            var saved = await closed.Task;
            dialog.SetSavedTemplates(templates.Shown, saved?.Id);
        };
        if (proposal is not null)
            dialog.Propose(proposal);
        else
            dialog.Recall(settings.Current.AgentStarts?.GetValueOrDefault(on.Key), choose: true);
        if (proposal is null && work is not null)
            dialog.StartOn(work);
        // This device remembers the last agent started on each computer (design 33 §4.4).
        dialog.AgentStarted += memory =>
        {
            var key = dialog.Computer?.Key ?? on.Key;
            settings.Update(s => s with { AgentStarts = new Dictionary<string, AgentStartMemory>(s.AgentStarts ?? []) { [key] = memory } });
        };
        showDialog(dialog);
        await FindAgentsAsync(dialog, dialog.Computer, on);
    }

    /// <summary>
    /// Tells the dialog which agents <paramref name="machine"/> has, as Settings › Agents finds them, and whether
    /// its shell is Windows' (design 33 §4.1). Only if <paramref name="choice"/> is still the dialog's computer:
    /// a slower answer for the one before must not land. A computer that cannot say leaves every agent offered,
    /// quoted for a POSIX shell only when it answered as one.
    /// </summary>
    static async Task FindAgentsAsync(NewTerminalViewModel dialog, ComputerChoice? choice, Machine machine)
    {
        IReadOnlySet<string>? found = null;
        bool? windows = null;
        try
        {
            var service = new AgentSetup.AgentSetupService(new AgentSetup.CoreComputerFiles(machine.Supervisor), NoReporters.Instance);
            if (await service.PlacesAsync() is { } places)
            {
                windows = places.Windows;
                var have = new HashSet<string>(StringComparer.Ordinal);
                foreach (var agent in AgentStart.All)
                    if (await service.StateAsync(places, agent.Setup) != AgentSetup.SetupState.NotFound)
                        have.Add(agent.Row.Agent);
                found = have;
            }
        }
        catch (Exception e) when (e is HerdrException or IOException or InvalidOperationException)
        {
            // Not found out: every agent stays offered.
        }
        // This computer's system is known without asking; another's only from its answer.
        if (windows is null && choice is not { Remote: true })
            windows = OperatingSystem.IsWindows();
        if (dialog.Computer != choice)
            return;
        if (windows is { } isWindows)
            dialog.SetAgents(found, isWindows);
        else
            dialog.AgentNoAnswer = true;
    }

    /// <summary>No reporter: the dialog only asks where things are and which agents are there.</summary>
    sealed class NoReporters : AgentSetup.IReporterBinaries
    {
        public static readonly NoReporters Instance = new();
        public byte[]? For(string rid) => null;
        public Version? Version => null;
    }

    /// <summary>The workspaces the new-terminal dialog offers on <paramref name="machine"/>: its own.</summary>
    static IReadOnlyList<WorkspaceChoice> WorkspaceChoices(Machine machine) =>
        machine.Store.Document.Workspaces.Select(w => new WorkspaceChoice(w.Id, w.Name)).ToList();

    /// <summary>
    /// Types into a shell just started the <c>sudo</c> that makes it an administrator's (<see cref="AdministratorLine"/>),
    /// once its computer's list says which shell it is. Nothing is typed when that never comes: a guess could
    /// be a command the shell does not know.
    /// </summary>
    public async Task BecomeAdministratorAsync(Machine on, string address)
    {
        if (await ShellOfAsync(on, address, TimeSpan.FromSeconds(5)) is not { } shell)
        {
            showNotice(Tr.NewTerminal_AsAdministratorUnknown);
            return;
        }

        if (await on.Actions.SendAsync(address, AdministratorLine(shell)) is { } failed)
            showNotice(failed);
    }

    /// <summary>The program a terminal runs, once its computer's list has it; null if it does not within <paramref name="wait"/>.</summary>
    static async Task<string?> ShellOfAsync(Machine on, string address, TimeSpan wait)
    {
        string? Found() => on.Terminals.Items.FirstOrDefault(t => t.Address == address)?.Terminal.Argv.FirstOrDefault();
        if (Found() is { } now)
            return now;
        var found = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check()
        {
            if (Found() is { } shell)
                found.TrySetResult(shell);
        }
        on.Terminals.Synced += Check;
        try
        {
            Check(); // a sync between the first look and the subscription
            return await found.Task.WaitAsync(wait);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            on.Terminals.Synced -= Check;
        }
    }

    /// <summary>
    /// What makes <paramref name="shell"/> an administrator's: on Windows the same shell under Windows' own
    /// <c>sudo</c> (its Inline mode keeps it in this terminal), elsewhere <c>sudo -s</c>, a root shell of the
    /// person's own kind. Leaving it (<c>exit</c>) comes back to the shell it was typed into.
    /// </summary>
    internal static string AdministratorLine(string shell) =>
        LooksWindows(shell) ? "sudo " + ProgramName(shell).ToLowerInvariant() : "sudo -s";

    /// <summary>A Windows program: a drive, a backslash or an .exe, or a shell only Windows starts by default (pwsh too: sudo pwsh works anywhere).</summary>
    static bool LooksWindows(string path) =>
        path.Contains('\\') || path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || (path.Length > 1 && path[1] == ':')
        || ProgramName(path).ToLowerInvariant() is "pwsh" or "powershell" or "cmd";
}
