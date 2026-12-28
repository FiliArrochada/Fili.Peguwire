using System.Text.Json;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Sheep identity (design 23 §P, ADR-0024): a sheep is a logical agent, its id on label
/// <c>peguwire.sheep</c>, what it is in core document <c>peguwire.flock</c>; it outlives Start again,
/// and two viewers of one core never make two sheep of one terminal.
/// </summary>
public class FlockTests
{
    const long Now = 1_800_000_000_000;

    static Terminal Agent(string address, long created, string? sheep = null, bool live = true, bool reported = true) => new()
    {
        Address = address,
        CreatedMs = created,
        State = live ? TerminalStates.Live : TerminalStates.Finished,
        Reported = reported,
        Labels = sheep is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [FlockDocument.SheepLabel] = sheep },
    };

    [Fact]
    public void A_terminal_whose_agent_reported_becomes_a_sheep_born_when_it_started()
    {
        var t1 = Agent("t1", 1000);

        var flock = FlockDocument.Empty.Reconcile([t1, Agent("t2", 2000, reported: false)], Now);

        var (id, sheep) = Assert.Single(flock.Sheep);
        Assert.Equal((FlockDocument.NewId(t1), 1000L, "t1", (long?)null), (id, sheep.Born, sheep.Address, sheep.Retired));
    }

    [Fact]
    public void Every_viewer_gives_a_terminal_the_same_id_and_a_reused_address_another()
    {
        Assert.Equal(FlockDocument.NewId(Agent("t1", 1000)), FlockDocument.NewId(Agent("t1", 1000)));
        Assert.NotEqual(FlockDocument.NewId(Agent("t1", 1000)), FlockDocument.NewId(Agent("t1", 1001)));
        Assert.Matches("^[0-9a-f]{12}$", FlockDocument.NewId(Agent("t1", 1000)));
    }

    [Fact]
    public void The_label_wins_over_the_terminal_s_own_id()
    {
        Assert.Equal("abc", FlockDocument.SheepIdOf(Agent("t9", 5, sheep: "abc", reported: false)));
        Assert.Null(FlockDocument.SheepIdOf(Agent("t9", 5, reported: false)));
    }

    [Fact]
    public void Only_terminals_with_a_sheep_and_no_label_are_labelled()
    {
        var unlabelled = FlockDocument.Unlabelled([Agent("t1", 1), Agent("t2", 2, sheep: "x"), Agent("t3", 3, reported: false)]).ToList();

        Assert.Equal([("t1", FlockDocument.NewId(Agent("t1", 1)))], unlabelled);
    }

    [Fact]
    public void Start_again_keeps_the_sheep_and_remembers_where_it_was()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);

        // Start again: the new terminal carries the label; the ended one is still listed, then removed.
        flock = flock.Reconcile([Agent("t1", 1000, sheep: "s", live: false), Agent("t2", 5000, sheep: "s")], Now);
        flock = flock.Reconcile([Agent("t2", 5000, sheep: "s")], Now);

        var sheep = Assert.Single(flock.Sheep).Value;
        Assert.Equal((1000L, "t2", (long?)null), (sheep.Born, sheep.Address, sheep.Retired));
        Assert.Equal(["t1"], sheep.Past!);
    }

    [Fact]
    public void An_ended_terminal_keeps_its_sheep_in_the_barn()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now)
            .Reconcile([Agent("t1", 1000, sheep: "s", live: false)], Now + 1);

        Assert.Equal(("t1", (long?)null), (flock.Sheep["s"].Address, flock.Sheep["s"].Retired));
    }

    [Fact]
    public void A_sheep_no_terminal_carries_is_retired_not_forgotten_and_comes_back()
    {
        var named = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now).WithName("s", "Dolly");

        var retired = named.Reconcile([], Now + 60_000);
        var back = retired.Reconcile([Agent("t4", 9000, sheep: "s")], Now + 120_000);

        Assert.Equal((Now + 60_000, "Dolly"), (retired.Sheep["s"].Retired, retired.Sheep["s"].Name));
        Assert.Equal(((long?)null, "Dolly", "t4"), (back.Sheep["s"].Retired, back.Sheep["s"].Name, back.Sheep["s"].Address));
    }

    [Fact]
    public void Retired_sheep_are_capped_longest_retired_first()
    {
        var flock = FlockDocument.Empty;
        for (var i = 0; i <= FlockDocument.RetiredKept; i++)
            flock = flock.Reconcile([Agent($"t{i}", i, sheep: $"s{i}")], Now + i);
        flock = flock.Reconcile([], Now + 1000);

        // s0..s99 were retired as the next came; s100 last of all. The oldest retired, s0, went.
        Assert.Equal(FlockDocument.RetiredKept, flock.Sheep.Count);
        Assert.DoesNotContain("s0", flock.Sheep.Keys);
        Assert.Contains("s100", flock.Sheep.Keys);
    }

    [Fact]
    public void Nothing_changed_is_the_same_document_so_nothing_is_written()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);
        var parsed = FlockDocument.Parse(flock.ToJson());

        Assert.Same(flock, flock.Reconcile([Agent("t1", 1000, sheep: "s")], Now + 5));
        Assert.Same(parsed, parsed.Reconcile([Agent("t1", 1000, sheep: "s")], Now + 5));
        Assert.Same(flock, flock.WithName("s", null));
    }

    [Fact]
    public void A_sheeps_name_is_cut_to_its_length_so_the_flock_stays_small()
    {
        // PR-18: only the screen used to cap a name; the document now does too.
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);

        Assert.Equal(new string('x', FlockDocument.NameLength), flock.WithName("s", " " + new string('x', 5000) + " ").Sheep["s"].Name);
        Assert.Equal("Dolly", flock.WithName("s", "  Dolly ").Sheep["s"].Name);
        Assert.Null(flock.WithName("s", "Dolly").WithName("s", "   ").Sheep["s"].Name);
    }

    [Fact]
    public void A_sheep_keeps_the_fleece_picked_for_it_across_a_write_and_a_retirement()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);

        var black = flock.WithLook("s", "black");
        var read = FlockDocument.Parse(black.ToJson());
        var back = read.Reconcile([], Now + 1).Reconcile([Agent("t2", 2000, sheep: "s")], Now + 2);

        Assert.Equal("black", read.Sheep["s"].Look);
        Assert.Contains("\"look\":\"black\"", black.ToJson().GetRawText());
        Assert.Equal("black", back.Sheep["s"].Look);
        Assert.NotEqual(flock, black); // a change, so it is written
        Assert.Same(black, black.WithLook("s", "black"));
        Assert.Same(flock, flock.WithLook("nobody", "black"));
        Assert.Null(black.WithLook("s", " ").Sheep["s"].Look); // blank: white again
        Assert.DoesNotContain("look", flock.ToJson().GetRawText()); // white is no field at all
    }

    [Fact]
    public void A_sheep_keeps_its_breed_and_a_breed_this_build_does_not_know_is_kept()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);

        var curly = flock.WithBreed("s", "curly");

        Assert.Equal("curly", FlockDocument.Parse(curly.ToJson()).Sheep["s"].Breed);
        Assert.NotEqual(flock, curly);
        Assert.Same(curly, curly.WithBreed("s", "curly"));
        Assert.Null(curly.WithBreed("s", "").Sheep["s"].Breed);
        var unknown = FlockDocument.Parse(JsonDocument.Parse("""{"v":1,"sheep":{"s":{"born":1,"address":"t1","breed":"merino"}}}""").RootElement);
        Assert.Equal("merino", unknown.WithName("s", "Dolly").Sheep["s"].Breed);
    }

    [Fact]
    public void Quests_are_added_ticked_given_and_taken_off_and_kept_across_a_write()
    {
        var flock = FlockDocument.Empty.Reconcile([Agent("t1", 1000, sheep: "s")], Now);

        var listed = flock.AddQuest("q1", "w-a", "  Ship the release notes  ", 10).AddQuest("q2", "w-a", "Fix the flaky test", 20).AddQuest("q3", "w-b", "Elsewhere", 5);
        var read = FlockDocument.Parse(listed.ToJson());

        Assert.Equal(["q1", "q2"], read.QuestsOf("w-a").Select(q => q.Id)); // only its workspace's, oldest first
        Assert.Equal("Ship the release notes", read.Quests!["q1"].Text); // trimmed
        Assert.Equal(listed, read);
        Assert.NotEqual(flock, listed); // a quest is a change: it is written
        Assert.DoesNotContain("quests", flock.ToJson().GetRawText()); // a flock with none writes no field

        var done = read.WithQuestDone("q1", 30);
        Assert.Equal(["q2", "q1"], done.QuestsOf("w-a").Select(q => q.Id)); // open first, then done
        Assert.Null(done.WithQuestDone("q1", null).Quests!["q1"].Done); // open again

        var given = done.GiveQuest("s", "q2");
        Assert.Equal("q2", given.QuestOfSheep("s")?.Id);
        Assert.Equal("q3", given.GiveQuest("s", "q3").QuestOfSheep("s")?.Id); // one quest at a time
        Assert.Null(given.GiveQuest("s", "q3").Quests!["q2"].Sheep);
        Assert.Null(given.GiveQuest("s", null).QuestOfSheep("s"));
        Assert.Null(given.WithQuestDone("q2", 40).QuestOfSheep("s")); // a done quest is no sheep's quest any more

        Assert.Equal(["q1"], given.WithoutQuest("q2").QuestsOf("w-a").Select(q => q.Id));
        Assert.Null(FlockDocument.Empty.AddQuest("q", "w", "x", 1).WithoutQuest("q").Quests); // none left: no field
    }

    [Fact]
    public void A_blank_quest_is_no_quest_a_long_one_is_cut_and_nothing_changed_is_the_same_document()
    {
        var flock = FlockDocument.Empty.AddQuest("q1", "w", "Write it", 1);

        Assert.Same(flock, flock.AddQuest("q2", "w", "   ", 2));
        Assert.Same(flock, flock.AddQuest("q1", "w", "Again", 2)); // an id already there
        Assert.Same(flock, flock.WithQuestDone("nobody", 3));
        Assert.Same(flock, flock.WithQuestDone("q1", null));
        Assert.Same(flock, flock.WithoutQuest("nobody"));
        Assert.Equal(FlockDocument.QuestLength, FlockDocument.Empty.AddQuest("q", "w", new string('x', 500), 1).Quests!["q"].Text.Length);
    }

    [Fact]
    public void Done_quests_are_capped_longest_done_first_and_open_ones_never_go()
    {
        var flock = FlockDocument.Empty.AddQuest("open", "w", "Still to do", 0);
        for (var i = 0; i <= FlockDocument.DoneQuestsKept; i++)
            flock = flock.AddQuest($"q{i}", "w", $"Quest {i}", i).WithQuestDone($"q{i}", 1000 + i);

        Assert.Contains("open", flock.Quests!.Keys);
        Assert.DoesNotContain("q0", flock.Quests.Keys);
        Assert.Contains($"q{FlockDocument.DoneQuestsKept}", flock.Quests.Keys);
        Assert.Equal(FlockDocument.DoneQuestsKept + 1, flock.Quests.Count);
    }

    [Fact]
    public void A_workspace_follows_one_tracker_until_told_none_and_the_same_one_again_is_no_change()
    {
        var following = FlockDocument.Empty.WithQuestSource("w", "github", "  owner/repo ", 50);

        Assert.Equal(("github", "owner/repo", 50L), (following.QuestSourceOf("w")!.Kind, following.QuestSourceOf("w")!.Where, following.QuestSourceOf("w")!.Since));
        Assert.Null(following.QuestSourceOf("other"));
        Assert.Equal(following, FlockDocument.Parse(following.ToJson()));
        Assert.Same(following, following.WithQuestSource("w", "github", "owner/repo", 90)); // the same tracker keeps when it began
        Assert.Equal("other/repo", following.WithQuestSource("w", "github", "other/repo").QuestSourceOf("w")!.Where);
        Assert.NotEqual(following, following.WithQuestSource("w", "github", "other/repo", 50)); // only the place differs
        Assert.Null(following.WithQuestSource("w", null, "owner/repo").QuestSources); // none left: no field
        Assert.Null(following.WithQuestSource("w", "github", "  ").QuestSourceOf("w")); // no place is none
        Assert.Same(FlockDocument.Empty, FlockDocument.Empty.WithQuestSource("w", null, null)); // nothing to take off
    }

    [Fact]
    public void A_keepsake_is_kept_once_per_event_and_past_the_cap_the_oldest_go()
    {
        var once = FlockDocument.Empty.WithKeepsakes([("github:o/r#pr1", new Keepsake { Workspace = "w", At = 10 }), ("github:o/r#pr2", new Keepsake { Workspace = "v", At = 20 })]);

        Assert.Equal((1, 1, 0), (once.KeepsakesOf("w"), once.KeepsakesOf("v"), once.KeepsakesOf("none")));
        Assert.Same(once, once.WithKeepsakes([("github:o/r#pr1", new Keepsake { Workspace = "w", At = 99 })])); // the same event again
        Assert.Equal(10, once.WithKeepsakes([("github:o/r#pr3", new Keepsake { Workspace = "w", At = 30 })]).Keepsakes!["github:o/r#pr1"].At);
        Assert.Equal(0, FlockDocument.Empty.KeepsakesOf("w"));
        Assert.NotEqual(once, once.WithKeepsakes([("github:o/r#pr3", new Keepsake { Workspace = "w", At = 30 })]));

        var full = FlockDocument.Empty.WithKeepsakes(Enumerable.Range(0, FlockDocument.KeepsakesKept + 1)
            .Select(i => ($"e{i}", new Keepsake { Workspace = "w", At = 1000 - i })));
        Assert.Equal(FlockDocument.KeepsakesKept, full.Keepsakes!.Count);
        Assert.DoesNotContain($"e{FlockDocument.KeepsakesKept}", full.Keepsakes.Keys); // the one that happened first
        Assert.Contains("e0", full.Keepsakes.Keys);
    }

    [Fact]
    public void Quests_trackers_and_keepsakes_missing_what_they_need_are_dropped_when_read()
    {
        var json = """
            {"v":1,"sheep":{"s":null,"t":{"born":1}},
             "quests":{"q":{"workspace":"w","text":"Keep"},"no-text":{"workspace":"w"},"no-place":{"text":"x"}},
             "questSources":{"w":{"kind":"github","where":"o/r"},"v":{"kind":"github"}},
             "keepsakes":{"k":{"workspace":"w","at":1},"lost":{"at":2}}}
            """;

        var read = FlockDocument.Parse(JsonDocument.Parse(json).RootElement);

        Assert.Equal(["t"], read.Sheep.Keys);
        Assert.Equal("", read.Sheep["t"].Address); // an address left out reads as none
        Assert.Equal(["q"], read.Quests!.Keys);
        Assert.Equal(["w"], read.QuestSources!.Keys);
        Assert.Equal(["k"], read.Keepsakes!.Keys);
        var bare = FlockDocument.Parse(JsonDocument.Parse("""{"v":1,"quests":{"x":{}},"questSources":{"x":{}},"keepsakes":{"x":{}}}""").RootElement);
        Assert.Null(bare.Quests); // none left: no field
        Assert.Null(bare.QuestSources);
        Assert.Null(bare.Keepsakes);
    }

    [Fact]
    public void A_sheep_not_stored_yet_can_still_be_named()
    {
        var t1 = Agent("t1", 1000);

        var named = FlockDocument.Empty.Ensure(t1).WithName(FlockDocument.NewId(t1), "Dolly");

        Assert.Equal(("Dolly", 1000L, "t1"), (named.Sheep[FlockDocument.NewId(t1)].Name, named.Sheep[FlockDocument.NewId(t1)].Born, named.Sheep[FlockDocument.NewId(t1)].Address));
        Assert.Same(named, named.Ensure(t1)); // there already: nothing to write
        Assert.Same(FlockDocument.Empty, FlockDocument.Empty.Ensure(Agent("t2", 5, reported: false))); // no sheep
    }

    [Fact]
    public void Fields_this_build_does_not_know_are_kept()
    {
        var json = """{"v":1,"sheep":{"s":{"born":1,"address":"t1","looks":{"fleece":3}}},"journal":[1]}""";

        var written = FlockDocument.Parse(JsonDocument.Parse(json).RootElement).WithName("s", "Dolly").ToJson().GetRawText();

        Assert.Contains("\"journal\":[1]", written);
        Assert.Contains("\"looks\":{\"fleece\":3}", written);
        Assert.Contains("\"name\":\"Dolly\"", written);
    }

    [Fact]
    public void A_document_with_gaps_or_never_written_reads_as_a_flock()
    {
        Assert.Empty(FlockDocument.Parse(JsonDocument.Parse("null").RootElement).Sheep);
        Assert.Empty(FlockDocument.Parse(JsonDocument.Parse("""{"v":1}""").RootElement).Sheep);
        Assert.Equal("", FlockDocument.Parse(JsonDocument.Parse("""{"sheep":{"s":{"born":1}}}""").RootElement).Sheep["s"].Address);
    }

    [Fact]
    public void Start_again_carries_the_sheep_label_to_the_new_terminal()
    {
        var options = TerminalLifecycle.AgainOptions(Agent("t1", 1000, sheep: "s", live: false));

        Assert.Equal("s", options.Labels![FlockDocument.SheepLabel]);
    }

    [Fact]
    public async Task A_sync_labels_the_terminal_and_stores_its_sheep()
    {
        var docs = new MemoryDocuments();
        var actions = new Labels();
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now), actions: actions);
        var t1 = Agent("t1", 1000);

        await store.SyncAsync([t1]);

        Assert.Equal([("t1", FlockDocument.NewId(t1))], actions.Set);
        Assert.Equal("t1", store.Document.Sheep[FlockDocument.NewId(t1)].Address);
        Assert.Equal(1UL, docs.Version);
    }

    [Fact]
    public async Task Two_viewers_syncing_at_once_make_one_sheep()
    {
        var docs = new MemoryDocuments();
        var time = new At(Now);
        var a = new FlockStore(docs, new InlineDispatcher(), time, actions: new Labels());
        var b = new FlockStore(docs, new InlineDispatcher(), time, actions: new Labels());
        Terminal[] terminals = [Agent("t1", 1000), Agent("t2", 2000)];
        await a.RefreshAsync();
        await b.RefreshAsync();
        // Each viewer sees one terminal, so neither can write the whole flock alone: a viewer that
        // wrote over the other's document instead of re-applying to it would lose that sheep.
        docs.WritesFirst(v => FlockDocument.Parse(v).Reconcile(terminals[..1], Now).ToJson());

        await Task.WhenAll(a.SyncAsync(terminals[..1]), b.SyncAsync(terminals[1..]));

        Assert.Equal(2, FlockDocument.Parse(docs.Value).Sheep.Count);
        Assert.Equal(FlockDocument.Parse(docs.Value).Sheep.Keys.Order(), terminals.Select(FlockDocument.NewId).Order());
    }

    [Fact]
    public async Task A_label_the_core_refuses_still_stores_the_sheep()
    {
        var docs = new MemoryDocuments();
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now), actions: new Labels { Error = "no such terminal" });
        var t1 = Agent("t1", 1000);

        await store.SyncAsync([t1]);

        Assert.Equal("t1", store.Document.Sheep[FlockDocument.NewId(t1)].Address);
    }

    [Fact]
    public async Task A_sync_that_fails_throws_nothing_and_the_next_one_runs()
    {
        var docs = new MemoryDocuments { Away = true };
        var actions = new Labels { Throws = true };
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now), actions: actions);
        var t1 = Agent("t1", 1000);

        await store.SyncAsync([t1]); // the label call throws
        actions.Throws = false;
        await store.SyncAsync([t1]); // the core is away: nothing written, nothing thrown
        docs.Away = false;
        await store.SyncAsync([t1]);

        Assert.Equal(1UL, docs.Version);
    }

    [Fact]
    public async Task A_sync_asked_for_while_one_runs_folds_into_one_more_run()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var actions = new Labels { Hold = hold };
        var store = new FlockStore(new MemoryDocuments(), new InlineDispatcher(), new At(Now), actions: actions);
        var t1 = Agent("t1", 1000);

        var first = store.SyncAsync([t1]);
        var second = store.SyncAsync([t1]);
        var third = store.SyncAsync([t1]);
        Assert.True(second.IsCompleted && third.IsCompleted); // folded: they return at once
        Assert.Single(actions.Set);
        hold.SetResult();
        await first;

        Assert.Equal(2, actions.Set.Count); // the run asked for meanwhile, once for both
    }

    [Fact]
    public async Task A_newer_flock_is_read_but_never_written()
    {
        var docs = new MemoryDocuments();
        docs.Write(JsonDocument.Parse("""{"v":2,"sheep":{}}""").RootElement);
        var store = new FlockStore(docs, new InlineDispatcher(), TimeProvider.System, actions: new Labels());

        await store.SyncAsync([Agent("t1", 1000)]);

        Assert.Equal((1UL, true), (docs.Version, store.IsReadOnly));
    }

    [Theory]
    [InlineData("""{"v":2,"sheep":[{"id":"s1"}]}""")]
    [InlineData("""{"v":1,"sheep":"not a map"}""")]
    [InlineData("""["a","flock","of","another","shape"]""")]
    public async Task A_flock_this_build_cannot_read_is_never_written(string json)
    {
        var docs = new MemoryDocuments();
        docs.Write(JsonDocument.Parse(json).RootElement);
        var store = new FlockStore(docs, new InlineDispatcher(), TimeProvider.System, actions: new Labels());

        await store.SyncAsync([Agent("t1", 1000)]);
        var edited = await store.UpdateAsync(d => d.WithQuestSource("w", "github", "owner/repo"));

        Assert.Equal((1UL, true, false), (docs.Version, store.IsReadOnly, edited));
        Assert.Equal(json, docs.Value.GetRawText());
    }

    [Fact]
    public async Task A_flock_mended_by_another_viewer_is_written_again()
    {
        var docs = new MemoryDocuments();
        docs.Write(JsonDocument.Parse("""{"v":1,"sheep":"not a map"}""").RootElement);
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now), actions: new Labels());
        await store.RefreshAsync();
        docs.Write(JsonDocument.Parse("""{"v":1,"sheep":{}}""").RootElement);

        await store.RefreshAsync();
        await store.SyncAsync([Agent("t1", 1000)]);

        Assert.Equal((3UL, false), (docs.Version, store.IsReadOnly));
    }

    static MirrorChange Doc(string name, ulong version) =>
        new(MirrorChangeKind.DocumentChanged, null, null, new HerdrEvent(7, "doc", null, null,
            JsonDocument.Parse($$"""{"name":"{{name}}","version":{{version}}}""").RootElement.Clone()));

    [Fact]
    public async Task The_flock_is_read_again_only_when_the_core_says_a_newer_flock_was_written()
    {
        var docs = new MemoryDocuments();
        docs.Write("""{"v":1,"sheep":{}}""");
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now));
        await store.RefreshAsync();
        docs.Write("""{"v":1,"sheep":{"s1":{"address":"t1","born":1000}}}""");

        store.OnMirrorChanged(Doc(FlockDocument.Name, 1)); // the version already read
        store.OnMirrorChanged(Doc("peguwire.board", 9));   // another document
        Assert.Equal(1UL, store.Version);

        store.OnMirrorChanged(Doc(FlockDocument.Name, 2));
        Assert.Equal(2UL, store.Version);
    }

    [Fact]
    public async Task The_flock_tells_its_listeners_until_they_leave_and_logs_to_the_logger_it_was_given()
    {
        var log = new RecordingLogger();
        var docs = new MemoryDocuments { Away = true };
        var store = new FlockStore(docs, new InlineDispatcher(), new At(Now), log);
        var told = 0;
        void Listen() => told++;
        store.Changed += Listen;

        await store.RefreshAsync();
        Assert.Contains(log.Lines, l => l.Text == "Flock document not read: not connected");

        docs.Away = false;
        docs.Write("""{"v":1,"sheep":{}}""");
        await store.RefreshAsync();
        var after = told;
        Assert.True(after > 0);

        store.Changed -= Listen;
        docs.Write("""{"v":1,"sheep":{"s1":{"address":"t1","born":1000}}}""");
        await store.RefreshAsync();
        Assert.Equal((after, 2UL), (told, store.Version));
    }

    sealed class At(long ms) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(ms);
    }

    sealed class Labels : ITerminalActions
    {
        public List<(string Address, string Id)> Set { get; } = [];

        /// <summary>What the core answers a label with; null: set.</summary>
        public string? Error { get; init; }

        /// <summary>Every label call throws while set, as with no connection.</summary>
        public bool Throws { get; set; }

        /// <summary>When set, the first label waits for it.</summary>
        public TaskCompletionSource? Hold { get; set; }

        public async Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels)
        {
            Set.Add((address, labels[FlockDocument.SheepLabel]));
            if (Throws)
                throw new InvalidOperationException("not connected");
            if (Hold is { } hold)
            {
                Hold = null;
                await hold.Task;
            }
            return Error;
        }

        public Task<string?> KeepAsync(string address, bool keep) => Task.FromResult<string?>(null);
        public Task<string?> EndAsync(string address) => throw new InvalidOperationException("The flock never ends a terminal.");
        public Task<string?> RemoveAsync(string address) => throw new InvalidOperationException("The flock never removes a terminal.");
        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options) => Task.FromResult<(string?, string?)>((null, null));
        public Task<string?> SendAsync(string address, string line) => Task.FromResult<string?>(null);
    }
}
