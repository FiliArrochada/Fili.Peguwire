using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Fili.Peguwire.ViewTests;

/// <summary>
/// Every window a test opened, its own or one the app opened for it (a dialog), closed when the test ends,
/// passed or failed. The tests share one app on one thread for the whole run (<c>PerAssembly</c>), so a
/// window left open keeps its view and drawing surface for the life of the process: a mutation run, which
/// reuses one process for every mutant, would pile them up. Test classes call <see cref="Track"/> when made
/// and <see cref="CloseAllAsync"/> when disposed.
/// </summary>
static class OpenWindows
{
    static readonly HashSet<Window> Open = [];
    static readonly Lock Gate = new();

    static OpenWindows()
    {
        Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) => { lock (Gate) Open.Add(w); }, RoutingStrategies.Direct);
        Window.WindowClosedEvent.AddClassHandler<Window>((w, _) => { lock (Gate) Open.Remove(w); }, RoutingStrategies.Direct);
    }

    /// <summary>Starts watching windows open and close (once a run; calling it again does nothing).</summary>
    public static void Track() { }

    /// <summary>How many windows are open now.</summary>
    public static int Count
    {
        get { lock (Gate) return Open.Count; }
    }

    /// <summary>Closes every window still open, on Avalonia's thread (xUnit may dispose a test on another).</summary>
    public static async Task CloseAllAsync()
    {
        if (Dispatcher.UIThread.CheckAccess())
            CloseAll();
        else
            await Dispatcher.UIThread.InvokeAsync(CloseAll);
    }

    static void CloseAll()
    {
        Window[] left;
        lock (Gate)
            left = Open.ToArray();
        // Owned windows (dialogs) first, so an owner never closes under one of its own.
        foreach (var window in left.OrderByDescending(w => w.Owner is null ? 0 : 1))
            window.Close();
        Dispatcher.UIThread.RunJobs();
    }
}
