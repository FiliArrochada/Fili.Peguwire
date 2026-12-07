using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.Settings;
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

    CompanionViewModel Panel(IBrain? scripted = null)
    {
        CompanionViewModel? panel = null;
        var br5 = new Br5Brain(_data, () => panel?.LastLooked ?? 0);
        var card = new FakeCard();
        var turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, card, _book, br5);
        panel = new CompanionViewModel(turns, br5, () => _claude, _store, _paths, _settings, new InlineDispatcher(), _data, _time) { Scripted = scripted };
        return panel;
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
}
