using System.Text.Json;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Sheep identity (design 23 §P, ADR-0024): a sheep is a logical agent, its id on label
/// <c>peguwire.sheep</c>, what it is in core document <c>peguwire.flock</c>; it outlives Start again,
/// and two viewers of one core never make two sheep of one terminal.
/// </summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the GUI (its dyes), which the core tests do not reference.
public class FlockTests
{
    [Fact]
    public void A_fleece_word_this_build_does_not_know_is_kept()
    {
        var flock = FlockDocument.Parse(JsonDocument.Parse("""{"v":1,"sheep":{"s":{"born":1,"address":"t1","look":"golden"}}}""").RootElement);

        Assert.Equal("golden", flock.WithName("s", "Dolly").Sheep["s"].Look);
        Assert.Equal(["blue", "red", "green", "brown"], PastureDyes.Shirts.Select(d => d.Key)); // frozen words, kept in files
    }
}
