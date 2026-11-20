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
