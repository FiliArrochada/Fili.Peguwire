using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The app's side of <c>peguwire mail</c> (design 35 §4 item 3): a count on each row, never the words (D84).</summary>
[Collection("LanguageSwitch")]
public sealed class MailStoreTests
{
    const long Now = 1_800_000_000_000;

    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    static MailDocument Mail(params (string To, long At)[] messages) =>
        messages.Select((m, i) => new MailMessage { Id = $"m-{i}", To = m.To, At = m.At, Kind = "report", Text = "secret words" })
            .Aggregate(MailDocument.Empty, (d, m) => d.With(m, Now));

    readonly List<Terminal> _terminals =
    [
        new() { Address = "t1", State = "live", Labels = Role("lead") },
        new() { Address = "t2", State = "live" },
        new() { Address = "t3", State = "finished", Labels = Role("reviewer") },
    ];

    [Fact]
    public void Each_live_terminal_counts_mail_to_its_address_and_to_the_role_it_holds()
    {
        var mail = Mail(("lead", Now - 10), ("t1", Now - 5), ("t2", Now - 1), ("reviewer", Now - 1), ("tester", Now - 1),
            ("t2", Now - (long)MailDocument.Lifetime.TotalMilliseconds - 1));

        var waiting = MailStore.Waiting(mail, _terminals, Now);

        Assert.Equal(2, waiting["t1"]);           // its address and its role
        Assert.Equal(1, waiting["t2"]);           // the expired one not counted
        Assert.False(waiting.ContainsKey("t3"));  // an ended terminal holds no role
        Assert.Equal(2, waiting.Count);           // a role nobody holds counts on no row
    }

    [Fact]
    public async Task The_store_reads_the_mail_and_says_when_it_changed()
    {
        var documents = new MemoryDocuments();
        documents.Write(Mail(("t2", Now - 1)).ToJson());
        var store = new MailStore(documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;

        await store.RefreshAsync();

        Assert.Equal("t2", Assert.Single(store.Document.Messages).To);
        Assert.True(changed > 0);
    }

    [Fact]
    public void A_row_says_how_many_wait_in_its_tooltip_and_name_never_what_they_say()
    {
        var row = new TerminalItemViewModel(_terminals[1]);

        row.SetWaitingMail(2);
        Assert.True(row.HasWaitingMail);
        Assert.Equal(Count(2, Tr.Mail_WaitingOne, Tr.Mail_WaitingMany), row.WaitingMailText);
        Assert.Contains(row.WaitingMailText, row.AccessibleName);
        Assert.Contains(row.WaitingMailText, row.RowTip);

        row.SetWaitingMail(1);
        Assert.Equal(Tr.Mail_WaitingOne, row.WaitingMailText);

        row.SetWaitingMail(0);
        Assert.False(row.HasWaitingMail);
        Assert.DoesNotContain(Tr.Mail_WaitingOne, row.AccessibleName);
    }
}
