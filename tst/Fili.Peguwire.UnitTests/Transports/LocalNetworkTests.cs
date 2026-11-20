using System.Net;
using Fili.Peguwire.Transport;
using Xunit;

namespace Fili.Peguwire.UnitTests.Transports;

public class LocalNetworkTests
{
    private static LocalNetwork.Candidate C(string address, int prefix, params string[] gateways) =>
        new(IPAddress.Parse(address), prefix, gateways.Select(IPAddress.Parse).ToList());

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
