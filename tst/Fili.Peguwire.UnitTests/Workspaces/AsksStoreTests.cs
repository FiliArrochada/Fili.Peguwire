using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The app's side of <c>peguwire flag</c> (design 21 §5): asks read, and cleared for every viewer.</summary>
public sealed class AsksStoreTests
{
    sealed class Documents : IWorkspaceDocuments
    {
        public JsonElement Value = JsonDocument.Parse("null").RootElement;
        public ulong Version;

        /// <summary>Called before a write lands: another viewer writing first.</summary>
        public Action? BeforeWrite;

        public Task<(JsonElement, ulong)> GetAsync(CancellationToken cancellationToken) => Task.FromResult((Value, Version));

        public Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken)
        {
            var other = BeforeWrite;
            BeforeWrite = null;
            other?.Invoke();
            if (version != Version)
                return Task.FromResult<ulong?>(null);
            (Value, Version) = (value, Version + 1);
            return Task.FromResult<ulong?>(Version);
        }

        public void Write(AsksDocument document) => (Value, Version) = (document.ToJson(), Version + 1);

        public AsksDocument Read() => AsksDocument.Parse(Value);
    }

    readonly Documents _documents = new();

    [Fact]
    public async Task Showing_or_dismissing_clears_the_ask_for_every_viewer_and_keeps_the_others()
    {
        _documents.Write(AsksDocument.Empty.With("t1", new Ask { At = 10, Note = "look" }).With("t2", new Ask { At = 11 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;
        await store.RefreshAsync();
        Assert.Equal("look", store.Document.Asks["t1"].Note);
        Assert.True(changed > 0);

        // Another viewer flags t3 just as this one clears t1: both survive.
        _documents.BeforeWrite = () => _documents.Write(_documents.Read().With("t3", new Ask { At = 12 }));
        Assert.True(await store.ClearAsync("t1", 10));
        Assert.Equal(["t2", "t3"], _documents.Read().Asks.Keys.Order().ToArray());
        Assert.Equal(["t2", "t3"], store.Document.Asks.Keys.Order().ToArray());
    }

    [Fact]
    public async Task An_ask_made_again_since_it_was_shown_is_not_cleared_by_the_old_one()
    {
        _documents.Write(AsksDocument.Empty.With("t1", new Ask { At = 10 }));
        var store = new AsksStore(_documents, new InlineDispatcher());
        await store.RefreshAsync();
        _documents.Write(AsksDocument.Empty.With("t1", new Ask { At = 20, Note = "again" }));

        Assert.True(await store.ClearAsync("t1", 10));
        Assert.Equal("again", _documents.Read().Asks["t1"].Note);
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
}
