using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Voice;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The companion's panel (16 § 3c): badge, consent card, notes, stop, settings, export.</summary>
public sealed class CompanionViewModelTests : IDisposable
{
    readonly ScratchDir _dir = new();
    readonly FakeData _data = new();
    readonly ProposalBook _book = new();
    readonly PathConsent _paths = new();
    readonly ManualTime _time = new();
    readonly CompanionStore _store;
    readonly SettingsStore _settings;
    IBrain? _claude;

    public CompanionViewModelTests()
    {
        _store = new CompanionStore(Path.Combine(_dir.Path, "store"));
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
        _data.Now = _time.GetUtcNow().ToUnixTimeMilliseconds();
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void What_agents_and_providers_keep_is_said_only_where_one_can_be_a_brain()
    {
        // Design 29's 19, 6d: a device offering neither was told about both.
        Assert.False(Panel().OffersOthers);
        Assert.True(Panel(server: (_, _) => null).OffersOthers);
        Assert.True(Panel(keyed: (_, _, _) => null, secrets: new MemorySecrets()).OffersOthers);
    }

    CompanionViewModel Panel(IBrain? scripted = null, Func<string, string, IBrain?>? server = null,
        Func<string, string, string, IBrain?>? keyed = null, ISecretStore? secrets = null, ILocalBrainSetup? local = null)
    {
        CompanionViewModel? panel = null;
        var br5 = new Br5Brain(_data, () => panel?.LastLooked ?? 0);
        var card = new FakeCard();
        var turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, card, _book, br5);
        panel = new CompanionViewModel(turns, br5, () => _claude, _store, _paths, _settings, new InlineDispatcher(), _data, _time)
        {
            Scripted = scripted,
            MakeServer = server,
            Secrets = secrets,
            MakeKeyed = keyed,
            Local = local,
        };
        return panel;
    }

    /// <summary>A secret store in memory that can be told to refuse, and counts what it was asked.</summary>
    sealed class MemorySecrets : ISecretStore
    {
        public Dictionary<string, string> Kept { get; } = [];
        public bool Refuse { get; set; }

        public void Save(string id, string secret)
        {
            if (Refuse)
                throw new InvalidOperationException("refused");
            Kept[id] = secret;
        }

        public string? Load(string id) => Kept.GetValueOrDefault(id);

        public void Delete(string id) => Kept.Remove(id);
    }

    /// <summary>The heads' factory: a real keyed model brain, refused as it refuses (FR-29); the key it got is kept for the test.</summary>
    static Func<string, string, string, IBrain?> RealKeyed(List<string>? keys = null) => (address, model, key) =>
    {
        keys?.Add(key);
        return Fili.Peguwire.Companion.Brain.OpenAi.ModelBrain.Make(BrainKinds.Keyed, address, model, key);
    };

    const string Canary = "canary-key-7f3a";

    [Fact]
    public void A_provider_and_its_key_are_set_with_the_key_only_in_the_secret_store()
    {
        var secrets = new MemorySecrets();
        var panel = Panel(keyed: RealKeyed(), secrets: secrets);
        Assert.True(panel.CanSetKeyed);
        panel.KeyedAddress = " https://models.example/v1beta/openai ";
        panel.KeyedModel = "small";
        panel.KeyedKey = Canary;
        panel.UseKeyed();

        Assert.Equal(Tr.Companion_KeyedSet, panel.Message);
        Assert.Equal(BrainKinds.Keyed, panel.SelectedBrain!.Kind);
        Assert.Equal(Tr.Companion_KeyedName, panel.SelectedBrain.Name);
        Assert.Equal(Canary, secrets.Kept[CompanionViewModel.KeyId]);
        Assert.Equal("", panel.KeyedKey); // the field is emptied, never filled again
        Assert.True(panel.KeySaved);
        Assert.Equal(new CompanionServer("https://models.example/v1beta/openai", "small"), _settings.Current.CompanionKeyed);
        Assert.DoesNotContain(Canary, File.ReadAllText(Path.Combine(_dir.Path, "settings.json")), StringComparison.Ordinal);
        Assert.Equal(Fmt(Tr.Companion_SendsTo, "https://models.example"), panel.Declaration[0]);
        Assert.Contains(Tr.Companion_CostKey, panel.Declaration);
        Assert.Contains(Tr.Companion_MaySlow, panel.Declaration);
        Assert.DoesNotContain(Tr.Companion_PlainHttp, panel.Declaration);
        Assert.False(panel.PathOn); // its path's consent is asked like any other
    }

    [Fact]
    public void A_saved_provider_is_made_again_at_start_with_the_key_read_back_and_a_blank_key_keeps_it()
    {
        var secrets = new MemorySecrets();
        var first = Panel(keyed: RealKeyed(), secrets: secrets);
        (first.KeyedAddress, first.KeyedModel, first.KeyedKey) = ("https://models.example/v1", "small", Canary);
        first.UseKeyed();

        var keys = new List<string>();
        var again = Panel(keyed: RealKeyed(keys), secrets: secrets);
        Assert.Equal([Canary], keys); // read back from the store, not from settings
        Assert.Equal(BrainKinds.Keyed, again.SelectedBrain!.Kind);
        Assert.Equal(("https://models.example/v1", "small", ""), (again.KeyedAddress, again.KeyedModel, again.KeyedKey));
        Assert.True(again.KeySaved);

        again.KeyedModel = "bigger"; // the key field left blank: the saved key is used
        again.UseKeyed();
        Assert.Equal([Canary, Canary], keys);
        Assert.Equal(Tr.Companion_KeyedSet, again.Message);

        secrets.Kept.Clear(); // the store lost it (a restore onto another phone): nothing is made, BR5 stays
        var lost = Panel(keyed: RealKeyed(), secrets: secrets);
        Assert.Equal([Br5Brain.Kind], lost.Brains.Select(b => b.Kind));
        Assert.False(lost.KeySaved);
    }

    [Fact]
    public void A_provider_is_refused_without_https_a_key_or_a_store_and_nothing_is_kept()
    {
        var secrets = new MemorySecrets();
        var panel = Panel(keyed: RealKeyed(), secrets: secrets);
        (panel.KeyedAddress, panel.KeyedModel, panel.KeyedKey) = ("http://models.example/v1", "small", Canary);
        panel.UseKeyed();
        Assert.Equal(Tr.Companion_KeyedRefused, panel.Message); // a key only over HTTPS (FR-29)

        (panel.KeyedAddress, panel.KeyedKey) = ("https://models.example/v1", "");
        panel.UseKeyed();
        Assert.Equal(Tr.Companion_KeyedIncomplete, panel.Message); // no key typed and none saved

        secrets.Refuse = true;
        panel.KeyedKey = Canary;
        panel.UseKeyed();
        Assert.Equal(Tr.Companion_KeyNotKept, panel.Message); // a store that refuses: no brain on a key not kept

        Assert.Empty(secrets.Kept);
        Assert.Null(_settings.Current.CompanionKeyed);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));
        Assert.False(Panel(keyed: RealKeyed()).CanSetKeyed); // no store on this device: BR2 is not offered
    }

    [Fact]
    public void Removing_the_provider_deletes_its_key()
    {
        var secrets = new MemorySecrets();
        var panel = Panel(keyed: RealKeyed(), secrets: secrets);
        (panel.KeyedAddress, panel.KeyedModel, panel.KeyedKey) = ("https://models.example/v1", "small", Canary);
        panel.UseKeyed();

        panel.KeyedAddress = "";
        panel.UseKeyed();

        Assert.Equal(Tr.Companion_KeyedRemoved, panel.Message);
        Assert.Empty(secrets.Kept);
        Assert.Null(_settings.Current.CompanionKeyed);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));
        Assert.False(panel.KeySaved);
    }

    /// <summary>The desktop head's factory: a real model brain, refused as it refuses (FR-29).</summary>
    static IBrain? RealServer(string address, string model)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
            return null;
        var endpoint = new Fili.Peguwire.Companion.Brain.OpenAi.ModelEndpoint(uri, model);
        return endpoint.Check() == Fili.Peguwire.Companion.Brain.OpenAi.EndpointRefusal.None
            ? new Fili.Peguwire.Companion.Brain.OpenAi.ModelBrain(BrainKinds.Server, endpoint)
            : null;
    }

    static FakeBrain Idle(string kind) => new(kind, true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None, "hi")));

    [Fact]
    public void Only_an_offered_brain_is_listed_whatever_the_head_makes()
    {
        Assert.True(BrainOffer.Offered(BrainKinds.Claude));
        Assert.True(BrainOffer.Offered(BrainKinds.Server));
        Assert.True(BrainOffer.Offered(BrainKinds.Keyed));     // the owner's decision, with its warning
        Assert.False(BrainOffer.Offered(BrainKinds.Copilot)); // built, not measured
        Assert.True(BrainOffer.MaySlow(BrainKinds.Keyed));
        Assert.False(BrainOffer.MaySlow(BrainKinds.Server));

        _claude = Idle(BrainKinds.Copilot); // an agent brain the head offers, of a kind never measured
        var panel = Panel(server: (_, _) => Idle(BrainKinds.Copilot));
        panel.ServerAddress = "https://example.invalid/v1";
        panel.ServerModel = "m";
        panel.UseServer();
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));

        _settings.Update(s => s with { CompanionBrain = BrainKinds.Copilot }); // a kind chosen in a settings file is not offered either
        Assert.Equal(Br5Brain.Kind, Panel(server: (_, _) => Idle(BrainKinds.Copilot)).SelectedBrain!.Kind);

        _claude = Idle(BrainKinds.Claude);
        var measured = Panel(server: (_, _) => Idle(BrainKinds.Server));
        measured.ServerAddress = "https://example.invalid/v1";
        measured.ServerModel = "m";
        measured.UseServer();
        Assert.Equal([Br5Brain.Kind, BrainKinds.Claude, BrainKinds.Server], measured.Brains.Select(b => b.Kind));
    }

    [Fact]
    public void A_saved_server_missing_a_field_is_not_made_and_the_panel_still_opens()
    {
        var file = Path.Combine(_dir.Path, "settings.json");
        File.WriteAllText(file, """{"companionServer":{"address":"http://127.0.0.1:9/v1"},"companionBrain":"model.server"}""");
        var reread = new SettingsStore(file);
        CompanionViewModel? panel = null;
        var br5 = new Br5Brain(_data, () => 0);
        var made = 0;
        panel = new CompanionViewModel(new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, new FakeCard(), _book, br5),
            br5, () => null, _store, _paths, reread, new InlineDispatcher(), _data, _time)
        {
            MakeServer = (a, m) => { made++; return RealServer(a, m); },
        };
        Assert.Equal(0, made);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));
        panel.UseServer(); // the fields are empty: removing nothing does not throw
        Assert.Equal(Tr.Companion_ServerRemoved, panel.Message);
    }

    /// <summary>BR6's setup with nothing behind it: each download ends as told.</summary>
    sealed class FakeLocal(LocalUnavailable why = LocalUnavailable.None) : ILocalBrainSetup
    {
        public Queue<LocalDownload> Outcomes { get; } = new();

        public LocalModelInfo Model { get; } = new("Tiny 1B", 1_234_000_000, "Apache-2.0", "its publisher");

        public LocalUnavailable Why => why;

        public bool Downloaded { get; private set; }

        public Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
        {
            var outcome = Outcomes.Dequeue();
            Downloaded = outcome == LocalDownload.Done;
            return Task.FromResult(outcome);
        }

        public void Remove() => Downloaded = false;

        public IBrain? Brain => Downloaded && why == LocalUnavailable.None ? new LocalStandIn() : null;

        sealed class LocalStandIn : IBrain
        {
            public BrainCapabilities Capabilities { get; } = new()
            {
                Kind = BrainKinds.Local, Path = new BrainPath(BrainKinds.Local, "this device", false), UsesTools = true, Cost = BrainCost.None,
            };

            public Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel) =>
                Task.FromResult(new BrainAnswer(BrainFailure.None, "a local answer"));
        }
    }

    [Fact]
    public async Task BR6_downloads_only_a_checked_model_is_not_offered_and_is_removed_on_request()
    {
        var local = new FakeLocal();
        var panel = Panel(local: local);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind)); // nothing downloaded: not offered
        Assert.True(panel.LocalCanDownload);
        Assert.Contains("Tiny 1B", panel.LocalAbout, StringComparison.Ordinal);
        Assert.Contains("Apache-2.0", panel.LocalAbout, StringComparison.Ordinal);

        local.Outcomes.Enqueue(LocalDownload.HashMismatch);
        await panel.DownloadLocalAsync();
        Assert.Equal(Tr.Companion_LocalHashMismatch, panel.Message);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));

        local.Outcomes.Enqueue(LocalDownload.Done);
        await panel.DownloadLocalAsync();
        Assert.Equal(Tr.Companion_LocalReady, panel.Message);
        Assert.False(panel.LocalCanDownload);
        Assert.True(panel.LocalDownloaded);
        // D70: no model within 2.5 GB passed S1, so BR6 is not offered even with its model downloaded.
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));

        panel.RemoveLocal();
        Assert.Equal(Tr.Companion_LocalRemoved, panel.Message);
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));
        Assert.Equal(Br5Brain.Kind, panel.SelectedBrain!.Kind);
        Assert.True(panel.LocalCanDownload);
    }

    [Fact]
    public void BR6_on_a_device_below_the_floor_says_why_and_offers_no_download()
    {
        var panel = Panel(local: new FakeLocal(LocalUnavailable.TooLittleMemory));
        Assert.False(panel.LocalCanDownload);
        Assert.Equal(Tr.Companion_LocalNoMemory, panel.LocalUnavailableText);
        Assert.False(Panel().CanSetLocal);
    }

    [Fact]
    public void A_model_server_is_set_declared_kept_refused_and_removed()
    {
        var panel = Panel(server: RealServer);
        Assert.True(panel.CanSetServer);
        panel.ServerAddress = " http://127.0.0.1:9/v1 ";
        panel.ServerModel = "small";
        panel.UseServer();
        Assert.Equal(Tr.Companion_ServerSet, panel.Message);
        Assert.Equal(BrainKinds.Server, panel.SelectedBrain!.Kind);
        Assert.Equal(Tr.Companion_ServerName, panel.SelectedBrain.Name);
        var here = Fmt(Tr.Companion_ServerHere, "http://127.0.0.1:9");
        Assert.Equal(Fmt(Tr.Companion_SendsTo, here), panel.Declaration[0]); // loopback still leaves: it may forward
        Assert.Contains(Tr.Companion_PlainHttp, panel.Declaration);
        Assert.Contains(Tr.Companion_CostNone, panel.Declaration);
        Assert.True(panel.Leaves);
        Assert.False(panel.PathOn); // its path's consent is asked like any other
        Assert.Equal(new CompanionServer("http://127.0.0.1:9/v1", "small"), _settings.Current.CompanionServer);

        var again = Panel(server: RealServer); // made again at start from settings
        Assert.Equal(BrainKinds.Server, again.SelectedBrain!.Kind);
        Assert.Equal("http://127.0.0.1:9/v1", again.ServerAddress);

        again.ServerAddress = "ftp://example.invalid/v1";
        again.UseServer();
        Assert.Equal(Tr.Companion_ServerRefused, again.Message);
        Assert.Equal(new CompanionServer("http://127.0.0.1:9/v1", "small"), _settings.Current.CompanionServer); // nothing changed
        Assert.Equal(BrainKinds.Server, again.SelectedBrain!.Kind);

        again.ServerAddress = "https://models.example.invalid/v1";
        again.UseServer();
        Assert.Equal(Fmt(Tr.Companion_SendsTo, "https://models.example.invalid"), again.Declaration[0]);
        Assert.DoesNotContain(Tr.Companion_PlainHttp, again.Declaration);

        again.ServerAddress = "";
        again.UseServer();
        Assert.Equal(Tr.Companion_ServerRemoved, again.Message);
        Assert.Null(_settings.Current.CompanionServer);
        Assert.Equal([Br5Brain.Kind], again.Brains.Select(b => b.Kind));
        Assert.Equal(Br5Brain.Kind, again.SelectedBrain!.Kind);
    }

    long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

    [Fact]
    public async Task A_damaged_notes_file_or_a_self_test_that_breaks_leaves_the_panel_working_and_says_why()
    {
        Directory.CreateDirectory(_store.Folder);
        File.WriteAllText(Path.Combine(_store.Folder, "notes.json"), "{ torn");

        var panel = Panel(); // made at app start: it must not throw
        Assert.Equal(Tr.Companion_StoreUnreadable, panel.Message);
        Assert.Empty(panel.Notes);

        var testing = new CompanionViewModel(new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, new FakeCard(), _book,
            new Br5Brain(_data, () => 0)), new Br5Brain(_data, () => 0), () => _claude, _store, _paths, _settings, new InlineDispatcher(), _data, _time)
        {
            ClaudeFound = () => true,
            ClaudeSelfTest = _ => throw new IOException("the book cannot be written"),
        };
        await testing.TestClaudeAsync();
        Assert.Equal(Tr.Companion_TestFailed, testing.Message);
        Assert.False(testing.Busy);
    }

    [Fact]
    public async Task The_badge_shows_only_after_something_new_since_the_window_was_last_in_front()
    {
        _data.Terminals.Add(FakeData.Agent(1) with { State = "blocked", WaitingSince = Now - 60_000 }); // already waiting
        var panel = Panel();

        await panel.WindowActiveChangedAsync(false);
        _time.Advance(TimeSpan.FromMinutes(5));
        _data.Now = Now;
        await panel.WindowActiveChangedAsync(true);
        Assert.False(panel.HasNews); // nothing changed while away

        await panel.WindowActiveChangedAsync(false);
        _time.Advance(TimeSpan.FromMinutes(1));
        _data.Terminals.Add(FakeData.Agent(2) with { State = "blocked", WaitingSince = Now });
        _time.Advance(TimeSpan.FromMinutes(1));
        _data.Now = Now;
        await panel.WindowActiveChangedAsync(true);
        Assert.True(panel.HasNews);

        panel.Toggle(); // opening the panel clears it
        Assert.False(panel.HasNews);
    }

    [Fact]
    public async Task The_consent_card_shows_exactly_the_items_and_answers_with_the_persons_choice()
    {
        var panel = Panel();
        var request = new ConsentRequest(DataClasses.Notes, "example.invalid", ["""{"text":"a"}""", """{"text":"b"}"""], FreshAfter: true);

        var asking = panel.AskAsync(request, CancellationToken.None);
        Assert.Equal(request.Items, panel.Card!.Items);
        Assert.True(panel.Card.FreshAfter);
        panel.ShareCardCommand.Execute(null);
        Assert.Equal(CardAnswer.Release, await asking);
        Assert.Null(panel.Card);

        asking = panel.AskAsync(request, CancellationToken.None);
        panel.RefuseCardCommand.Execute(null);
        Assert.Equal(CardAnswer.Refuse, await asking);

        using var cancel = new CancellationTokenSource();
        asking = panel.AskAsync(request, cancel.Token);
        await cancel.CancelAsync(); // the card's time ran out
        Assert.Equal(CardAnswer.Silent, await asking);
    }

    [Fact]
    public async Task A_question_button_is_answered_by_BR5_and_shown_and_the_stop_withdraws_proposals()
    {
        var panel = Panel();
        await panel.AskQuestionAsync(Br5Question.NeedsMe);
        Assert.Equal([Tr.Companion_You, Tr.Companion_Br5Name], panel.Lines.Select(l => l.Who));
        Assert.Equal(Tr.Companion_NobodyWaits, panel.Lines[1].Text);
        Assert.Null(panel.Lines[1].Usage); // BR5 costs nothing to say

        _book.Add(new AnswerPlan { Computer = "core-a", Address = "t1", Started = 1, Seq = 1, Agent = "claude", Text = "yes" });
        panel.Stop();
        Assert.Empty(_book.Pending);
        Assert.Equal(Tr.Companion_Stopped, panel.Lines[^1].Text);
    }

    [Fact]
    public void A_line_copied_to_a_note_is_shown_to_edit_first_and_keeps_its_mark()
    {
        var panel = Panel();
        panel.CopyToNote(new CompanionLine("x", "use port 8080", false, false, null));
        Assert.Equal("use port 8080", panel.NoteDraft); // nothing saved yet
        Assert.Empty(panel.Notes);

        panel.NoteDraft = "use port 8081";
        panel.SaveNote();
        var row = Assert.Single(panel.Notes);
        Assert.True(row.FromConversation);

        panel.EditNote(row);
        panel.NoteDraft = "use port 9090";
        panel.SaveNote();
        Assert.True(Assert.Single(panel.Notes).FromConversation);
        Assert.Equal("use port 9090", _store.Notes().Single().Text);

        panel.NoteSearch = "9090";
        Assert.Single(panel.Notes);
        panel.NoteSearch = "nothing";
        Assert.Empty(panel.Notes);
    }

    [Fact]
    public void A_paths_consent_and_local_only_are_kept_in_settings_and_read_back()
    {
        _claude = new FakeBrain(BrainKinds.Claude, true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None, "x")));
        var panel = Panel();
        panel.SelectedBrain = panel.Brains.Single(b => b.Kind == BrainKinds.Claude);
        Assert.False(panel.PathOn); // off until the person turns it on

        panel.PathOn = true;
        panel.PathNotes = true;
        Assert.Equal((int)(DataClasses.AppState | DataClasses.Notes), _settings.Current.CompanionPaths![BrainKinds.Claude].Classes);
        Assert.Equal(BrainKinds.Claude, _settings.Current.CompanionBrain);

        _paths.TurnOff(BrainKinds.Claude);
        var reread = Panel(); // a new panel reads what was kept into the shared consent
        Assert.True(reread.PathOn);

        reread.LocalOnly = true;
        Assert.False(reread.PathOn); // local only refuses every path
        Assert.True(_settings.Current.CompanionLocalOnly);
        Assert.Equal(PathState.Off, _paths.Check(new BrainPath(BrainKinds.Claude, "example.invalid", true)).State);
    }

    [Fact]
    public async Task Export_is_one_readable_text_and_delete_all_empties_the_store()
    {
        var panel = Panel();
        panel.NoteDraft = "the relay key rotates on Fridays";
        panel.SaveNote();
        await panel.AskQuestionAsync(Br5Question.Usage);

        var text = panel.ExportText();
        Assert.Contains("the relay key rotates on Fridays", text, StringComparison.Ordinal);
        Assert.Contains(Br5Brain.Label(Br5Question.Usage), text, StringComparison.Ordinal);
        Assert.Contains(Br5Brain.Kind, text, StringComparison.Ordinal);

        panel.DeleteAll();
        Assert.Empty(_store.Notes());
        Assert.Empty(_store.Conversations());
        Assert.Empty(panel.Lines);
        Assert.Empty(panel.Notes);
    }

    [Fact]
    public void Failures_and_usage_are_said_in_words_never_an_invented_figure()
    {
        var claude = new FakeBrain(BrainKinds.Claude, true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None)), BrainCost.PersonsPlan);
        Assert.Equal(Tr.Companion_UsageNone, CompanionViewModel.UsageText(null, claude));
        Assert.Contains(Tr.Companion_Unknown, CompanionViewModel.UsageText(new ReportedUsage { OutputTokens = 5 }, claude), StringComparison.Ordinal);
        Assert.Null(CompanionViewModel.UsageText(null, new Br5Brain(_data, () => 0)));
        foreach (var failure in Enum.GetValues<BrainFailure>().Where(f => f != BrainFailure.None))
            Assert.False(string.IsNullOrWhiteSpace(CompanionViewModel.FailureText(failure, "B", "D")));
        Assert.Equal(Fmt(Tr.Companion_FailPathOff, "D"), CompanionViewModel.FailureText(BrainFailure.PathOff, "B", "D"));
    }

    [Fact]
    public void A_model_server_s_time_out_says_to_ask_again_once_it_has_loaded()
    {
        // 17 § BR3: a server started cold took 245 s on its first request, past the turn's limit.
        Assert.Equal(Fmt(Tr.Companion_FailTimedOutServer, "B"), CompanionViewModel.FailureText(BrainFailure.TimedOut, "B", "D", kind: BrainKinds.Server));
        Assert.Equal(Fmt(Tr.Companion_FailTimedOut, "B"), CompanionViewModel.FailureText(BrainFailure.TimedOut, "B", "D", kind: BrainKinds.Claude));
        Assert.Equal(Fmt(Tr.Companion_FailError, "B"), CompanionViewModel.FailureText(BrainFailure.BrainError, "B", "D", kind: BrainKinds.Server));
    }

    [Fact]
    public void A_used_up_quota_says_so_with_its_reset_only_when_one_was_given()
    {
        var at = DateTimeOffset.Now.AddMinutes(5);
        Assert.Equal(Fmt(Tr.Companion_FailQuota, "B"), CompanionViewModel.FailureText(BrainFailure.QuotaUsed, "B", "D"));
        Assert.Equal(Fmt(Tr.Companion_FailQuotaUntil, "B", CompanionViewModel.ResetText(at)), CompanionViewModel.FailureText(BrainFailure.QuotaUsed, "B", "D", at));
        Assert.NotEqual(Fmt(Tr.Companion_FailError, "B"), CompanionViewModel.FailureText(BrainFailure.QuotaUsed, "B", "D"));

        var now = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero).ToLocalTime();
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        Assert.Equal(now.AddHours(1).ToString("t", culture), CompanionViewModel.ResetText(now.AddHours(1), now));
        Assert.Equal(now.AddDays(1).ToString("g", culture), CompanionViewModel.ResetText(now.AddDays(1), now)); // another day names its date
    }

    [Fact]
    public void Claude_Code_offered_after_the_panel_was_made_is_listed_when_the_panel_opens()
    {
        var panel = Panel(); // the head has not learnt yet that the self-test passed
        Assert.Equal([Br5Brain.Kind], panel.Brains.Select(b => b.Kind));

        _claude = new FakeBrain(BrainKinds.Claude, true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None, "x")));
        panel.Toggle();
        Assert.Equal([Br5Brain.Kind, BrainKinds.Claude], panel.Brains.Select(b => b.Kind));
        Assert.Equal(Br5Brain.Kind, panel.SelectedBrain!.Kind); // nothing chosen for the person
    }

    [Fact]
    public async Task A_scripted_brain_is_listed_after_BR5_and_its_answers_are_its_own_in_order()
    {
        var file = Path.Combine(_dir.Path, "script.txt");
        File.WriteAllLines(file, ["first answer", "", "second answer"]);
        var panel = Panel(ScriptedBrain.FromFile(file));
        Assert.Equal([Br5Brain.Kind, ScriptedBrain.Kind], panel.Brains.Select(b => b.Kind));

        panel.SelectedBrain = panel.Brains[1];
        foreach (var expected in new[] { "first answer", "second answer", "second answer" })
        {
            panel.Input = "who needs me";
            await panel.AskAsync();
            Assert.Equal((Tr.Companion_ScriptedName, expected), (panel.Lines[^1].Who, panel.Lines[^1].Text)); // the script's, not BR5's
        }
        Assert.Null(ScriptedBrain.FromFile(Path.Combine(_dir.Path, "missing.txt")));
    }

    [Fact]
    public async Task BR5_takes_no_typed_words_and_a_model_brain_does()
    {
        var panel = Panel(ScriptedBrain.FromFile(WriteScript("an answer")));
        Assert.Equal(Br5Brain.Kind, panel.SelectedBrain!.Kind);
        Assert.False(panel.CanType); // buttons only (D67): the text box gives way to a line
        panel.Input = "who needs me";
        await panel.AskAsync();
        Assert.Empty(panel.Lines); // nothing typed reaches BR5
        Assert.Equal("who needs me", panel.Input); // and the words are left where they were

        var changed = new List<string?>();
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        panel.SelectedBrain = panel.Brains[1];
        Assert.True(panel.CanType);
        Assert.Contains(nameof(CompanionViewModel.CanType), changed); // the view follows the choice
        await panel.AskAsync();
        Assert.Equal((Tr.Companion_ScriptedName, "an answer"), (panel.Lines[^1].Who, panel.Lines[^1].Text));

        await panel.AskQuestionAsync(Br5Question.NeedsMe); // a button still asks BR5, whatever brain is chosen
        Assert.Equal(Tr.Companion_Br5Name, panel.Lines[^1].Who);
    }

    string WriteScript(params string[] answers)
    {
        var file = Path.Combine(_dir.Path, "script-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllLines(file, answers);
        return file;
    }

    [Fact]
    public async Task A_spoken_answer_asks_its_question_stops_refuses_a_card_and_never_approves_one()
    {
        var panel = Panel();
        await panel.HeardAsync("words no list holds", refused: false);
        Assert.Empty(panel.Lines); // nothing asked: not the first question by default
        var last = Enum.GetValues<Br5Question>()[^1];
        await panel.HeardAsync(Br5Brain.Label(last), refused: false);
        Assert.Equal([Tr.Companion_You, Tr.Companion_Br5Name], panel.Lines.Select(l => l.Who)); // as its button
        Assert.Equal(Br5Brain.Label(last), panel.Lines[0].Text);

        var request = new ConsentRequest(DataClasses.Notes, "example.invalid", ["""{"text":"a"}"""], FreshAfter: true);
        var asking = panel.AskAsync(request, CancellationToken.None);
        await panel.HeardAsync(Tr.Speech_Yes, refused: false);
        Assert.False(asking.IsCompleted); // D36: a spoken yes releases nothing
        Assert.Equal(Tr.Voice_YesApprovesNothing, panel.Lines[^1].Text);
        await panel.HeardAsync(Tr.Speech_No, refused: false);
        Assert.Equal(CardAnswer.Refuse, await asking.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        await panel.HeardAsync(null, refused: true);
        Assert.Equal(Tr.Voice_MicRefused, panel.Lines[^1].Text);
        await panel.HeardAsync(null, refused: false);
        Assert.Equal(Tr.Voice_HeardNothing, panel.Lines[^1].Text);

        _book.Add(new AnswerPlan { Computer = "core-a", Address = "t1", Started = 1, Seq = 1, Agent = "claude", Text = "yes" });
        await panel.HeardAsync(Tr.Speech_StopWord, refused: false);
        Assert.Empty(_book.Pending);
        Assert.Equal(Tr.Companion_Stopped, panel.Lines[^1].Text);
    }

    [Fact]
    public async Task A_missing_voice_language_is_offered_only_downloaded_when_taken_and_its_outcome_said()
    {
        var language = Tr.CultureName;
        var ear = new VoiceTests.FakeEar("xx-XX") { Downloadable = [language], Download = SpeechDownload.Scheduled };
        var panel = Panel();
        panel.Listener = new Listener(() => ear, new Speaker(() => null));

        await panel.TalkAsync();
        Assert.True(panel.VoiceDownloadOffered);
        Assert.Equal(Tr.Voice_CanDownload, panel.Lines[^1].Text);
        Assert.Empty(ear.Asked); // offered, never done unasked

        await panel.DownloadVoiceAsync();
        Assert.False(panel.VoiceDownloadOffered);
        Assert.False(panel.VoiceDownloading);
        Assert.Equal([Tr.Voice_Downloading, Tr.Voice_DownloadScheduled], panel.Lines.TakeLast(2).Select(l => l.Text));
        Assert.Equal([language], ear.Asked);

        ear.Download = SpeechDownload.Failed;
        await panel.TalkAsync(); // still missing: offered again
        Assert.True(panel.VoiceDownloadOffered);
        await panel.DownloadVoiceAsync();
        Assert.Equal(Tr.Voice_DownloadFailed, panel.Lines[^1].Text);

        ear.Download = SpeechDownload.Done;
        await panel.TalkAsync();
        await panel.DownloadVoiceAsync();
        Assert.Equal(Tr.Voice_Downloaded, panel.Lines[^1].Text);
        Assert.Null(panel.Listener.Unavailable(language)); // heard now

        var deaf = new VoiceTests.FakeEar("xx-XX"); // nothing the system can download
        var other = Panel();
        other.Listener = new Listener(() => deaf, new Speaker(() => null));
        await other.TalkAsync();
        Assert.False(other.VoiceDownloadOffered);
        Assert.Equal(Tr.Voice_Unavailable, other.Lines[^1].Text);
        await other.DownloadVoiceAsync(); // nothing offered: nothing asked
        Assert.Empty(deaf.Asked);
    }

    sealed class FakeSpeechModel : ISpeechModel
    {
        public LocalModelInfo Info { get; } = new("Tiny ear", 190_000_000, "MIT", "its maker");
        public bool Downloaded { get; private set; }
        public bool Held { get; set; }
        public int Downloads { get; private set; }
        public Queue<LocalDownload> Outcomes { get; } = new();

        public async Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
        {
            Downloads++;
            if (Outcomes.TryDequeue(out var outcome))
            {
                Downloaded = outcome == LocalDownload.Done;
                return outcome;
            }
            try
            {
                await Task.Delay(Timeout.Infinite, cancel);
            }
            catch (OperationCanceledException)
            {
            }
            return LocalDownload.Cancelled;
        }

        public void Remove() => Downloaded = Held;
    }

    [Fact]
    public async Task Peguwires_own_speech_model_is_described_first_downloaded_when_taken_cancelled_and_removed()
    {
        var model = new FakeSpeechModel();
        var ear = new VoiceTests.FakeEar("xx-XX") { Downloadable = [Tr.CultureName], Model = model };
        var panel = Panel();
        panel.Listener = new Listener(() => ear, new Speaker(() => null));

        await panel.TalkAsync();
        Assert.True(panel.VoiceDownloadOffered);
        Assert.Equal(0, model.Downloads); // offered, never done unasked
        foreach (var part in new[] { "Tiny ear", "190", "MIT", "its maker" })
            Assert.Contains(part, panel.Lines[^1].Text, StringComparison.Ordinal);
        Assert.Contains("190", panel.VoiceDownloadText, StringComparison.Ordinal);

        var downloading = panel.DownloadVoiceAsync();
        Assert.True(panel.VoiceModelDownloading);
        await panel.TalkAsync();
        Assert.Equal(Tr.Voice_ModelDownloading, panel.Lines[^1].Text); // still coming, not offered twice
        Assert.False(panel.VoiceDownloadOffered);
        panel.CancelVoiceModel();
        await downloading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(Tr.Companion_LocalCancelled, panel.Lines[^1].Text);
        Assert.False(panel.VoiceModelDownloading);

        model.Outcomes.Enqueue(LocalDownload.HashMismatch);
        await panel.TalkAsync();
        await panel.DownloadVoiceAsync();
        Assert.Equal(Tr.Companion_LocalHashMismatch, panel.Lines[^1].Text);
        Assert.False(panel.VoiceModelDownloaded);

        model.Outcomes.Enqueue(LocalDownload.Done);
        await panel.TalkAsync();
        await panel.DownloadVoiceAsync();
        Assert.Equal(Tr.Voice_Downloaded, panel.Lines[^1].Text);
        Assert.True(panel.VoiceModelDownloaded);
        Assert.Empty(ear.Asked); // the system was asked for nothing

        model.Held = true;
        panel.RemoveVoiceModel();
        Assert.Equal(Tr.Voice_ModelNotRemoved, panel.Message);
        model.Held = false;
        panel.RemoveVoiceModel();
        Assert.Equal(Tr.Voice_ModelRemoved, panel.Message);
        Assert.False(panel.VoiceModelDownloaded);
    }

    [Fact]
    public async Task A_press_while_the_language_downloads_says_it_is_still_coming()
    {
        var ear = new VoiceTests.FakeEar("xx-XX") { Downloadable = [Tr.CultureName], Downloading = new() };
        var panel = Panel();
        panel.Listener = new Listener(() => ear, new Speaker(() => null));
        await panel.TalkAsync();
        var downloading = panel.DownloadVoiceAsync();
        Assert.True(panel.VoiceDownloading);

        var lines = panel.Lines.Count;
        await panel.TalkAsync();
        Assert.Equal(lines + 1, panel.Lines.Count); // said again, at this press
        Assert.Equal(Tr.Voice_Downloading, panel.Lines[^1].Text);
        Assert.False(panel.VoiceDownloadOffered); // not offered twice
        Assert.Single(ear.Asked);

        ear.Downloading.SetResult();
        await downloading;
        Assert.Equal(Tr.Voice_Downloaded, panel.Lines[^1].Text);
    }

    [Fact]
    public async Task A_tap_keeps_listening_and_letting_go_of_a_hold_takes_what_was_said()
    {
        var ear = new VoiceTests.FakeEar(Tr.CultureName) { SaidSoFar = Tr.Speech_No };
        var panel = Panel();
        panel.Listener = new Listener(() => ear, new Speaker(() => null));

        var talking = panel.TalkAsync();
        await ear.Drained.Task.WaitAsync(TimeSpan.FromSeconds(5));
        panel.LetGo(CompanionViewModel.HoldToTalk - TimeSpan.FromMilliseconds(1)); // a tap: still waiting for speech
        await Task.Delay(100);
        Assert.False(talking.IsCompleted);
        Assert.True(panel.Listening);

        panel.LetGo(CompanionViewModel.HoldToTalk); // a hold let go: what was said so far
        await talking.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(panel.Listening);
        Assert.Equal(Fmt(Tr.Voice_Heard, Tr.Speech_No), panel.Lines[^1].Text);

        panel.LetGo(TimeSpan.FromSeconds(3)); // nothing listening: nothing to end
        Assert.False(panel.Listening);
    }
}
