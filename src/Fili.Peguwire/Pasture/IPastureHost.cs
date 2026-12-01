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

    /// <summary>Starts an ended terminal again, as its sidebar menu's <i>Start again</i> (the sheep comes back with it).</summary>
    Task StartAgainAsync(TerminalItemViewModel item);

    /// <summary>
    /// Names <paramref name="item"/>'s sheep in its computer's flock (blank: no name, its terminal's shows);
    /// false when it could not be stored. Its terminal's name is left as it is.
    /// </summary>
    Task<bool> RenameSheepAsync(TerminalItemViewModel item, string? name);

    /// <summary>Gives <paramref name="item"/>'s sheep a fleece in its computer's flock (null: white); false when it could not be stored.</summary>
    Task<bool> SetFleeceAsync(TerminalItemViewModel item, string? fleece);

    /// <summary>The flock of <paramref name="owner"/>'s core as it is now (its quests); null when there is none to read.</summary>
    FlockDocument? FlockOf(Connection.Machine? owner);

    /// <summary>Changes <paramref name="owner"/>'s flock with <paramref name="edit"/> (a pure function, re-applied on a conflict); false when not stored.</summary>
    Task<bool> EditFlockAsync(Connection.Machine? owner, Func<FlockDocument, FlockDocument> edit);

    /// <summary>
    /// Runs <paramref name="line"/> in <paramref name="owner"/>'s own shell through its core (<c>machine.exec</c>): its
    /// code and what it printed; null when it could not be run (not connected, the core refused).
    /// </summary>
    Task<(int Code, string Output)?> ShellAsync(Connection.Machine? owner, string line);

    /// <summary>This device's settings now: the Shepherd's house shows the Pasture's.</summary>
    Settings.AppSettings Settings { get; }

    /// <summary>
    /// Changes the Pasture's settings (the house) and applies them at once: <paramref name="change"/> sets only the
    /// Pasture's fields, so nothing else in Settings changes.
    /// </summary>
    void ChangePastureSettings(Func<Settings.AppSettings, Settings.AppSettings> change);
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

    public Task StartAgainAsync(TerminalItemViewModel item) => main.StartAgainAsync(item);

    public Task<bool> RenameSheepAsync(TerminalItemViewModel item, string? name) =>
        item.Owner?.Flock is { } flock && FlockDocument.SheepIdOf(item.Terminal) is { } id
            ? flock.UpdateAsync(d => d.Ensure(item.Terminal).WithName(id, name))
            : Task.FromResult(false);

    public Task<bool> SetFleeceAsync(TerminalItemViewModel item, string? fleece) =>
        item.Owner?.Flock is { } flock && FlockDocument.SheepIdOf(item.Terminal) is { } id
            ? flock.UpdateAsync(d => d.Ensure(item.Terminal).WithLook(id, fleece))
            : Task.FromResult(false);

    public FlockDocument? FlockOf(Connection.Machine? owner) => owner?.Flock?.Document;

    public Task<bool> EditFlockAsync(Connection.Machine? owner, Func<FlockDocument, FlockDocument> edit) =>
        owner?.Flock is { } flock ? flock.UpdateAsync(edit) : Task.FromResult(false);

    public async Task<(int Code, string Output)?> ShellAsync(Connection.Machine? owner, string line)
    {
        if (owner?.Supervisor.Current is not { } core)
            return null;
        try
        {
            var result = await core.Machines.ExecAsync(new HerdrNet.Model.ExecOptions { Line = line, Timeout = TimeSpan.FromSeconds(20) }).ConfigureAwait(false);
            return result.Code is { } code ? (code, System.Text.Encoding.UTF8.GetString(result.Stdout)) : null; // no code: it never finished
        }
        catch (HerdrNet.HerdrException)
        {
            return null;
        }
    }

    public Settings.AppSettings Settings => main.CurrentSettings;

    public void ChangePastureSettings(Func<Settings.AppSettings, Settings.AppSettings> change) => main.ChangePastureSettings(change);
}
