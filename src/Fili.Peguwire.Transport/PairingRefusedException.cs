using HerdrNet;

namespace Fili.Peguwire.Transport;

/// <summary>
/// The paired computer turned this device away: it no longer takes its key (unpaired there), or it
/// answered with another server key than the pairing carried. Trying again changes nothing until the
/// person acts, so no countdown is shown, and the carrier does not dial again until asked
/// (<see cref="IRefusingCarrier"/>): every try is a failed login there, and SSH servers penalise those.
/// </summary>
public sealed class PairingRefusedException(string message, Exception? inner = null) : HerdrConnectionException(message, inner);

/// <summary>A carrier that remembers a refusal and fails at once, without dialling, until <see cref="AllowAgain"/>.</summary>
public interface IRefusingCarrier
{
    /// <summary>The person asked to try again (or paired again): the next attempt dials.</summary>
    void AllowAgain();
}
