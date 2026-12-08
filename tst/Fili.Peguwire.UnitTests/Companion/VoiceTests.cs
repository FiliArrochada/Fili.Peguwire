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
        await speaker.Idle.WaitAsync(Test);
        Assert.Equal(["terminal 3 needs you."], voice.Said);
        speak = false;
        desk.FromWindow([row], inFront: false);
        Assert.Null(desk.FromWindow([row with { State = TerminalDisplayState.NeedsYou }], inFront: false));
        await speaker.Idle.WaitAsync(Test);
        Assert.Single(voice.Said);
    }

    [Fact]
    public async Task Lines_are_said_in_order_and_the_stop_silences_the_line_and_drops_the_rest()
    {
        var voice = new FakeVoice("en") { Hold = true };
        var speaker = new Speaker(() => voice);
        speaker.Say(["one", "two", "three"], "en");
        await voice.Started.Task.WaitAsync(Test);
        Assert.Equal("one", speaker.Speaking);
        speaker.Stop();
        await speaker.Idle.WaitAsync(Test);
        Assert.Equal(["one"], voice.Said);
        Assert.True(voice.Cancelled);
        Assert.Null(speaker.Speaking);
        voice.Hold = false;
        speaker.Say(["four"], "en");
        await speaker.Idle.WaitAsync(Test);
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
        await speaker.Idle.WaitAsync(Test);
        speaker.Say(["dois"], "pt-PT");
        await speaker.Idle.WaitAsync(Test);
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
        await speak.WaitAsync(Test);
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
        await speak.WaitAsync(Test);
    }

    [Fact]
    public async Task Ssip_lists_each_voice_language_once()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        await using var session = new SsipSession(await daemon.ConnectAsync());
        var list = session.LanguagesAsync(Test);
        Assert.Equal("LIST SYNTHESIS_VOICES", await daemon.ReadAsync());
        await daemon.SendAsync("249-English (America)\ten-US\tnone\r\n249-English (America)+Adam\ten-US\tAdam\r\n249-Portuguese\tpt\tnone\r\n249 OK VOICE LIST SENT");
        Assert.Equal(["en-US", "pt"], await list.WaitAsync(Test));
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

    sealed class FakeVoice(string language) : ISpeechOut
    {
        public List<string> Said { get; } = [];
        public bool Hold { get; set; }
        public bool Cancelled { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Engine => "fake";
        public string HowToAddVoice => "Add a fake voice.";
        public bool HasVoice(string l) => VoiceMatch.Pick([language], l) is not null;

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
