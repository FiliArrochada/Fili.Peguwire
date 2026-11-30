using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Shell;

public sealed partial class MainViewModel
{
    /// <summary>
    /// Opens the terminal a clicked notification named (<paramref name="terminal"/>, an alert's key:
    /// computer key and address, <see cref="AlertDesk.Of"/>), as a click on its row would. One no longer
    /// in the list, or ended since, is left alone: the window has come forward, and that is all. The
    /// key may come from a link anyone can open, so it only ever picks among the rows shown.
    /// </summary>
    public Task OpenNotifiedAsync(string terminal) =>
        AllItems.FirstOrDefault(i => !i.IsEnded && AlertDesk.Of(i).Key == terminal) is { } item ? OpenAsync(item) : Task.CompletedTask;
}
