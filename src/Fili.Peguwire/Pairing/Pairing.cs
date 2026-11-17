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
/// One way this computer can let another device in to its core (*Give access*); each way
/// is a project of its own (<c>Fili.Peguwire.Transport.&lt;type&gt;</c>), registered by the head that
/// can offer it. Every device it lets in gets a credential of its own, listed here and removed by
/// <see cref="Unpair"/>.
/// </summary>
public interface IPairingMethod
{
    /// <summary>The kind its codes carry: the transport project's own word (<see cref="IPairingTransport.Kind"/>).</summary>
    string Kind { get; }

    /// <summary>Its name in the dialog's choice of ways.</summary>
    string Name { get; }

    /// <summary>Why no device can be let in this way here (no SSH server, no hc…); null when one can.</summary>
    string? Unavailable { get; }

    /// <summary>What letting a device in this way does, shown first.</summary>
    string Explain { get; }

    /// <summary>What else to know before adding one (where its key goes, a permission prompt…), each a line.</summary>
    IReadOnlyList<string> Notes { get; }

    /// <summary>The address the code offers unless the person changes it: this machine on its network.</summary>
    string DefaultHost { get; }

    /// <summary>The port the code offers unless the person changes it.</summary>
    int DefaultPort { get; }

    /// <summary>
    /// Lets <paramref name="deviceName"/> in and returns the link and its QR code. The code tells the
    /// other device to reach <paramref name="host"/>:<paramref name="port"/>, which may be a VPN name or
    /// a forwarded address rather than this machine's own.
    /// </summary>
    PairingOffer Offer(string deviceName, string host, int port);

    /// <summary>The devices let in this way.</summary>
    IReadOnlyList<PairedDevice> Devices();

    /// <summary>Removes a device's credential: it can no longer connect.</summary>
    void Unpair(string id);
}

/// <summary>
/// A way in that is set up on this computer before it offers anything, and is not reached at an
/// address of this computer's own (a relay: its address and key). The dialog then asks for these
/// instead of this computer's address and port.
/// </summary>
public interface IPairingSetup
{
    /// <summary>Whether it is set up: until then the dialog shows the setup.</summary>
    bool IsSetUp { get; }

    /// <summary>What setting it up means, shown above the fields.</summary>
    string SetupExplain { get; }

    /// <summary>The address field's label, and its current value (empty before the first setup).</summary>
    string AddressLabel { get; }

    string Address { get; }

    /// <summary>The key field's label; the key itself is never shown again once saved.</summary>
    string KeyLabel { get; }

    /// <summary>Where it reaches devices through, as shown while set up (<c>relay.example.org</c>).</summary>
    string Through { get; }

    /// <summary>What is wrong with it now (the relay refused the key); null when nothing is known to be.</summary>
    string? Problem { get; }

    /// <summary>
    /// Saves the setup; null when done, else what is wrong. An empty <paramref name="key"/> keeps the
    /// one already saved.
    /// </summary>
    string? SetUp(string address, string key);
}

/// <summary>
/// How a device reaches a computer it joined, for one kind of pairing code (*Get access*): the code's
/// kind picks it. Each head registers the kinds it can carry.
/// </summary>
public interface IPairingTransport
{
    /// <summary>
    /// The kind it carries, a word its own project names (<c>ssh</c>, <c>web</c>): written into every code
    /// and every joined computer, so it never changes once published.
    /// </summary>
    string Kind { get; }

    /// <summary>
    /// Reads a link of its kind (whitespace already taken out): the computer and the secret to keep, or
    /// null when it is not a whole, valid code. Never throws on bad input: it comes from outside.
    /// </summary>
    JoinCode? Read(string link);

    /// <summary>The transport to <paramref name="machine"/>'s core with the secret its code gave.</summary>
    HerdrNet.Transport.IHerdrTransport Carrier(PairedMachine machine, string secret);
}

/// <summary>What a pairing code gives the joining device: the computer (settings) and its secret (the encrypted store).</summary>
public sealed record JoinCode(PairedMachine Machine, string Secret);

/// <summary>Picks the transport for a joined computer by its kind.</summary>
public static class PairingTransports
{
    /// <summary>
    /// The carrier to <paramref name="machine"/>: its kind's transport with <paramref name="secret"/>, or a
    /// <see cref="NoCarrier"/> saying why not (no secret, or a kind this build cannot carry).
    /// </summary>
    public static HerdrNet.Transport.IHerdrTransport For(IEnumerable<IPairingTransport> transports, PairedMachine machine, string? secret) =>
        secret is not null && transports.FirstOrDefault(t => t.Kind == machine.Kind) is { } transport
            ? transport.Carrier(machine, secret)
            : new NoCarrier(machine.Name);

    /// <summary>
    /// Reads a link (scanned, or pasted with stray spaces and line breaks) through the transport of its
    /// kind; null when it is not a code, or of a kind this build cannot carry.
    /// </summary>
    public static JoinCode? Read(IEnumerable<IPairingTransport> transports, string? text)
    {
        var link = PairingLink.Normalize(text);
        return PairingLink.KindOf(link) is { } kind && transports.FirstOrDefault(t => t.Kind == kind) is { } transport
            ? transport.Read(link)
            : null;
    }
}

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

/// <summary>A joined computer this build cannot reach (no transport for its kind, or no key): every attempt fails, saying so.</summary>
public sealed class NoCarrier(string name) : HerdrNet.Transport.IHerdrTransport
{
    public string Description => name;

    public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) =>
        throw new HerdrNet.HerdrConnectionException(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_NoKey, name));
}

/// <summary>
/// A pairing link and its QR code (true: a dark module). <paramref name="Id"/> is the credential just
/// added (Cancel unpairs it); <paramref name="Warning"/> says where the code connects and who else could use it.
/// </summary>
public sealed record PairingOffer(string Id, string Link, string Warning, bool[,] Modules);

/// <summary>A device whose credential this machine accepts.</summary>
public sealed record PairedDevice(string Id, string Name);

/// <summary>A device let in with a token: this machine keeps only the token's SHA-256 (hex), to check it.</summary>
public sealed record TokenDevice(string Id, string Name, string TokenHash);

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
