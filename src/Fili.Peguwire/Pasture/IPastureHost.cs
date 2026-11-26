using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// What the Pasture asks of the window it watches: open a sheep's terminal, and move one to another
/// paddock by the sidebar's rules. It never ends, removes or marks anything read.
/// </summary>
public interface IPastureHost
{
    /// <summary>Opens <paramref name="item"/>'s terminal, as its sidebar row would.</summary>
    void Open(TerminalItemViewModel item);

    /// <summary>What a drag of <paramref name="item"/> carries (its pane value); null when it cannot be dragged.</summary>
    string? PaneRefOf(TerminalItemViewModel item);

    /// <summary>Where a dragged terminal would go on <paramref name="paddock"/>: a workspace id, "" for none, null for nowhere.</summary>
    string? DropTarget(string pane, PaddockViewModel paddock);

    /// <summary>Moves a dragged terminal into <paramref name="paddock"/>.</summary>
    Task DropAsync(string pane, PaddockViewModel paddock);
}

/// <summary>The main window's view model as the Pasture's host; <paramref name="opened"/> runs after a sheep opens its terminal.</summary>
public sealed class MainPastureHost(MainViewModel main, Action? opened = null) : IPastureHost
{
    public void Open(TerminalItemViewModel item)
    {
        main.OpenAgentCommand.Execute(item);
        opened?.Invoke();
    }

    public string? PaneRefOf(TerminalItemViewModel item) => main.PaneRefOf(item);

    public string? DropTarget(string pane, PaddockViewModel paddock) => main.PaddockDropTarget(pane, paddock);

    public Task DropAsync(string pane, PaddockViewModel paddock) => main.DropOnPaddockAsync(pane, paddock);
}
