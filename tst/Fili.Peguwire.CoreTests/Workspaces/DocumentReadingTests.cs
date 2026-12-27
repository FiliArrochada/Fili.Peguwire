using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>
/// Core documents <c>peguwire.mail</c> and <c>peguwire.asks</c> as the command and the app read them: never
/// written yet is empty, unreadable is never written over, and taken mail goes with the expired.
/// </summary>
public sealed class DocumentReadingTests
{
    static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Taking_mail_leaves_the_rest_and_drops_what_expired()
    {
        const long now = 10L * 24 * 3600 * 1000;
        var expired = now - (long)MailDocument.Lifetime.TotalMilliseconds;
        var doc = MailDocument.Empty with
        {
            Messages =
            [
                new MailMessage { Id = "a", To = "lead", At = now, Text = "taken" },
                new MailMessage { Id = "b", To = "lead", At = now, Text = "left" },
                new MailMessage { Id = "c", To = "lead", At = expired, Text = "stale" },
            ],
        };

        Assert.Equal(["b"], doc.Without(["a"], now).Messages.Select(m => m.Id));
    }

    [Fact]
    public void Mail_never_written_is_empty_and_unreadable_mail_is_never_written_over()
    {
        Assert.Empty(MailDocument.Parse(default).Messages);
        Assert.True(MailDocument.Parse(Json("[1]")).Writable);

        var broken = MailDocument.Parse(Json("""{"v":1,"messages":5}"""));
        Assert.Empty(broken.Messages);
        Assert.False(broken.Writable);
    }

    [Fact]
    public void Asks_never_written_are_empty_and_unreadable_asks_are_never_written_over()
    {
        Assert.Empty(AsksDocument.Parse(default).Asks);
        Assert.True(AsksDocument.Parse(Json("[1]")).Writable);

        var broken = AsksDocument.Parse(Json("""{"v":1,"asks":5}"""));
        Assert.False(broken.Writable);
    }
}
