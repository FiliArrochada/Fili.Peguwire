using HerdrNet.Transport;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// Joins and carries a computer by a Remote Desktop code (<see cref="RdpCode"/>): <see cref="RdpCarrier"/>
/// with its token. Windows desktop only. Carrying one makes sure mstsc has the plug-in (<see cref="RdpPlugin"/>),
/// so it is set up once a computer is joined this way, and again after every update.
/// </summary>
public sealed class RdpTransport : IPairingTransport
{
    public string Kind => RdpCode.Kind;

    public JoinCode? Read(string link) => RdpCode.Parse(link) is { } code ? new JoinCode(code.ToMachine(), code.Token) : null;

    public IHerdrTransport Carrier(PairedMachine machine, string secret)
    {
        RdpPlugin.EnsureRegistered();
        return new RdpCarrier(machine.HostKey, secret, machine.Name, RdpPlugin.EnsureRegistered, RdpPlugin.WindowWithoutPlugin);
    }
}
