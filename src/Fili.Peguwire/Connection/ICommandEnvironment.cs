namespace Fili.Peguwire.Connection;

/// <summary>What a saved connection's command gets in its environment, where a head can run one (the desktop).</summary>
public interface ICommandEnvironment
{
    /// <summary>The variables for <paramref name="connection"/>'s command, or null for none.</summary>
    IReadOnlyDictionary<string, string?>? For(string connection);
}
