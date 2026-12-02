using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh.Host;
using Xunit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// What giving access over SSH knows will keep a device out before any code is made: the server's user
/// and group lines, and an address on a network Windows counts as public (docs/design/26).
/// </summary>
public class SshAccessTests
{
    static readonly string[] Zoe = ["zoe", @"DESK\zoe"];

    [Theory]
    [InlineData("", true, SshdAccess.Allowed)]
    [InlineData("DenyUsers zoe", true, SshdAccess.DeniedByName)]
    [InlineData("DenyUsers bob z*", true, SshdAccess.DeniedByName)]
    [InlineData("DenyUsers zo", true, SshdAccess.Allowed)]
    [InlineData("AllowUsers bob", true, SshdAccess.NotListed)]
    [InlineData("AllowUsers bob\nAllowUsers zoe@10.0.0.*", true, SshdAccess.Allowed)]
    [InlineData(@"AllowUsers desk\Zoe", true, SshdAccess.Allowed)]
    [InlineData("AllowUsers Zoe", false, SshdAccess.NotListed)]
    [InlineData("AllowUsers zoey z?", true, SshdAccess.NotListed)]
    [InlineData("AllowUsers zo?", true, SshdAccess.Allowed)]
    [InlineData("#AllowUsers bob", true, SshdAccess.Allowed)]
    [InlineData("AllowGroups sshusers", true, SshdAccess.LimitedByGroup)]
    [InlineData("AllowUsers zoe\nDenyGroups guests", true, SshdAccess.LimitedByGroup)]
    [InlineData("Port 22\nMatch Group administrators\n  AllowUsers bob", true, SshdAccess.Allowed)]
    public void The_servers_user_and_group_lines_say_whether_this_account_gets_in(string config, bool ignoreCase, SshdAccess expected) =>
        Assert.Equal(expected, SshdConfig.Access(config.Split('\n'), Zoe, ignoreCase));

    [Fact]
    public void An_account_the_server_turns_away_is_a_warning_naming_it()
    {
        Assert.Empty(SshPairingMethod.WarningsFor(SshdAccess.Allowed, "zoe"));
        Assert.Equal([Fmt(Tr.Pair_SshdDenies, "zoe")], SshPairingMethod.WarningsFor(SshdAccess.DeniedByName, "zoe"));
        Assert.Equal([Fmt(Tr.Pair_SshdNotListed, "zoe")], SshPairingMethod.WarningsFor(SshdAccess.NotListed, "zoe"));
        Assert.Equal([Fmt(Tr.Pair_SshdGroups, "zoe")], SshPairingMethod.WarningsFor(SshdAccess.LimitedByGroup, "zoe"));
    }

    static readonly LocalNetwork.LocalAddress[] Here =
    [
        new("192.0.2.23", "Wi-Fi", "{AAA}"),
        new("198.51.100.7", "ZeroTier One", "{BBB}"),
        new("172.20.0.1", "vEthernet (WSL)", "{CCC}"),
    ];

    static readonly Dictionary<string, NetworkCategory> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["{aaa}"] = NetworkCategory.Private,
        ["{BBB}"] = NetworkCategory.Public,
    };

    [Fact]
    public void An_address_on_a_public_network_warns_and_a_private_one_only_says_where_it_is()
    {
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_AddressOnPublic, "198.51.100.7", "ZeroTier One"), true), SshPairingMethod.Describe(" 198.51.100.7 ", Here, Categories));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_AddressOnPrivate, "192.0.2.23", "Wi-Fi"), false), SshPairingMethod.Describe("192.0.2.23", Here, Categories));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_AddressOn, "172.20.0.1", "vEthernet (WSL)"), false), SshPairingMethod.Describe("172.20.0.1", Here, Categories));
    }

    [Fact]
    public void An_address_elsewhere_may_be_forwarded_and_a_name_says_nothing()
    {
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_AddressElsewhere, "203.0.113.9"), false), SshPairingMethod.Describe("203.0.113.9", Here, Categories));
        Assert.Null(SshPairingMethod.Describe("desk.example.org", Here, Categories));
        Assert.Null(SshPairingMethod.Describe("  ", Here, Categories));
    }

    [Fact]
    public void Windows_names_each_networks_adapter_as_dotnet_does()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var ids = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Select(n => n.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var categories = NetworkCategories.ByAdapter();

        // A machine on any network has at least one; each must be an adapter .NET lists, or no address would ever match it.
        Assert.All(categories.Keys, id => Assert.Contains(id, ids));
        if (System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
            Assert.NotEmpty(categories);
    }

    [Fact]
    public void The_offers_log_line_says_where_the_address_is_in_english()
    {
        Assert.Equal("on ZeroTier One, public network", SshPairingMethod.WhereInLog("198.51.100.7", Here, Categories));
        Assert.Equal("on vEthernet (WSL), unknown network", SshPairingMethod.WhereInLog("172.20.0.1", Here, Categories));
        Assert.Equal("not an address of this computer", SshPairingMethod.WhereInLog("desk.example.org", Here, Categories));
    }
}
