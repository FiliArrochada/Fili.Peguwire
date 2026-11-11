using Fili.Peguwire.Connection;

namespace Fili.Peguwire.Common;

/// <summary>
/// Opens another core in a window of its own: one window shows one core (ADR-0011). The desktop head
/// starts another Peguwire process; a single-view platform (phone, browser) has no second window.
/// </summary>
public interface IWindowLauncher
{
    /// <summary>False where a second window cannot exist: the palette then offers none.</summary>
    bool CanOpen { get; }

    /// <summary>Opens <paramref name="profile"/>'s core, or this machine's when null. Throws when it cannot start.</summary>
    void Open(ConnectionProfile? profile);
}

/// <summary>For single-view heads: never a second window.</summary>
public sealed class NoWindowLauncher : IWindowLauncher
{
    public bool CanOpen => false;

    public void Open(ConnectionProfile? profile) => throw new NotSupportedException("This platform shows one window.");
}
