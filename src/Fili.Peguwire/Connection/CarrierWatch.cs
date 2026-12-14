using HerdrNet;

namespace Fili.Peguwire.Connection;

/// <summary>
/// Dials a computer again by itself when its carrier sees it become reachable
/// (<see cref="Transport.IReachableCarrier"/>: a Remote Desktop session opened), while its supervisor
/// waits for the person: after its first attempts, or after a loss. An exception to ADR-0011, which
/// otherwise leaves that to *Reconnect*: looking costs nothing and dials nothing. It acts only when
/// the computer goes from unreachable to reachable, so one that is there but fails for another
/// reason (a stopped core) still waits for the person, and nothing loops.
/// </summary>
public sealed class CarrierWatch
{
    /// <summary>How often it looks while waiting.</summary>
    internal static TimeSpan Every { get; set; } = TimeSpan.FromSeconds(2);

    readonly ConnectionSupervisor _supervisor;
    // The carrier itself, asked again at every look: a joined computer's is made at its first dial
    // (DeferredCarrier), and what answers before then is a stand-in.
    readonly HerdrNet.Transport.IHerdrTransport _carrier;
    readonly Lock _gate = new();
    CancellationTokenSource? _watching;

    CarrierWatch(ConnectionSupervisor supervisor, HerdrNet.Transport.IHerdrTransport carrier)
    {
        (_supervisor, _carrier) = (supervisor, carrier);
        supervisor.StateChanged += OnState;
        OnState(supervisor.StateDetails);
    }

    /// <summary>Watches <paramref name="supervisor"/>'s computer when its carrier can be watched; null when it cannot.</summary>
    public static CarrierWatch? For(ConnectionSupervisor supervisor, HerdrNet.Transport.IHerdrTransport? carrier) =>
        carrier is not null && Transport.Carriers.Find<Transport.IReachableCarrier>(carrier) is not null ? new CarrierWatch(supervisor, carrier) : null;

    /// <summary>Whether the supervisor waits for the person: no attempt of its own is coming.</summary>
    internal static bool WaitsForPerson(HerdrConnectionStateChange change) =>
        change.State == HerdrConnectionState.Disconnected
        || change.State is HerdrConnectionState.Connecting or HerdrConnectionState.Reconnecting && change.Error is not null && change.NextAttemptIn is null;

    void OnState(HerdrConnectionStateChange change)
    {
        lock (_gate)
        {
            if (WaitsForPerson(change))
            {
                if (_watching is null)
                {
                    _watching = new CancellationTokenSource();
                    _ = WatchAsync(change.State == HerdrConnectionState.Disconnected, _watching.Token);
                }

                return;
            }

            // Connected, stopped, or trying by itself: nothing to watch for now.
            _watching?.Cancel();
            _watching = null;
        }
    }

    async Task WatchAsync(bool lost, CancellationToken stop)
    {
        try
        {
            var seenAway = false;
            while (!stop.IsCancellationRequested)
            {
                if (Transport.Carriers.Find<Transport.IReachableCarrier>(_carrier)?.Reachable != true)
                {
                    seenAway = true;
                }
                else if (seenAway)
                {
                    lock (_gate)
                    {
                        if (stop.IsCancellationRequested)
                            return;
                        _watching = null;
                    }

                    // After a loss only a start request dials again (HerdrNet); the far side's Peguwire
                    // runs hc connect for every way in alike.
                    _supervisor.RetryNow(startCore: lost);
                    return;
                }

                await Task.Delay(Every, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
