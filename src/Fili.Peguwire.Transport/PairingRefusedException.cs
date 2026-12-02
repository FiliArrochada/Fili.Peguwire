using HerdrNet;

namespace Fili.Peguwire.Transport;

/// <summary>
/// The paired computer turned this device away: it no longer takes its key (unpaired there), or it
/// answered with another server key than the pairing carried. Trying again changes nothing until the
/// person acts, so no countdown is shown, and the carrier does not dial again until asked
/// (<see cref="IRefusingCarrier"/>): every try is a failed login there, and SSH servers penalise those.
/// </summary>
public sealed class PairingRefusedException(string message, Exception? inner = null) : HerdrConnectionException(message, inner)
{
    /// <summary>
    /// What answered is not the computer the code named (another server key or certificate): the
    /// address leads elsewhere, or it was reinstalled. False: the computer turned this device's key away.
    /// </summary>
    public bool OtherComputer { get; init; }
}

/// <summary>A carrier that remembers a refusal and fails at once, without dialling, until <see cref="AllowAgain"/>.</summary>
public interface IRefusingCarrier
{
    /// <summary>The person asked to try again (or paired again): the next attempt dials.</summary>
    void AllowAgain();

    /// <summary>Whether the next attempt fails at once without dialling (refused before, not allowed again yet).</summary>
    bool Refusing { get; }
}

/// <summary>A carrier that can say a little more about its last attempt, for the log: what answered.</summary>
public interface IDialNotes
{
    /// <summary>
    /// A short note on the last attempt (the SSH server's version, which proves it was reached), or null.
    /// Text the other side chose: it is logged only through <see cref="SafeText.OneLine"/>.
    /// </summary>
    string? LastNote { get; }
}
