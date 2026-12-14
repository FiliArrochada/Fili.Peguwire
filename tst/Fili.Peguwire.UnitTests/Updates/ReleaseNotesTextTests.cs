using Fili.Peguwire.Updates;

namespace Fili.Peguwire.UnitTests;

/// <summary>A version's notes as packed into an update (docs/versions/README.md's shape), read for the app to show.</summary>
public class ReleaseNotesTextTests
{
    const string Notes = """
        # 0.9.0

        <!-- A note to whoever writes the page,
        over two lines. -->

        Sheep and settings, tidied.

        ## What changed

        ### Improved

        - **Sheep sit closer together.** Each carries its terminal's
          state icon, as in the [sidebar](https://github.com/o/r/blob/v0.9.0/docs/guide/README.md#sidebar).
        - **Settings on a phone has no shortcuts.**

        ### Fixed

        * A `code` word and __strong__ words.
        """;

    [Fact]
    public void Headings_items_and_paragraphs_come_out_as_plain_words()
    {
        var blocks = ReleaseNotesText.Read(Notes);

        Assert.Equal(
        [
            new NoteBlock(NoteKind.Heading, "", "0.9.0", 1),
            new NoteBlock(NoteKind.Text, "", "Sheep and settings, tidied."),
            new NoteBlock(NoteKind.Heading, "", "What changed", 2),
            new NoteBlock(NoteKind.Heading, "", "Improved", 3),
            // An item's lines join; its bold headline stands apart; a link is its words.
            new NoteBlock(NoteKind.Item, "Sheep sit closer together.", "Each carries its terminal's state icon, as in the sidebar."),
            new NoteBlock(NoteKind.Item, "Settings on a phone has no shortcuts.", ""),
            new NoteBlock(NoteKind.Heading, "", "Fixed", 3),
            new NoteBlock(NoteKind.Item, "", "A code word and strong words."),
        ], blocks);
    }

    [Fact]
    public void Nothing_but_a_comment_is_nothing() =>
        Assert.Empty(ReleaseNotesText.Read("<!-- only this -->\n\n"));
}
