using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Connection;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Shell;
using Fili.Peguwire.UnitTests.Companion;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A companion's proposals through today's dialogs (design 29, phase 2): a start fills New terminal and only
/// its Start confirms it; an answer brings its terminal on screen and is checked again, live, at its button.
/// </summary>
public sealed partial class MainViewModelTests
{
    readonly ManualTime _clock = new();
    ProposalBook? _book;
    ConsentGate? _gate;

    /// <summary>This computer, connected as core "core-a", taking proposals.</summary>
    (ProposalBook Book, ConsentGate Gate) Proposing()
    {
        var here = _vm.Computers.All.Single();
        here.KnownCoreId = "core-a";
        here.Connection.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connected, null, 0, null));
        _book = new ProposalBook(_clock);
        _gate = new ConsentGate(_book);
        _vm.UseProposals(_book, _gate);
        return (_book, _gate);
    }

    static StartPlan Start(string computer = "core-a") => new()
    {
        Computer = computer, Folder = @"D:\work", Agent = "claude", Task = "fix the failing test", CommandLine = "claude \"fix the failing test\"",
    };

    (NewTerminalViewModel Dialog, Proposal Proposal) Proposed(ProposalBook book)
    {
        NewTerminalViewModel? opened = null;
        _view.NewTerminalRequested += d => opened = d;
        var proposal = book.Add(Start())!;
        Assert.NotNull(opened);
        return (opened, proposal);
    }

    [Fact]
    public async Task A_proposed_start_fills_new_terminal_without_a_default_button_and_only_start_confirms_it_once()
    {
        var (book, gate) = Proposing();
        _actions.Starts = "t9";

        var (dialog, proposal) = Proposed(book);
        var withdrawn = new List<string>();
        book.Withdrawn += ids => withdrawn.AddRange(ids);

        // Filled from the plan, the task shown whole, and Enter does not start it.
        Assert.True(dialog.IsProposed);
        Assert.False(dialog.StartsOnEnter);
        Assert.Equal(("claude \"fix the failing test\"", @"D:\work", "fix the failing test"), (dialog.CommandLine, dialog.Folder, dialog.ProposalTask));
        Assert.Empty(_actions.Runs);

        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Equal("claude \"fix the failing test\"", Assert.Single(_actions.Runs).Line);
        Assert.Equal("", dialog.Error);
        Assert.Empty(book.Pending);
        Assert.Empty(withdrawn); // confirmed, not withdrawn
        Assert.Equal(Confirmation.Unknown, gate.Confirm(proposal.Id, proposal.Hash, ConfirmedBy.Button).Item1); // used once
    }

    [Fact]
    public async Task A_proposed_start_the_person_changed_starts_as_their_own_and_the_plan_goes_unused()
    {
        var (book, _) = Proposing();
        _actions.Starts = "t9";
        var (dialog, proposal) = Proposed(book);
        var withdrawn = new List<string>();
        book.Withdrawn += ids => withdrawn.AddRange(ids);

        dialog.CommandLine = "claude";
        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Equal("claude", Assert.Single(_actions.Runs).Line);
        Assert.Equal("", dialog.Error);
        Assert.Empty(book.Pending);
        Assert.Equal([proposal.Id], withdrawn); // unused: never confirmed by a request it did not propose
    }

    [Fact]
    public async Task A_proposed_start_whose_time_runs_out_or_is_stopped_closes_its_dialog_and_starts_nothing()
    {
        var (book, _) = Proposing();
        _actions.Starts = "t9";

        foreach (var end in new Action[] { () => _clock.Advance(ProposalBook.Lifetime + TimeSpan.FromSeconds(1)), () => book.WithdrawAll() })
        {
            var (dialog, _) = Proposed(book);
            var closed = new List<bool>();
            dialog.Closed += closed.Add;
            end();
            Assert.Equal([false], closed);
            Assert.False(dialog.IsProposed);
            book.WithdrawAll();
            Assert.Equal([false], closed); // heard once, then no longer listening
        }
        Assert.Empty(_actions.Runs);
    }

    [Fact]
    public async Task A_proposed_start_refused_at_its_button_takes_its_command_away_so_a_second_press_runs_nothing()
    {
        var (book, gate) = Proposing();
        _actions.Starts = "t9";
        var (dialog, proposal) = Proposed(book);
        gate.Confirm(proposal.Id, proposal.Hash, ConfirmedBy.Button); // used elsewhere: gone from the book, no withdrawal heard

        await dialog.StartCommand.ExecuteAsync(null);
        Assert.Equal(Tr.Companion_ProposalGone, dialog.Error);
        Assert.False(dialog.StartCommand.CanExecute(null));
        await dialog.StartCommand.ExecuteAsync(null);

        Assert.Empty(_actions.Runs);
        Assert.Equal("", dialog.CommandLine);
    }

    [Fact]
    public async Task A_plan_withdrawn_before_its_posted_dialog_arrives_opens_none()
    {
        var (book, _) = Proposing();
        var opened = 0;
        _view.NewTerminalRequested += _ => opened++;
        var (_, proposal) = Proposed(book); // opened once, as added
        book.WithdrawAll(); // the stop, before a second delivery of the post

        await _vm.Proposals.ShowAsync(proposal);

        Assert.Equal(1, opened);
    }

    [Fact]
    public void Cancelling_a_proposed_start_withdraws_it_and_a_proposal_for_a_computer_not_here_is_withdrawn_unseen()
    {
        var (book, _) = Proposing();
        var (dialog, _) = Proposed(book);

        dialog.CancelCommand.Execute(null);
        Assert.Empty(book.Pending);

        var opened = 0;
        _view.NewTerminalRequested += _ => opened++;
        book.Add(Start(computer: "core-elsewhere"));
        Assert.Equal(0, opened);
        Assert.Empty(book.Pending);
    }

    // ---- Answers -------------------------------------------------------------------------------

    /// <summary>t1 on this computer: a shell whose Claude reports it is blocked, record sequence 3, started at 1000.</summary>
    static Terminal Waiting(long created = 1000, long seq = 3, string state = "blocked") => T("t1") with
    {
        Pid = 100, CreatedMs = created, Reported = true,
        Status = new TerminalStatus { State = state, App = "claude" },
        Foreground = new ForegroundProcess { Pid = 100, Name = "pwsh.exe", Argv = ["pwsh.exe", "-NoExit"], Cwd = @"D:\work" },
        Labels = new Dictionary<string, string> { [AgentRecord.Label] = new AgentRecord { Agent = "claude", Seq = seq }.ToLabel() },
    };

    static readonly LocalProcess ClaudeUnderShell = new("claude.exe", [@"C:\Users\me\.local\bin\claude.exe"], @"D:\work", DateTimeOffset.UnixEpoch, Pid: 200, Parent: 100);

    (AnswerConfirmation Asked, Proposal Proposal) AnswerProposed(ProposalBook book)
    {
        _terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = Waiting() });
        AnswerConfirmation? asked = null;
        _view.AnswerRequested += a => asked = a;
        var proposal = book.Add(new AnswerPlan { Computer = "core-a", Address = "t1", Started = 1000, Seq = 3, Agent = "claude", Text = "yes, go on" })!;
        Assert.NotNull(asked);
        return (asked, proposal);
    }

    [Fact]
    public void An_answer_shown_hears_its_own_withdrawal_once_and_nothing_after_it_stops_listening()
    {
        var (book, _) = Proposing();
        var (asked, _) = AnswerProposed(book);

        var other = book.Add(new AnswerPlan { Computer = "core-a", Address = "t1", Started = 1000, Seq = 3, Agent = "claude", Text = "no, stop" });
        Assert.NotNull(other);

        var (closed, unheard) = (0, 0);
        var listening = asked.WhenWithdrawn!(() => closed++);
        asked.WhenWithdrawn!(() => unheard++).Dispose(); // a dialog already gone hears nothing
        book.Withdraw(other.Id); // another plan: not this dialog's
        Assert.Equal(0, closed);
        book.WithdrawAll(); // the stop
        Assert.Equal(1, closed);
        book.WithdrawAll();
        Assert.Equal(1, closed); // withdrawn once, heard once
        Assert.Equal(0, unheard);
        listening.Dispose();
    }

    [Fact]
    public void A_proposed_answer_shows_its_terminal_and_its_suggestion_word_for_word_and_says_nothing_is_typed()
    {
        var (book, _) = Proposing();

        var (asked, _) = AnswerProposed(book);

        Assert.Equal("t1", _vm.FocusedTerminal?.Address); // the live view: on screen beside the dialog
        Assert.Equal("yes, go on", asked.Text);
        Assert.Contains("claude", asked.Lead, StringComparison.Ordinal);
        Assert.Contains(Tr.Companion_AnswerShown, asked.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Tr.Companion_AnswerUnconfirmed, asked.Message, StringComparison.Ordinal); // this computer's
    }

    [Fact]
    public async Task A_forged_record_with_no_agent_process_under_the_shell_is_refused()
    {
        var (book, _) = Proposing();
        var (asked, _) = AnswerProposed(book);
        _actions.Live["t1"] = Waiting();
        _running.Now = []; // any program can write the record; no agent runs here

        Assert.Equal(Tr.Companion_AnswerNoAgent, await asked.GoAsync());
        Assert.Empty(_actions.Sent);
    }

    [Fact]
    public async Task A_moved_target_or_a_record_that_moved_on_is_refused()
    {
        var (book, _) = Proposing();
        _running.Now = [ClaudeUnderShell];

        var (asked, _) = AnswerProposed(book);
        _actions.Live["t1"] = Waiting(created: 2000); // another terminal at the address
        Assert.Equal(Tr.Companion_AnswerMoved, await asked.GoAsync());

        (asked, _) = AnswerProposed(book);
        _actions.Live["t1"] = Waiting(seq: 4); // the agent reported again since
        Assert.Equal(Tr.Companion_AnswerChanged, await asked.GoAsync());

        (asked, _) = AnswerProposed(book);
        _actions.Live.Remove("t1"); // gone
        Assert.Equal(Tr.Companion_AnswerGone, await asked.GoAsync());
        Assert.Empty(_actions.Sent);
    }

    [Fact]
    public async Task An_answer_that_passes_every_check_focuses_its_terminal_types_nothing_and_its_button_works_once()
    {
        var (book, _) = Proposing();
        _running.Now = [ClaudeUnderShell];
        var (asked, _) = AnswerProposed(book);
        _actions.Live["t1"] = Waiting();
        var slot = Assert.Single(_vm.Slots, s => s.Item?.Address == "t1");
        _vm.FocusPane(slot.Index + 1); // the person looked elsewhere meanwhile
        Assert.False(slot.IsFocused);

        Assert.Null(await asked.GoAsync());
        Assert.True(slot.IsFocused); // the person answers it there, with the keyboard
        Assert.Empty(_actions.Sent); // nothing typed, no key pressed
        Assert.Equal(Tr.Companion_AnswerExpired, await asked.GoAsync()); // the plan was used
    }

    [Fact]
    public async Task An_answer_whose_terminal_left_the_screen_meanwhile_focuses_nothing_and_says_so()
    {
        var (book, _) = Proposing();
        _running.Now = [ClaudeUnderShell];
        var (asked, _) = AnswerProposed(book);
        _actions.Live["t1"] = Waiting();
        Assert.Single(_vm.Slots, s => s.Item?.Address == "t1");
        await _vm.CloseFocusedPaneAsync(); // the person closed its pane meanwhile
        Assert.DoesNotContain(_vm.Slots, s => s.Item?.Address == "t1");

        Assert.Equal(Tr.Companion_AnswerNotShown, await asked.GoAsync());
        Assert.Empty(_actions.Sent);
    }

    [Fact]
    public void A_second_proposal_book_is_ignored_the_window_keeps_the_first()
    {
        var (first, _) = Proposing();
        var second = new ProposalBook(_clock);
        _vm.UseProposals(second, new ConsentGate(second));
        var opened = 0;
        _view.NewTerminalRequested += _ => opened++;

        second.Add(Start());
        Assert.Equal(0, opened);
        first.Add(Start());
        Assert.Equal(1, opened);
    }
}
