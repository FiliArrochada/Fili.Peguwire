using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Tools;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>What the read tools read, from fixtures only (phase 1: no notes store, no consent card yet); counts every read.</summary>
sealed class FakeData : ICompanionData
{
    public List<TerminalSnapshot> Terminals { get; } = [];
    public List<HistoryEntry>? History { get; set; } = [];
    public List<AdviceSnapshot> Advice { get; } = [];
    public List<NoteSnapshot>? Notes { get; set; } = [];
    public int Reads { get; private set; }

    public long Now { get; set; } = 1_800_000_000_000;

    public ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel) { Reads++; return new(Terminals); }
    public ValueTask<IReadOnlyList<HistoryEntry>?> HistoryAsync(CancellationToken cancel) { Reads++; return new(History); }
    public ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel) { Reads++; return new(Advice); }
    public ValueTask<IReadOnlyList<NoteSnapshot>?> NotesAsync(CancellationToken cancel) { Reads++; return new(Notes); }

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
