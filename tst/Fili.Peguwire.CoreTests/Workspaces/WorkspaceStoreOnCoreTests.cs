using System.Text;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The layout document on a real connection (ADR-0006): read when the core is reached and when another viewer
/// writes a newer one, written with the version read, and a pane emptied when its terminal goes on the core,
/// whoever removed it, even while nobody watched.
/// </summary>
public sealed class WorkspaceStoreOnCoreTests : IAsyncDisposable
{
    const uint Events = 7;
    static CancellationToken Token => TestContext.Current.CancellationToken;
    readonly ScriptedCore _core = new();
    readonly ConnectionSupervisor _supervisor;
    readonly InlineDispatcher _ui = new();

    public WorkspaceStoreOnCoreTests() =>
        _supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = _core.Transport, FirstAttempts = 1, MirrorTerminals = true });

    static string Layout(string name, params string?[] panes)
    {
        var doc = WorkspaceDocument.Empty.AddWorkspace("w", name, "t").WithTab("w", "t", t => t.WithPreset(LayoutPresets.Columns));
        for (var i = 0; i < panes.Length; i++)
            if (panes[i] is { } address)
            {
                var pane = i;
                doc = doc.WithTab("w", "t", t => t.WithPane(pane, address));
            }
        return doc.ToJson().GetRawText();
    }

    /// <summary>The core has <paramref name="terminals"/> live, and the layout shows t1 and t2.</summary>
    void Core(params string[] terminals)
    {
        _core.Put(WorkspaceDocument.Name, Layout("api", "t1", "t2"));
        var list = string.Join(",", terminals.Select(t => ScriptedCore.TerminalJson(t)));
        _core.Answers[HerdrMethods.EventsSubscribe] = _ => new($$"""{"seq":1,"terminals":[{{list}}],"channel":{{Events}}}""");
    }

    Task SayAsync(string json) =>
        _core.SendAsync(Events, ScriptedCore.Kind.Data, Encoding.UTF8.GetBytes("{\"jsonrpc\":\"2.0\",\"method\":\"event\",\"params\":" + json + "}\n"));

    Task DocChangedAsync(long seq, string name, ulong version) =>
        SayAsync($$$"""{"seq":{{{seq}}},"type":"doc","data":{"name":"{{{name}}}","version":{{{version}}}}}""");

    async Task ConnectedAsync()
    {
        _supervisor.Start();
        await _supervisor.WaitForConnectionAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
        await Eventually.WaitAsync(() => _supervisor.Mirror is not null);
    }

    WorkspaceStore Store() => new(_supervisor, _ui, NullLogger<WorkspaceStore>.Instance);

    int Reads()
    {
        lock (_core.Calls)
            return _core.Calls.Count(c => c == "doc.get");
    }

    string?[] PanesInCore() => WorkspaceDocument.Parse(System.Text.Json.JsonDocument.Parse(_core.Document(WorkspaceDocument.Name)!.Value.Json).RootElement)
        .Find("w")!.Tabs[0].Panes.ToArray();

    [Fact]
    public async Task Made_before_the_core_is_reached_it_reads_the_layout_once_it_is()
    {
        Core("t1", "t2");
        var store = Store();
        Assert.False(store.IsLoaded);

        await ConnectedAsync();

        await Eventually.WaitAsync(() => store.IsLoaded);
        Assert.Equal("api", Assert.Single(store.Document.Workspaces).Name);
    }

    [Fact]
    public async Task Made_while_connected_it_reads_the_layout_at_once()
    {
        Core("t1", "t2");
        await ConnectedAsync();

        var store = Store();

        await Eventually.WaitAsync(() => store.IsLoaded);
        Assert.Equal("api", Assert.Single(store.Document.Workspaces).Name);
    }

    [Fact]
    public async Task A_newer_layout_written_elsewhere_is_read_again_and_another_document_or_the_same_version_is_not()
    {
        Core("t1", "t2");
        var store = Store();
        await ConnectedAsync();
        await Eventually.WaitAsync(() => store.IsLoaded && store.Version == 1);
        await Task.Delay(200, Token); // the first snapshot's own read settles
        var reads = Reads();

        await DocChangedAsync(2, WorkspaceDocument.Name, 1);  // the version already read
        await DocChangedAsync(3, "peguwire.flock", 9);         // another document
        _core.Put(WorkspaceDocument.Name, Layout("infra", "t1", "t2"));
        await DocChangedAsync(4, WorkspaceDocument.Name, 2);  // another viewer wrote it

        await Eventually.WaitAsync(() => store.Document.Workspaces.Single().Name == "infra");
        await Task.Delay(200, Token);
        Assert.Equal(reads + 1, Reads());
        Assert.Equal(2UL, store.Version);
    }

    [Fact]
    public async Task A_terminal_removed_on_the_core_leaves_its_pane_empty_in_the_layout()
    {
        Core("t1", "t2");
        var store = Store();
        await ConnectedAsync();
        await Eventually.WaitAsync(() => store.IsLoaded);

        await SayAsync("""{"seq":2,"type":"removed","terminal":"t2","data":{}}""");

        await Eventually.WaitAsync(() => PanesInCore()[1] is null);
        Assert.Equal(new string?[] { "t1", null }, PanesInCore());
    }

    [Fact]
    public async Task A_terminal_gone_while_nobody_watched_is_emptied_once_the_snapshot_says_so()
    {
        Core("t1"); // t2 was removed while this viewer was away

        var store = Store();
        await ConnectedAsync();

        await Eventually.WaitAsync(() => PanesInCore()[1] is null);
        Assert.Equal(new string?[] { "t1", null }, PanesInCore());
        Assert.Equal(new string?[] { "t1", null }, store.Document.Find("w")!.Tabs[0].Panes);
    }

    [Fact]
    public async Task A_write_uses_the_version_read_and_a_write_elsewhere_meanwhile_is_kept()
    {
        Core("t1", "t2");
        var store = Store();
        await ConnectedAsync();
        await Eventually.WaitAsync(() => store.IsLoaded && store.Version == 1);
        _core.Put(WorkspaceDocument.Name, Layout("infra", "t1", "t2")); // no event yet: the write meets it

        Assert.True(await store.UpdateAsync(d => d.AddWorkspace("w-2", "two", "t-2"), Token));

        var inCore = WorkspaceDocument.Parse(System.Text.Json.JsonDocument.Parse(_core.Document(WorkspaceDocument.Name)!.Value.Json).RootElement);
        Assert.Equal(["infra", "two"], inCore.Workspaces.Select(w => w.Name));
        Assert.Equal(3UL, _core.Document(WorkspaceDocument.Name)!.Value.Version);
        Assert.Equal(3UL, store.Version); // the version the core gave the write, so the next one needs no reread
    }

    [Fact]
    public async Task Cleared_it_follows_that_core_no_more()
    {
        Core("t1", "t2");
        var store = Store();
        await ConnectedAsync();
        await Eventually.WaitAsync(() => store.IsLoaded);
        await Task.Delay(200, Token);

        store.Clear();
        var reads = Reads();
        _core.Put(WorkspaceDocument.Name, Layout("infra", "t1", "t2"));
        await DocChangedAsync(2, WorkspaceDocument.Name, 2);
        await SayAsync("""{"seq":3,"type":"removed","terminal":"t2","data":{}}""");
        await Eventually.WaitAsync(() => _supervisor.Mirror!.Seq == 3);
        await Task.Delay(300, Token);

        Assert.Equal(reads, Reads());
        Assert.False(store.IsLoaded);
        Assert.Equal("t2", PanesInCore()[1]); // nothing written for it either
    }

    [Fact]
    public async Task Not_connected_a_read_keeps_what_is_shown_and_a_write_fails()
    {
        var store = Store();

        await store.RefreshAsync(Token);

        Assert.False(store.IsLoaded);
        Assert.False(await store.UpdateAsync(d => d.AddWorkspace("w-2", "two", "t-2"), Token));
    }

    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        await _core.DisposeAsync();
    }
}
