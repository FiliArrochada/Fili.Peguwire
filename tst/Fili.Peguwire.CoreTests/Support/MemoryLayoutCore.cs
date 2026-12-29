using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>A core in memory for the layout verbs' tests; UnitTests compiles this same file (linked).</summary>
internal sealed class MemoryLayoutCore : ILayoutCore
{
    public List<Terminal> Terminals { get; } = [];
    public Dictionary<string, (JsonElement Value, ulong Version)> Documents { get; } = [];
    public List<(string Address, IReadOnlyDictionary<string, string> Labels)> Labelled { get; } = [];

    /// <summary>Writes refused as conflicts before one goes through; another viewer writes at each.</summary>
    public int Clashes { get; set; }
    public Func<string, JsonElement>? OtherWriter { get; set; }

    public Task<IReadOnlyList<Terminal>> TerminalsAsync(CancellationToken cancel) => Task.FromResult<IReadOnlyList<Terminal>>(Terminals);

    public Task LabelAsync(string address, IReadOnlyDictionary<string, string> labels, CancellationToken cancel)
    {
        Labelled.Add((address, labels));
        var i = Terminals.FindIndex(t => t.Address == address);
        var merged = new Dictionary<string, string>(Terminals[i].Labels);
        foreach (var (k, v) in labels)
            if (v.Length == 0) merged.Remove(k);
            else merged[k] = v;
        Terminals[i] = Terminals[i] with { Labels = merged };
        return Task.CompletedTask;
    }

    /// <summary>How many times each document was read.</summary>
    public Dictionary<string, int> Reads { get; } = [];

    public Task<(JsonElement Value, ulong Version)> GetAsync(string name, CancellationToken cancel)
    {
        Reads[name] = Reads.GetValueOrDefault(name) + 1;
        return Task.FromResult(Documents.TryGetValue(name, out var d) ? d : (JsonDocument.Parse("null").RootElement, 0UL));
    }

    public Task<bool> TrySetAsync(string name, JsonElement value, ulong version, CancellationToken cancel)
    {
        var current = Documents.TryGetValue(name, out var d) ? d.Version : 0;
        if (Clashes > 0)
        {
            Clashes--;
            Documents[name] = (OtherWriter?.Invoke(name) ?? (Documents.TryGetValue(name, out var o) ? o.Value : JsonDocument.Parse("null").RootElement), current + 1);
            return Task.FromResult(false);
        }
        if (version != current)
            return Task.FromResult(false);
        Documents[name] = (value, current + 1);
        return Task.FromResult(true);
    }

    /// <summary>Linked machines' documents, by machine then name; a machine in <see cref="Unreachable"/> refuses.</summary>
    public Dictionary<(string Machine, string Name), (JsonElement Value, ulong Version)> On { get; } = [];
    public HashSet<string> Unreachable { get; } = [];

    public Task<(JsonElement Value, ulong Version)> GetOnAsync(string name, string machine, CancellationToken cancel) =>
        Unreachable.Contains(machine)
            ? throw new HerdrNet.HerdrRpcException("doc.get", -32000, "the machine is not connected", "unavailable", null)
            : Task.FromResult(On.TryGetValue((machine, name), out var d) ? d : (JsonDocument.Parse("null").RootElement, 0UL));

    public Task<bool> TrySetOnAsync(string name, JsonElement value, ulong version, string machine, CancellationToken cancel)
    {
        var current = On.TryGetValue((machine, name), out var d) ? d.Version : 0;
        if (version != current)
            return Task.FromResult(false);
        On[(machine, name)] = (value, current + 1);
        return Task.FromResult(true);
    }

    /// <summary>What each start was given, in order; a start is refused while <see cref="RunRefusal"/> is set.</summary>
    public List<TerminalRunOptions> Started { get; } = [];
    public string? RunRefusal { get; set; }

    /// <summary>While set, a started program ends at once with this exit code, as one the core could not run does.</summary>
    public int? EndsAtOnce { get; set; }
    public List<string> Removed { get; } = [];

    public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options, CancellationToken cancel)
    {
        if (RunRefusal is { } why)
            return Task.FromResult<(string?, string?)>((null, why));
        Started.Add(options);
        var address = $"t{Terminals.Count + Removed.Count + 1}";
        Terminals.Add(new Terminal
        {
            Address = address, Name = options.Name, State = EndsAtOnce is null ? "live" : "finished", ExitCode = EndsAtOnce,
            Argv = options.Argv ?? [], Cwd = options.Cwd ?? "",
            Labels = options.Labels ?? new Dictionary<string, string>(),
        });
        return Task.FromResult<(string?, string?)>((address, null));
    }

    public Task<string?> RemoveAsync(string address, CancellationToken cancel)
    {
        Removed.Add(address);
        Terminals.RemoveAll(t => t.Address == address);
        return Task.FromResult<string?>(null);
    }

    /// <summary>What each watch heard from (documents, terminal); a test announces a change with <see cref="Announce"/>, and <see cref="Drop"/> ends the connection.</summary>
    public List<(IReadOnlyCollection<string> Documents, string? Terminal)> Watched { get; } = [];
    readonly System.Threading.Channels.Channel<bool> _changes = System.Threading.Channels.Channel.CreateUnbounded<bool>();
    public int Disposed { get; private set; }

    public void Announce() => _changes.Writer.TryWrite(true);
    public void Drop() => _changes.Writer.TryComplete();

    public Task<ILayoutChanges> WatchAsync(IReadOnlyCollection<string> documents, string? terminal, CancellationToken cancel)
    {
        Watched.Add((documents, terminal));
        return Task.FromResult<ILayoutChanges>(new MemoryChanges(this));
    }

    sealed class MemoryChanges(MemoryLayoutCore core) : ILayoutChanges
    {
        public async Task<bool> NextAsync(CancellationToken cancel) =>
            await core._changes.Reader.WaitToReadAsync(cancel) && core._changes.Reader.TryRead(out _);

        public ValueTask DisposeAsync()
        {
            core.Disposed++;
            return ValueTask.CompletedTask;
        }
    }

    public WorkspaceDocument Layout => WorkspaceDocument.Parse(GetAsync(WorkspaceDocument.Name, default).Result.Value);
    public AsksDocument Asks => AsksDocument.Parse(GetAsync(AsksDocument.Name, default).Result.Value);
}
