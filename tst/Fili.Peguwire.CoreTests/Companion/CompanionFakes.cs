using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>What the tools read, from fixtures only (no notes store until phase 3); counts every read.</summary>
sealed class FakeData : ICompanionData
{
    public List<TerminalSnapshot> Terminals { get; } = [];
    public List<HistoryEntry> History { get; } = [];
    public List<AdviceSnapshot> Advice { get; } = [];
    public List<NoteSnapshot> Notes { get; } = [];

    /// <summary>Folders by "computer/terminal" or "computer#project".</summary>
    public Dictionary<string, string> Folders { get; } = [];

    public List<string> SetUp { get; } = ["claude", "codex"];
    public int Reads { get; private set; }

    public long Now { get; set; } = 1_800_000_000_000;

    public string? PreferredAgent { get; set; }

    public ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel) { Reads++; return new(Terminals); }
    public ValueTask<IReadOnlyList<HistoryEntry>> HistoryAsync(CancellationToken cancel) { Reads++; return new(History); }
    public ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel) { Reads++; return new(Advice); }
    public ValueTask<IReadOnlyList<NoteSnapshot>> NotesAsync(CancellationToken cancel) { Reads++; return new(Notes); }

    public ValueTask<string?> FolderOfAsync(string computer, string? terminal, string? project, CancellationToken cancel)
    {
        Reads++;
        var key = terminal is not null ? $"{computer}/{terminal}" : $"{computer}#{project}";
        return new(Folders.GetValueOrDefault(key));
    }

    public ValueTask<IReadOnlyList<string>> AgentsSetUpAsync(string computer, CancellationToken cancel) { Reads++; return new(SetUp); }

    /// <summary>As the app's shell rule: a task holding a quote or a dollar is refused.</summary>
    public string? StartCommand(string computer, string agent, string task) =>
        task.IndexOfAny(['"', '$', '`']) >= 0 ? null : $"{agent} \"{task}\"";

    public static TerminalSnapshot Agent(int n, string? layout = null, string? sheep = null, string? core = null) => new()
    {
        Computer = "core-a",
        Address = $"t{n}",
        Number = n,
        CoreName = core,
        LayoutName = layout,
        SheepName = sheep,
        State = "working",
        Progress = 40,
        Agent = new AgentRecord { Agent = "claude", At = 1000 + n, SameFails = 2, Limits = [new UsageLimit("five_hour", 300, 42.5, 1_800_000_100_000)] },
    };
}

/// <summary>Time that moves only when told, with timers that fire as it passes them.</summary>
sealed class ManualTime : TimeProvider
{
    readonly Lock _lock = new();
    readonly List<Timer> _timers = [];
    long _ticks = DateTimeOffset.UnixEpoch.AddYears(56).UtcTicks;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
            return new DateTimeOffset(_ticks, TimeSpan.Zero);
    }

    public override long GetTimestamp()
    {
        lock (_lock)
            return _ticks;
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public void Advance(TimeSpan by)
    {
        List<Timer> due;
        lock (_lock)
        {
            _ticks += by.Ticks;
            due = [.. _timers.Where(t => t.Due is { } d && d <= _ticks)];
            foreach (var t in due)
                t.Due = null;
        }
        foreach (var t in due)
            t.Fire();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer(this, () => callback(state));
        timer.Change(dueTime, period);
        lock (_lock)
            _timers.Add(timer);
        return timer;
    }

    sealed class Timer(ManualTime time, Action fire) : ITimer
    {
        public long? Due;

        public void Fire() => fire();

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (time._lock)
                Due = dueTime == Timeout.InfiniteTimeSpan ? null : time._ticks + dueTime.Ticks;
            return true;
        }

        public void Dispose()
        {
            lock (time._lock)
            {
                Due = null;
                time._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Turns for the tools' tests.</summary>
static class Turn
{
    /// <summary>A brain on this device: nothing is asked, everything is returned.</summary>
    public static CompanionTurn Local() => new(new TurnClock(TimeSpan.FromMinutes(5)), ReleaseGates.StaysOnDevice);

    /// <summary>A brain off the device where no card can be shown: notes and history are never returned.</summary>
    public static CompanionTurn NothingLeaves() => new(new TurnClock(TimeSpan.FromMinutes(5)));

    public static CompanionTurn With(IReleaseGate gate, TurnClock? clock = null) => new(clock ?? new TurnClock(TimeSpan.FromMinutes(5)), gate);
}

/// <summary>
/// A consent card answered by the test: a fixed answer, or held until <see cref="Answer"/>. Keeps every
/// request it was shown.
/// </summary>
sealed class FakeCard(CardAnswer? fixedAnswer = CardAnswer.Release) : IConsentCard
{
    TaskCompletionSource<CardAnswer> _held = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<ConsentRequest> Shown { get; } = [];

    /// <summary>Completes when a card is shown (for a held card).</summary>
    public TaskCompletionSource ShownSignal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<CardAnswer> AskAsync(ConsentRequest request, CancellationToken cancel)
    {
        lock (Shown)
            Shown.Add(request);
        ShownSignal.TrySetResult();
        if (fixedAnswer is { } answer)
            return answer;
        return await _held.Task.WaitAsync(cancel).ConfigureAwait(false);
    }

    public void Answer(CardAnswer answer) => _held.TrySetResult(answer);
}

/// <summary>Every message logged, formatted, so a test can look for words that must not be there.</summary>
sealed class CapturingLogger : ILogger
{
    public List<string> Lines { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (Lines)
            Lines.Add(formatter(state, exception));
    }
}

/// <summary>
/// The real offered-tools check (1c), fed what an agent's init would offer: Peguwire's seven for a pass,
/// the seven and a built-in for a failure. The bridge's tests ran against a stand-in in 1b and run on this now.
/// </summary>
sealed class InitCheck : IToolCheckGate
{
    readonly Fili.Peguwire.Companion.Containment.OfferedToolsCheck _check = new();
    public Task<ToolCheck> Verdict => _check.Verdict;
    public void Decide(ToolCheck verdict) =>
        _check.Offered(verdict == ToolCheck.Passed ? [.. ToolCatalog.AllowList] : [.. ToolCatalog.AllowList, "Bash"]);
}

/// <summary>A check that breaks instead of deciding (faulted or cancelled): the real one never does, the bridge must cope if it ever did.</summary>
sealed class BrokenCheck : IToolCheckGate
{
    readonly TaskCompletionSource<ToolCheck> _verdict = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<ToolCheck> Verdict => _verdict.Task;
    public void Fault() => _verdict.TrySetException(new InvalidOperationException("the check broke"));
    public void Abandon() => _verdict.TrySetCanceled();
}
