using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Rdp;
using Fili.Peguwire.Transport.Rdp.Host;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>A name the person gives this computer stands in for its hostname: in its status line and in the codes it gives.</summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the Remote Desktop transport, which the core tests do not reference.
public sealed class ComputerNameTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-name-");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task A_code_this_computer_gives_carries_its_name()
    {
        var settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        settings.Update(s => s with { LocalName = "desk" });
        await using var method = new RdpPairingMethod(Options.Create(new HerdrOptions()), settings, NullLoggerFactory.Instance,
            () => new WebGatewayTests.EchoCore(), () => null, windows: true);

        var code = RdpCode.Parse(method.Offer("Laptop", "", 0).Link)!;

        Assert.Equal("desk", code.Name);
        Assert.Contains("\"localName\": \"desk\"", File.ReadAllText(Path.Combine(_dir.Path, "settings.json")));
    }
}
