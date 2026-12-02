using Fili.Peguwire.Transport.Ssh.Host;

namespace Fili.Peguwire.UnitTests;

/// <summary>An administrator's own authorized_keys is read only when sshd_config does not send them elsewhere.</summary>
public class SshdConfigTests
{
    [Theory]
    [InlineData("Match Group administrators")]
    [InlineData("  match group Administrators")]
    [InlineData("Match Group \"administrators\"")]
    [InlineData("Match Group administrators # Windows' default")]
    public void The_default_block_sends_administrators_elsewhere(string line) =>
        Assert.True(SshdConfig.SendsAdministratorsElsewhere(["AuthorizedKeysFile .ssh/authorized_keys", line,
            "       AuthorizedKeysFile __PROGRAMDATA__/ssh/administrators_authorized_keys"]));

    [Theory]
    [InlineData("#Match Group administrators")]
    [InlineData("# Match Group administrators")]
    [InlineData("Match Group administrators-lite")]
    [InlineData("Match User admin")]
    public void A_commented_or_other_block_does_not(string line) =>
        Assert.False(SshdConfig.SendsAdministratorsElsewhere(["AuthorizedKeysFile .ssh/authorized_keys", line]));

    [Theory]
    [InlineData(22, "#Port 22", "AuthorizedKeysFile .ssh/authorized_keys")]
    [InlineData(2222, "Port 2222", "AuthorizedKeysFile .ssh/authorized_keys")]
    [InlineData(2200, "  port 2200   # moved", "Port 2201")]                  // sshd takes the first
    [InlineData(22, "Match Group administrators", "Port 2222")]               // a Match block cannot set it
    [InlineData(22, "Port 0", "Port 99999")]                                   // not a port
    public void The_servers_port_is_its_first_active_port_line_else_22(int port, string first, string second) =>
        Assert.Equal(port, SshdConfig.Port(["# sshd_config", first, second]));
}
