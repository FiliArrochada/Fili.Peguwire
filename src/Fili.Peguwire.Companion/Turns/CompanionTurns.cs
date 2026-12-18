using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Turns;

/// <summary>What one turn came to: the chosen brain's answer, and BR5's when that brain gave none (FR-24).</summary>
/// <param name="Conversation">The conversation the turn was kept in (null if the store could not be written).</param>
/// <param name="Brain">The kind of the brain that was asked.</param>
/// <param name="Answer">Its answer, or its typed failure.</param>
/// <param name="Fallback">BR5's answer when the chosen brain failed (not when it was stopped); said as BR5's, never passed off as the other's.</param>
/// <param name="Tools">The tools the brain used, by name and outcome.</param>
public sealed record TurnOutcome(string? Conversation, string Brain, BrainAnswer Answer, BrainAnswer? Fallback, IReadOnlyList<ToolUse> Tools);

/// <summary>A tool a brain used: its name, outcome word and plan id (a proposal); never its arguments or result.</summary>
public sealed record ToolUse(string Tool, string Outcome, string? Plan);

/// <summary>What the stop did (FR-17): whether a turn was running, how many proposals went, how long it took.</summary>
public sealed record StopResult(bool TurnStopped, int Withdrawn, TimeSpan Took);

/// <summary>
/// The turn runner (16 § 3a): one turn at a time, through the path's consent (<see cref="PathConsent"/>), a
/// <see cref="TurnClock"/>, the brain, then the store. A path that is off sends nothing. A brain that fails is a
/// typed state, and BR5 answers the same words beside it (FR-24): there is no silent switch to another brain.
/// The store keeps what the person saw: the words, the answer, the brain's kind, tools by name and outcome, plan
/// ids and the reported usage; a store that cannot be written loses the record, never the turn.
/// </summary>
public sealed class CompanionTurns(CompanionStore store, ICompanionTools tools, PathConsent paths, IConsentCard card, ProposalBook book, IBrain br5)
{
    /// <summary>A turn's limit (FR-33, provisional), its clock paused while a consent card waits.</summary>
    public TimeSpan Limit { get; init; } = TimeSpan.FromMinutes(3);

    /// <summary>
    /// The terminals, for the sidebar names the person's words hold (D77, <see cref="SidebarNames.Named"/>); none named
    /// without it.
    /// </summary>
    public ICompanionData? Data { get; init; }

    readonly Lock _lock = new();
    CancellationTokenSource? _running;

    /// <summary>A turn is running.</summary>
    public bool Busy
    {
        get
        {
            lock (_lock)
                return _running is not null;
        }
    }

    /// <summary>
    /// Runs one turn of <paramref name="words"/> on <paramref name="brain"/>, kept in <paramref name="conversation"/>
    /// (a new one when null, or when it was answered by another kind of brain). Null when a turn is already running.
    /// </summary>
    public async Task<TurnOutcome?> RunAsync(IBrain brain, string words, string? conversation, CancellationToken cancel = default)
    {
        var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        lock (_lock)
        {
            if (_running is not null)
            {
                stop.Dispose();
                return null;
            }
            _running = stop;
        }
        try
        {
            var kind = brain.Capabilities.Kind;
            conversation = Keep(() => conversation is not null && store.FindConversation(conversation)?.Brain == kind
                ? conversation
                : store.StartConversation(kind));
            // What came before this question, read before it is recorded (D77): only for a brain that takes it.
            var sent = brain.Capabilities.TakesEarlier
                ? EarlierTurns.Compose(EarlierTurns.Of(conversation is null ? null : Keep(() => store.FindConversation(conversation))),
                    await NamedAsync(words, stop.Token).ConfigureAwait(false), words)
                : words;
            Record(conversation, new ConversationEntry { Kind = EntryKind.Asked, Text = words });

            var recording = new RecordingTools(tools);
            var answer = await AskAsync(brain, sent, recording, stop.Token).ConfigureAwait(false);
            foreach (var use in recording.Uses)
                Record(conversation, new ConversationEntry { Kind = use.Plan is null ? EntryKind.Tool : EntryKind.Proposed, Tool = use.Tool, Outcome = use.Outcome, Plan = use.Plan });
            Record(conversation, Entry(answer));

            BrainAnswer? fallback = null;
            if (answer.Failure is not (BrainFailure.None or BrainFailure.Stopped) && !ReferenceEquals(brain, br5))
            {
                fallback = await AskAsync(br5, words, tools, stop.Token).ConfigureAwait(false);
                // BR5's answer is marked as BR5's (its kind as the outcome), so the record says who answered.
                var entry = Entry(fallback);
                Record(conversation, entry.Kind == EntryKind.Answered ? entry with { Outcome = br5.Capabilities.Kind } : entry);
            }
            return new TurnOutcome(conversation, kind, answer, fallback, recording.Uses);
        }
        finally
        {
            lock (_lock)
                _running = null;
            stop.Dispose();
        }
    }

    /// <summary>
    /// The stop (FR-17): cancels the running turn (a contained brain's tree ends with it), withdraws every pending
    /// proposal, and touches no terminal. Works with or without a turn running.
    /// </summary>
    public StopResult Stop()
    {
        var clock = Stopwatch.StartNew();
        CancellationTokenSource? running;
        lock (_lock)
            running = _running;
        var stopped = false;
        if (running is not null)
        {
            try
            {
                running.Cancel();
                stopped = true;
            }
            catch (ObjectDisposedException)
            {
                // it ended meanwhile
            }
        }
        var withdrawn = book.WithdrawAll();
        return new StopResult(stopped, withdrawn, clock.Elapsed);
    }

    /// <summary>The sidebar names in <paramref name="words"/>; none when the terminals cannot be read.</summary>
    async Task<IReadOnlyList<string>> NamedAsync(string words, CancellationToken cancel)
    {
        if (Data is null)
            return [];
        try
        {
            return SidebarNames.Named(words, await Data.TerminalsAsync(cancel).ConfigureAwait(false));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return []; // the names only help: a question goes without them rather than not at all
        }
    }

    async Task<BrainAnswer> AskAsync(IBrain brain, string words, ICompanionTools with, CancellationToken stop)
    {
        var path = brain.Capabilities.Path;
        if (paths.Check(path).State != PathState.On)
            return new BrainAnswer(BrainFailure.PathOff);
        using var clock = new TurnClock(Limit);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stop, clock.Expired);
        var turn = new CompanionTurn(clock, paths.GateFor(path, card, freshAfter: true));
        try
        {
            var answer = await brain.TurnAsync(words, with, turn, both.Token).ConfigureAwait(false);
            // A brain sees one token for the stop and the limit: the limit running out is a time-out, never the stop.
            return answer.Failure == BrainFailure.Stopped && !stop.IsCancellationRequested && clock.Expired.IsCancellationRequested
                ? answer with { Failure = BrainFailure.TimedOut }
                : answer;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return new BrainAnswer(BrainFailure.Stopped);
        }
        catch (OperationCanceledException) when (clock.Expired.IsCancellationRequested)
        {
            return new BrainAnswer(BrainFailure.TimedOut);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // A brain that breaks is a typed state like any other failure (BR5 then answers beside it), never a turn left hanging.
            return new BrainAnswer(BrainFailure.BrainError);
        }
    }

    static ConversationEntry Entry(BrainAnswer answer) => answer switch
    {
        { Answered: true } => new ConversationEntry { Kind = EntryKind.Answered, Text = answer.Text, Usage = answer.Usage },
        { Failure: BrainFailure.Stopped } => new ConversationEntry { Kind = EntryKind.Stopped, Usage = answer.Usage },
        _ => new ConversationEntry { Kind = EntryKind.Failed, Outcome = OutcomeWord(answer.Failure), Usage = answer.Usage },
    };

    /// <summary>A failure as stored: a fixed word per state, frozen once published.</summary>
    public static string OutcomeWord(BrainFailure failure) => failure switch
    {
        BrainFailure.Missing => "missing",
        BrainFailure.NotSelfTested => "not-self-tested",
        BrainFailure.PathOff => "path-off",
        BrainFailure.BrainError => "brain-error",
        BrainFailure.Contained => "contained",
        BrainFailure.StartFailed => "start-failed",
        BrainFailure.TimedOut => "timed-out",
        BrainFailure.Stopped => "stopped",
        BrainFailure.QuotaUsed => "quota-used",
        BrainFailure.Unchecked => "unchecked",
        _ => "none",
    };

    void Record(string? conversation, ConversationEntry entry)
    {
        if (conversation is not null)
            Keep(() => store.Append(conversation, entry));
    }

    static T? Keep<T>(Func<T> write)
    {
        try
        {
            return write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return default;
        }
    }

    /// <summary>Passes every call through and notes its tool, outcome and plan id; keeps nothing else of it.</summary>
    sealed class RecordingTools(ICompanionTools inner) : ICompanionTools
    {
        readonly List<ToolUse> _uses = [];

        public IReadOnlyList<ToolUse> Uses
        {
            get
            {
                lock (_uses)
                    return [.. _uses];
            }
        }

        public IReadOnlyList<ToolSpec> List => inner.List;

        public async ValueTask<ToolResult> CallAsync(ToolId tool, JsonElement? arguments, CompanionTurn turn, CancellationToken cancel)
        {
            var result = await inner.CallAsync(tool, arguments, turn, cancel).ConfigureAwait(false);
            var (outcome, plan) = Read(result);
            lock (_uses)
                _uses.Add(new ToolUse(ToolCatalog.Of(tool).Name, outcome, ToolCatalog.Proposes(tool) ? plan : null));
            return result;
        }

        static (string Outcome, string? Plan) Read(ToolResult result)
        {
            try
            {
                using var json = JsonDocument.Parse(result.Text);
                var root = json.RootElement;
                if (root.TryGetProperty("refused", out _))
                    return ("refused", null);
                if (result.IsError)
                    return ("error", null);
                if (root.TryGetProperty("shared", out var shared) && shared.ValueKind == JsonValueKind.False)
                    return ("not-shared", null);
                var plan = root.TryGetProperty("planId", out var p) && p.ValueKind == JsonValueKind.String && CompanionStore.IsId(p.GetString()) ? p.GetString() : null;
                return ("ok", plan);
            }
            catch (JsonException)
            {
                return (result.IsError ? "error" : "ok", null);
            }
        }
    }
}
