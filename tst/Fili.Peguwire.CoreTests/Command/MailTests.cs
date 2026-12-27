using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Messages between agents (design 35 §4 item 3): core document <c>peguwire.mail</c> on its own; <c>mail</c> and <c>inbox</c> are in UnitTests.</summary>
public sealed class MailTests
{
    [Fact]
    public void The_document_cuts_long_text_drops_expired_messages_and_keeps_the_newest_when_full()
    {
        var now = 10L * 24 * 3600 * 1000;
        var old = new MailMessage { Id = "old", To = "lead", At = now - (long)MailDocument.Lifetime.TotalMilliseconds, Text = "stale" };
        var doc = MailDocument.Empty with { Messages = [old] };

        doc = doc.With(new MailMessage { Id = "long", To = "lead", At = now, Text = new string('x', MailDocument.MaxText + 50) }, now);
        Assert.Equal(["long"], doc.Messages.Select(m => m.Id));
        Assert.Equal(MailDocument.MaxText, doc.Messages[0].Text.Length);

        for (var i = 0; i < MailDocument.MaxMessages; i++)
            doc = doc.With(new MailMessage { Id = $"m{i}", To = "lead", At = now, Text = "t" }, now);
        Assert.Equal(MailDocument.MaxMessages, doc.Messages.Count);
        Assert.Equal("m0", doc.Messages[0].Id);
        Assert.Equal($"m{MailDocument.MaxMessages - 1}", doc.Messages[^1].Id);
    }

    [Fact]
    public void A_newer_builds_fields_are_kept_and_a_message_missing_its_id_is_dropped()
    {
        var value = JsonDocument.Parse("""
            {"v":1,"later":1,"messages":[{"id":"a","to":"lead","at":5,"kind":"report","text":"hi","seen":true},{"to":"lead","text":"no id"}]}
            """).RootElement;

        var doc = MailDocument.Parse(value);

        var kept = Assert.Single(doc.Messages);
        Assert.True(doc.Extra!.ContainsKey("later"));
        Assert.True(kept.Extra!.ContainsKey("seen"));
        Assert.Contains("\"later\"", doc.ToJson().GetRawText());
        Assert.False(MailDocument.Parse(JsonDocument.Parse("""{"v":2}""").RootElement).Writable);
    }

    [Fact]
    public void For_gives_the_unexpired_messages_it_is_asked_for_oldest_first()
    {
        const long now = 10L * 24 * 3600 * 1000;
        var lifetime = (long)MailDocument.Lifetime.TotalMilliseconds;
        var doc = MailDocument.Empty with
        {
            Messages =
            [
                new MailMessage { Id = "expired", To = "lead", At = now - lifetime, Text = "stale" },
                new MailMessage { Id = "last-moment", To = "lead", At = now - lifetime + 1, Text = "just in time" },
                new MailMessage { Id = "other", To = "worker", At = now, Text = "not for the lead" },
                new MailMessage { Id = "newest", To = "lead", At = now, Text = "fresh" },
            ],
        };

        Assert.Equal(["last-moment", "newest"], doc.For(m => m.To == "lead", now).Select(m => m.Id));
        Assert.Equal(["other"], doc.For(m => m.To == "worker", now).Select(m => m.Id));
        Assert.Equal(["last-moment", "other", "newest"], doc.Without([], now).Messages.Select(m => m.Id));
    }

    [Fact]
    public void A_message_without_its_recipient_or_its_text_is_dropped()
    {
        var doc = MailDocument.Parse(JsonDocument.Parse("""
            {"v":1,"messages":[
              {"id":"no-to","text":"for nobody"},
              {"id":"empty-to","to":"","text":"for nobody either"},
              {"id":"null-text","to":"lead","text":null},
              {"id":"kept","to":"lead","at":5,"text":"hi"}]}
            """).RootElement);

        var kept = Assert.Single(doc.Messages);
        Assert.Equal("kept", kept.Id);
        Assert.Equal("report", kept.Kind);                                   // a message written without a kind is a report
        Assert.True(doc.Writable);
    }

    [Fact]
    public void The_documents_name_words_and_fields_are_frozen()
    {
        Assert.Equal("peguwire.mail", MailDocument.Name);
        Assert.Equal(["report", "task"], MailDocument.Kinds);
        Assert.Equal(["done", "blocked", "waiting", "script"], MailDocument.States);
        Assert.Equal("report", new MailMessage().Kind);

        var full = MailDocument.Empty.With(new MailMessage
        {
            Id = "m1", To = "lead", From = "t2", FromRole = "worker", FromComputer = "laptop", At = 5, Kind = "task", State = "blocked", Text = "hi",
        }, 5);
        Assert.Equal(
            """{"v":1,"messages":[{"id":"m1","to":"lead","from":"t2","from_role":"worker","from_computer":"laptop","at":5,"kind":"task","state":"blocked","text":"hi"}]}""",
            full.ToJson().GetRawText());

        var bare = MailDocument.Empty.With(new MailMessage { Id = "m2", To = "t7", At = 5, Text = "hi" }, 5);
        Assert.Equal("""{"v":1,"messages":[{"id":"m2","to":"t7","at":5,"kind":"report","text":"hi"}]}""", bare.ToJson().GetRawText());
    }
}
