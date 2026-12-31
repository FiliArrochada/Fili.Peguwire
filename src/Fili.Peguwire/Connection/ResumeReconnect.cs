using HerdrNet;

namespace Fili.Peguwire.Connection;

/// <summary>
/// A phone's app coming back to the front dials again a computer whose line was lost meanwhile
/// (owner, 2026-11-30). Out of sight, Android may hold the app's work: back in front, the connection
/// counts that time as silence ("sent nothing for 132 s") and waits for the person's Reconnect, after
/// every trip to the home screen. Coming back is that request (ADR-0011: a remote comes back on request):
/// exactly one attempt per computer per trip (D110), now for one waiting for the person, or for a loss
/// noticed within <see cref="Grace"/> after, as the silence is only counted once the app runs again.
/// </summary>
public sealed class ResumeReconnect(MachineRegistry computers, TimeProvider? clock = null)
{
    /// <summary>How long after coming back a loss still counts as the trip's.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(20);

    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Lock _gate = new();
    readonly HashSet<Machine> _followed = [];
    readonly HashSet<Machine> _dialled = []; // this trip's: each computer once
    DateTimeOffset? _resumedAt;

    /// <summary>Follows every computer, and those added later. UI thread.</summary>
    public void Start()
    {
        computers.Changed += FollowAll;
        FollowAll();
    }

    void FollowAll()
    {
        foreach (var machine in computers.All)
            if (_followed.Add(machine))
            {
                machine.Supervisor.StateChanged += change => OnState(machine, change);
                // The registry starts a computer before it says one came: a loss already waiting counts too.
                OnState(machine, machine.Supervisor.StateDetails);
            }
    }

    void OnState(Machine machine, HerdrConnectionStateChange change)
    {
        lock (_gate)
            if (machine.IsOff || !ShouldRetry(change, _resumedAt, _clock.GetUtcNow()) || !_dialled.Add(machine))
                return;
        Retry(machine, change);
    }

    /// <summary>The app came back to the front: every computer waiting for the person is dialled again.</summary>
    public void Resumed()
    {
        var waiting = new List<(Machine Machine, HerdrConnectionStateChange State)>();
        lock (_gate)
        {
            _resumedAt = _clock.GetUtcNow();
            _dialled.Clear();
            foreach (var machine in computers.All)
                // Never one the person disconnected (D124): that one waits for their Connect alone.
                if (!machine.IsOff && machine.Supervisor.StateDetails is { } now && CarrierWatch.WaitsForPerson(now) && _dialled.Add(machine))
                    waiting.Add((machine, now));
        }
        foreach (var (machine, now) in waiting)
            Retry(machine, now);
    }

    /// <summary>A loss noticed within <see cref="Grace"/> of coming back, while the person waits on it, is dialled again.</summary>
    internal static bool ShouldRetry(HerdrConnectionStateChange change, DateTimeOffset? resumedAt, DateTimeOffset now) =>
        resumedAt is { } at && now - at <= Grace && CarrierWatch.WaitsForPerson(change);

    static void Retry(Machine machine, HerdrConnectionStateChange change) =>
        machine.Supervisor.RetryNow(startCore: change.State == HerdrConnectionState.Disconnected);
}
