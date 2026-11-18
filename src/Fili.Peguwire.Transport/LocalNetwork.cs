using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Fili.Peguwire.Transport;

/// <summary>This machine on its network, as a way to give access offers it.</summary>
public static class LocalNetwork
{
    /// <summary>
    /// The IPv4 address of the interface with a gateway (the one a device on this network reaches); the
    /// machine's name when there is none.
    /// </summary>
    public static string Address() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => n.GetIPProperties())
            .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any)))
            .SelectMany(p => p.UnicastAddresses)
            .Select(a => a.Address)
            .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString()
        ?? Environment.MachineName;
}
