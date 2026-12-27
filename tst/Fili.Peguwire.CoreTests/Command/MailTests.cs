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
}
