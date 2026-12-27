using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>A brain whose turn the test writes; counts its turns.</summary>
sealed class FakeBrain(string kind, bool leavesDevice, Func<string, ICompanionTools, CompanionTurn, CancellationToken, Task<BrainAnswer>> turn, BrainCost cost = BrainCost.None) : IBrain
{
    public int Turns;

    public BrainCapabilities Capabilities { get; } = new() { Kind = kind, Path = new BrainPath(kind, "example.invalid", leavesDevice), UsesTools = true, Cost = cost };

    public Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn t, CancellationToken cancel)
    {
        Interlocked.Increment(ref Turns);
        return turn(words, tools, t, cancel);
    }
}

/// <summary>The turn runner and the stop (16 § 3a; FR-17, FR-24, ADR-0026).</summary>
public sealed class CompanionTurnsTests : IDisposable
{
    readonly TempFolder _dir = new();
    readonly FakeData _data = new();
    readonly ProposalBook _book = new();
    readonly PathConsent _paths = new();
    readonly FakeCard _card = new();
    readonly CompanionStore _store;
    readonly CompanionTurns _turns;

    public CompanionTurnsTests()
    {
        _store = new CompanionStore(_dir.Path);
        _turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, _card, _book, new Br5Brain(_data, () => 0));
    }

    public void Dispose() => _dir.Dispose();

    static FakeBrain Answering(string text, bool leaves = true) => new("agent.fake", leaves, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None, text)));

    List<EntryKind> Kinds(TurnOutcome outcome) => [.. _store.FindConversation(outcome.Conversation!)!.Entries.Select(e => e.Kind)];

    [Fact]
    public async Task A_path_that_is_off_sends_nothing_and_BR5_answers_beside_the_typed_state()
    {
        var brain = Answering("from the model");

        var outcome = (await _turns.RunAsync(brain, "who needs me?", null))!;

        Assert.Equal(0, brain.Turns); // the words never went
        Assert.Equal(BrainFailure.PathOff, outcome.Answer.Failure);
        Assert.True(outcome.Fallback!.Answered);
        Assert.Equal(Br5Brain.Unknown(), outcome.Fallback.Text); // typed words: BR5 lists its buttons, never a guess (D67)
        var entries = _store.FindConversation(outcome.Conversation!)!.Entries;
        Assert.Equal([EntryKind.Asked, EntryKind.Failed, EntryKind.Answered], entries.Select(e => e.Kind));
        Assert.Equal("path-off", entries[1].Outcome);
        Assert.Equal(Br5Brain.Kind, entries[2].Outcome); // said as BR5's
    }

    [Fact]
    public async Task A_brain_that_fails_is_a_typed_state_and_BR5_answers_while_one_that_answers_is_kept_with_its_usage()
    {
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        var failing = new FakeBrain("agent.fake", true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.BrainError)));

        var failed = (await _turns.RunAsync(failing, "anything", null))!;
        Assert.Equal(1, failing.Turns);
        Assert.Equal(BrainFailure.BrainError, failed.Answer.Failure);
        Assert.Equal(Br5Brain.Unknown(), failed.Fallback!.Text); // BR5 lists what it can answer: never a guess

        var answering = new FakeBrain("agent.fake", true, (_, _, _, _) =>
            Task.FromResult(new BrainAnswer(BrainFailure.None, "all quiet", new ReportedUsage { InputTokens = 12, OutputTokens = 3 })));
        var answered = (await _turns.RunAsync(answering, "and now?", failed.Conversation))!;
        Assert.Null(answered.Fallback);
        Assert.Equal(failed.Conversation, answered.Conversation); // the same brain kind keeps its conversation
        var last = _store.FindConversation(answered.Conversation!)!.Entries[^1];
        Assert.Equal(("all quiet", 3L), (last.Text, last.Usage!.OutputTokens));
    }

    [Fact]
    public async Task A_used_up_quota_is_kept_as_such_with_its_reset_and_BR5_answers_with_no_switch_of_brain()
    {
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        var resets = new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);
        var limited = new FakeBrain("agent.fake", true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.QuotaUsed, ResetsAt: resets)));

        var outcome = (await _turns.RunAsync(limited, "anything", null))!;

        Assert.Equal((BrainFailure.QuotaUsed, (DateTimeOffset?)resets), (outcome.Answer.Failure, outcome.Answer.ResetsAt));
        Assert.True(outcome.Fallback!.Answered);
        var entries = _store.FindConversation(outcome.Conversation!)!.Entries;
        Assert.Equal("quota-used", entries[1].Outcome);
        Assert.Equal(Br5Brain.Kind, entries[2].Outcome);
        Assert.Equal("agent.fake", _store.FindConversation(outcome.Conversation!)!.Brain); // the person's brain stays chosen
    }

    [Fact]
    public async Task The_store_keeps_tool_names_outcomes_and_plan_ids_never_a_tools_arguments_or_results()
    {
        _data.Notes.Add(new NoteSnapshot("canary-note-text", "person", 1));
        _data.Terminals.Add(FakeData.Agent(1) with { State = "blocked", Started = 1_700_000_000_000, Agent = new AgentRecord { Agent = "claude", Seq = 42 } });
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState | DataClasses.Notes);
        var brain = new FakeBrain("agent.fake", true, async (_, tools, turn, cancel) =>
        {
            await tools.CallAsync(ToolId.Notes, JsonDocument.Parse("""{"keywords":"canary-search-word"}""").RootElement, turn, cancel);
            await tools.CallAsync(ToolId.ProposeAnswer, JsonDocument.Parse("""{"terminal":"t1","text":"canary-answer-text"}""").RootElement, turn, cancel);
            return new BrainAnswer(BrainFailure.None, "done");
        });

        var outcome = (await _turns.RunAsync(brain, "look", null))!;

        Assert.Equal([("peguwire_notes", "ok"), ("peguwire_propose_answer", "ok")], outcome.Tools.Select(t => (t.Tool, t.Outcome)));
        var plan = Assert.Single(_book.Pending).Id;
        var conversation = _store.FindConversation(outcome.Conversation!)!;
        Assert.Equal(plan, Assert.Single(conversation.Entries, e => e.Kind == EntryKind.Proposed).Plan);
        var file = File.ReadAllText(Path.Combine(_dir.Path, "conversations", outcome.Conversation + ".json"));
        Assert.DoesNotContain("canary", file, StringComparison.Ordinal); // neither the arguments nor the results
        Assert.Contains("peguwire_notes", file, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_stop_cancels_the_turn_withdraws_every_proposal_and_is_quick()
    {
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        _book.Add(new AnswerPlan { Computer = "core-a", Address = "t1", Started = 1, Seq = 1, Agent = "claude", Text = "yes" });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var brain = new FakeBrain("agent.fake", true, async (_, _, _, cancel) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, cancel);
            return new BrainAnswer(BrainFailure.None, "never");
        });

        var running = _turns.RunAsync(brain, "a long one", null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(_turns.Busy);
        Assert.Null(await _turns.RunAsync(brain, "a second at once", null)); // one turn at a time

        var stop = _turns.Stop();
        var outcome = (await running.WaitAsync(TimeSpan.FromSeconds(10)))!;

        Assert.True(stop.TurnStopped);
        Assert.Equal(1, stop.Withdrawn);
        Assert.Empty(_book.Pending);
        Assert.True(stop.Took < TimeSpan.FromMilliseconds(100), $"took {stop.Took.TotalMilliseconds} ms"); // NFR-3
        Assert.Equal(BrainFailure.Stopped, outcome.Answer.Failure);
        Assert.Null(outcome.Fallback); // stopped is the person's doing: BR5 does not answer instead
        Assert.Equal([EntryKind.Asked, EntryKind.Stopped], Kinds(outcome));
        Assert.False(_turns.Busy);
        Assert.False(_turns.Stop().TurnStopped); // with no turn it still works
    }

    [Fact]
    public async Task A_turn_past_its_limit_ends_as_timed_out_and_BR5_answers()
    {
        var turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, _card, _book, new Br5Brain(_data, () => 0))
        {
            Limit = TimeSpan.FromMilliseconds(100),
        };
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        var brain = new FakeBrain("agent.fake", true, async (_, _, _, cancel) =>
        {
            await Task.Delay(Timeout.Infinite, cancel);
            return new BrainAnswer(BrainFailure.None);
        });

        // A button's words (its label): BR5 answers that question beside the time-out.
        var outcome = (await turns.RunAsync(brain, Br5Brain.Label(Br5Question.Finished), null).WaitAsync(TimeSpan.FromSeconds(10)))!;

        Assert.Equal(BrainFailure.TimedOut, outcome.Answer.Failure);
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Companion_NothingFinished, outcome.Fallback!.Text);
    }

    [Fact]
    public async Task A_brain_that_throws_is_a_brain_error_kept_in_the_store_and_BR5_answers()
    {
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        var brain = new FakeBrain("agent.fake", true, (_, _, _, _) => throw new InvalidOperationException("broken"));

        var outcome = (await _turns.RunAsync(brain, "anything", null))!;

        Assert.Equal(BrainFailure.BrainError, outcome.Answer.Failure);
        Assert.True(outcome.Fallback!.Answered);
        Assert.Equal([EntryKind.Asked, EntryKind.Failed, EntryKind.Answered], Kinds(outcome));
        Assert.False(_turns.Busy);
    }

    [Fact]
    public async Task A_brain_that_says_stopped_when_the_limit_ran_out_timed_out_and_its_clock_is_the_turns()
    {
        var turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, _card, _book, new Br5Brain(_data, () => 0))
        {
            Limit = TimeSpan.FromMilliseconds(100),
        };
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState);
        var brain = new FakeBrain("agent.fake", true, async (_, _, turn, cancel) =>
        {
            // As Claude Code's run does: one token for both, its end reported as a stop.
            await Task.Delay(Timeout.Infinite, cancel).ContinueWith(_ => { }, TaskScheduler.Default);
            return new BrainAnswer(turn.Clock.Expired.IsCancellationRequested ? BrainFailure.Stopped : BrainFailure.None);
        });

        var outcome = (await turns.RunAsync(brain, "what finished?", null).WaitAsync(TimeSpan.FromSeconds(10)))!;

        Assert.Equal(BrainFailure.TimedOut, outcome.Answer.Failure);
        Assert.NotNull(outcome.Fallback);
    }

    [Theory]
    [InlineData(BrainTurnEnd.AgentMissing, null, BrainFailure.Missing)]
    [InlineData(BrainTurnEnd.NotSelfTested, null, BrainFailure.NotSelfTested)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.AgentError, BrainFailure.BrainError)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.CheckFailed, BrainFailure.Contained)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.OtherToolAsked, BrainFailure.Contained)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.VersionChanged, BrainFailure.Contained)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.NoInit, BrainFailure.Contained)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.StartFailed, BrainFailure.StartFailed)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.FolderRefused, BrainFailure.StartFailed)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.TimedOut, BrainFailure.TimedOut)]
    [InlineData(BrainTurnEnd.Ran, AgentRunEnd.Stopped, BrainFailure.Stopped)]
    public void Claude_Codes_ends_become_the_contracts_typed_states(BrainTurnEnd end, AgentRunEnd? run, BrainFailure expected)
    {
        var result = new BrainTurnResult(end, Fili.Peguwire.Companion.Containment.SelfTestState.Passed, run is { } r ? new AgentRunResult(r) : null);
        Assert.Equal(expected, ClaudeCodeBrainAdapter.Answer(result).Failure);
        Assert.Equal("hello", ClaudeCodeBrainAdapter.Answer(new BrainTurnResult(BrainTurnEnd.Ran, default, new AgentRunResult(AgentRunEnd.Completed, Answer: "hello"))).Text);
    }

    [Fact]
    public void Usage_is_what_the_result_event_reports_and_nothing_else()
    {
        using var full = JsonDocument.Parse("""{"type":"result","total_cost_usd":0.0123,"usage":{"input_tokens":10,"cache_creation_input_tokens":100,"cache_read_input_tokens":1000,"output_tokens":7}}""");
        var usage = ClaudeCodeRun.UsageOf(full.RootElement)!;
        Assert.Equal((1110L, 7L, 0.0123), (usage.InputTokens, usage.OutputTokens, usage.CostUsd));

        using var none = JsonDocument.Parse("""{"type":"result","usage":{"output_tokens":"many"}}""");
        Assert.Null(ClaudeCodeRun.UsageOf(none.RootElement)); // nothing reported: no figure, never an invented one
    }
}
