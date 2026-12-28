using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The app's side of <c>peguwire flag</c> (design 21 §5): asks read, and cleared for every viewer.</summary>
public sealed class AsksStoreTests
{
    readonly MemoryDocuments _documents = new();

    /// <summary>Another viewer, or another build, writes <paramref name="document"/>.</summary>
    void Write(AsksDocument document) => _documents.Write(document.ToJson());

    AsksDocument Read() => AsksDocument.Parse(_documents.Value);

    [Fact]
    public async Task Showing_or_dismissing_clears_the_ask_for_every_viewer_and_keeps_the_others()
    {
        Write(AsksDocument.Empty.With("t1", new Ask { At = 10, Note = "look" }).With("t2", new Ask { At = 11 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;
        await store.RefreshAsync();
        Assert.Equal("look", store.Document.Asks["t1"].Note);
        Assert.True(changed > 0);

        // Another viewer flags t3 just as this one clears t1: both survive.
        _documents.Interlopers.Enqueue(() => Write(Read().With("t3", new Ask { At = 12 })));
        Assert.True(await store.ClearAsync("t1", 10));
        Assert.Equal(["t2", "t3"], Read().Asks.Keys.Order().ToArray());
        Assert.Equal(["t2", "t3"], store.Document.Asks.Keys.Order().ToArray());
    }

    [Fact]
    public async Task An_ask_made_again_since_it_was_shown_is_not_cleared_by_the_old_one()
    {
        Write(AsksDocument.Empty.With("t1", new Ask { At = 10 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        await store.RefreshAsync();
        Write(AsksDocument.Empty.With("t1", new Ask { At = 20, Note = "again" }));

        Assert.True(await store.ClearAsync("t1", 10));
        Assert.Equal("again", Read().Asks["t1"].Note);
    }

    [Fact]
    public async Task Clearing_gives_up_after_three_retries_and_keeps_the_ask()
    {
        Write(AsksDocument.Empty.With("t1", new Ask { At = 10 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        for (var i = 0; i < 10; i++)
        {
            var at = 20 + i;
            _documents.Interlopers.Enqueue(() => Write(Read().With($"o{at}", new Ask { At = at })));
        }

        Assert.False(await store.ClearAsync("t1", 10));

        Assert.Equal(AsksStore.ConflictRetries + 1, _documents.Attempts);
        Assert.Contains("t1", Read().Asks.Keys);
    }

    [Fact]
    public async Task Asks_a_newer_Peguwire_wrote_are_shown_but_never_written()
    {
        _documents.Value = JsonDocument.Parse("""{"v":2,"asks":{"t1":{"at":5}}}""").RootElement;
        _documents.Version = 3;
        var store = new AsksStore(_documents, new InlineDispatcher());
        await store.RefreshAsync();
        Assert.Single(store.Document.Asks);

        Assert.False(await store.ClearAsync("t1", 5));
        Assert.Equal(3UL, _documents.Version);
    }

    [Fact]
    public async Task With_the_core_away_the_asks_last_read_stay_and_clearing_says_it_did_not()
    {
        Write(AsksDocument.Empty.With("t1", new Ask { At = 10 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        await store.RefreshAsync();
        _documents.Away = true;

        await store.RefreshAsync(); // no throw
        Assert.False(await store.ClearAsync("t1", 10));

        Assert.Single(store.Document.Asks);
        _documents.Away = false;
        Assert.True(await store.ClearAsync("t1", 10)); // the gate was let go both times
        Assert.Empty(Read().Asks);
    }

    [Fact]
    public async Task A_core_with_no_asks_read_again_is_no_change()
    {
        var store = new AsksStore(_documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;

        await store.RefreshAsync();
        await store.RefreshAsync();
        Assert.Equal(0, changed);

        Write(AsksDocument.Empty); // written, still empty: a new version is news
        await store.RefreshAsync();
        Assert.Equal(1, changed);

        await store.RefreshAsync(); // that version again, read into a new but still empty document
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task An_ask_another_viewer_cleared_first_is_gone_here_too()
    {
        Write(AsksDocument.Empty.With("t1", new Ask { At = 10 }).With("t2", new Ask { At = 11 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        await store.RefreshAsync();
        Write(Read().With("t1", null)); // another viewer showed it, and the core has not said so yet

        Assert.True(await store.ClearAsync("t1", 10));

        Assert.Equal(["t2"], store.Document.Asks.Keys.ToArray());
    }

    [Fact]
    public async Task Asks_not_read_are_logged_to_the_logger_it_was_given()
    {
        var log = new RecordingLogger();
        _documents.Away = true;
        var store = new AsksStore(_documents, new InlineDispatcher(), log);

        await store.RefreshAsync();

        Assert.Contains(log.Lines, l => l.Text == "Asks not read: not connected");
    }
}
