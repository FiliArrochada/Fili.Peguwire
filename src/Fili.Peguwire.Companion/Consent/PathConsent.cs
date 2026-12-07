namespace Fili.Peguwire.Companion.Consent;

/// <summary>
/// A path data takes: a brain (or a cloud speech service) and where its data goes. <see cref="LeavesDevice"/>
/// is false only for a path whose data stays on this device (BR5, a loopback server), which needs no consent.
/// </summary>
public sealed record BrainPath(string Brain, string Destination, bool LeavesDevice);

/// <summary>What <see cref="PathConsent.Check"/> found for a path.</summary>
public enum PathState
{
    /// <summary>Never turned on (or turned off): nothing goes.</summary>
    Off,

    /// <summary>Turned on for another destination: asked again before anything goes (D28).</summary>
    DestinationChanged,

    On,
}

/// <summary>
/// Consent per path (D28, ADR-0030; FR-14, FR-15): every path whose data leaves the device is off until the
/// person turns it on, naming its destination and the data classes it carries, and is asked again when the
/// destination changes. A local-only switch refuses every one. Notes and history are still asked by a card
/// each time (<see cref="TurnConsent"/>); the path only says whether a card may ask at all. Kept in memory
/// here; Settings › Companion keeps it (phase 3).
/// </summary>
public sealed class PathConsent
{
    readonly Dictionary<string, (string Destination, DataClasses Classes)> _on = new(StringComparer.Ordinal);
    readonly Lock _lock = new();

    /// <summary>Refuses every path that leaves the device, whatever was turned on (FR-14).</summary>
    public bool LocalOnly { get; set; }

    /// <summary>The person turned the path on, having seen its destination and classes.</summary>
    public void TurnOn(BrainPath path, DataClasses classes)
    {
        lock (_lock)
            _on[path.Brain] = (path.Destination, classes);
    }

    public void TurnOff(string brain)
    {
        lock (_lock)
            _on.Remove(brain);
    }

    /// <summary>Whether data may take <paramref name="path"/> now, and which classes it carries.</summary>
    public (PathState State, DataClasses Classes) Check(BrainPath path)
    {
        if (!path.LeavesDevice)
            return (PathState.On, DataClasses.AppState | DataClasses.Notes | DataClasses.History);
        if (LocalOnly)
            return (PathState.Off, DataClasses.None);
        lock (_lock)
        {
            if (!_on.TryGetValue(path.Brain, out var given))
                return (PathState.Off, DataClasses.None);
            return string.Equals(given.Destination, path.Destination, StringComparison.Ordinal)
                ? (PathState.On, given.Classes)
                : (PathState.DestinationChanged, DataClasses.None);
        }
    }

    /// <summary>
    /// The release gate for one turn on <paramref name="path"/>: none needed on the device; cards for what the
    /// path carries where it is on; nothing leaves where it is off or its destination changed.
    /// </summary>
    public IReleaseGate GateFor(BrainPath path, IConsentCard card, bool freshAfter)
    {
        if (!path.LeavesDevice)
            return ReleaseGates.StaysOnDevice;
        var (state, classes) = Check(path);
        return state == PathState.On
            ? new TurnConsent(card, path.Destination, classes & (DataClasses.Notes | DataClasses.History), freshAfter)
            : ReleaseGates.NothingLeaves;
    }
}
