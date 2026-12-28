using System.Text.Json;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;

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

    static MirrorChange Doc(string name, ulong version, MirrorChangeKind kind = MirrorChangeKind.DocumentChanged) =>
        new(kind, null, null, new HerdrEvent(7, "doc", null, null,
            JsonDocument.Parse($$"""{"name":"{{name}}","version":{{version}}}""").RootElement.Clone()));

    [Fact]
    public async Task The_board_is_read_again_only_when_the_core_says_a_newer_board_was_written()
    {
        var documents = new MemoryDocuments();
        documents.Write(BoardDocument.Empty.WithTask("t2", "adding tests", 1).ToJson());
        var store = new BoardStore(documents, new InlineDispatcher());
        await store.RefreshAsync();
        documents.Write(BoardDocument.Empty.WithTask("t2", "fixing the build", 2).ToJson());

        store.OnMirrorChanged(Doc("peguwire.mail", 2));                              // another document
        store.OnMirrorChanged(Doc(BoardDocument.Name, 1));                           // the board as already read
        store.OnMirrorChanged(Doc(BoardDocument.Name, 2, MirrorChangeKind.Updated)); // not a document change
        Assert.Equal("adding tests", store.Document.Tasks["t2"].Text);

        store.OnMirrorChanged(Doc(BoardDocument.Name, 2));
        await Eventually.WaitAsync(() => store.Document.Tasks["t2"].Text == "fixing the build");
    }

    [Fact]
    public async Task A_board_the_core_cannot_give_is_logged_and_the_last_one_read_stays()
    {
        var documents = new MemoryDocuments();
        documents.Write(BoardDocument.Empty.WithTask("t2", "adding tests", 1).ToJson());
        var failing = new FailingDocuments(documents);
        var logger = new RecordingLogger();
        var store = new BoardStore(failing, new InlineDispatcher(), logger);
        await store.RefreshAsync();

        failing.Fails = true;
        await store.RefreshAsync();

        Assert.Equal("adding tests", store.Document.Tasks["t2"].Text);
        Assert.Contains("Board not read", logger.All);
        Assert.DoesNotContain("adding tests", logger.All); // never a word of the board
    }

    sealed class FailingDocuments(MemoryDocuments inner) : IWorkspaceDocuments
    {
        public bool Fails { get; set; }

        public Task<(JsonElement Value, ulong Version)> GetAsync(CancellationToken cancellationToken) =>
            Fails ? throw new HerdrConnectionException("core gone", null) : inner.GetAsync(cancellationToken);

        public Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken) =>
            inner.TrySetAsync(value, version, cancellationToken);
    }
}
