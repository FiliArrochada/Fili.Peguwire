using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The window's asks (<c>peguwire flag</c>, design 21 §5): every computer's, oldest first, each on a terminal this
/// window lists; Show opens the terminal and clears the ask, Dismiss only clears it, and a clear that fails says so.
/// </summary>
public sealed class AskListTests : IAsyncDisposable
{
    readonly TempFolder _dir = new("peguwire-asks-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    readonly List<string> _opened = [];
    readonly List<string> _errors = [];

    public AskListTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    Machine Make(string key, params string[] terminals)
    {
        var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var active = new ActiveConnection(null);
        var machine = new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments(), _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        List(machine, terminals);
        _made.Add(machine);
        return machine;
    }

    static void List(Machine machine, params string[] terminals) =>
        machine.Terminals.Sync(terminals.ToDictionary(t => t, t => new Terminal { Address = t, State = "live" }));

    (AsksStore Store, MemoryDocuments Documents) Store(params (string Address, Ask Ask)[] asks)
    {
        var documents = new MemoryDocuments();
        var doc = AsksDocument.Empty;
        foreach (var (address, ask) in asks)
            doc = doc.With(address, ask);
        documents.Write(doc.ToJson());
        return (new AsksStore(documents, _ui), documents);
    }

    AskList List(Func<Machine, string, LinkReach>? reach = null, Func<string, Task>? review = null) =>
        new(item => { _opened.Add(item.Address); return Task.CompletedTask; }, _errors.Add, reach, review);

    [Fact]
    public async Task Every_computers_asks_are_shown_oldest_first_and_only_on_terminals_listed()
    {
        var here = Make(Machine.LocalKey, "t1", "t2");
        var box = Make(Machine.ProfileKey("box"), "t1");
        var (hereAsks, _) = Store(("t1", new Ask { At = 30, By = "t1" }), ("t2", new Ask { At = 10, By = "t2" }), ("t9", new Ask { At = 1, By = "t9" }));
        var (boxAsks, _) = Store(("t1", new Ask { At = 20, By = "t1", Note = "look" }));
        var asks = List();
        asks.Follow(here, hereAsks);
        asks.Follow(box, boxAsks);
        Assert.False(asks.HasAsks);

        await hereAsks.RefreshAsync();
        await boxAsks.RefreshAsync();

        Assert.Equal([10L, 20L, 30L], asks.Items.Select(a => a.At));
        Assert.Equal("look", asks.Items[1].Note);
        Assert.True(asks.HasAsks);

        // The terminal not listed yet comes: its ask is shown then, first.
        List(here, "t1", "t2", "t9");
        Assert.Equal([1L, 10L, 20L, 30L], asks.Items.Select(a => a.At));
    }

    [Fact]
    public async Task The_same_asks_keep_their_notices_and_a_new_one_on_a_terminal_replaces_its_notice()
    {
        var here = Make(Machine.LocalKey, "t1", "t2");
        var (store, documents) = Store(("t1", new Ask { At = 5, By = "t1" }));
        var asks = List();
        asks.Follow(here, store);
        await store.RefreshAsync();
        var first = Assert.Single(asks.Items);

        asks.Refresh();
        List(here, "t1", "t2");
        Assert.Same(first, Assert.Single(asks.Items));

        documents.Write(AsksDocument.Empty.With("t1", new Ask { At = 6, By = "t1" }).ToJson());
        await store.RefreshAsync();
        Assert.NotSame(first, Assert.Single(asks.Items));
        Assert.Equal(6, asks.Items[0].At);
    }

    [Fact]
    public async Task A_renamed_terminal_shows_its_new_name_on_its_ask()
    {
        var here = Make(Machine.LocalKey, "t1");
        var (store, _) = Store(("t1", new Ask { At = 5, By = "t1" }));
        var asks = List();
        asks.Follow(here, store);
        await store.RefreshAsync();
        var before = asks.Items[0].Terminal;

        here.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = new() { Address = "t1", State = "live", Name = "builder" } });

        Assert.NotEqual("builder", before);
        Assert.Equal("builder", asks.Items[0].Terminal);
    }

    [Fact]
    public async Task Show_opens_the_terminal_and_clears_its_ask_and_dismiss_only_clears()
    {
        var here = Make(Machine.LocalKey, "t1", "t2");
        var (store, documents) = Store(("t1", new Ask { At = 5, By = "t1" }), ("t2", new Ask { At = 6, By = "t2" }));
        var asks = List();
        asks.Follow(here, store);
        await store.RefreshAsync();

        await asks.Items[0].Show.ExecuteAsync(null);
        Assert.Equal(["t1"], _opened);
        Assert.Equal([6L], asks.Items.Select(a => a.At));
        Assert.False(AsksDocument.Parse(documents.Value).Asks.ContainsKey("t1"));

        await asks.Items[0].Dismiss.ExecuteAsync(null);
        Assert.Equal(["t1"], _opened);
        Assert.Empty(asks.Items);
        Assert.False(asks.HasAsks);
        Assert.Empty(AsksDocument.Parse(documents.Value).Asks);
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task A_clear_that_fails_says_so_and_the_ask_stays()
    {
        var here = Make(Machine.LocalKey, "t1");
        var (store, documents) = Store(("t1", new Ask { At = 5, By = "t1" }));
        var asks = List();
        asks.Follow(here, store);
        await store.RefreshAsync();
        documents.Away = true;

        await asks.Items[0].Dismiss.ExecuteAsync(null);

        Assert.Equal([Tr.Core_NotConnected], _errors);
        Assert.Single(asks.Items);
    }

    [Fact]
    public async Task Asks_of_a_computer_no_longer_in_the_window_go()
    {
        var here = Make(Machine.LocalKey, "t1");
        var box = Make(Machine.ProfileKey("box"), "t1");
        var (hereAsks, _) = Store(("t1", new Ask { At = 5, By = "t1" }));
        var (boxAsks, _) = Store(("t1", new Ask { At = 6, By = "t1" }));
        var asks = List();
        asks.Follow(here, hereAsks);
        asks.Follow(box, boxAsks);
        await hereAsks.RefreshAsync();
        await boxAsks.RefreshAsync();

        asks.Keep([here, box]);
        Assert.Equal(2, asks.Items.Count);
        asks.Keep([here]);

        Assert.Equal([5L], asks.Items.Select(a => a.At));
    }

    [Fact]
    public async Task A_link_ask_is_reviewed_where_this_window_can_link_its_computer_then_cleared()
    {
        var here = Make(Machine.LocalKey, "t1", "t2");
        var (store, _) = Store(("t1", new Ask { At = 5, By = "t1", Link = "den" }), ("t2", new Ask { At = 6, By = "t2", Link = "far" }));
        var asked = new List<(Machine, string)>();
        var reviewed = new List<string>();
        var asks = List((m, c) => { asked.Add((m, c)); return c == "den" ? LinkReach.Here : LinkReach.NotJoined; },
            c => { reviewed.Add(c); return Task.CompletedTask; });
        asks.Follow(here, store);
        await store.RefreshAsync();

        Assert.Equal([(here, "den"), (here, "far")], asked);
        Assert.True(asks.Items[0].CanReview);
        Assert.False(asks.Items[1].CanReview);
        Assert.Equal(Fmt(Tr.Ask_LinkNotJoined, "far"), asks.Items[1].Where);

        await asks.Items[0].Review.ExecuteAsync(null);

        Assert.Equal(["den"], reviewed);
        Assert.Equal([6L], asks.Items.Select(a => a.At));
    }

    [Fact]
    public async Task Without_a_way_to_link_a_link_ask_is_only_shown()
    {
        var here = Make(Machine.LocalKey, "t1");
        var (store, _) = Store(("t1", new Ask { At = 5, By = "t1", Link = "den" }));
        var noReach = List(review: _ => Task.CompletedTask);
        var noReview = List((_, _) => LinkReach.Here);
        noReach.Follow(here, store);
        noReview.Follow(here, store);

        await store.RefreshAsync();

        Assert.False(noReach.Items[0].CanReview);
        Assert.Equal(Fmt(Tr.Ask_LinkElsewhere, Tr.Pair_Join), noReach.Items[0].Where);
        Assert.False(noReview.Items[0].CanReview);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var m in _made)
            await m.Supervisor.DisposeAsync();
        _dir.Dispose();
    }
}
