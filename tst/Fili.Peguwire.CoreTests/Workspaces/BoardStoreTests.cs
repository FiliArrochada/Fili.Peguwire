using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The app's side of <c>peguwire board</c> (design 38 §5): read for the Board page, never written.</summary>
public sealed class BoardStoreTests
{
    [Fact]
    public async Task The_store_reads_the_board_says_when_it_changed_and_never_writes_it()
    {
        var documents = new MemoryDocuments();
        documents.Write(BoardDocument.Empty.WithTask("t2", "adding tests", 1).ToJson());
        var store = new BoardStore(documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;

        await store.RefreshAsync();

        Assert.Equal("adding tests", store.Document.Tasks["t2"].Text);
        Assert.Equal(1, changed);
        await store.RefreshAsync();              // the same version: nothing to say
        Assert.Equal(1, changed);
        Assert.Equal(0, documents.Attempts);     // the app never writes the board
    }
}
