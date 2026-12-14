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
    readonly Lock _gate = new();
    readonly HashSet<Machine> _followed = [];
    bool? _said;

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
                machine.Supervisor.StateChanged += _ => Update();
        Update();
    }

    /// <summary>Tells the notice when what it should say changes: any computer waiting for the person, or none.</summary>
    internal void Update()
    {
        var lost = computers.All.ToList().Any(m => m.Supervisor.StateDetails is { } s && CarrierWatch.WaitsForPerson(s));
        lock (_gate)
        {
            if (_said == lost)
                return;
            _said = lost;
        }
        notifications.KeepRunningLost(lost);
    }
}
