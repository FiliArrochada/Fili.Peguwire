namespace Fili.Peguwire.Terminals;

/// <summary>
/// Unread clears on focus, not on attach (P8): when a terminal's pane has had keyboard focus in the
/// active window for <see cref="Dwell"/> while it is unread, it is marked read up to its turn. A glance
/// (shown in a split, focus elsewhere, window in the background) leaves it unread. UI thread only.
/// </summary>
public sealed class SeenTracker
{
    /// <summary>How long a pane must hold focus.</summary>
    public static readonly TimeSpan Dwell = TimeSpan.FromSeconds(1);

    readonly Func<TimeSpan, Action, IDisposable> _schedule;
    readonly Func<string, bool> _isUnread;
    readonly Action<string> _markRead;
    string? _focused;
    bool _active = true;
    IDisposable? _pending;

    /// <param name="schedule">Runs an action once after a delay, on the UI thread; disposing cancels it.</param>
    /// <param name="isUnread">Whether a terminal is unread now.</param>
    /// <param name="markRead">Sets its <c>herdr.seen</c>.</param>
    public SeenTracker(Func<TimeSpan, Action, IDisposable> schedule, Func<string, bool> isUnread, Action<string> markRead)
    {
        _schedule = schedule;
        _isUnread = isUnread;
        _markRead = markRead;
    }

    /// <summary>The terminal whose pane has keyboard focus now; null when focus is anywhere else.</summary>
    public void Focused(string? address)
    {
        if (address == _focused)
            return;
        _focused = address;
        Restart();
    }

    /// <summary>The window became active or inactive.</summary>
    public void WindowActive(bool active)
    {
        if (active == _active)
            return;
        _active = active;
        Restart();
    }

    /// <summary>Terminals changed (a turn ended while focused): start counting if not already.</summary>
    public void TerminalsChanged()
    {
        if (_pending is null)
            Restart();
    }

    void Restart()
    {
        _pending?.Dispose();
        _pending = null;
        if (!_active || _focused is not { } address || !_isUnread(address))
        {
            _marked = null;
            return;
        }

        if (_marked == address)
            return; // marked; waiting for the label to come back through the mirror
        _pending = _schedule(Dwell, () =>
        {
            _pending = null;
            if (_active && _focused == address && _isUnread(address))
            {
                _marked = address;
                _markRead(address);
            }
        });
    }

    string? _marked;
}
