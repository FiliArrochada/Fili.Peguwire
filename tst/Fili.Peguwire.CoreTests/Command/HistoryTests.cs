using System.Text.Json;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Core document <c>peguwire.history</c> as read (design 22 step 5, D14); how the reporter keeps it is tested in UnitTests.</summary>
public class HistoryTests
{
    static AgentRecord Claude(string session = "s-1", long? limited = null, int compactions = 0) => new()
    {
        Agent = "claude", Session = session, Model = "opus", Tokens = new TokenCounts(1000, 200, 5000, null), Cost = 0.5,
        Compactions = compactions, RateLimitedAt = limited,
    };

    [Fact]
    public void Nothing_written_yet_reads_as_an_empty_history()
    {
        Assert.Empty(HistoryDocument.Read(default)!.Entries);
        Assert.Empty(HistoryDocument.Read(JsonDocument.Parse("null").RootElement)!.Entries);
    }

    [Theory]
    [InlineData("""{"v":2,"entries":[]}""")] // a newer build's: never written over
    [InlineData("""[1,2]""")]
    [InlineData("""{"v":1,"entries":"x"}""")]
    public void A_document_of_another_shape_is_left_alone(string json) => Assert.Null(HistoryDocument.Read(JsonDocument.Parse(json).RootElement));
}
