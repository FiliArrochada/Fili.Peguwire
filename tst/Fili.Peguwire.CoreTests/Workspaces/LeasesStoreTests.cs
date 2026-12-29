using System.Text.Json;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The app's side of <c>peguwire lease</c> (design 39 Â§2): read for the Board page, never written.</summary>
public sealed class LeasesStoreTests
{
    static readonly HashSet<string> Live = ["t1", "t2"];

    static JsonElement Held(string who) =>
        LeasesDocument.Empty.Take("stryker", who, 3_600_000, 0, null, Live, 1_800_000_000_000, queue: false).Next!.ToJson();

    static MirrorChange Doc(string name, ulong version, MirrorChangeKind kind = MirrorChangeKind.DocumentChanged) =>
        new(kind, null, null, new HerdrEvent(7, "doc", null, null,
            JsonDocument.Parse($$"""{"name":"{{name}}","version":{{version}}}""").RootElement.Clone()));

    [Fact]
    public async Task The_store_reads_the_leases_says_when_they_changed_and_never_writes_them()
    {
        var documents = new MemoryDocuments();
        documents.Write(Held("t1"));
        var store = new LeasesStore(documents, new InlineDispatcher());
        var changed = 0;
        store.Changed += () => changed++;

        await store.RefreshAsync();

        Assert.Equal("t1", store.Document.Leases["stryker"].Holder);
        Assert.Equal(1, changed);
        await store.RefreshAsync();              // the same version: nothing to say
        Assert.Equal(1, changed);
        Assert.Equal(0, documents.Attempts);     // the app never writes a lease
    }

    [Fact]
    public async Task The_leases_are_read_again_only_when_the_core_says_newer_ones_were_written()
    {
        var documents = new MemoryDocuments();
        documents.Write(Held("t1"));
        var store = new LeasesStore(documents, new InlineDispatcher());
        await store.RefreshAsync();
        documents.Write(Held("t2"));

        store.OnMirrorChanged(Doc(BoardDocument.Name, 2));                             // another document
        store.OnMirrorChanged(Doc(LeasesDocument.Name, 1));                            // as already read
        store.OnMirrorChanged(Doc(LeasesDocument.Name, 2, MirrorChangeKind.Updated));  // not a document change
        Assert.Equal("t1", store.Document.Leases["stryker"].Holder);

        store.OnMirrorChanged(Doc(LeasesDocument.Name, 2));
        await Eventually.WaitAsync(() => store.Document.Leases["stryker"].Holder == "t2");
    }

    [Fact]
    public async Task Leases_the_core_cannot_give_are_logged_and_the_last_read_stay()
    {
        var documents = new MemoryDocuments();
        documents.Write(Held("t1"));
        var failing = new FailingDocuments(documents);
        var logger = new RecordingLogger();
        var store = new LeasesStore(failing, new InlineDispatcher(), logger);
        await store.RefreshAsync();

        failing.Fails = true;
        await store.RefreshAsync();

        Assert.Equal("t1", store.Document.Leases["stryker"].Holder);
        Assert.Contains("Leases not read", logger.All);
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
