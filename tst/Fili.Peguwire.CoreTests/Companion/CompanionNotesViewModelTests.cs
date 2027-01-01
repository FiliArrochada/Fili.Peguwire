using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Store;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The notes on their own, without the panel: what the person writes, edits, finds and deletes.</summary>
public sealed class CompanionNotesViewModelTests : IDisposable
{
    readonly TempFolder _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Deleting_the_note_being_edited_clears_the_draft_and_the_rest_stay_newest_first()
    {
        var store = new CompanionStore(Path.Combine(_dir.Path, "store"));
        var messages = new List<string>();
        var notes = new CompanionNotesViewModel(store, messages.Add);
        foreach (var text in new[] { "first", "second", "third" })
        {
            notes.Draft = text;
            notes.Save();
            Thread.Sleep(2); // a later Made for each
        }
        Assert.Equal(new[] { "third", "second", "first" }, notes.Rows.Select(r => r.Text));

        var second = notes.Rows[1];
        notes.Edit(second);
        Assert.Equal("second", notes.Draft);
        notes.Delete(second);
        Assert.Null(notes.Editing);
        Assert.Equal("", notes.Draft);
        Assert.Equal(new[] { "third", "first" }, notes.Rows.Select(r => r.Text));

        // Deleting another note leaves a draft being written alone.
        notes.Draft = "half written";
        notes.Delete(notes.Rows[0]);
        Assert.Equal("half written", notes.Draft);
        Assert.Equal(new[] { "first" }, notes.Rows.Select(r => r.Text));
        Assert.Empty(messages);
    }

    [Fact]
    public void A_line_copied_from_a_conversation_keeps_its_mark_and_a_typed_one_does_not()
    {
        var store = new CompanionStore(Path.Combine(_dir.Path, "store"));
        var notes = new CompanionNotesViewModel(store, _ => { });
        notes.CopyFrom(new CompanionLine("Claude", "use port 8080", IsPerson: false, IsState: false, Usage: null));
        Assert.True(notes.DraftFromConversation);
        notes.Save();
        Assert.False(notes.DraftFromConversation);
        notes.Draft = "my own";
        notes.Save();
        // Matched by words, not by Made: both saves can fall in one clock tick.
        var saved = store.Notes().ToDictionary(n => n.Text, n => n.Source);
        Assert.Equal(2, saved.Count);
        Assert.Equal(NoteSource.Conversation, saved["use port 8080"]);
        Assert.Equal(NoteSource.Person, saved["my own"]);
    }
}
