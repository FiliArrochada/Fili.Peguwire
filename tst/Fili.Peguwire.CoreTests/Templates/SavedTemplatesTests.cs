using System.Text.Json;
using Fili.Peguwire.Templates;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Saved templates (design 33 §4.5): core document <c>peguwire.templates</c>, a copy on every computer, merged template
/// by template so that every computer reaches the same document whichever order the copies meet in.
/// </summary>
public sealed class SavedTemplatesTests
{
    static SavedTemplate T(string id, string name, long updated, string agent = "claude") =>
        new() { Id = id, Name = name, Agent = agent, Updated = updated };

    static SavedTemplatesDocument Doc(params SavedTemplate[] templates) =>
        new() { Templates = templates.ToDictionary(t => t.Id) };

    static SavedTemplatesDocument Parse(string json) => SavedTemplatesDocument.Parse(JsonDocument.Parse(json).RootElement);

    [Fact]
    public void The_newer_copy_of_a_template_wins_and_each_side_keeps_what_the_other_lacks()
    {
        var here = Doc(T("a", "Reviewer", 100), T("b", "Tester", 50));
        var there = Doc(T("a", "Reviewer (strict)", 200), T("c", "Docs", 10));

        var merged = here.Merge(there);

        Assert.Equal(["Docs", "Reviewer (strict)", "Tester"], merged.Shown.Select(t => t.Name));
        Assert.True(merged.SameAs(there.Merge(here)));
    }

    [Fact]
    public void A_deletion_stays_as_a_marker_so_an_older_copy_does_not_bring_it_back()
    {
        var both = Doc(T("a", "Reviewer", 100));
        var here = both.Delete("a", now: 150);

        Assert.Empty(here.Shown);
        Assert.Equal(new SavedTemplate { Id = "a", Updated = 150, Deleted = true }, here.Templates["a"] with { Extra = null });
        Assert.Empty(here.Merge(both).Shown);
        Assert.Empty(both.Merge(here).Shown);
        // Saved again later, anywhere, it comes back.
        Assert.Single(here.Merge(both.Save(T("a", "Reviewer", 0), now: 300)).Shown);
    }

    [Fact]
    public void An_edit_wins_over_what_it_edited_even_where_this_clock_is_behind()
    {
        var there = Doc(T("a", "Reviewer", 5_000));

        var here = there.Save(T("a", "Reviewer v2", 0), now: 1_000); // this computer's clock is behind

        Assert.Equal(5_001, here.Templates["a"].Updated);
        Assert.Equal("Reviewer v2", there.Merge(here).Shown.Single().Name);
    }

    [Fact]
    public void At_the_same_time_a_deletion_wins_then_the_same_one_on_every_computer()
    {
        var kept = T("a", "Reviewer", 100);
        var gone = new SavedTemplate { Id = "a", Updated = 100, Deleted = true };
        Assert.Empty(Doc(kept).Merge(Doc(gone)).Shown);
        Assert.Empty(Doc(gone).Merge(Doc(kept)).Shown);

        var one = T("a", "Alpha", 100);
        var other = T("a", "Beta", 100);
        Assert.Equal(Doc(one).Merge(Doc(other)).Shown.Single().Name, Doc(other).Merge(Doc(one)).Shown.Single().Name);
    }

    [Fact]
    public void Copies_meeting_in_any_order_reach_the_same_document()
    {
        var a = Parse("""{"v":1,"templates":{"x":{"name":"X","agent":"codex","updated":3}},"theme":"a"}""");
        var b = Parse("""{"v":1,"templates":{"x":{"name":"X2","agent":"codex","updated":2},"y":{"name":"Y","agent":"gemini","updated":1}},"theme":"b"}""");
        var c = Parse("""{"v":1,"templates":{"y":{"updated":4,"deleted":true},"z":{"name":"Z","agent":"claude","updated":1,"color":"red"}}}""");

        var first = a.Merge(b).Merge(c);
        foreach (var other in new[] { c.Merge(b).Merge(a), b.Merge(c).Merge(a), c.Merge(a.Merge(b)) })
            Assert.True(first.SameAs(other), other.ToJson().GetRawText());
        Assert.Equal(["X", "Z"], first.Shown.Select(t => t.Name));
    }

    [Fact]
    public void Read_leniently_and_written_back_with_everything_it_did_not_know()
    {
        var json = """{"v":1,"templates":{"ok":{"name":"Reviewer","agent":"claude","options":"--model opus","instructions":"Read only.\nBe brief.","updated":7,"icon":"eye"},"odd":{"name":42},"blank":{"agent":"claude"}},"sharedWith":["x"]}""";

        var read = Parse(json);

        var ok = Assert.Single(read.Shown);
        Assert.Equal(("ok", "Reviewer", "claude", "--model opus", "Read only.\nBe brief.", 7L), (ok.Id, ok.Name, ok.Agent, ok.Options, ok.Instructions, ok.Updated));
        Assert.Equal(["blank", "odd"], read.Unread.Keys.Order());
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(json).RootElement, read.ToJson()));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("""{"templates":[]}""")]
    public void Anything_but_templates_reads_as_none(string json)
    {
        Assert.Empty(Parse(json).Shown);
    }

    [Fact]
    public void A_newer_version_is_kept_as_it_says()
    {
        Assert.Equal(2, Parse("""{"v":2,"templates":{}}""").V);
        Assert.Equal(SavedTemplatesDocument.SupportedVersion, Parse("""{"templates":{}}""").V);
    }
}
