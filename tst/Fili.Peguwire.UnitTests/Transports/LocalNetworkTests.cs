using System.Net;
using Fili.Peguwire.Transport;
using Xunit;

namespace Fili.Peguwire.UnitTests.Transports;

public class LocalNetworkTests
{
    private static LocalNetwork.Candidate C(string address, int prefix, params string[] gateways) =>
        new(IPAddress.Parse(address), prefix, gateways.Select(IPAddress.Parse).ToList());

    [Fact]
    public void Away_from_home_offers_the_vpns_known_by_name_and_nothing_else()
    {
        var found = LocalNetwork.Named([
            ("Wi-Fi Intel(R) Wi-Fi 6 AX201", IPAddress.Parse("192.168.1.98")),
            ("ZeroTier One [a84ac5c10a9afa5b] ZeroTier Virtual Port", IPAddress.Parse("10.147.17.63")),
            ("vEthernet (WSL) Hyper-V Virtual Ethernet Adapter", IPAddress.Parse("172.20.0.1")),
            ("tailscale0", IPAddress.Parse("100.101.102.103")),
            ("utun4", IPAddress.Parse("100.90.1.2")),          // Tailscale on macOS: known by its range
            ("Ethernet", IPAddress.Parse("100.128.0.1")),      // just outside 100.64.0.0/10
        ]);

        Assert.Equal([
            new LocalNetwork.VirtualNetwork("ZeroTier", "10.147.17.63"),
            new LocalNetwork.VirtualNetwork("Tailscale", "100.101.102.103"),
            new LocalNetwork.VirtualNetwork("Tailscale", "100.90.1.2"),
        ], found);
    }

    [Fact]
    public void A_virtual_network_listed_first_loses_to_the_router_s_subnet()
    {
        // ZeroTier on Windows: listed before Wi-Fi, with a gateway outside its own /24.
        var picked = LocalNetwork.Pick([
            C("192.168.56.1", 24),
            C("10.147.17.63", 24, "25.255.255.254"),
            C("192.168.1.16", 24, "192.168.1.1"),
        ]);

        Assert.Equal(IPAddress.Parse("192.168.1.16"), picked);
    }

    [Fact]
    public void With_no_gateway_in_its_subnet_the_first_with_a_gateway_is_kept()
    {
        var picked = LocalNetwork.Pick([
            C("192.168.56.1", 24),
            C("10.147.17.63", 24, "25.255.255.254"),
        ]);

        Assert.Equal(IPAddress.Parse("10.147.17.63"), picked);
    }

    [Fact]
    public void No_gateway_at_all_picks_nothing() =>
        Assert.Null(LocalNetwork.Pick([C("192.168.56.1", 24)]));
}
