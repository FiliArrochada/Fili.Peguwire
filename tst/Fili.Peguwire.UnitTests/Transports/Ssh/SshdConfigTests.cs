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
}
