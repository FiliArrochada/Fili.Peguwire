using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>A name the person gives this computer stands in for its hostname: in its status line and in the codes it gives.</summary>
public sealed class ComputerNameTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-name-");

    public void Dispose() => _dir.Dispose();

    [Theory]
    [InlineData("host-1", null, true, "host-1")]
    [InlineData("host-1", "  ", true, "host-1")]
    [InlineData("host-1", " desk ", true, "desk")]
    [InlineData("far-away", "desk", false, "far-away")]
    public void This_computer_goes_by_its_name_and_others_by_their_cores(string reported, string? name, bool thisComputer, string shown) =>
        Assert.Equal(shown, ConnectionViewModel.ShownCoreName(reported, name, thisComputer));

    [Fact]
    public void Without_a_name_it_is_the_hostname_in_lowercase()
    {
        Assert.Equal(Environment.MachineName.ToLowerInvariant(), new AppSettings().ComputerName);
        Assert.Equal("desk", new AppSettings { LocalName = " desk " }.ComputerName);
    }

}
