using System.Text.Json.Nodes;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// What the companion's tools read from the app (16 § 3a): a reached computer's terminals, the history and advice
/// filed by its core, the person's notes, and the folder and agents of a computer named by its core.
/// </summary>
public sealed class AppCompanionDataTests : IAsyncDisposable
{
    const string Core = "c0ffee"; // the scripted core's id
    readonly TempFolder _dir = new("peguwire-companion-data-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly ScriptedCore _core = new();
    readonly ConnectionSupervisor _reached;
    readonly ConnectionSupervisor _away;
    readonly Machine _here;
    readonly Machine _box;
    readonly MachineRegistry _computers;
    static readonly DateTimeOffset Now = new(2026, 12, 27, 16, 0, 0, TimeSpan.Zero);

    public AppCompanionDataTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        (_here, _reached) = Make(Machine.LocalKey, null, _core.Transport);
        // Never started: away, known only by the core id it had when last reached.
        (_box, _away) = Make(Machine.ProfileKey("box"), new ConnectionProfile("box", "ssh box hc connect"), new MachineRegistryTests.Nowhere());
        _box.KnownCoreId = "core-box";
        _computers = new MachineRegistry(_here, _box);
    }

    (Machine, ConnectionSupervisor) Make(string key, ConnectionProfile? profile, HerdrNet.Transport.IHerdrTransport carrier)
    {
        var options = new HerdrOptions { Carrier = carrier, FirstAttempts = 1, MirrorTerminals = false };
        var supervisor = new ConnectionSupervisor(options);
        var active = new ActiveConnection(profile);
        return (new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(options), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments { Away = true }, _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions()), supervisor);
    }

    async Task<AppCompanionData> DataAsync(CompanionStore? store = null)
    {
        _reached.Start();
        await Eventually.WaitAsync(() => _here.CoreId == Core);
        return new AppCompanionData(_computers, _ui, _dir.Path, store, new FixedTime(Now));
    }

    static Dictionary<string, string> Reports(string agent, string? session = null, string? project = null) =>
        new() { [AgentRecord.Label] = new AgentRecord { Agent = agent, Session = session, Project = project }.ToLabel() };

    [Fact]
    public async Task Only_a_reached_computers_terminals_are_read_each_as_it_is_now()
    {
        var data = await DataAsync();
        // Seen working first: a wait is dated from the change seen, never from the first sight.
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t12"] = T("t12", status: "working") with { Name = "api", Labels = Reports("claude", "s-1") },
            ["t3"] = T("t3", status: "blocked"),
        });
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t12"] = T("t12") with
            {
                Name = "api",
                Status = new TerminalStatus { State = "blocked", Kind = "question" },
                Labels = Reports("claude", "s-1"),
            },
            ["t3"] = T("t3", status: "working") with { Reason = "restarted", ExitCode = 0 }, // a live one's old end is not said
            ["t4"] = T("t4", state: TerminalStates.Finished) with
            {
                Status = new TerminalStatus { State = "blocked", Kind = "question" },
                Reason = "exited",
                ExitCode = 2,
            },
        });
        _box.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "working") });

        var terminals = await data.TerminalsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["t12", "t3", "t4"], terminals.Select(t => t.Address).Order());
        Assert.All(terminals, t => Assert.Equal(Core, t.Computer)); // box is away: none of its terminals

        var asking = terminals.Single(t => t.Address == "t12");
        Assert.Equal((12, "api", "blocked", "question", false), (asking.Number, asking.CoreName, asking.State, asking.Kind, asking.Ended));
        Assert.NotNull(asking.WaitingSince);
        Assert.Equal(("claude", "s-1"), (asking.Agent!.Agent, asking.Agent.Session));

        var working = terminals.Single(t => t.Address == "t3");
        Assert.Equal(("working", null, null), (working.State, working.Kind, working.WaitingSince)); // working since a change seen: no wait
        Assert.Equal((null, null), (working.EndReason, working.ExitCode));
        Assert.Null(working.Agent);

        var ended = terminals.Single(t => t.Address == "t4");
        Assert.Equal((true, null, null, null), (ended.Ended, ended.State, ended.Kind, ended.WaitingSince)); // what it said last is over
        Assert.Equal(("exited", 2), (ended.EndReason, ended.ExitCode));
        Assert.Equal((null, null), (asking.EndReason, asking.ExitCode));
    }

    [Fact]
    public async Task History_and_open_advice_are_read_for_the_reached_cores_and_advice_names_the_terminal_reporting_its_session()
    {
        HistoryArchive.Save(Path.Combine(_dir.Path, "history", Core + ".json"),
            JsonNode.Parse("""[{"agent":"claude","session":"s-1","end":10}]""")!.AsArray());
        HistoryArchive.Save(Path.Combine(_dir.Path, "history", "core-box.json"),
            JsonNode.Parse("""[{"agent":"codex","session":"s-9","end":20}]""")!.AsArray());
        var at = Now.ToUnixTimeMilliseconds();
        await new AdviceLog(_dir.Path).SaveAsync(
        [
            (Core, new AdviceEntry { Advice = "fresh", At = at, Agent = "claude", Session = "s-1" }),
            (Core, new AdviceEntry { Advice = "compact", At = at + 1, Agent = "claude", Session = "s-1", Cleared = "followed", ClearedAt = at + 2 }),
            (Core, new AdviceEntry { Advice = "fresh", At = at + 3, Agent = "claude", Session = "s-gone" }), // no terminal reports it now
            ("core-box", new AdviceEntry { Advice = "fresh", At = at + 4, Agent = "codex", Session = "s-1" }), // another computer's
        ], Now);
        var data = await DataAsync();
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t2"] = T("t2", status: "working") with { Labels = Reports("claude", "s-1") },
            ["t5"] = T("t5", status: "working") with { Labels = Reports("claude", "s-other") },
        });

        // Every session archived on this device, an away computer's too: history outlives its connection.
        var history = await data.HistoryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["s-1", "s-9"], history.Select(h => h.Session).Order());

        var advice = await data.AdviceAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("fresh", "t2", at), Assert.Single(advice) is var a ? (a.Kind, a.Terminal, a.Since) : default);
    }

    [Fact]
    public async Task Notes_say_whether_the_person_or_a_conversation_wrote_them_and_without_a_store_there_are_none()
    {
        var store = new CompanionStore(Path.Combine(_dir.Path, "store"));
        store.AddNote("typed");
        store.AddNote("copied", NoteSource.Conversation);
        var data = await DataAsync(store);

        var notes = await data.NotesAsync(TestContext.Current.CancellationToken);
        Assert.Equal([("copied", "conversation"), ("typed", "person")], notes.Select(n => (n.Text, n.Source)).Order());
        Assert.Empty(await new AppCompanionData(_computers, _ui, _dir.Path, null).NotesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_folder_is_a_live_terminals_by_address_or_by_project_and_agents_set_up_are_those_reporting()
    {
        var data = await DataAsync();
        _here.Terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "working") with { Cwd = "/srv/api", Labels = Reports("claude", project: "p-api") },
            ["t2"] = T("t2", status: "working") with { Cwd = "", Labels = Reports("codex", project: "p-web") },  // no folder to give
            ["t3"] = T("t3", state: TerminalStates.Finished) with { Cwd = "/srv/old", Labels = Reports("claude", project: "p-old") },
            ["t4"] = T("t4", status: "working") with { Cwd = "/srv/web", Labels = Reports("claude", project: "p-web") },
            ["t5"] = T("t5", status: "working") with { Cwd = "/srv/misc", Labels = Reports("claude") }, // no project: never one asked for none
        });
        _box.Terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = T("t1", status: "working") with { Cwd = "/home/box", Labels = Reports("gemini") } });
        var cancel = TestContext.Current.CancellationToken;

        Assert.Equal("/srv/api", await data.FolderOfAsync(Core, "t1", null, cancel));
        Assert.Equal("/srv/web", await data.FolderOfAsync(Core, null, "p-web", cancel)); // t2 has none: the next of that project
        Assert.Null(await data.FolderOfAsync(Core, "t3", null, cancel));                 // ended
        Assert.Null(await data.FolderOfAsync(Core, null, "p-old", cancel));
        Assert.Null(await data.FolderOfAsync(Core, null, null, cancel));                  // neither asked: no guess
        Assert.Null(await data.FolderOfAsync("no-such-core", "t1", null, cancel));
        Assert.Equal("/home/box", await data.FolderOfAsync("core-box", "t1", null, cancel)); // an away computer by the core it had

        Assert.Equal(["claude", "codex"], (await data.AgentsSetUpAsync(Core, cancel)).Order());
        Assert.Empty(await data.AgentsSetUpAsync("no-such-core", cancel));
    }

    [Fact]
    public async Task The_clock_and_a_start_line_come_from_the_app()
    {
        var data = await DataAsync();
        Assert.Equal(Now.ToUnixTimeMilliseconds(), data.Now);
        Assert.Null(data.PreferredAgent);
        Assert.Equal("claude 'fix the build'", data.StartCommand(Core, "claude", "fix the build"));
    }

    sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public async ValueTask DisposeAsync()
    {
        _computers.Dispose();
        await _reached.DisposeAsync();
        await _away.DisposeAsync();
        await _core.DisposeAsync();
        _dir.Dispose();
    }
}
