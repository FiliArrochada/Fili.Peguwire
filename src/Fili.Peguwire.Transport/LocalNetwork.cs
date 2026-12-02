using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Fili.Peguwire.Transport;

/// <summary>This machine on its network, as a way to give access offers it.</summary>
public static class LocalNetwork
{
    /// <summary>
    /// The IPv4 address a device on this network reaches: one whose interface's gateway lies inside the
    /// address's own subnet (a real router). The first address with any gateway when none does, and the
    /// machine's name when there is none.
    /// </summary>
    public static string Address()
    {
        var candidates = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => n.GetIPProperties())
            .SelectMany(p => p.UnicastAddresses
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => new Candidate(
                    a.Address,
                    a.PrefixLength,
                    p.GatewayAddresses.Select(g => g.Address).ToList())))
            .ToList();
        return Pick(candidates)?.ToString() ?? Environment.MachineName;
    }

    /// <summary>An IPv4 address of this machine, the adapter it is on (as the system names it) and that adapter's id.</summary>
    public sealed record LocalAddress(string Address, string Adapter, string AdapterId);

    /// <summary>
    /// Every IPv4 address of an adapter that is up, loopback and self-assigned (169.254.x.x) ones left
    /// out: the addresses a device could be given, each with where it is.
    /// </summary>
    public static IReadOnlyList<LocalAddress> Addresses() =>
        [.. NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IsSelfAssigned(a.Address))
                .Select(a => new LocalAddress(a.Address.ToString(), n.Name, n.Id)))];

    static bool IsSelfAssigned(IPAddress address) => (ToUInt(address) & 0xFFFF0000) == 0xA9FE0000;   // 169.254.0.0/16

    /// <summary>One IPv4 address of an interface that is up, with its prefix and that interface's gateways.</summary>
    internal sealed record Candidate(IPAddress Address, int PrefixLength, IReadOnlyList<IPAddress> Gateways);

    /// <summary>
    /// The address a device on the network should dial. A virtual network (ZeroTier, some VPNs) reports a
    /// gateway outside its own subnet, and may come first in the list: an address whose gateway is inside its
    /// subnet wins over it.
    /// </summary>
    internal static IPAddress? Pick(IEnumerable<Candidate> candidates)
    {
        var withGateway = candidates
            .Select(c => (c.Address, c.PrefixLength, Gateways: c.Gateways
                .Where(g => g.AddressFamily == AddressFamily.InterNetwork && !g.Equals(IPAddress.Any))
                .ToList()))
            .Where(c => c.Gateways.Count > 0)
            .ToList();
        return withGateway.FirstOrDefault(c => c.Gateways.Any(g => SameSubnet(c.Address, g, c.PrefixLength))).Address
            ?? withGateway.FirstOrDefault().Address;
    }

    /// <summary>A virtual network this machine is on, by its product's name, and its address there.</summary>
    public sealed record VirtualNetwork(string Name, string Address);

    /// <summary>
    /// The VPNs this machine is on that a device away from home can use (ZeroTier, Tailscale…), each with
    /// its IPv4 address: what *Away from home* offers. Only networks known by name: a hypervisor's or WSL's
    /// virtual adapter reaches nothing outside this machine.
    /// </summary>
    public static IReadOnlyList<VirtualNetwork> VirtualNetworks() => Named(NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => (n.Name + " " + n.Description, a.Address))));

    static readonly string[] VpnNames = ["ZeroTier", "Tailscale", "WireGuard", "NetBird", "Nebula", "Hamachi"];

    /// <summary>Each address on an interface named after a known VPN, or in Tailscale's 100.64.0.0/10, once.</summary>
    internal static IReadOnlyList<VirtualNetwork> Named(IEnumerable<(string Interface, IPAddress Address)> addresses) =>
        [.. addresses
            .Select(a => (Name: VpnNames.FirstOrDefault(v => a.Interface.Contains(v, StringComparison.OrdinalIgnoreCase))
                ?? (InTailscaleRange(a.Address) ? "Tailscale" : null), a.Address))
            .Where(a => a.Name is not null)
            .Select(a => new VirtualNetwork(a.Name!, a.Address.ToString()))
            .Distinct()];

    static bool InTailscaleRange(IPAddress address) => (ToUInt(address) & 0xFFC00000) == 0x64400000;   // 100.64.0.0/10

    private static bool SameSubnet(IPAddress a, IPAddress b, int prefixLength)
    {
        if (prefixLength is <= 0 or > 32) return false;
        var mask = uint.MaxValue << (32 - prefixLength);
        return (ToUInt(a) & mask) == (ToUInt(b) & mask);
    }

    private static uint ToUInt(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return (uint)bytes[0] << 24 | (uint)bytes[1] << 16 | (uint)bytes[2] << 8 | bytes[3];
    }
}
