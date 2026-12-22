using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Common.ShellCommand;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What becomes of a terminal by the person's explicit word (ADR-0009): End, End and remove, Remove, *Start again*
/// and *Start fresh with handoff*, each only after its confirmation; and the removals Peguwire did not make
/// (<see cref="SayGone"/>). The new terminal of a start takes the old one's place in every layout that showed it.
/// </summary>
/// <param name="computers">Every computer, whose layouts may show a terminal of another.</param>
/// <param name="logger">The window's log.</param>
/// <param name="ownerOf">The computer a terminal is on.</param>
/// <param name="actionsOf">What runs, ends and removes on it.</param>
/// <param name="showError">Says something failed.</param>
/// <param name="showNotice">Says something, for a while (null: the usual while).</param>
/// <param name="startedFresh">Records that *Start fresh* was taken (design 28).</param>
/// <param name="replaceLoose">Puts a started terminal where the old one was shown on its own: computer, old, new.</param>
public sealed class TerminalLifecycle(MachineRegistry computers, ILogger logger, Func<TerminalItemViewModel, Machine> ownerOf,
    Func<TerminalItemViewModel, ITerminalActions> actionsOf, Action<string> showError, Action<string, TimeSpan?> showNotice,
    Action<TerminalItemViewModel> startedFresh, Action<Machine, string, string> replaceLoose)
{
    Machine OwnerOf(TerminalItemViewModel item) => ownerOf(item);
    ITerminalActions ActionsOf(TerminalItemViewModel item) => actionsOf(item);
    void ShowError(string text) => showError(text);
    void ShowNotice(string text, TimeSpan? showFor = null) => showNotice(text, showFor);

    /// <summary>
    /// The other computers whose layout shows <paramref name="address"/> of <paramref name="owner"/>, as another core's
    /// terminal (phase D), each with how it names an address of <paramref name="owner"/>'s (<see cref="PaneRef.Of"/>).
    /// </summary>
    IEnumerable<(Machine Other, Func<string, string> PaneOf)> ShownElsewhere(Machine owner, string address)
    {
        if (owner.KnownCoreId is not { } core)
            yield break;
        foreach (var other in computers.All.Where(m => m != owner))
        {
            var pane = PaneRef.Of(address, core, other.KnownCoreId);
            if (pane != address && other.Store.Document.Locate(pane).Any())
                yield return (other, a => PaneRef.Of(a, core, other.KnownCoreId));
        }
    }

    /// <summary>
    /// Ends the program; with <paramref name="remove"/>, its record too, once the core has it finished (the
    /// core removes only a finished terminal). Only from the confirmation dialog (P13, ADR-0009), whose
    /// one answer covers both.
    /// </summary>
    public async Task EndConfirmedAsync(TerminalItemViewModel item, bool remove = false)
    {
        if (await ActionsOf(item).EndAsync(item.Address) is { } error)
        {
            ShowError(error);
            return;
        }

        if (!remove)
            return;
        if (!await EndedAsync(item, EndWait))
        {
            ShowError(Fmt(Tr.Notice_EndedNotRemoved, item.Title));
            return;
        }

        await RemoveConfirmedAsync(item);
    }

    /// <summary>How long <i>End and remove</i> waits for the core to report the program finished.</summary>
    public TimeSpan EndWait { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>True once <paramref name="item"/> shows ended (the mirror's finished event), false after <paramref name="within"/>.</summary>
    static async Task<bool> EndedAsync(TerminalItemViewModel item, TimeSpan within)
    {
        if (item.IsEnded)
            return true;
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (item.IsEnded)
                ended.TrySetResult();
        }

        item.PropertyChanged += Changed;
        try
        {
            await Task.WhenAny(ended.Task, Task.Delay(within));
            return item.IsEnded;
        }
        finally
        {
            item.PropertyChanged -= Changed;
        }
    }

    /// <summary>
    /// Terminals that left <paramref name="machine"/>'s list without Peguwire removing them (<see cref="RemovalWatch"/>):
    /// each is logged; two or more in one burst are said too, as the person may think their own click did it.
    /// </summary>
    public void SayGone(Machine machine, IReadOnlyList<Terminal> gone, DateTimeOffset now)
    {
        var (unasked, burst) = machine.Removals.Seen(gone, now);
        foreach (var t in unasked)
            logger.LogWarning("{Computer} {Terminal} was removed, not by Peguwire (it was {State}, {Reason})", machine.Key, t.Address, t.State, t.Reason ?? "-");
        if (burst is null)
            return;
        logger.LogWarning("{Computer} lost {Count} terminals in one burst, not by Peguwire", machine.Key, burst.Count);
        var addresses = burst.OrderBy(TerminalDisplayRules.Number).ThenBy(a => a, StringComparer.Ordinal);
        ShowNotice(Fmt(Tr.Notice_RemovedNotByUs, burst.Count, machine.Name, string.Join(", ", addresses)), TimeSpan.FromSeconds(20));
    }

    /// <summary>Removes <paramref name="address"/>'s record on <paramref name="owner"/>, telling its <see cref="RemovalWatch"/> first.</summary>
    internal static Task<string?> RemoveOnAsync(Machine owner, string address, ITerminalActions? actions = null)
    {
        owner.Removals.Requested(address, DateTimeOffset.UtcNow);
        return (actions ?? owner.Actions).RemoveAsync(address);
    }

    /// <summary>Removes a finished terminal's record and empties the panes that showed it. Only from the confirmation dialog.</summary>
    public async Task RemoveConfirmedAsync(TerminalItemViewModel item)
    {
        if (await RemoveOnAsync(OwnerOf(item), item.Address, ActionsOf(item)) is { } error)
        {
            ShowError(error);
            return;
        }

        var owner = OwnerOf(item);
        await owner.Store.UpdateAsync(d => d.ForgetTerminal(item.Address));
        // Panes of other computers' layouts that showed it, as another core's terminal (phase D).
        foreach (var (other, paneOf) in ShownElsewhere(owner, item.Address))
            await other.Store.UpdateAsync(d => d.ForgetTerminal(paneOf(item.Address)));
    }

    /// <summary>
    /// Starts a finished terminal again (after a reboot, say): Herdr Core cannot revive one, so a new terminal
    /// runs its command in its folder, with its name, labels (its workspace among them) and keep, and takes
    /// its place in every layout that showed it. When an agent reported in it, the command it ran is typed
    /// into the new shell (<see cref="AgentPrograms.Remember"/>). Once the new one runs, the ended one's record is removed:
    /// the press is the person's explicit action (ADR-0009), and nothing ends, as its program had finished.
    /// A start that fails leaves it listed. An agent whose session was never recorded is not started again
    /// at all (<see cref="NotResumable(TerminalItemViewModel)"/>): it would begin a new one.
    /// </summary>
    public async Task StartAgainAsync(TerminalItemViewModel item)
    {
        if (await StartAgainCoreAsync(item) is { } error)
            ShowError(error);
    }

    /// <summary>Starts every ended terminal of a workspace again, as <see cref="StartAgainAsync"/>; the first failure is shown.</summary>
    public async Task StartAllAgainAsync(WorkspaceGroupViewModel group)
    {
        string? first = null;
        foreach (var item in group.Terminals.Where(t => t.IsEnded).ToList())
            first ??= await StartAgainCoreAsync(item);
        if (first is not null)
            ShowError(first);
    }

    /// <summary>
    /// Why *Start again* cannot bring back <paramref name="item"/>'s agent, for its menu item's tooltip and the
    /// message a press shows; null when it can start it (design 32 §6).
    /// </summary>
    public string? NotResumable(TerminalItemViewModel item) =>
        ResumesNothing(item.Terminal, OwnerOf(item).Store.Document.Programs?.GetValueOrDefault(item.Address))
            ? Fmt(Tr.Notice_NotResumable, item.Title) : null;

    /// <summary>
    /// True when an agent ran in <paramref name="terminal"/> but no session it can resume was recorded: it
    /// reported (OSC 7501) with nothing recorded, or what was recorded names no session
    /// (<see cref="AgentSessions.ResumedIn"/>; an agent with no resume of its own names none). Only an agent
    /// that reported has a command recorded (<see cref="AgentPrograms.Remember"/>). Started again it would begin a
    /// new session, never the one that ended; and <c>--continue</c> opens the wrong one when two share a
    /// folder (owner, 2026-12-11). A program no agent reported in starts again as it was.
    /// </summary>
    public static bool ResumesNothing(Terminal terminal, TerminalProgram? program) =>
        AgentSessions.ResumesNothing(program?.Argv, terminal.Reported);

    /// <summary>
    /// What *Start fresh* would type and run for <paramref name="item"/> (<see cref="StartFresh.PlanFor"/>),
    /// for the confirmation to show; null when what runs there is not known.
    /// </summary>
    public StartFresh.Plan? PlanStartFresh(TerminalItemViewModel item, DateTimeOffset now) =>
        StartFresh.PlanFor(item.Terminal, OwnerOf(item).Store.Document.Programs?.GetValueOrDefault(item.Address), now);

    /// <summary>
    /// *Start fresh with handoff* (docs/design/22 D19), only after the person confirmed <paramref name="plan"/> (<see cref="MainView"/>):
    /// the agent writes its handoff, then the same agent starts fresh in a new terminal and reads it
    /// (<see cref="StartFresh"/>). The new terminal takes the old one's place wherever it was shown, unless
    /// starting it failed. Only once the fresh agent is <see cref="StartFresh.Outcome.Ready"/> is the old one
    /// ended (owner, 2026-12-04): the confirmation says so, which makes it the person's explicit action
    /// (ADR-0009); it stays listed, ended, for them to remove. Anything short of ready leaves it running.
    /// </summary>
    public async Task StartFreshConfirmedAsync(TerminalItemViewModel item, StartFresh.Plan plan)
    {
        if (!StartFresh.Offered(item))
            return;
        var owner = OwnerOf(item);
        var outcome = await StartFresh.RunAsync(owner.Actions, item.Terminal, item.Title, plan, text => ShowNotice(text));
        // Its handoff arrived and the fresh agent started: the *Start fresh* advice was acted on (design 28).
        if (outcome.Started is not null)
            startedFresh(item);
        if (outcome is { Started: { } started, Failed: false })
            await TakePlaceAsync(owner, item.Address, started);
        if (outcome is { Started: { } fresh, Ready: true })
        {
            if (await owner.Actions.EndAsync(item.Address) is null)
                ShowNotice(Fmt(Tr.Handoff_Replaced, fresh, item.Title));
            else
                ShowError(Fmt(Tr.Handoff_NotEnded, fresh, item.Title));
            return;
        }
        if (outcome.Failed)
            ShowError(outcome.Message);
        else
            ShowNotice(outcome.Message);
    }

    public async Task<string?> StartAgainCoreAsync(TerminalItemViewModel item)
    {
        if (!item.IsEnded)
            return null;
        if (NotResumable(item) is { } why)
            return why;
        var owner = OwnerOf(item);
        // A name is unique among live terminals: one already taken (started by hand meanwhile) is left off.
        var nameTaken = item.Terminal.Name is { Length: > 0 } name
            && owner.Terminals.Items.Any(t => t.Terminal.IsLive && t.Terminal.Name == name);
        // What its agent ran, if one reported (the core knows only the shell it was typed into).
        var program = owner.Store.Document.Programs?.GetValueOrDefault(item.Address);
        // So is a role (D86): one given to another terminal meanwhile stays there.
        var roleTaken = TerminalRoles.Of(item.Terminal.Labels) is { } role
            && owner.Terminals.Items.Any(t => t.Terminal.IsLive && TerminalRoles.Of(t.Terminal.Labels) == role);
        var options = AgainOptions(item.Terminal, nameTaken, roleTaken);
        if (program?.Cwd is { } where)
            options = options with { Cwd = where };
        // The agent was the terminal's own program: run it as recorded (a Claude's --resume kept), type nothing.
        var itself = AgentSessions.RunsItself(item.Terminal.Argv, program?.Argv);
        if (itself)
            options = options with { Argv = program!.Argv };
        // What will be typed is known before anything starts: a line that cannot be typed safely starts nothing.
        var typed = program is { Argv.Count: > 0 } && !itself;
        var line = typed ? CommandLine(program!.Argv, item.Terminal.Argv.FirstOrDefault()) : null;
        if (typed && line is null)
            return Fmt(Tr.Notice_UnsafeCommand, item.Title);
        var (started, error) = await owner.Actions.RunAsync(options);
        if (started is null)
            return error ?? Tr.Notice_NotStarted;

        await TakePlaceAsync(owner, item.Address, started);

        // Typed into its shell, as the person did: quitting the agent leaves the shell, as before.
        var sent = line is not null ? await owner.Actions.SendAsync(started, line) : null;

        // The ended one is gone from the list: pressing Start again is the person's word for it (owner,
        // 2026-11-28). Only once the new one runs; its program had already finished, so nothing ends.
        if (await RemoveOnAsync(owner, item.Address) is { } removeError)
            return sent ?? removeError;
        await owner.Store.UpdateAsync(d => d.ForgetTerminal(item.Address));
        return sent;
    }

    /// <summary>
    /// Puts <paramref name="started"/> in <paramref name="old"/>'s place wherever it was shown: on its own, in
    /// every pane and tab of its computer's layout, and in other computers' layouts that showed it as another
    /// core's terminal (phase D). For a terminal started to replace another (*Start again*, *Start fresh*).
    /// </summary>
    async Task TakePlaceAsync(Machine owner, string old, string started)
    {
        // Shown on its own: the new one takes its place there too, before the list has heard of it.
        replaceLoose(owner, old, started);
        await owner.Store.UpdateAsync(d => d.Replacing(old, started));
        foreach (var (other, paneOf) in ShownElsewhere(owner, old))
            await other.Store.UpdateAsync(d => d.Replacing(paneOf(old), paneOf(started)));
    }

    /// <summary>
    /// What starts <paramref name="ended"/> again: its command (none: the machine's shell), folder, name,
    /// labels but the read mark, keep, and machine (<c>machine/t7</c> ran on <c>machine</c>).
    /// </summary>
    public static TerminalRunOptions AgainOptions(Terminal ended, bool nameTaken = false, bool roleTaken = false)
    {
        // Not the last report either: the new terminal's agent reports its own, and until it does the old one
        // would show a session (and a state) that may not have come back (design 32 §4).
        var labels = ended.Labels.Where(l => l.Key != TerminalDisplayRules.SeenLabel && l.Key != AgentReport.Label
            && !(roleTaken && l.Key == TerminalRoles.Label)).ToDictionary();
        var slash = ended.Address.IndexOf('/');
        return new TerminalRunOptions
        {
            Argv = ended.Argv.Count > 0 ? ended.Argv : null,
            Name = !nameTaken && ended.Name is { Length: > 0 } name ? name : null,
            Cwd = ended.Cwd is { Length: > 0 } cwd ? cwd : null,
            Labels = labels.Count > 0 ? labels : null,
            Keep = ended.Keep ? true : null,
            On = slash > 0 ? ended.Address[..slash] : null,
        };
    }
}
