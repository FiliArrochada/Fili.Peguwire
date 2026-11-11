namespace Fili.Peguwire.Pairing;

/// <summary>Secrets kept encrypted by the platform (Android Keystore, iOS Keychain), never in a plain file.</summary>
public interface ISecretStore
{
    void Save(string id, string secret);

    /// <summary>The secret, or null when there is none (or it can no longer be decrypted).</summary>
    string? Load(string id);

    void Delete(string id);
}

/// <summary>
/// A computer offering phones its core (desktop head): each phone gets a key of its own, which this
/// machine's SSH server lets run nothing but <c>hc connect</c>; unpairing removes it.
/// </summary>
public interface IPhonePairing
{
    /// <summary>Why no phone can be paired here (no SSH server, no hc…); null when one can.</summary>
    string? Unavailable { get; }

    /// <summary>Where the keys go (shown before adding one).</summary>
    string KeysFile { get; }

    /// <summary>What else to know before adding a key (Windows will ask for permission…); null when nothing.</summary>
    string? Note { get; }

    /// <summary>What a paired phone's key may run.</summary>
    string ForcedCommand { get; }

    /// <summary>The address the code offers unless the person changes it: this machine on its network.</summary>
    string DefaultHost { get; }

    /// <summary>
    /// Makes a key for <paramref name="phoneName"/>, lets it in, and returns the link and its QR code. The
    /// code tells the other device to reach <paramref name="host"/>:<paramref name="port"/>, which may be a
    /// VPN name or a forwarded address rather than this machine's own.
    /// </summary>
    PhoneOffer Offer(string phoneName, string host, int port);

    /// <summary>The phones paired with this machine.</summary>
    IReadOnlyList<PairedPhone> Phones();

    /// <summary>Removes a phone's key: it can no longer connect.</summary>
    void Unpair(string id);
}

/// <summary>
/// A desktop joining computers by code (docs/design/17): every joined computer is one more computer in
/// the window, so nothing is "in use" (<see cref="IComputerPairing.Machine"/> is null) and nothing
/// switches. Its own type, so a phone's one-at-a-time pairing is never taken for it.
/// </summary>
public interface IComputerJoining : IComputerPairing;

/// <summary>
/// The SSH connection to a computer this desktop joined by a pairing code (docs/design/17), with the
/// key from the secret store; the head that can carry SSH provides it.
/// </summary>
public interface IJoinedCarriers
{
    /// <summary>The transport to <paramref name="machine"/>'s core; it fails, saying why, when its key is gone.</summary>
    HerdrNet.Transport.IHerdrTransport For(PairedMachine machine);
}

/// <summary>A joined computer this build cannot reach (no SSH, or no key): every attempt fails, saying so.</summary>
public sealed class NoCarrier(string name) : HerdrNet.Transport.IHerdrTransport
{
    public string Description => name;

    public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) =>
        throw new HerdrNet.HerdrConnectionException(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_NoKey, name));
}

/// <summary>A pairing link and its QR code (true: a dark module).</summary>
public sealed record PhoneOffer(PairingCode Code, bool[,] Modules);

/// <summary>A phone whose key this machine accepts.</summary>
public sealed record PairedPhone(string Id, string Name);

/// <summary>
/// A phone pairing with computers and reaching one's core at a time over SSH (Android and iOS heads).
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

    /// <summary>Uses computer <paramref name="id"/>: leaves the current one and connects to it.</summary>
    void Switch(string id);

    /// <summary>
    /// Forgets computer <paramref name="id"/> and its key (that computer still lists the phone until it
    /// unpairs it). Forgetting the one in use switches to another, if any.
    /// </summary>
    void Forget(string id);

    /// <summary>Paired, switched or forgotten (on the UI thread).</summary>
    event Action? Changed;
}
