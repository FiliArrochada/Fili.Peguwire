using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A core document in memory (<see cref="IWorkspaceDocuments"/>): one value and its version, written only at
/// the version read, as the core does. It can be away (every call throws, as with no connection), and another
/// viewer can write first (<see cref="Interlopers"/>).
/// </summary>
sealed class MemoryDocuments : IWorkspaceDocuments
{
    /// <summary>The stored value; JSON null until written. Set it to start from a document already there.</summary>
    public JsonElement Value { get; set; } = JsonDocument.Parse("null").RootElement;

    /// <summary>The stored version; 0 until written.</summary>
    public ulong Version { get; set; }

    /// <summary>Every write asked for, whether it landed or conflicted.</summary>
    public int Attempts { get; private set; }

    /// <summary>The writes that landed (not those of <see cref="Write"/>).</summary>
    public int Writes { get; private set; }

    /// <summary>Every read and write throws "not connected" while set.</summary>
    public bool Away { get; set; }

    /// <summary>Other viewers: each runs once, just before the next write asked for lands.</summary>
    public Queue<Action> Interlopers { get; } = new();

    public Task<(JsonElement Value, ulong Version)> GetAsync(CancellationToken cancellationToken) =>
        Away ? throw new InvalidOperationException("not connected") : Task.FromResult((Value, Version));

    public Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken)
    {
        if (Away)
            throw new InvalidOperationException("not connected");
        Attempts++;
        if (Interlopers.TryDequeue(out var other))
            other();
        if (version != Version)
            return Task.FromResult<ulong?>(null);
        Write(value);
        Writes++;
        return Task.FromResult<ulong?>(Version);
    }

    /// <summary>Another viewer, or another build, writes <paramref name="value"/>.</summary>
    public void Write(JsonElement value) => (Value, Version) = (value, Version + 1);

    /// <summary>Another viewer, or another build, writes <paramref name="json"/>.</summary>
    public void Write(string json) => Write(JsonDocument.Parse(json).RootElement.Clone());

    /// <summary>Another viewer edits the value just before the next write asked for lands.</summary>
    public void WritesFirst(Func<JsonElement, JsonElement> edit) => Interlopers.Enqueue(() => Write(edit(Value)));
}
