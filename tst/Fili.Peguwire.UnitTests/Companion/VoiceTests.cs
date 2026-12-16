using System.Net;
using System.Net.Sockets;
using System.Text;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Translations.Languages;
using Fili.Peguwire.Voice;
using Xunit;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Phase 5a (design 29): what is spoken, in which voice, when, and how it is stopped.</summary>
public sealed class VoiceTests
{
    static readonly CancellationToken Test = TestContext.Current.CancellationToken;

    [Fact]
    public void A_spoken_name_is_the_persons_own_or_the_terminals_number_never_the_cores()
    {
        Assert.Equal("review", SpokenWords.Name("review", "t7"));
        Assert.Equal("terminal 7", SpokenWords.Name(null, "t7"));
        Assert.Equal("terminal 12", SpokenWords.Name("", "rohan/t12"));
        Assert.Equal("a terminal", SpokenWords.Name(null, "weird"));
        // The subject the window builds carries that name, never the row's title from the core.
        var alert = new AgentAlert(AgentAlertKind.NeedsYou, "c/t7", "rm -rf the-core-title", "needs you", SpokenWords.Name(null, "t7"));
        Assert.Equal("terminal 7 needs you.", SpokenWords.Line(alert));
        Assert.DoesNotContain("core-title", SpokenWords.Line(alert));
    }

    [Fact]
    public void A_line_naming_the_stop_word_keeps_the_spoken_stop_off_while_it_is_said()
    {
        Assert.True(SpokenWords.StopCounts(null, "stop"));
        Assert.True(SpokenWords.StopCounts("terminal 7 needs you.", "stop"));
        Assert.False(SpokenWords.StopCounts("Stop needs you.", "stop"));
        Assert.True(SpokenWords.StopCounts("stopped needs you.", "stop"));
        // Accents and case ignored: a recogniser may hear "arrete".
        Assert.False(SpokenWords.StopCounts("Le terminal ARRETE a besoin de vous.", "arrête"));
        Assert.False(SpokenWords.StopCounts("O terminal parar precisa de si.", "parar"));
    }

    [Fact]
    public void Every_language_has_a_stop_word_and_templates_that_keep_the_name()
    {
        foreach (var language in new Fili.Peguwire.Translations.Interfaces.IMessages[] { new English(), new Portuguese(), new Spanish(), new French() })
        {
            Assert.False(string.IsNullOrWhiteSpace(language.Speech_StopWord));
            Assert.Contains("{0}", language.Speech_NeedsYou);
            Assert.Contains("{0}", language.Speech_LimitReset);
            Assert.Contains("{0}", language.Speech_NoVoice);
        }
    }

    [Fact]
    public void A_read_back_says_the_proposals_exact_text_and_its_terminal_and_never_promises_enter()
    {
        var answer = new Fili.Peguwire.Companion.Proposals.AnswerPlan { Computer = "c", Address = "t4", Started = 1, Seq = 1, Agent = "claude", Text = "yes, run the tests" };
        var said = SpokenWords.ReadBack(answer, "terminal 4");
        Assert.Contains("yes, run the tests", said);
        Assert.Contains("terminal 4", said);
        Assert.Equal("Proposed answer for a terminal: yes, run the tests. Nothing is typed: the dialog's button takes you to the terminal to answer.",
            SpokenWords.ReadBack(answer, null));
        var start = new Fili.Peguwire.Companion.Proposals.StartPlan { Computer = "c", Folder = "D:/w", Agent = "claude", Task = "t", CommandLine = "claude \"fix it\"" };
        Assert.Contains("claude \"fix it\"", SpokenWords.ReadBack(start, null));
        foreach (var language in new Fili.Peguwire.Translations.Interfaces.IMessages[] { new English(), new Portuguese(), new Spanish(), new French() })
        {
            Assert.Contains("{1}", language.Speech_ReadBackAnswer);
            Assert.Contains("{0}", language.Speech_ReadBackStart);
            Assert.DoesNotContain("Enter", language.Speech_ReadBackAnswer);
        }
    }

    [Theory]
    [InlineData("pt-PT", "pt", "pt-BR,pt,en-US")]
    [InlineData("pt-PT", "pt-PT", "pt-BR,pt-PT")]
    [InlineData("pt-PT", null, "pt-BR,en-US")]
    [InlineData("en", "en-US", "fr-FR,en-US")]
    [InlineData("es-ES", "es", "es-419,es")]
    [InlineData("fr-FR", "fr-FR", "fr-BE,fr-FR")]
    [InlineData("fr-FR", null, "fr-BE,fr-CH")]
    public void A_voice_is_the_apps_language_or_none(string language, string? expected, string installed) =>
        Assert.Equal(expected, VoiceMatch.Pick(installed.Split(','), language));

    [Fact]
    public void Alerts_are_spoken_only_out_of_sight_with_the_setting_on_and_always_shown_too()
    {
        var alerts = new[]
        {
            new AgentAlert(AgentAlertKind.NeedsYou, "c/t1", "build", "needs you", "terminal 1"),
            new AgentAlert(AgentAlertKind.LimitReset, "c/t2", "review", "usage limit reset at 15:00", "review"),
        };
        Assert.Empty(AgentAlertWatch.Speak(alerts, inFront: true, speakOn: true).Spoken);
        Assert.Empty(AgentAlertWatch.Speak(alerts, inFront: false, speakOn: false).Spoken);
        var (spoken, notice) = AgentAlertWatch.Speak(alerts, inFront: false, speakOn: true);
        Assert.Equal(["terminal 1 needs you.", "review: the usage limit has reset."], spoken);
        // The reset is already a notice (Route); the one needing you becomes one too.
        Assert.Equal(AgentAlertWatch.Line(alerts[0]), notice);
    }

    [Fact]
    public async Task The_desk_speaks_through_the_speaker_and_returns_the_notice()
    {
        var voice = new FakeVoice("en");
        var speaker = new Speaker(() => voice);
        var speak = true;
        var desk = new AlertDesk(() => null, () => false, speaker: speaker, speakOn: () => speak);
        var row = new AlertSubject("c/t3", "core name", TerminalDisplayState.Working, "working", null, Spoken: "terminal 3");
        Assert.Null(desk.FromWindow([row], inFront: false));
        var notice = desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" }], inFront: false);
        Assert.Equal("core name: needs you", notice);
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(["terminal 3 needs you."], voice.Said);
        speak = false;
        desk.FromWindow([row], inFront: false);
        Assert.Null(desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou }], inFront: false));
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Single(voice.Said);
    }

    [Fact]
    public async Task While_the_Pasture_shows_a_spoken_alert_is_said_once_in_the_window()
    {
        // PR-02: the Pasture's notice already says needing you; the spoken copy must not repeat it.
        var voice = new FakeVoice("en");
        var speaker = new Speaker(() => voice);
        var desk = new AlertDesk(() => null, () => false, speaker: speaker, speakOn: () => true);
        var row = new AlertSubject("c/t3", "core name", TerminalDisplayState.Working, "working", null, Spoken: "terminal 3");
        Assert.Null(desk.FromWindow([row], inFront: false, pastureShows: true));
        var notice = desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" }], inFront: false, pastureShows: true);
        Assert.Equal("core name: needs you", notice);
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(["terminal 3 needs you."], voice.Said);
    }

    [Theory]
    [InlineData("Stop", null, "stop")]
    [InlineData("stop!", null, "stop")]
    [InlineData("Arrête", null, "arrête")]
    [InlineData("arrete", null, "arrête")] // accents dropped on both sides
    [InlineData("don't stop", null, null)] // a whole result only: never a word inside one
    [InlineData("yes, start it", null, null)]
    [InlineData("stop", 0.3f, null)] // under the floor
    [InlineData("stop", -1f, "stop")] // no confidence given
    public void A_free_result_counts_only_as_a_whole_choice(string result, float? confidence, string? expected) =>
        Assert.Equal(expected, ChoiceMatch.Pick([result], confidence is { } c ? [c] : null, ["stop", "arrête", "yes"], 0.5f));

    [Fact]
    public void The_best_result_that_is_a_choice_wins_and_weak_ones_are_skipped()
    {
        Assert.Equal("no", ChoiceMatch.Pick(["know", "no"], [0.9f, 0.6f], ["yes", "no"], 0.5f));
        Assert.Null(ChoiceMatch.Pick(["no"], [0.2f], ["yes", "no"], 0.5f));
        Assert.Equal("Who needs me?", ChoiceMatch.Pick(["who needs me"], null, ["Who needs me?", "yes"], 0.5f));
    }

    [Fact]
    public void Why_no_result_was_a_choice_is_the_nearest_miss()
    {
        string[] choices = ["Who needs me?", "stop"];
        Assert.Equal(NoChoice.NoResults, ChoiceMatch.Why([], null, choices, 0.5f));
        Assert.Equal(NoChoice.BelowFloor, ChoiceMatch.Why(["who needs me", "don't stop"], [0.3f, 0.9f], choices, 0.5f));
        Assert.Equal(NoChoice.InLongerPhrase, ChoiceMatch.Why(["hello", "don't stop now"], [0.9f, 0.9f], choices, 0.5f));
        Assert.Equal(NoChoice.OtherWords, ChoiceMatch.Why(["who needs milk", "stopping"], null, choices, 0.5f)); // whole words only
    }

    [Fact]
    public void Confidences_that_are_all_zero_count_as_not_given()
    {
        Assert.Equal("yes", ChoiceMatch.Pick(["yes", "yeah"], [0f, 0f], ["yes", "no"], 0.5f));
        Assert.Null(ChoiceMatch.Pick(["yes", "no"], [0f, 0.9f], ["yes", "maybe"], 0.5f)); // one given: the zero is a real zero
    }

    [Fact]
    public async Task An_alert_spoken_while_the_app_is_hidden_is_shown_once_it_is_back()
    {
        var voice = new FakeVoice("en");
        var speaker = new Speaker(() => voice);
        var desk = new AlertDesk(() => null, () => false, speaker: speaker, speakOn: () => true);
        var row = new AlertSubject("c/t3", "core name", TerminalDisplayState.Working, "working", null, Spoken: "terminal 3");
        Assert.Null(desk.FromWindow([row], inFront: false));
        desk.Hidden = true;
        desk.FromHidden([row with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" }]);
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(["terminal 3 needs you."], voice.Said);

        desk.Hidden = false;
        Assert.Equal("core name: needs you", desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" }], inFront: true));
        Assert.Null(desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" }], inFront: true)); // once
    }

    [Fact]
    public async Task Alerts_missed_while_hidden_keep_only_the_newest_few()
    {
        var voice = new FakeVoice("en");
        var speaker = new Speaker(() => voice);
        var desk = new AlertDesk(() => null, () => false, speaker: speaker, speakOn: () => true);
        var rows = Enumerable.Range(1, 5).Select(i => new AlertSubject($"c/t{i}", $"c{i}", TerminalDisplayState.Working, "working", null, Spoken: $"terminal {i}")).ToList();
        Assert.Null(desk.FromWindow(rows, inFront: false));
        desk.Hidden = true;
        for (var n = 1; n <= rows.Count; n++)
            desk.FromHidden([.. rows.Select((r, i) => i < n ? r with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" } : r)]);
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);

        desk.Hidden = false;
        var shown = desk.FromWindow([.. rows.Select(r => r with { State = TerminalDisplayState.NeedsYou, StateText = "needs you" })], inFront: true);
        Assert.Equal("c3: needs you · c4: needs you · c5: needs you", shown);
    }

    [Fact]
    public async Task Lines_are_said_in_order_and_the_stop_silences_the_line_and_drops_the_rest()
    {
        var voice = new FakeVoice("en") { Hold = true };
        var speaker = new Speaker(() => voice);
        speaker.Say(["one", "two", "three"], "en");
        await voice.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal("one", speaker.Speaking);
        speaker.Stop();
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(["one"], voice.Said);
        Assert.True(voice.Cancelled);
        Assert.Null(speaker.Speaking);
        voice.Hold = false;
        speaker.Say(["four"], "en");
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(["one", "four"], voice.Said);
    }

    [Fact]
    public async Task No_voice_for_the_language_is_silence_and_one_notice_naming_how_to_add_one()
    {
        var voice = new FakeVoice("en-US");
        var speaker = new Speaker(() => voice);
        var notices = new List<string>();
        speaker.NoVoice += notices.Add;
        speaker.Say(["um"], "pt-PT");
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        speaker.Say(["dois"], "pt-PT");
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Empty(voice.Said);
        var notice = Assert.Single(notices);
        Assert.Contains(voice.HowToAddVoice, notice);
    }

    [Fact]
    public async Task Ssip_names_the_client_sends_the_text_on_the_socket_and_ends_on_the_daemons_word()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        var hello = session.HelloAsync(Test);
        Assert.Equal("SET self CLIENT_NAME user:peguwire:speech", await daemon.ReadAsync());
        await daemon.SendAsync("208 OK CLIENT NAME SET");
        Assert.Equal("SET self NOTIFICATION all on", await daemon.ReadAsync());
        await daemon.SendAsync("218 OK NOTIFICATION SET");
        await hello;

        var speak = session.SpeakAsync("first\n.dot line", "pt", Test);
        Assert.Equal("SET self LANGUAGE pt", await daemon.ReadAsync());
        await daemon.SendAsync("201 OK LANGUAGE SET");
        Assert.Equal("SPEAK", await daemon.ReadAsync());
        await daemon.SendAsync("230 OK RECEIVING DATA");
        Assert.Equal("first", await daemon.ReadAsync());
        Assert.Equal("..dot line", await daemon.ReadAsync());
        Assert.Equal(".", await daemon.ReadAsync());
        await daemon.SendAsync("225-41\r\n225 OK MESSAGE QUEUED");
        await daemon.SendAsync("701-41\r\n701-7\r\n701 BEGIN");
        // Another message's end is not ours.
        await daemon.SendAsync("702-40\r\n702-7\r\n702 END");
        await Task.Delay(300, Test);
        Assert.False(speak.IsCompleted);
        await daemon.SendAsync("702-41\r\n702-7\r\n702 END");
        await speak.WaitAsync(TimeSpan.FromSeconds(5), Test);
    }

    [Fact]
    public async Task Ssip_stop_cancels_this_clients_messages_only()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        using var stop = new CancellationTokenSource();
        var speak = session.SpeakAsync("hello", "en", stop.Token);
        Assert.Equal("SET self LANGUAGE en", await daemon.ReadAsync());
        await daemon.SendAsync("201 OK LANGUAGE SET");
        Assert.Equal("SPEAK", await daemon.ReadAsync());
        await daemon.SendAsync("230 OK RECEIVING DATA");
        Assert.Equal("hello", await daemon.ReadAsync());
        Assert.Equal(".", await daemon.ReadAsync());
        await daemon.SendAsync("225-9\r\n225 OK MESSAGE QUEUED");
        stop.Cancel();
        Assert.Equal("CANCEL self", await daemon.ReadAsync());
        await daemon.SendAsync("210 OK CANCELED");
        await daemon.SendAsync("703-9\r\n703-7\r\n703 CANCELED");
        await speak.WaitAsync(TimeSpan.FromSeconds(5), Test);
    }

    [Fact]
    public async Task Ssip_lists_each_voice_language_once()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        var list = session.LanguagesAsync(Test);
        Assert.Equal("LIST SYNTHESIS_VOICES", await daemon.ReadAsync());
        await daemon.SendAsync("249-English (America)\ten-US\tnone\r\n249-English (America)+Adam\ten-US\tAdam\r\n249-Portuguese\tpt\tnone\r\n249 OK VOICE LIST SENT");
        Assert.Equal(["en-US", "pt"], await list.WaitAsync(TimeSpan.FromSeconds(5), Test));
    }

    [Theory]
    [InlineData("pt PT")]
    [InlineData("en\r\nQUIT")]
    [InlineData("")]
    public async Task Ssip_refuses_a_language_that_is_not_one_word(string language)
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        await Assert.ThrowsAsync<ArgumentException>(() => session.SpeakAsync("x", language, Test).WaitAsync(TimeSpan.FromSeconds(2), Test));
    }

    [Fact]
    public async Task A_press_silences_the_apps_speech_first_and_hears_one_choice()
    {
        var voice = new FakeVoice("en") { Hold = true };
        var speaker = new Speaker(() => voice);
        var ear = new FakeEar("en") { Hears = ["yes"] };
        var listener = new Listener(() => ear, speaker);
        speaker.Say(["a long line"], "en");
        await voice.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);

        var heard = await listener.PressAsync(["yes", "no"], "en", Test);

        Assert.Equal("yes", heard);
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test); // the line's cancel lands on the speaker's thread
        Assert.True(voice.Cancelled); // it never listens over itself
        Assert.Equal(TimeSpan.FromSeconds(15), ear.Windows[0]); // 07: a press listens 15 s at most
        Assert.Null(listener.Unavailable("en"));
        Assert.NotNull(listener.Unavailable("pt-PT")); // no recogniser: typing and buttons, said in words
        Assert.Null(await listener.PressAsync(["sim"], "pt-PT", Test));
    }

    [Fact]
    public async Task The_spoken_stop_listens_only_during_a_turn_or_speech_after_a_first_press_and_not_to_its_own_line()
    {
        var voice = new FakeVoice("en") { Hold = true };
        var speaker = new Speaker(() => voice) { EchoWindow = TimeSpan.Zero }; // the window has a test of its own
        var ear = new FakeEar("en");
        var listener = new Listener(() => ear, speaker);
        var stops = 0;

        listener.WatchStop(true, "en", () => stops++);
        Assert.False(listener.Watching); // the microphone was never used this run

        ear.Hears = ["no"];
        await listener.PressAsync(["yes", "no"], "en", Test);
        listener.WatchStop(false, "en", () => stops++);
        Assert.False(listener.Watching); // nothing runs

        // The app says a line holding the stop word: a stop heard then is its own echo.
        speaker.Say(["Stop needs you."], "en");
        await voice.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);
        ear.Hears = ["stop", "stop"];
        listener.WatchStop(true, "en", () => stops++);
        Assert.True(listener.Watching);
        await ear.Drained.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(0, stops);
        speaker.Stop();
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);

        // A turn runs, nothing is spoken: the stop counts, once.
        ear.Reset(["stop"]);
        listener.WatchStop(false, "en", () => { });
        listener.WatchStop(true, "en", () => stops++);
        for (var i = 0; i < 250 && stops == 0; i++)
            await Task.Delay(20, Test);
        Assert.Equal(1, stops);
        for (var i = 0; i < 50 && listener.Watching; i++)
            await Task.Delay(20, Test);
        Assert.False(listener.Watching); // heard once, then it listens no more
    }

    [Fact]
    public async Task A_stop_heard_just_after_the_apps_own_line_ended_is_still_its_echo()
    {
        var voice = new FakeVoice("en");
        var speaker = new Speaker(() => voice);
        var ear = new FakeEar("en") { Hears = ["no"] };
        var listener = new Listener(() => ear, speaker);
        await listener.PressAsync(["yes", "no"], "en", Test);
        // A recogniser reports a word after the silence that follows it: by then the line has ended.
        speaker.Say(["Stop needs you."], "en");
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Null(speaker.Speaking);
        var stops = 0;
        ear.Reset(["stop"]);
        listener.WatchStop(true, "en", () => stops++);
        await ear.Drained.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Equal(0, stops);
        listener.WatchStop(false, "en", () => { });
    }

    [Fact]
    public async Task A_stop_while_the_voice_is_looked_for_drops_the_line_already_taken()
    {
        using var look = new ManualResetEventSlim(false);
        var voice = new FakeVoice("en") { HoldLook = look };
        var speaker = new Speaker(() => voice);
        speaker.Say(["one"], "en");
        await voice.Looking.Task.WaitAsync(TimeSpan.FromSeconds(5), Test);
        speaker.Stop(); // the queue is empty: "one" was taken, its voice is being looked for
        look.Set();
        await speaker.Idle.WaitAsync(TimeSpan.FromSeconds(5), Test);
        Assert.Empty(voice.Said);
    }

    [Fact]
    public async Task Ssip_stop_before_the_message_is_queued_still_cancels_it()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        using var stop = new CancellationTokenSource();
        var speak = session.SpeakAsync("hello", "en", stop.Token);
        Assert.Equal("SET self LANGUAGE en", await daemon.ReadAsync());
        await daemon.SendAsync("201 OK LANGUAGE SET");
        Assert.Equal("SPEAK", await daemon.ReadAsync());
        await daemon.SendAsync("230 OK RECEIVING DATA");
        Assert.Equal("hello", await daemon.ReadAsync());
        Assert.Equal(".", await daemon.ReadAsync());
        stop.Cancel(); // before the daemon said which message it queued
        await Task.Delay(100, Test);
        await daemon.SendAsync("225-9\r\n225 OK MESSAGE QUEUED");
        Assert.Equal("CANCEL self", await daemon.ReadAsync());
        await daemon.SendAsync("210 OK CANCELED");
        await daemon.SendAsync("703-9\r\n703-7\r\n703 CANCELED");
        await speak.WaitAsync(TimeSpan.FromSeconds(5), Test);
    }

    [Fact]
    public async Task A_refused_microphone_keeps_the_stop_to_its_chord_and_button()
    {
        var ear = new FakeEar("en") { Refuse = true };
        var listener = new Listener(() => ear, new Speaker(() => null));
        Assert.Null(await listener.PressAsync(["yes"], "en", Test));
        Assert.True(listener.Refused);
        listener.WatchStop(true, "en", () => { });
        Assert.False(listener.Watching);
    }

    [Fact]
    public async Task A_recogniser_too_heavy_to_leave_running_never_watches_for_the_stop()
    {
        var ear = new FakeEar("en") { Hears = ["no"], WatchesStop = false };
        var listener = new Listener(() => ear, new Speaker(() => null));
        Assert.Equal("no", await listener.PressAsync(["yes", "no"], "en", Test)); // a press works
        listener.WatchStop(true, "en", () => { });
        Assert.False(listener.Watching);
        Assert.Single(ear.Windows); // only the press listened
    }

    [Fact]
    public async Task A_missing_language_is_offered_only_where_the_system_can_download_it()
    {
        var ear = new FakeEar("en") { Downloadable = ["en-US", "es-ES", "pt-BR"] };
        var listener = new Listener(() => ear, new Speaker(() => null));
        Assert.False(listener.CanDownload("en")); // heard already: nothing to offer
        Assert.False(listener.CanDownload("pt-PT")); // only another region on offer
        Assert.True(listener.CanDownload("es"));
        Assert.NotNull(listener.Unavailable("es"));

        Assert.Equal(SpeechDownload.Done, await listener.DownloadAsync("es", Test));
        Assert.Equal(["es"], ear.Asked);
        Assert.Null(listener.Unavailable("es")); // heard now
        Assert.False(listener.CanDownload("es"));

        ear.Download = SpeechDownload.Failed;
        Assert.Equal(SpeechDownload.Failed, await listener.DownloadAsync("pt-PT", Test));
        Assert.NotNull(listener.Unavailable("pt-PT"));

        var none = new Listener(() => null, new Speaker(() => null));
        Assert.False(none.CanDownload("es"));
        Assert.Equal(SpeechDownload.Failed, await none.DownloadAsync("es", Test));
    }

    /// <summary>A stand-in microphone: answers each listen with the next word it is given, then nothing until cancelled.</summary>
    internal sealed class FakeEar(string language) : ISpeechIn
    {
        readonly Queue<string> _hears = new();
        readonly List<string> _installed = [language];

        /// <summary>The languages the system could download for it.</summary>
        public string[] Downloadable { get; init; } = [];

        /// <summary>What a download comes to; Done installs the language.</summary>
        public SpeechDownload Download { get; set; } = SpeechDownload.Done;

        /// <summary>The languages a download was asked for, in order.</summary>
        public List<string> Asked { get; } = [];

        /// <summary>The model Peguwire itself downloads for it, if any.</summary>
        public ISpeechModel? Model { get; init; }

        /// <summary>False: too heavy to run for as long as a turn does.</summary>
        public bool WatchesStop { get; init; } = true;

        public bool CanWatchStop(string l) => WatchesStop;

        public bool CanDownload(string l) => VoiceMatch.Pick(Downloadable, l) is not null;

        /// <summary>Set: a download stays in progress until it completes.</summary>
        public TaskCompletionSource? Downloading { get; set; }

        public async Task<SpeechDownload> DownloadAsync(string l, CancellationToken cancel)
        {
            Asked.Add(l);
            if (Downloading is { } holding)
                await holding.Task;
            if (Download == SpeechDownload.Done)
                _installed.Add(l);
            return Download;
        }

        public List<TimeSpan> Windows { get; } = [];
        public bool Refuse { get; init; }
        public TaskCompletionSource Drained { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IEnumerable<string> Hears { set { lock (_hears) foreach (var w in value) _hears.Enqueue(w); } }
        public void Reset(IEnumerable<string> words) { Drained = new(TaskCreationOptions.RunContinuationsAsynchronously); Hears = words; }
        public string Engine => "fake";
        public bool Refused { get; private set; }
        public bool CanListen(string l) => VoiceMatch.Pick(_installed, l) is not null;

        /// <summary>What has been said so far in a listen nothing ended yet: given when the person lets go.</summary>
        public string? SaidSoFar { get; set; }

        public async Task<string?> ListenAsync(IReadOnlyList<string> choices, string l, TimeSpan window, CancellationToken cancel, CancellationToken finish = default)
        {
            Windows.Add(window);
            Refused = Refuse;
            if (Refuse)
                return null;
            lock (_hears)
                if (_hears.TryDequeue(out var word))
                    return choices.Contains(word) ? word : null;
            Drained.TrySetResult();
            using var both = CancellationTokenSource.CreateLinkedTokenSource(cancel, finish);
            try
            {
                await Task.Delay(Timeout.Infinite, both.Token);
            }
            catch (OperationCanceledException)
            {
            }
            return !cancel.IsCancellationRequested && finish.IsCancellationRequested && SaidSoFar is { } said && choices.Contains(said) ? said : null;
        }
    }

    sealed class FakeVoice(string language) : ISpeechOut
    {
        public List<string> Said { get; } = [];
        public bool Hold { get; set; }
        public bool Cancelled { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Engine => "fake";
        public string HowToAddVoice => "Add a fake voice.";
        public ManualResetEventSlim? HoldLook { get; init; }
        public TaskCompletionSource Looking { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasVoice(string l)
        {
            Looking.TrySetResult();
            HoldLook?.Wait(TimeSpan.FromSeconds(5));
            return VoiceMatch.Pick([language], l) is not null;
        }

        public async Task SpeakAsync(string text, string l, CancellationToken cancel)
        {
            lock (Said)
                Said.Add(text);
            Started.TrySetResult();
            if (!Hold)
                return;
            try
            {
                await Task.Delay(Timeout.Infinite, cancel);
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
            }
        }

        public void Stop() { }
    }

    /// <summary>A stand-in speech-dispatcher on loopback TCP: reads the client's lines, sends the replies a test gives.</summary>
    sealed class FakeDaemon : IAsyncDisposable
    {
        readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        TcpClient? _accepted;
        StreamReader? _reader;
        Stream? _stream;

        public static Task<FakeDaemon> StartAsync()
        {
            var d = new FakeDaemon();
            d._listener.Start();
            return Task.FromResult(d);
        }

        public async Task<Stream> ConnectAsync()
        {
            var client = new TcpClient();
            var accept = _listener.AcceptTcpClientAsync(Test).AsTask();
            await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)_listener.LocalEndpoint).Port, Test);
            _accepted = await accept;
            _stream = _accepted.GetStream();
            _reader = new StreamReader(_stream, Encoding.UTF8);
            return client.GetStream();
        }

        public async Task<string?> ReadAsync() => await _reader!.ReadLineAsync(Test).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Test);

        public async Task SendAsync(string reply)
        {
            await _stream!.WriteAsync(Encoding.UTF8.GetBytes(reply + "\r\n"), Test);
            await _stream.FlushAsync(Test);
        }

        public ValueTask DisposeAsync()
        {
            _accepted?.Dispose();
            _listener.Stop();
            _listener.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
