using HerdrNet.Model;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// Tells the terminals Peguwire removed from those that went without it asking (owner, 2026-12-11: ended
/// terminals vanished from a rebooted computer's core when one other terminal was ended and removed, and
/// nothing said by whom). One per computer: <see cref="Requested"/> is told before every <c>terminal.rm</c>
/// Peguwire sends, <see cref="Seen"/> gets every row that left the list. It only tells; it changes nothing.
/// </summary>
public sealed class RemovalWatch
{
    /// <summary>Removals this close to the one before belong to the same burst.</summary>
    public static readonly TimeSpan Burst = TimeSpan.FromSeconds(5);

    /// <summary>How long a removal Peguwire asked for waits for its terminal to leave the list.</summary>
    public static readonly TimeSpan RequestKept = TimeSpan.FromMinutes(1);

    readonly Lock _gate = new();
    readonly Dictionary<string, DateTimeOffset> _requested = new();
    readonly List<string> _burst = [];
    DateTimeOffset _last = DateTimeOffset.MinValue;

    /// <summary>Peguwire is about to remove <paramref name="address"/> (before the call: its event may come before the reply).</summary>
    public void Requested(string address, DateTimeOffset now)
    {
        lock (_gate)
            _requested[address] = now;
    }

    /// <summary>
    /// Takes the terminals that left the list: those nobody here asked to remove (and the core was not told
    /// to remove when they ended, <see cref="Terminal.Rm"/>), and, once two or more went in one burst,
    /// every address of that burst so far, to be said; null when there is nothing to say.
    /// </summary>
    public (IReadOnlyList<Terminal> Unasked, IReadOnlyList<string>? Burst) Seen(IReadOnlyList<Terminal> gone, DateTimeOffset now)
    {
        lock (_gate)
        {
            foreach (var stale in _requested.Where(r => now - r.Value > RequestKept).Select(r => r.Key).ToList())
                _requested.Remove(stale);
            var unasked = gone.Where(t => !_requested.Remove(t.Address) && !t.Rm).ToList();
            if (unasked.Count == 0)
                return (unasked, null);
            if (now - _last > Burst)
                _burst.Clear();
            _last = now;
            _burst.AddRange(unasked.Select(t => t.Address));
            return (unasked, _burst.Count >= 2 ? _burst.ToList() : null);
        }
    }
}
