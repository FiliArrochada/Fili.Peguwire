using Fili.Peguwire.Pairing;
using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Relay;

/// <summary>Joins and carries a computer by a relay pairing code (<see cref="RelayCode"/>): <see cref="RelayCarrier"/> with its token.</summary>
public sealed class RelayTransport : IPairingTransport
{
    public string Kind => RelayCode.Kind;

    public JoinCode? Read(string link) => RelayCode.Parse(link) is { } code ? new JoinCode(code.ToMachine(), code.Token) : null;

    public IHerdrTransport Carrier(PairedMachine machine, string secret) =>
        new RelayCarrier(new Uri(machine.Address ?? throw new InvalidOperationException("A relay computer has no address.")), machine.HostKey, secret, machine.Name);
}
