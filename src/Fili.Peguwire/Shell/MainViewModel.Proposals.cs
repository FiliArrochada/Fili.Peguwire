using Fili.Peguwire.Agents;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// An answer a companion suggested (design 29, FR-6 as changed in phase 3): its text word for word, which
/// terminal and what it reports itself as, for the person to answer there themselves. Cancel is the
/// default; the button (D36) checks the terminal again and gives it keyboard focus, and nothing is ever
/// typed. <see cref="GoAsync"/> returns null once the terminal has focus, else why not.
/// <see cref="WhenWithdrawn"/> calls back once on the UI thread if the plan is withdrawn while shown (the stop,
/// its time running out), so the dialog closes rather than offering a button that can only refuse.
/// </summary>
public sealed record AnswerConfirmation(string Title, string Lead, string Text, string Message, Func<Task<string?>> GoAsync, Action Withdraw,
    Func<Action, IDisposable>? WhenWithdrawn = null);

public sealed partial class MainViewModel
{
    ProposalBook? _book;
    ConsentGate? _gate;

    /// <summary>The companion's panel, when the head turned it on (<see cref="Companion.CompanionOptions"/>); null: no companion at all.</summary>
    public Companion.CompanionViewModel? Companion
    {
        get => _companion;
        set
        {
            if (value is not null)
                value.SettingsAsked = () => ShowSettings(atCompanion: true);
            SetProperty(ref _companion, value);
        }
    }

    Companion.CompanionViewModel? _companion;

    /// <summary>An answer is to be confirmed: the view shows it (its pane is already on screen).</summary>
    public event Action<AnswerConfirmation>? AnswerRequested;

    /// <summary>
    /// Takes the companion's proposals (set by the app once): each one added opens today's dialog for it, a
    /// start in New terminal, an answer beside its pane. Nothing runs until that dialog's button.
    /// </summary>
    public void UseProposals(ProposalBook book, ConsentGate gate)
    {
        if (_book is not null)
            return;
        (_book, _gate) = (book, gate);
        book.Added += proposal => _ui.Post(() => _ = ShowProposalAsync(proposal));
    }

    /// <summary>The stop: every pending proposal goes; a dialog still open for one then confirms nothing.</summary>
    public int WithdrawProposals() => _book?.WithdrawAll() ?? 0;

    internal async Task ShowProposalAsync(Proposal proposal)
    {
        // Added is posted here: a plan withdrawn before it arrived (the stop) opens no dialog.
        if (_book is { } pending && !pending.Pending.Any(p => p.Id == proposal.Id))
            return;
        if (_book is not { } book ||Computers.FindByCore(proposal.Plan.Computer) is not { Connection.IsConnected: true } machine)
        {
            _book?.Withdraw(proposal.Id);
            return;
        }
        ReadBack(proposal.Plan, machine);
        switch (proposal.Plan)
        {
            case StartPlan start:
                await _newTerminals.OpenAsync(machine, new ProposedStart(machine.Key, start.Folder, start.CommandLine, start.Agent, start.Task,
                    unchanged => ConfirmStart(proposal, unchanged), () => book.Withdraw(proposal.Id), closed => WhenWithdrawn(proposal.Id, closed)));
                break;
            case AnswerPlan answer:
                await ShowAnswerAsync(machine, proposal, answer);
                break;
            default:
                book.Withdraw(proposal.Id);
                break;
        }
    }

    /// <summary>
    /// The read-back (design 29, phase 5): with speech on, the proposal is said as its dialog opens, in the
    /// app's language, naming its terminal as it may be spoken. The dialog shows the same words; speech is
    /// never the only cue, and a spoken "yes" still confirms nothing (D36).
    /// </summary>
    void ReadBack(ProposalPlan plan, Machine machine)
    {
        if (Companion is null || _settings.Current.SpeakAlerts != true)
            return;
        var name = plan is AnswerPlan answer && machine.Terminals.Find(answer.Address) is { } item
            ? Voice.SpokenWords.Name(item.DisplayName, item.Address) : null;
        Speaker.Say([Voice.SpokenWords.ReadBack(plan, name)], Tr.CultureName);
    }

    /// <summary>
    /// Start was pressed on a proposed New terminal: the plan is confirmed by that press if what runs is still
    /// the plan; changed, it is the person's own request and the plan goes unused. Null: start.
    /// </summary>
    string? ConfirmStart(Proposal proposal, bool unchanged)
    {
        if (!unchanged)
        {
            _book?.Withdraw(proposal.Id);
            return null;
        }
        var (confirmation, _) = _gate!.Confirm(proposal.Id, proposal.Hash, ConfirmedBy.Button);
        return confirmation == Confirmation.Confirmed ? null : Tr.Companion_ProposalGone;
    }

    /// <summary>Only this computer's own core runs its terminals here, so only there can an agent process be looked for.</summary>
    bool OnThisComputer(Machine machine, string address) => machine.Key == Machine.LocalKey && _access.OnComputer && !address.Contains('/');

    async Task ShowAnswerAsync(Machine machine, Proposal proposal, AnswerPlan plan)
    {
        if (machine.Terminals.Find(plan.Address) is not { } item)
        {
            _book!.Withdraw(proposal.Id);
            return;
        }
        // The live view (design 29): the terminal on screen in the main window, beside the dialog.
        await OpenAsync(item);
        var here = OnThisComputer(machine, plan.Address);
        var lines = new List<string> { Tr.Companion_AnswerShown };
        if (!here)
            lines.Add(Tr.Companion_AnswerUnconfirmed);
        AnswerRequested?.Invoke(new AnswerConfirmation(Fmt(Tr.Companion_AnswerTitle, item.Title), Fmt(Tr.Companion_AnswerLead, item.Title, plan.Agent),
            plan.Text, string.Join("\n\n", lines), () => GoAnswerAsync(machine, proposal, plan, here), () => _book!.Withdraw(proposal.Id),
            closed => WhenWithdrawn(proposal.Id, closed)));
    }

    /// <summary>Calls <paramref name="closed"/> once, on the UI thread, when proposal <paramref name="id"/> is withdrawn; disposing stops listening.</summary>
    internal IDisposable WhenWithdrawn(string id, Action closed)
    {
        if (_book is not { } book)
            return new Listening(() => { });
        void Seen(IReadOnlyList<string> ids) // a plan is withdrawn once at most
        {
            if (ids.Contains(id))
                _ui.Post(closed);
        }
        book.Withdrawn += Seen;
        return new Listening(() => book.Withdrawn -= Seen);
    }

    sealed class Listening(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }

    /// <summary>
    /// The answer's button was pressed: the plan is used (once), the terminal read again live and checked
    /// (<see cref="AnswerCheck"/>), then its pane gets keyboard focus for the person to answer it. Nothing is
    /// typed, and no key is pressed: an agent's prompt is a menu whose Enter takes the highlighted option,
    /// whatever was typed (16 § Record). Null once focused, else why not.
    /// </summary>
    internal async Task<string?> GoAnswerAsync(Machine machine, Proposal proposal, AnswerPlan plan, bool here)
    {
        var (confirmation, _) = _gate!.Confirm(proposal.Id, proposal.Hash, ConfirmedBy.Button);
        if (confirmation != Confirmation.Confirmed)
            return Tr.Companion_AnswerExpired;
        var terminal = await machine.Actions.GetLiveAsync(plan.Address);
        var live = terminal is null ? null
            : new LiveTarget(terminal.IsLive, terminal.CreatedMs, terminal.Status?.State, AgentRecord.FromLabel(terminal.Labels.GetValueOrDefault(AgentRecord.Label)));
        var verdict = AnswerCheck.Verify(plan, live, here, here && terminal is not null && AgentPrograms.Runs(terminal, _processes));
        if (Refusal(verdict) is { } refused)
            return refused;
        if (Slots.FirstOrDefault(s => s.Item is { } i && i.Address == plan.Address && OwnerOf(i) == machine) is not { Pane: not null } slot)
            return Tr.Companion_AnswerNotShown;
        FocusPane(slot.Index); // gives the terminal keyboard focus, now or once it is live
        return null;
    }

    static string? Refusal(AnswerVerdict verdict) => verdict switch
    {
        AnswerVerdict.Go or AnswerVerdict.GoUnconfirmed => null,
        AnswerVerdict.Gone => Tr.Companion_AnswerGone,
        AnswerVerdict.Moved => Tr.Companion_AnswerMoved,
        AnswerVerdict.NotWaiting => Tr.Companion_AnswerNotWaiting,
        AnswerVerdict.RecordChanged => Tr.Companion_AnswerChanged,
        _ => Tr.Companion_AnswerNoAgent,
    };
}
