using Fili.Peguwire.Companion.Consent;

namespace Fili.Peguwire.Companion.Turns;

/// <summary>
/// One turn as the tools see it: its clock (paused while the person is asked) and the gate that says whether
/// notes or history may go to its brain (FR-15). A turn made with no gate lets nothing leave.
/// </summary>
public sealed class CompanionTurn(TurnClock clock, IReleaseGate? release = null)
{
    public TurnClock Clock { get; } = clock;

    public IReleaseGate Release { get; } = release ?? ReleaseGates.NothingLeaves;
}
