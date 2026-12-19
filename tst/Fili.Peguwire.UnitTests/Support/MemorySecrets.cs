using Fili.Peguwire.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A secret store in memory (<see cref="ISecretStore"/>) that can be told to refuse a save, as a locked keyring or a
/// full disk does, or to give nothing back, as a keyring whose unlock prompt went unanswered; it counts its reads.
/// </summary>
sealed class MemorySecrets : ISecretStore
{
    /// <summary>What it holds, by id.</summary>
    public Dictionary<string, string> Kept { get; } = [];

    /// <summary>Saving fails from then on, with "the store is locked".</summary>
    public bool Refuses { get; set; }

    /// <summary>Reads give nothing while set; what was saved is still held.</summary>
    public bool Locked { get; set; }

    /// <summary>How many times it was read.</summary>
    public int Loads { get; private set; }

    /// <summary>Runs on every read, before it answers (a read that waits on an unlock prompt).</summary>
    public Action? OnLoad { get; set; }

    public void Save(string id, string secret)
    {
        if (Refuses)
            throw new IOException("the store is locked");
        Kept[id] = secret;
    }

    public string? Load(string id)
    {
        Loads++;
        OnLoad?.Invoke();
        return Locked ? null : Kept.GetValueOrDefault(id);
    }

    public void Delete(string id) => Kept.Remove(id);
}
