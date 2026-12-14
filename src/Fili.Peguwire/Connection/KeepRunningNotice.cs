using Fili.Peguwire.Common;

namespace Fili.Peguwire.Connection;

/// <summary>
/// What the phone's ongoing notice says while it keeps running in the background (22d #23): "watching your
/// agents" only while it can, and that a computer waits for Reconnect once one does (ADR-0011: a lost line
/// waits for the person), so the notice never says the phone watches what it no longer reaches. It changes
/// only the notice's words; nothing reconnects here.
/// </summary>
public sealed class KeepRunningNotice(MachineRegistry computers, ISystemNotifications notifications)
{
    /// <summary>One followed computer: its handler, to let go of it, and whether its line waits for the person.</summary>
    sealed class Followed(Action<HerdrNet.HerdrConnectionStateChange> handler)
    {
        public Action<HerdrNet.HerdrConnectionStateChange> Handler { get; } = handler;
        public bool Lost { get; set; }
    }

    readonly Lock _gate = new();
    readonly Dictionary<Machine, Followed> _followed = [];
    bool? _said;

    /// <summary>Follows every computer, and those added later; lets go of those removed. UI thread.</summary>
    public void Start()
    {
        computers.Changed += FollowAll;
        FollowAll();
    }

    // The registry is read only here, on the UI thread that changes it. A state change arrives on the
    // computer's own thread, also while the app is out of sight and its UI thread does no work (Android): it
    // updates that computer alone, under the lock, never walking the registry.
    void FollowAll()
    {
        var now = computers.All.ToList();
        lock (_gate)
        {
            foreach (var gone in _followed.Keys.Except(now).ToList())
            {
                gone.Supervisor.StateChanged -= _followed[gone].Handler;
                _followed.Remove(gone);
            }
            foreach (var machine in now.Where(m => !_followed.ContainsKey(m)))
            {
                var followed = new Followed(_ => Update(machine));
                _followed[machine] = followed;
                machine.Supervisor.StateChanged += followed.Handler;
            }
        }
        foreach (var machine in now)
            Update(machine);
    }

    /// <summary>
    /// Takes <paramref name="machine"/>'s state, then tells the notice when what it should say changes: any
    /// computer waiting for the person, or none.
    /// </summary>
    void Update(Machine machine)
    {
        lock (_gate)
        {
            if (!_followed.TryGetValue(machine, out var followed))
                return; // removed meanwhile
            // Read under the lock: whoever takes it last reads the latest state, so an older reading (the UI
            // thread's, on a registry change) never overwrites a newer one.
            followed.Lost = machine.Supervisor.StateDetails is { } s && CarrierWatch.WaitsForPerson(s);
            var any = _followed.Values.Any(f => f.Lost);
            if (_said == any)
                return;
            _said = any;
            // Told under the lock, so two computers' threads never deliver their answers out of order.
            notifications.KeepRunningLost(any);
        }
    }
}
