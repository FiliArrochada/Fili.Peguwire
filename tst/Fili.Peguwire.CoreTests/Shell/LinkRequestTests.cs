using System.Text.Json;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// <c>peguwire link</c>'s request in the window (design 21 §10.3): stored beside the asks, shown with who asked
/// for which computer, and offered for review only where this window can link it.
/// </summary>
public sealed class LinkRequestTests
{
    static AskNotice Notice(Ask ask, LinkReach reach, Func<Task>? review = null) =>
        new("pc|t1|5|desk", "lead", ask, () => Task.CompletedTask, () => Task.CompletedTask, reach, review ?? (() => Task.CompletedTask));

    [Fact]
    public void A_request_keeps_its_computer_trimmed_and_cut_and_an_older_ask_reads_as_before()
    {
        var asks = AsksDocument.Empty.With("t1", new Ask { At = 5, Link = $"  {new string('d', 80)}  " });
        var read = AsksDocument.Parse(asks.ToJson());
        Assert.Equal(new string('d', AsksDocument.MaxComputer), read.Asks["t1"].Link);
        Assert.Equal(read.Asks["t1"].Link, read.Asks["t1"].Computer);

        // What a build before link requests wrote, and what it would keep: no link fields at all.
        var old = AsksDocument.Parse(JsonDocument.Parse("""{"v":1,"asks":{"t2":{"at":3,"note":"look"}}}""").RootElement);
        Assert.Null(old.Asks["t2"].Computer);
        Assert.DoesNotContain("link", old.ToJson().GetRawText());
    }

    [Fact]
    public async Task Only_a_window_that_joined_the_computer_on_the_asking_core_offers_review()
    {
        var reviewed = 0;
        var here = Notice(new Ask { At = 5, Link = "desk", Note = "its tests" }, LinkReach.Here, () => { reviewed++; return Task.CompletedTask; });
        Assert.True(here.CanReview);
        Assert.Null(here.Where);
        Assert.Equal(Fmt(Tr.Ask_LinkTitle, "lead", "desk"), here.Title);
        Assert.Equal($"{Fmt(Tr.Ask_LinkTitle, "lead", "desk")}: its tests", here.Spoken);
        await here.Review.ExecuteAsync(null);
        Assert.Equal(1, reviewed);

        var unknown = Notice(new Ask { At = 5, Link = "desk" }, LinkReach.NotJoined);
        Assert.False(unknown.CanReview);
        Assert.False(unknown.Review.CanExecute(null));
        Assert.Equal(Fmt(Tr.Ask_LinkNotJoined, "desk"), unknown.Where);

        var elsewhere = Notice(new Ask { At = 5, Unlink = "desk" }, LinkReach.Elsewhere);
        Assert.False(elsewhere.CanReview);
        Assert.True(elsewhere.Stop);
        Assert.Equal(Fmt(Tr.Ask_UnlinkTitle, "lead", "desk"), elsewhere.Title);
        Assert.Equal(Fmt(Tr.Ask_LinkElsewhere, Tr.Pair_Join), elsewhere.Where);
    }

    [Fact]
    public void An_ask_to_look_offers_no_review_even_where_links_are_made()
    {
        var look = Notice(new Ask { At = 5 }, LinkReach.Here);
        Assert.False(look.CanReview);
        Assert.Null(look.Where);
        Assert.Equal(Fmt(Tr.Ask_Title, "lead"), look.Title);
    }
}
