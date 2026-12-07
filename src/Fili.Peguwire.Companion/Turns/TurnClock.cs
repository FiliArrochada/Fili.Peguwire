namespace Fili.Peguwire.Companion.Turns;

/// <summary>
/// A turn's wall limit (FR-33) that stops while the person is asked something: a consent card waiting
/// (FR-15) takes none of the turn's time, so a careful reader never loses the turn. <see cref="Expired"/>
/// is cancelled once the running time reaches the limit; pauses nest, and the clock runs again only when
/// the last one ends.
/// </summary>
public sealed class TurnClock : IDisposable
{
    readonly TimeProvider _time;
    readonly CancellationTokenSource _expired = new();
    readonly ITimer _timer;
    readonly Lock _lock = new();
    TimeSpan _left;
    long _since;
    int _pauses;
    bool _disposed;

    public TurnClock(TimeSpan limit, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _left = limit;
        _since = _time.GetTimestamp();
        _timer = _time.CreateTimer(_ => Check(), null, limit, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Cancelled when the turn has run its limit, pauses not counted.</summary>
    public CancellationToken Expired => _expired.Token;

    /// <summary>The running time left; frozen while paused, zero once expired.</summary>
    public TimeSpan Left
    {
        get
        {
            lock (_lock)
                return _expired.IsCancellationRequested ? TimeSpan.Zero : Remaining();
        }
    }

    public bool Paused
    {
        get
        {
            lock (_lock)
                return _pauses > 0;
        }
    }

    /// <summary>Stops the clock until the returned handle is disposed (once; a second dispose does nothing).</summary>
    public IDisposable Pause()
    {
        lock (_lock)
        {
            // Measured before counting the pause: Remaining() of a paused clock is the time it froze at.
            if (_pauses == 0 && !_disposed && !_expired.IsCancellationRequested)
            {
                _left = Remaining();
                _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
            _pauses++;
        }
        return new Resume(this);
    }

    void Unpause()
    {
        lock (_lock)
        {
            if (--_pauses > 0 || _disposed || _expired.IsCancellationRequested)
                return;
            _since = _time.GetTimestamp();
            _timer.Change(_left > TimeSpan.Zero ? _left : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Under the lock: the running time left now.</summary>
    TimeSpan Remaining()
    {
        if (_pauses > 0)
            return _left;
        var left = _left - _time.GetElapsedTime(_since);
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    void Check()
    {
        lock (_lock)
        {
            if (_disposed || _pauses > 0 || _expired.IsCancellationRequested)
                return;
            var left = Remaining();
            if (left > TimeSpan.Zero)
            {
                _timer.Change(left, Timeout.InfiniteTimeSpan); // fired early: a timer's tick is not exact
                return;
            }
        }
        _expired.Cancel();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;
            _disposed = true;
        }
        // Only the timer: the token stays readable by a call that still holds it (a source with no timer holds nothing).
        _timer.Dispose();
    }

    sealed class Resume(TurnClock clock) : IDisposable
    {
        int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0)
                clock.Unpause();
        }
    }
}
