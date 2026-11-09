using System.Diagnostics;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Common;

/// <summary>
/// With <c>--log</c>: every 50 ms posts a no-op to the UI thread at Input priority (what a key press
/// waits behind) and logs, once a second, the worst wait and the working set. Off otherwise.
/// </summary>
internal sealed class UiLagMonitor(ILogger<UiLagMonitor> logger) : IDisposable
{
    Timer? _probe, _report;
    double _worstMs;

    public void Start()
    {
        _probe = new Timer(_ =>
        {
            var posted = Stopwatch.GetTimestamp();
            Dispatcher.UIThread.Post(() =>
            {
                var waited = Stopwatch.GetElapsedTime(posted).TotalMilliseconds;
                if (waited > _worstMs)
                    _worstMs = waited;
            }, DispatcherPriority.Input);
        }, null, 50, 50);
        _report = new Timer(_ =>
        {
            var worst = Interlocked.Exchange(ref _worstMs, 0);
            // Environment.WorkingSet, not Process.WorkingSet64, which snapshots every process on Windows.
            logger.LogDebug("UI input lag max {Lag:0} ms, working set {Ws:0} MiB", worst, Environment.WorkingSet / 1048576.0);
        }, null, 1000, 1000);
    }

    public void Dispose()
    {
        _probe?.Dispose();
        _report?.Dispose();
    }
}
