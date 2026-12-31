using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Companion;

/// <summary>
/// What the companion's tools read, from the app (16 § 3a): every computer's terminals from the mirror, the
/// history archive and the advice log beside the settings, and the store's notes. Reads only; consent is the
/// tools' (FR-15). Terminals are read on the UI thread, where the mirror's rows live.
/// </summary>
public sealed class AppCompanionData(MachineRegistry computers, IUiDispatcher ui, string? settingsFolder, CompanionStore? store, TimeProvider? time = null)
    : ICompanionData
{
    readonly TimeProvider _time = time ?? TimeProvider.System;

    public long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>No default agent is set in this phase: the picker chooses from the usage limits (FR-5).</summary>
    public string? PreferredAgent => null;

    public async ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel) =>
        // None of a computer the person disconnected, also where another core reaches it as one of its machines (D124).
        await OnUiAsync<IReadOnlyList<TerminalSnapshot>>(() => computers.All.Where(m => m.CoreId is not null)
            .SelectMany(m => m.Terminals.Items.Where(i => computers.Reached(m, i.Address)?.IsOff != true).Select(i => Snapshot(m, i))).ToList()).ConfigureAwait(false);

    public ValueTask<IReadOnlyList<HistoryEntry>> HistoryAsync(CancellationToken cancel) =>
        new(HistoryArchive.ReadAll(settingsFolder, computers.All.Select(m => m.CoreId).OfType<string>()).Select(a => a.Entry).ToList());

    public async ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel)
    {
        var terminals = await TerminalsAsync(cancel).ConfigureAwait(false);
        var open = AdviceLog.ReadAll(settingsFolder, computers.All.Select(m => m.CoreId).OfType<string>())
            .Where(a => a.Entry.Cleared is null);
        // The advice log keeps agent and session, not addresses: the terminal is the one whose agent reports that session now.
        return [.. open.Select(a => terminals.FirstOrDefault(t => t.Computer == a.CoreId && t.Agent?.Session is { } s && s == a.Entry.Session) is { } t
                ? new AdviceSnapshot(a.Entry.Advice, t.Address, a.Entry.At)
                : null)
            .OfType<AdviceSnapshot>()];
    }

    public ValueTask<IReadOnlyList<NoteSnapshot>> NotesAsync(CancellationToken cancel) =>
        new(store is null ? [] : [.. store.Notes().Select(n => new NoteSnapshot(n.Text, n.Source == NoteSource.Conversation ? "conversation" : "person", n.Made))]);

    public async ValueTask<string?> FolderOfAsync(string computer, string? terminal, string? project, CancellationToken cancel) =>
        await OnUiAsync(() =>
        {
            if (computers.FindByCore(computer) is not { } machine)
                return null;
            var open = machine.Terminals.Items.Where(i => i.Terminal.IsLive && i.Terminal.Cwd is { Length: > 0 });
            var item = terminal is not null
                ? open.FirstOrDefault(i => i.Address == terminal)
                : open.FirstOrDefault(i => project is not null && RecordOf(i)?.Project == project);
            return item?.Terminal.Cwd;
        }).ConfigureAwait(false);

    /// <summary>The agents seen reporting on that computer: an agent that reports was set up there (design 22).</summary>
    public async ValueTask<IReadOnlyList<string>> AgentsSetUpAsync(string computer, CancellationToken cancel) =>
        await OnUiAsync(() => computers.FindByCore(computer) is { } machine
            ? (IReadOnlyList<string>)[.. machine.Terminals.Items.Select(i => RecordOf(i)?.Agent).OfType<string>().Distinct(StringComparer.Ordinal)]
            : []).ConfigureAwait(false);

    /// <summary>The agent's name and the task as one quoted argument, under the app's shell rule (null when refused).</summary>
    public string? StartCommand(string computer, string agent, string task) => Common.ShellCommand.CommandLine([agent, task], null);

    static AgentRecord? RecordOf(TerminalItemViewModel item) => AgentRecord.FromLabel(item.Terminal.Labels.GetValueOrDefault(AgentRecord.Label));

    internal static TerminalSnapshot Snapshot(Machine machine, TerminalItemViewModel item)
    {
        var t = item.Terminal;
        var blocked = !item.IsEnded && t.Status?.State == "blocked";
        return new TerminalSnapshot
        {
            Computer = machine.CoreId!,
            Address = item.Address,
            Number = (int)Math.Min(TerminalDisplayRules.Number(item.Address), int.MaxValue),
            Started = t.CreatedMs,
            CoreName = t.Name,
            LayoutName = item.DisplayName,
            SheepName = machine.Flock?.SheepOf(t)?.Sheep?.Name,
            State = item.IsEnded ? null : t.Status?.State,
            Kind = blocked ? t.Status?.Kind : null,
            Progress = item.IsEnded ? null : t.Status?.Progress,
            WaitingSince = blocked ? item.StateSince?.ToUnixTimeMilliseconds() : null,
            Agent = RecordOf(item),
            Ended = item.IsEnded,
            EndReason = item.IsEnded ? t.Reason : null,
            ExitCode = item.IsEnded ? t.ExitCode : null,
            MailWaiting = item.WaitingMail,
            Asking = item.AskWaiting,
            Board = item.Board,
        };
    }

    async Task<T> OnUiAsync<T>(Func<T> read)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.Post(() =>
        {
            try
            {
                done.SetResult(read());
            }
            catch (Exception e)
            {
                done.SetException(e);
            }
        });
        return await done.Task.ConfigureAwait(false);
    }
}
