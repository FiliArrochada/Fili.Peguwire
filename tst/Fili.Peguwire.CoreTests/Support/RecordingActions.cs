using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A core's terminal actions (<see cref="ITerminalActions"/>) that record what was asked and answer as told;
/// nothing is ended, removed, started or typed anywhere.
/// </summary>
sealed class RecordingActions : ITerminalActions
{
    /// <summary>Labels set, in order.</summary>
    public List<(string Address, IReadOnlyDictionary<string, string> Labels)> Labelled { get; } = [];

    /// <summary>Ends and removals, in order.</summary>
    public List<string> Ended { get; } = [];

    /// <summary>Removals alone (they are in <see cref="Ended"/> too).</summary>
    public List<string> Removed { get; } = [];

    /// <summary>The address <see cref="RunAsync"/> starts; null: it refuses.</summary>
    public string? Starts { get; set; }

    /// <summary>Addresses for the next starts, before <see cref="Starts"/>.</summary>
    public Queue<string> StartsNext { get; } = [];

    /// <summary>What <see cref="RunAsync"/> was asked to start, in order.</summary>
    public List<TerminalRunOptions> Runs { get; } = [];

    /// <summary>What was typed into which terminal.</summary>
    public List<(string Address, string Line)> Sent { get; } = [];

    /// <summary>What <see cref="SendAndWaitAsync"/> answers: the turn ended, or why nothing was typed.</summary>
    public (bool Ended, string? Error) TurnEnds { get; set; } = (true, null);

    /// <summary>For *Start fresh*: whether the handoff file is there afterwards (null: cannot tell).</summary>
    public bool? FileThere { get; set; }

    /// <summary>For *Start fresh*: what a fresh agent says once up (null: it did not come up in time).</summary>
    public string? ComesUp { get; set; } = "idle";

    /// <summary>Files written (an agent's task), with how many starts there had been by then.</summary>
    public List<(string Path, string Text, string? Cwd, int RunsBefore)> Written { get; } = [];

    /// <summary>Why writing a file fails; null: it is written.</summary>
    public string? WriteFails { get; set; }

    /// <summary>What <see cref="GetLiveAsync"/> answers, by address (a companion's answer is checked against it).</summary>
    public Dictionary<string, Terminal> Live { get; } = [];

    public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels)
    {
        Labelled.Add((address, labels));
        return Task.FromResult<string?>(null);
    }

    public Task<string?> KeepAsync(string address, bool keep)
    {
        Kept.Add((address, keep));
        return Task.FromResult<string?>(null);
    }

    /// <summary>Keep asked of each terminal, in order.</summary>
    public List<(string Address, bool Keep)> Kept { get; } = [];

    public Task<string?> EndAsync(string address)
    {
        Ended.Add(address);
        return Task.FromResult<string?>(null);
    }

    public Task<string?> RemoveAsync(string address)
    {
        Removed.Add(address);
        Ended.Add(address);
        return Task.FromResult<string?>(null);
    }

    public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options)
    {
        Runs.Add(options);
        return Task.FromResult<(string?, string?)>(StartsNext.TryDequeue(out var next) ? (next, null)
            : Starts is { } address ? (address, null) : (null, "not here"));
    }

    /// <summary>Why typing fails; null: it is typed.</summary>
    public string? SendFails { get; set; }

    public Task<string?> SendAsync(string address, string line)
    {
        Sent.Add((address, line));
        return Task.FromResult(SendFails);
    }

    public Task<(bool Ended, string? Error)> SendAndWaitAsync(string address, string line, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        if (TurnEnds.Error is null)
            Sent.Add((address, line));
        return Task.FromResult(TurnEnds);
    }

    public Task<bool?> FileExistsAsync(string path, string? cwd, string? on) => Task.FromResult(FileThere);

    public Task<string?> WriteFileAsync(string path, string text, string? cwd)
    {
        if (WriteFails is null)
            Written.Add((path, text, cwd, Runs.Count));
        return Task.FromResult(WriteFails);
    }

    public Task<string?> WaitNotWorkingAsync(string address, TimeSpan limit, CancellationToken cancellationToken = default) =>
        Task.FromResult(ComesUp);

    public Task<Terminal?> GetLiveAsync(string address) => Task.FromResult(Live.GetValueOrDefault(address));
}
