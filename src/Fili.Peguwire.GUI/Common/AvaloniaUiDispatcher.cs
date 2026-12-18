using Avalonia.Threading;

namespace Fili.Peguwire.Common;

/// <summary>Avalonia's UI thread.</summary>
public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    /// <inheritdoc />
    public void Post(Action action) => Dispatcher.UIThread.Post(action, DispatcherPriority.Background);

    /// <inheritdoc />
    public IDisposable PostAfter(TimeSpan delay, Action action) => DispatcherTimer.RunOnce(action, delay);
}
