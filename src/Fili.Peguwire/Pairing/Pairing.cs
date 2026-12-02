using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// A desktop joining computers by code (docs/design/17): every joined computer is one more computer in
/// the window, so nothing is "in use" (<see cref="IComputerPairing.Machine"/> is null) and nothing
/// switches. Its own type, so a phone's one-at-a-time pairing is never taken for it.
/// </summary>
public interface IComputerJoining : IComputerPairing;

/// <summary>
/// The connection to a computer this desktop joined by a pairing code (docs/design/17), with the
/// secret from the store, carried by the transport of its kind.
/// </summary>
public interface IJoinedCarriers
{
    /// <summary>The transport to <paramref name="machine"/>'s core; it fails, saying why, when its key is gone.</summary>
    HerdrNet.Transport.IHerdrTransport For(PairedMachine machine);
}

/// <summary>
/// A phone pairing with computers and reaching one's core at a time (Android and iOS heads).
/// It keeps every computer it paired with; the one in use is <see cref="Machine"/>.
/// </summary>
public interface IComputerPairing
{
    /// <summary>The computer in use; null when none is paired.</summary>
    PairedMachine? Machine { get; }

    /// <summary>Every computer paired with, in pairing order.</summary>
    IReadOnlyList<PairedMachine> Machines { get; }

    /// <summary>
    /// Pairs from a link (scanned or pasted), adds the computer (a new code from the same computer and
    /// account replaces its old one) and switches to it; null when done, else why not.
    /// </summary>
    string? Pair(string link);

    /// <summary>
    /// Tries the code's computer once, keeping nothing (<see cref="PairingCheck"/>): Pair calls this first
    /// so a code that cannot connect says why in the dialog, not later in a tooltip.
    /// </summary>
    Task<PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default);

    /// <summary>Uses computer <paramref name="id"/>: leaves the current one and connects to it.</summary>
    void Switch(string id);

    /// <summary>
    /// Forgets computer <paramref name="id"/> and its key (that computer still lists the phone until it
    /// unpairs it). Forgetting the one in use switches to another, if any.
    /// </summary>
    void Forget(string id);

    /// <summary>Paired, switched or forgotten (on the UI thread).</summary>
    event Action? Changed;

    /// <summary>
    /// The computer in use said it unpaired this device, which then forgot it (on the UI thread, after
    /// <see cref="Changed"/>). Only a carrier that can hear that raises it (<see cref="IUnpairingCarrier"/>).
    /// </summary>
    event Action<PairedMachine>? Removed { add { } remove { } }
}
