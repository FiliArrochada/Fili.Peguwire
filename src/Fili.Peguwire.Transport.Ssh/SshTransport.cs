using Fili.Peguwire.Pairing;
using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Ssh;

/// <summary>
/// Joins and carries a computer by an SSH pairing code (<see cref="PairingCode"/>): <see cref="SshCarrier"/>
/// with the private key the code gave.
/// </summary>
public sealed class SshTransport : IPairingTransport
{
    public string Kind => PairingKinds.Ssh;

    public JoinCode? Read(string link) => PairingCode.Parse(link) is { } code ? new JoinCode(code.ToMachine(), code.Key) : null;

    public IHerdrTransport Carrier(PairedMachine machine, string secret) => new SshCarrier(machine, secret);
}
