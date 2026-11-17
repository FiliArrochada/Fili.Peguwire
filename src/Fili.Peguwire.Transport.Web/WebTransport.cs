using Fili.Peguwire.Pairing;
using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Web;

/// <summary>Joins and carries a computer by a web pairing code (<see cref="WebCode"/>): <see cref="WebCarrier"/> with its token.</summary>
public sealed class WebTransport : IPairingTransport
{
    public string Kind => PairingKinds.Web;

    public JoinCode? Read(string link) => WebCode.Parse(link) is { } code ? new JoinCode(code.ToMachine(), code.Token) : null;

    public IHerdrTransport Carrier(PairedMachine machine, string secret) => new WebCarrier(WebCode.ConnectUri(machine, secret), machine.HostKey, machine.Name);
}
