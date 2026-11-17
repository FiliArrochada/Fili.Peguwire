using Fili.Peguwire.Pairing;
using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Ssh;

/// <summary>Carries a computer joined by an SSH pairing code: <see cref="SshCarrier"/> with the key the code gave.</summary>
public sealed class SshTransport : IPairingTransport
{
    public string Kind => PairingKinds.Ssh;

    public IHerdrTransport Carrier(PairedMachine machine, string secret) => new SshCarrier(machine, secret);
}
