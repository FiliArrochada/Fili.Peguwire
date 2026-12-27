using Fili.Peguwire.Connection;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The Pasture's reader (design 31): every session of every computer, what each is doing, found by any of its words,
/// and a computer that drops keeps its sessions, no longer live and no longer opened.
/// </summary>
public sealed class ValleyResearchTests : IAsyncDisposable
{
    readonly TempFolder _dir = new("peguwire-valley-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<ConnectionSupervisor> _supervisors = [];
    readonly Machine _here;
    readonly Machine _box;
    static readonly DateTimeOffset Now = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);

    public ValleyResearchTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        _here = Make(Machine.LocalKey, null);
        _box = Make(Machine.ProfileKey("scratch-b"), new ConnectionProfile("scratch-b", "ssh box hc connect"));
    }

    Machine Make(string key, ConnectionProfile? profile)
    {
        // Never started: nothing here connects.
        var supervisor = new ConnectionSupervisor(new HerdrOptions
        {
            Session = "peguwire-unit-" + Guid.NewGuid().ToString("N"),
            Transport = HerdrTransportPreference.Direct,
        });
        _supervisors.Add(supervisor);
        var active = new ActiveConnection(profile);
        return new Machine(key, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments(), _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
    }

    static TerminalItemViewModel Item(Machine? owner, Terminal terminal) => new(terminal) { Owner = owner };

    static Terminal Status(string address, string state, string? kind = null) =>
        // Done shows as done only with a turn not yet seen; idle has none.
        T(address, turn: state == "done" ? 1 : 0) with { Status = new TerminalStatus { State = state, Kind = kind } };

    [Theory]
    [InlineData("error", null, "Error")]
    [InlineData("error", "question", "Error")]        // an error says more than its kind
    [InlineData("blocked", "question", "Question")]
    [InlineData("blocked", "permission", "Permission")]
    [InlineData("blocked", "other", "Blocked")]
    [InlineData("blocked", null, "Blocked")]
    [InlineData("working", null, "Working")]
    [InlineData("idle", null, "Idle")]
    [InlineData("done", null, "Done")]
    public void What_a_session_is_doing_comes_from_its_status(string state, string? kind, string expected) =>
        Assert.Equal(expected, ValleySession.ActivityOf(Item(_here, Status("t1", state, kind))).ToString());

    [Fact]
    public void An_ended_session_is_ended_whatever_it_said_last_and_one_with_no_status_is_unknown()
    {
        Assert.Equal(ValleyActivity.Ended, ValleySession.ActivityOf(Item(_here, Status("t1", "blocked", "question") with { State = TerminalStates.Finished })));
        Assert.Equal(ValleyActivity.Unknown, ValleySession.ActivityOf(Item(_here, T("t1"))));
    }

    [Theory]
    [InlineData("blocked", "question", true, true)]
    [InlineData("blocked", "permission", true, true)]
    [InlineData("blocked", null, true, true)]
    [InlineData("error", null, true, true)]
    [InlineData("working", null, true, false)]
    [InlineData("done", null, true, false)]
    [InlineData("blocked", "question", false, false)] // a computer away: nobody can answer it now
    public void Only_a_live_session_that_waits_or_failed_needs_attention(string state, string? kind, bool live, bool expected)
    {
        var session = ValleySession.Observe(_here, Item(_here, Status("t1", state, kind)), Now) with { Live = live };
        Assert.Equal(expected, session.NeedsAttention);
    }

    [Fact]
    public async Task A_session_is_seen_with_its_names_folder_and_last_words_and_opens_only_while_live()
    {
        await _box.Store.UpdateAsync(d => d.AddWorkspace("w-b", "Backend", "t2"));
        var inWorkspace = Item(_box, T("t2", reported: true) with
        {
            Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-b" },
            Cwd = "/srv/api",
            Status = new TerminalStatus { State = "blocked", Kind = "question", App = "claude", Message = "Run the tests?" },
        });

        var session = ValleySession.Observe(_box, inWorkspace, Now);

        Assert.Equal(("w-b", "Backend"), (session.WorkspaceId, session.Workspace));
        Assert.Equal(("claude", "/srv/api", "Run the tests?"), (session.Agent, session.Folder, session.Preview));
        Assert.Equal(inWorkspace.Title, session.Name);
        Assert.Equal((true, true, Now), (session.OnMap, session.Live, session.Seen));
        Assert.Same(inWorkspace, session.Target);
        Assert.Equal(new ValleySessionKey(_box, _box.KnownCoreId, "t2", inWorkspace.Terminal.CreatedMs, null), session.Key);
        Assert.Equal($"{_box.Name} / Backend", session.Location);
        Assert.Equal($"{_box.Name} / Backend · {inWorkspace.Title} · t2", session.Caption);

        var loose = ValleySession.Observe(_box, Item(_box, T("t3")), Now);
        Assert.Equal((null, Tr.Workspaces_None), (loose.WorkspaceId, loose.Workspace));
        Assert.False(loose.OnMap); // no status and no agent: no sheep for it

        var gone = Item(_box, T("t4", status: "done") with { Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = "w-gone" } });
        Assert.Equal(Tr.Workspaces_None, ValleySession.Observe(_box, gone, Now).Workspace); // a workspace no longer in the layout

        var ended = ValleySession.Observe(_box, Item(_box, T("t5", status: "done", state: TerminalStates.Finished)), Now);
        Assert.Null(ended.Target);
        Assert.False(ended.OnMap);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("backend", true)]                  // its workspace, any case
    [InlineData("SCRATCH t2", true)]               // its computer and address: every word somewhere
    [InlineData("claude /srv", true)]              // its agent and folder
    [InlineData("backend frontend", false)]        // every word must match
    [InlineData("nowhere", false)]
    public void A_session_is_found_by_every_word_of_a_query(string query, bool expected)
    {
        var session = ValleySession.Observe(_box, Item(_box, T("t2") with
        {
            Cwd = "/srv/api",
            Status = new TerminalStatus { State = "working", App = "claude" },
        }), Now) with { Workspace = "Backend" };

        Assert.Equal(expected, session.Matches(query));
    }

    [Fact]
    public void A_computer_that_drops_keeps_its_sessions_not_live_and_one_that_leaves_takes_them()
    {
        var research = new ValleyResearch();
        var (here, box) = (new ValleyFarm(_here), new ValleyFarm(_box));
        var hereItem = Item(_here, T("t1", status: "working"));
        var boxItem = Item(_box, T("t1", status: "blocked"));
        TerminalItemViewModel[] items = [hereItem, boxItem, Item(null, T("t9", status: "working"))]; // one with no computer: never a session

        here.Observe(true, Now, []);
        box.Observe(true, Now, []);
        research.Sync([here, box], items, Now);

        Assert.Equal([_here, _box], research.Sessions.Select(s => s.Key.Machine));
        Assert.All(research.Sessions, s => Assert.True(s.Live));
        var boxKey = research.Sessions[1].Key;
        Assert.Same(boxItem, research.Find(boxKey)!.Target);

        // box drops: what was last seen of it stays, not live, with nothing to open; here is seen again.
        box.Observe(false, Now.AddMinutes(1), []);
        research.Sync([here, box], items, Now.AddMinutes(1));
        var kept = research.Find(boxKey)!;
        Assert.Equal((false, null, Now), (kept.Live, kept.Target, kept.Seen));
        Assert.Equal(Now.AddMinutes(1), research.Find(research.Sessions[0].Key)!.Seen);

        // box leaves the window: its sessions go, and come back only once it is seen live again.
        research.Sync([here], items, Now.AddMinutes(2));
        Assert.Equal([_here], research.Sessions.Select(s => s.Key.Machine));
        Assert.Null(research.Find(boxKey));
        research.Sync([here, box], items, Now.AddMinutes(3));
        Assert.Equal([_here], research.Sessions.Select(s => s.Key.Machine));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var s in _supervisors)
            await s.DisposeAsync();
        _dir.Dispose();
    }
}
