namespace Fili.Peguwire.Transport;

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

    /// <summary>
    /// Whether the code names an address the person may change (<see cref="DefaultHost"/>, <see cref="DefaultPort"/>);
    /// false where the device finds this computer another way (an open Remote Desktop session).
    /// </summary>
    bool AsksAddress => true;

    /// <summary>The address the code offers unless the person changes it: this machine on its network.</summary>
    string DefaultHost { get; }

    /// <summary>The port the code offers unless the person changes it.</summary>
    int DefaultPort { get; }

    /// <summary>
    /// What is known to keep a device out this way whatever the address (the server turns this account
    /// away), each a line; shown as a warning before a code is made, which is still allowed.
    /// </summary>
    IReadOnlyList<string> Warnings => [];

    /// <summary>
    /// What <paramref name="host"/> means here: the adapter and network it is on, and a warning when
    /// that network is known to keep this way closed; null when there is nothing to say.
    /// </summary>
    AddressNote? DescribeAddress(string host) => null;

    /// <summary>This machine's addresses a device could be given, each with its adapter, to pick from.</summary>
    IReadOnlyList<LocalNetwork.LocalAddress> Addresses => [];

    /// <summary>
    /// What this computer's server has seen of other machines since the code was shown at
    /// <paramref name="since"/> (<paramref name="waited"/> ago), asked again and again while the code
    /// waits: the latest attempt and how it went, or that none has come; null when nothing is known.
    /// </summary>
    AddressNote? ServerNote(DateTimeOffset since, TimeSpan waited) => null;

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

/// <summary>What an address means for a way in (<see cref="IPairingMethod.DescribeAddress"/>): words, and whether they warn.</summary>
public sealed record AddressNote(string Text, bool Warning);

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

/// <summary>
/// A carrier that can see, without dialling, whether its computer can be reached now (an open
/// Remote Desktop session with Peguwire in it). A computer reached through one is dialled again by
/// itself when it becomes reachable while the app waits for the person (ADR-0011's exception):
/// only on that change, so a computer that is there but fails for another reason still waits.
/// </summary>
public interface IReachableCarrier
{
    /// <summary>Whether the computer can be reached now. Cheap, and never opens a connection.</summary>
    bool Reachable { get; }
}

/// <summary>What a pairing code gives the joining device: the computer (settings) and its secret (the encrypted store).</summary>
public sealed record JoinCode(PairedMachine Machine, string Secret);

/// <summary>Picks the transport for a joined computer by its kind.</summary>
public static class PairingTransports
{
    /// <summary>
    /// The carrier to <paramref name="machine"/>: its kind's transport with <paramref name="secret"/>, or a
    /// <see cref="NoCarrier"/> saying why not (no secret, or a kind this build cannot carry). With
    /// <paramref name="log"/>, every attempt it makes is logged (<see cref="LoggedCarrier"/>): find what
    /// the carrier can do through <see cref="Carriers.Find{T}"/>, never with <c>is</c>.
    /// </summary>
    public static HerdrNet.Transport.IHerdrTransport For(IEnumerable<IPairingTransport> transports, PairedMachine machine, string? secret,
        Microsoft.Extensions.Logging.ILogger? log = null) =>
        secret is not null && transports.FirstOrDefault(t => t.Kind == machine.Kind) is { } transport
            ? log is null ? transport.Carrier(machine, secret) : new LoggedCarrier(transport.Carrier(machine, secret), machine, log)
            : new NoCarrier(machine.Name);

    /// <summary>
    /// The carrier to <paramref name="machine"/> with its secret read only at the first dial, off the UI
    /// thread (<see cref="DeferredCarrier"/>); an attempt without a secret fails saying so, and the next
    /// one reads it again.
    /// </summary>
    public static HerdrNet.Transport.IHerdrTransport For(IEnumerable<IPairingTransport> transports, PairedMachine machine, Func<string?> secret,
        Microsoft.Extensions.Logging.ILogger? log = null)
    {
        if (transports.FirstOrDefault(t => t.Kind == machine.Kind) is not { } transport)
            return new NoCarrier(machine.Name);
        var deferred = new DeferredCarrier(transport.Carrier(machine, ""),
            () => secret() is { } s ? transport.Carrier(machine, s) : null, () => new NoCarrier(machine.Name));
        return log is null ? deferred : new LoggedCarrier(deferred, machine, log);
    }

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
public sealed record PairingOffer(string Id, string Link, string Warning, bool[,] Modules, IReadOnlyList<string>? DeviceSteps = null)
{
    /// <summary>What to do on the other device, in order: the way's own steps, else open Peguwire and scan or paste.</summary>
    public IReadOnlyList<string> Steps => DeviceSteps ?? ScanSteps;

    /// <summary>The steps of a code a phone scans or another device pastes.</summary>
    public static IReadOnlyList<string> ScanSteps =>
        [Localization.Texts.Tr.Pair_StepOpen, Localization.Texts.Fmt(Localization.Texts.Tr.Pair_StepScan, Localization.Texts.Tr.Pair_DeviceTitle, Localization.Texts.Tr.Pair_Join)];
}

/// <summary>A device whose credential this machine accepts.</summary>
public sealed record PairedDevice(string Id, string Name);

/// <summary>A device let in with a token: this machine keeps only the token's SHA-256 (hex), to check it.</summary>
public sealed record TokenDevice(string Id, string Name, string TokenHash);
