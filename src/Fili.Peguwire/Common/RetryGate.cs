namespace Fili.Peguwire.Common;

/// <summary>
/// When a system service that failed is tried again (design 22d step 5): not at once (a notification
/// service that is missing fails every time, and each failure is logged), and not never (one that was
/// only restarting, or a bus that dropped, comes back), but after <see cref="Wait"/>. Thread-safe.
/// </summary>
public sealed class RetryGate(TimeProvider? clock = null)
{
    /// <summary>How long after a failure the service is left alone.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromMinutes(5);

    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    long _closedUntil; // UTC ticks; 0 when open

    /// <summary>True unless a failure was recorded less than <see cref="Wait"/> ago.</summary>
    public bool Open => _clock.GetUtcNow().UtcTicks >= Interlocked.Read(ref _closedUntil);

    /// <summary>The service failed: left alone for <see cref="Wait"/>.</summary>
    public void Failed() => Interlocked.Exchange(ref _closedUntil, (_clock.GetUtcNow() + Wait).UtcTicks);
}
