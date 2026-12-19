using System.Windows.Input;
using Material.Icons;

namespace Fili.Peguwire.Connection;

/// <summary>
/// One computer's line in the sidebar, drawn by one template (<c>ComputerLine</c>, D81): a computer
/// Peguwire connects to (<see cref="ComputerRowViewModel"/>) and a machine a core added
/// (<see cref="MachineItemViewModel"/>) look and reconnect alike.
/// </summary>
public interface IComputerLine
{
    string Name { get; }

    /// <summary>What its connection is doing, in one line under the name.</summary>
    string Detail { get; }

    /// <summary>The row's tooltip.</summary>
    string Why { get; }

    /// <summary>A sentence under the detail (why it is not connected, or that its programs stop at logout); null for none.</summary>
    string? Note { get; }

    /// <summary>The note is a warning: it carries the warning sign.</summary>
    bool NoteWarns { get; }

    bool IsConnected { get; }

    /// <summary>The reconnect button shows.</summary>
    bool CanReconnect { get; }

    /// <summary>What the reconnect button does: no parameter.</summary>
    ICommand Reconnect { get; }

    /// <summary>The reconnect button's tooltip and accessible name.</summary>
    string ReconnectText { get; }

    /// <summary>The reconnect button's icon.</summary>
    MaterialIconKind ReconnectIcon { get; }
}
