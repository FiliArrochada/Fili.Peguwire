using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fili.Peguwire.UnitTests.Agents;

/// <summary>
/// Core document <c>peguwire.history</c> and its entries as a reader takes them (design 22 step 5, D14): a
/// bad entry is skipped, never the history; a document this build does not know is left alone.
/// </summary>
public class HistoryReadTests
{
    static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void A_document_with_no_version_is_one_of_this_builds()
    {
        var doc = HistoryDocument.Read(Json("""{"entries":[{"agent":"claude","session":"s-1","start":1,"end":2}]}"""))!;

        Assert.Equal(HistoryDocument.Version, doc.V);
        Assert.Equal("s-1", Assert.Single(doc.Entries).Session);
        Assert.Equal(1, HistoryDocument.Version);
        Assert.Equal("peguwire.history", HistoryDocument.Name);
    }

    [Theory]
    [InlineData("""{"v":0,"entries":[]}""")]
    [InlineData("""{"v":"1","entries":[]}""")]
    [InlineData("\"history\"")]
    [InlineData("3")]
    public void A_document_of_another_version_or_shape_is_left_alone(string json) => Assert.Null(HistoryDocument.Read(Json(json)));

    [Fact]
    public void A_document_keeps_its_unknown_fields_and_every_entry_in_order()
    {
        var doc = HistoryDocument.Read(Json("""{"v":1,"note":"x","entries":[{"session":"a"},null,{"session":"b"}]}"""))!;

        Assert.Equal(["a", "b"], doc.Entries.Select(e => e.Session));
        Assert.Equal("x", doc.Extra!["note"].GetString());
    }

    [Fact]
    public void An_entry_that_is_no_object_is_none()
    {
        Assert.Null(HistoryEntry.Read(null));
        Assert.Null(HistoryEntry.Read(JsonValue.Create(3)));
        Assert.Null(HistoryEntry.Read(JsonValue.Create("entry")));
        Assert.Null(HistoryEntry.Read(new JsonArray(new JsonObject())));
    }

    [Fact]
    public void An_entry_is_read_with_every_field_and_keeps_those_it_does_not_know()
    {
        var entry = HistoryEntry.Read(JsonNode.Parse("""
            {"agent":"codex","session":"s-9","model":"m","start":10,"end":20,"turns":3,"tokens":{"in":5},"cost":0.25,
             "compactions":1,"limitHits":2,"models":{"m":3},"outcome":{"tests":3}}
            """))!;

        Assert.Equal(("codex", "s-9", "m", 10L, 20L, 3), (entry.Agent, entry.Session, entry.Model, entry.Start, entry.End, entry.Turns));
        Assert.Equal(5, entry.Tokens!.In);
        Assert.Equal(0.25, entry.Cost);
        Assert.Equal((1, 2), (entry.Compactions, entry.LimitHits));
        Assert.Equal(3, entry.Models!["m"]);
        Assert.True(entry.Extra!.ContainsKey("outcome"));
    }

    [Fact]
    public void Tokens_or_models_not_of_their_shape_read_as_not_reported_and_the_entry_stays()
    {
        var entry = HistoryEntry.Read(JsonNode.Parse("""{"agent":"claude","session":"s-1","turns":4,"tokens":"lots","models":[1]}"""))!;

        Assert.Equal(4, entry.Turns);
        Assert.Null(entry.Tokens);
        Assert.Null(entry.Models);
    }

    [Fact]
    public void A_name_or_number_of_another_type_reads_as_not_reported_and_the_rest_stays()
    {
        var entry = HistoryEntry.Read(JsonNode.Parse("""{"agent":["claude"],"session":"s-1","turns":"many","start":1.5,"end":7}"""))!;

        Assert.Null(entry.Agent);
        Assert.Equal("s-1", entry.Session);
        Assert.Equal((0, 0L, 7L), (entry.Turns, entry.Start, entry.End));
    }
}
