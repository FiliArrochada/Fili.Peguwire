using Avalonia.Threading;

namespace Fili.Peguwire.Common;

/// <summary>The UI thread, behind a seam so view models run in tests without Avalonia.</summary>
public interface IUiDispatcher
{
    /// <summary>Runs <paramref name="action"/> on the UI thread, later.</summary>
    void Post(Action action);

    /// <summary>Runs <paramref name="action"/> once on the UI thread after <paramref name="delay"/>; disposing cancels it.</summary>
    IDisposable PostAfter(TimeSpan delay, Action action);
}

/// <summary>Avalonia's UI thread.</summary>
public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    /// <inheritdoc />
    public void Post(Action action) => Dispatcher.UIThread.Post(action, DispatcherPriority.Background);

    /// <inheritdoc />
    public IDisposable PostAfter(TimeSpan delay, Action action) => DispatcherTimer.RunOnce(action, delay);
}
