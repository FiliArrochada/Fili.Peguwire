using System.Net;
using System.Security.Cryptography;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Brain.Local;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Voice;
using Fili.Peguwire.Voice.Whisper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Voice input where the system has no recogniser (D75): which engine is used, when a phrase ends, what counts as a choice.</summary>
public sealed class WhisperSpeechInTests : IDisposable
{
    static readonly string[] Choices = ["Quem precisa de mim?", "O que terminou?", "Há conselhos?", "Utilização e reposições", "sim", "não", "parar"];
    static readonly TimeSpan Window = TimeSpan.FromSeconds(5);
    static CancellationToken Test => TestContext.Current.CancellationToken;

    readonly TempFolder _temp = new("peguwire-voice-");

    /// <summary>The models' folder, not made yet: a test makes it, or a download does.</summary>
    string _folder => Path.Combine(_temp.Path, "voice");
    static readonly byte[] Bytes = [1, 2, 3, 4];

    static readonly LocalModel Tiny = new(new LocalModelInfo("Tiny ear", 4, "MIT", "its maker"), new Uri("https://models.invalid/ear.bin"),
        Convert.ToHexStringLower(SHA256.HashData(Bytes)), "ear.bin");

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("Utilização em reposições.", "Utilização e reposições")] // one letter more, as Whisper wrote it
    [InlineData("O que terminu?", "O que terminou?")] // one dropped
    [InlineData("o que terminau", "O que terminou?")] // one changed
    [InlineData("Quem precisa de mim?", "Quem precisa de mim?")]
    [InlineData("Não.", "não")]
    [InlineData("O que termina?", null)] // two letters
    [InlineData("Quem precisa de ajuda?", null)]
    [InlineData("Aconselho!", null)]
    [InlineData("Há conselho?", null)] // two words: exact or nothing
    [InlineData("sem", null)] // one letter from "sim", and another word
    [InlineData("pagar", null)]
    [InlineData("Não parar.", null)]
    [InlineData("", null)]
    public void Only_a_long_phrase_may_be_one_letter_off(string heard, string? choice) => Assert.Equal(choice, ChoiceMatch.PickNear(heard, Choices));

    [Fact]
    public void One_letter_from_two_choices_is_neither() =>
        Assert.Null(ChoiceMatch.PickNear("what is nat", ["what is nap", "what is nab"]));

    [Fact]
    public void A_phrase_ends_after_quiet_not_at_a_breath_and_a_click_is_no_phrase()
    {
        var capture = new PhraseCapture();
        Assert.False(capture.Add(Quiet(0.5)));
        Assert.Null(capture.Phrase());
        Assert.False(capture.Add(Speech(0.04))); // a key
        Assert.False(capture.Add(Quiet(1.5)));
        Assert.Null(capture.Phrase());

        Assert.False(capture.Add(Speech(0.5)));
        Assert.False(capture.Add(Quiet(0.4))); // a breath
        Assert.False(capture.Add(Speech(1.0)));
        Assert.False(capture.Add(Quiet(0.5)));
        Assert.True(capture.Add(Quiet(0.3)));
        // The speech, its breath and a little around it: never the two seconds before it.
        Assert.InRange(capture.Phrase()!.Length / (double)PhraseCapture.Rate, 2.3, 2.6);
    }

    [Fact]
    public void Speech_is_found_over_a_noisy_room_and_the_room_alone_is_none()
    {
        var capture = new PhraseCapture();
        Assert.False(capture.Add(Tone(3, 0.02f)));
        Assert.Null(capture.Phrase());
        Assert.False(capture.Add(Tone(0.5, 0.3f)));
        Assert.True(capture.Add(Tone(0.8, 0.02f)));
        Assert.NotNull(capture.Phrase());
    }

    [Fact]
    public async Task The_systems_recogniser_is_used_where_it_knows_the_language_and_Whisper_only_once_downloaded()
    {
        var system = new VoiceTests.FakeEar("en") { Hears = ["yes"] };
        var engine = new FakeEngine("Não.");
        var ear = Ear(engine, new FakeMicrophone(Said), system);
        Assert.True(ear.CanListen("en"));
        Assert.False(ear.CanDownload("en"));
        Assert.True(ear.CanWatchStop("en"));
        Assert.Equal("yes", await ear.ListenAsync(["yes"], "en", Window, Test));
        Assert.Empty(engine.Opened);

        Assert.False(ear.CanListen("pt-PT"));
        Assert.True(ear.CanDownload("pt-PT"));
        Assert.False(ear.CanDownload("de")); // not a language the app has
        Assert.Null(await ear.ListenAsync(Choices, "pt-PT", Window, Test));
        Assert.Empty(engine.Opened);

        Assert.Equal(LocalDownload.Done, await ear.Model!.DownloadAsync(new Progress<double>(), Test));
        Assert.True(ear.CanListen("pt-PT"));
        Assert.False(ear.CanDownload("pt-PT"));
        Assert.False(ear.CanWatchStop("pt-PT")); // too heavy to leave running
        Assert.Equal("não", await ear.ListenAsync(Choices, "pt-PT", Window, Test));
        Assert.Equal(("pt-PT", Path.Combine(_folder, "ear.bin")), Assert.Single(engine.Opened));
        Assert.Equal(1, engine.Freed); // nothing stays in memory between presses

        ear.Model.Remove();
        Assert.False(ear.CanListen("pt-PT"));
        Assert.True(ear.CanDownload("pt-PT"));
    }

    [Fact]
    public async Task A_processor_that_cannot_run_it_is_offered_nothing()
    {
        var ear = new WhisperSpeechIn(null, new FakeMicrophone(Said), new FakeEngine("sim"), _folder, supported: false, NullLogger.Instance, Tiny, new Served());
        Assert.False(ear.CanDownload("pt-PT"));
        Assert.Null(ear.Model);
        Directory.CreateDirectory(_folder);
        await File.WriteAllBytesAsync(Path.Combine(_folder, "ear.bin"), Bytes, Test);
        Assert.False(ear.CanListen("pt-PT"));
    }

    [Fact]
    public async Task Silence_never_reaches_the_engine_and_letting_go_takes_what_was_said()
    {
        var engine = new FakeEngine("sim");
        var silent = await Ready(engine, new FakeMicrophone(() => Quiet(0.1)));
        Assert.Null(await silent.ListenAsync(Choices, "pt-PT", TimeSpan.FromMilliseconds(200), Test));
        Assert.Equal(0, engine.Heard);

        // Speech with no quiet after it: only letting go ends it.
        var microphone = new FakeMicrophone(() => Speech(0.1));
        var held = await Ready(engine, microphone);
        using var letGo = new CancellationTokenSource();
        var listening = held.ListenAsync(Choices, "pt-PT", TimeSpan.FromMinutes(1), Test, letGo.Token);
        await Task.Delay(300, Test);
        Assert.False(listening.IsCompleted);
        await letGo.CancelAsync();
        Assert.Equal("sim", await listening.WaitAsync(Window, Test));
        Assert.Equal(0, microphone.Running); // let go of as well
        Assert.Equal(engine.Opened.Count, engine.Freed);
    }

    [Fact]
    public async Task No_microphone_is_refused_a_broken_engine_is_nothing_heard_and_no_word_is_logged()
    {
        var log = new Lines();
        var none = await Ready(new FakeEngine("sim"), new FakeMicrophone(null), log);
        Assert.Null(await none.ListenAsync(Choices, "pt-PT", Window, Test));
        Assert.True(none.Refused);

        var broken = await Ready(new FakeEngine(null), new FakeMicrophone(Said), log);
        Assert.Null(await broken.ListenAsync(Choices, "pt-PT", Window, Test));
        Assert.False(broken.Refused);

        var heard = await Ready(new FakeEngine("Utilização em reposições"), new FakeMicrophone(Said), log);
        Assert.Equal("Utilização e reposições", await heard.ListenAsync(Choices, "pt-PT", Window, Test));
        Assert.Contains(log.All, l => l.Contains("a choice", StringComparison.Ordinal));
        Assert.DoesNotContain(log.All, l => l.Contains("reposi", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_model_is_pinned_to_one_revision_and_the_phrases_are_told_as_sentences()
    {
        Assert.Matches("/resolve/[0-9a-f]{40}/", VoiceModels.Small.Address.AbsolutePath);
        Assert.Matches("^[0-9a-f]{64}$", VoiceModels.Small.Sha256);
        Assert.Equal("Quem precisa de mim? sim.", WhisperEngine.Prompt(["Quem precisa de mim?", "sim"]));
    }

    WhisperSpeechIn Ear(ISpeechEngine engine, IMicrophone microphone, ISpeechIn? system = null, ILogger? log = null) =>
        new(system, microphone, engine, _folder, supported: true, log ?? NullLogger.Instance, Tiny, new Served());

    async Task<WhisperSpeechIn> Ready(ISpeechEngine engine, IMicrophone microphone, ILogger? log = null)
    {
        var ear = Ear(engine, microphone, null, log);
        Assert.Equal(LocalDownload.Done, await ear.DownloadAsync(new Progress<double>(), Test));
        return ear;
    }

    static float[] Tone(double seconds, float level) =>
        Enumerable.Range(0, (int)(seconds * PhraseCapture.Rate)).Select(i => level * MathF.Sin(i * 0.2f)).ToArray();

    static float[] Speech(double seconds) => Tone(seconds, 0.3f);
    static float[] Quiet(double seconds) => Tone(seconds, 0.0005f);

    /// <summary>Half a second of speech, then quiet.</summary>
    static float[] Said() => Quiet(0.2).Concat(Speech(0.5)).Concat(Quiet(1)).ToArray();

    sealed class Served : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Bytes) });
    }

    /// <summary>Gives the same piece again and again while open; null: no microphone.</summary>
    sealed class FakeMicrophone(Func<float[]>? piece) : IMicrophone
    {
        int _running;
        public int Running => _running;

        public IDisposable Open(Action<float[]> heard)
        {
            if (piece is null)
                throw new InvalidOperationException();
            Interlocked.Increment(ref _running);
            var stop = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                while (!stop.IsCancellationRequested)
                {
                    heard(piece());
                    await Task.Delay(20);
                }
            });
            return new Closing(() => { stop.Cancel(); Interlocked.Decrement(ref _running); });
        }

        sealed class Closing(Action close) : IDisposable
        {
            public void Dispose() => close();
        }
    }

    /// <summary>Hears the same words in anything; null: it fails.</summary>
    sealed class FakeEngine(string? words) : ISpeechEngine, ISpeechSession
    {
        public List<(string Language, string Model)> Opened { get; } = [];
        public int Heard { get; private set; }
        public int Freed { get; private set; }

        public Task<ISpeechSession> OpenAsync(string model, string language, IReadOnlyList<string> choices, CancellationToken cancel)
        {
            Opened.Add((language, model));
            return Task.FromResult<ISpeechSession>(this);
        }

        public Task<string> HearAsync(float[] samples, CancellationToken cancel)
        {
            Heard++;
            return words is null ? throw new DllNotFoundException() : Task.FromResult(words);
        }

        public ValueTask DisposeAsync()
        {
            Freed++;
            return ValueTask.CompletedTask;
        }
    }

    sealed class Lines : ILogger
    {
        public List<string> All { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format)
        {
            lock (All)
                All.Add(format(state, e) + e?.Message);
        }
    }
}
