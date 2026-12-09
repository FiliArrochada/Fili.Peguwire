using System.Diagnostics;
using System.Net.Sockets;
using System.Speech.Synthesis;
using Fili.Peguwire.Common;
using Fili.Peguwire.Voice;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The app's voice on Windows (design 29 phase 5): SAPI through <c>System.Speech</c>, which lists the desktop
/// voices and the ones a person adds as Windows language features (the phase 5 spike: Helia, Pablo, Paul…),
/// all local. The text goes to the engine through its library. One synthesizer per line, disposed after.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class WindowsSpeechOut(ILogger<WindowsSpeechOut> logger) : ISpeechOut
{
    readonly Lock _gate = new();
    SpeechSynthesizer? _current;

    public string Engine => "SAPI";

    public string HowToAddVoice => Tr.Speech_AddVoiceWindows;

    public bool HasVoice(string language) => VoiceFor(language) is not null;

    /// <summary>The name of an enabled voice speaking <paramref name="language"/>, or null.</summary>
    static string? VoiceFor(string language)
    {
        using var synth = new SpeechSynthesizer();
        var voices = synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo).ToList();
        var culture = VoiceMatch.Pick(voices.Select(v => v.Culture.Name), language);
        return culture is null ? null : voices.First(v => string.Equals(v.Culture.Name, culture, StringComparison.OrdinalIgnoreCase)).Name;
    }

    public async Task SpeakAsync(string text, string language, CancellationToken cancel)
    {
        if (VoiceFor(language) is not { } voice)
            return;
        using var synth = new SpeechSynthesizer();
        synth.SelectVoice(voice);
        synth.SetOutputToDefaultAudioDevice();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        synth.SpeakCompleted += (_, e) =>
        {
            if (e.Error is { } error)
                logger.LogWarning("Speech: SAPI ended with {Kind}", error.GetType().Name);
            done.TrySetResult();
        };
        lock (_gate)
            _current = synth;
        try
        {
            // Queued first, then the stop registered: a stop that came while the voice was looked for then
            // cancels the queued line at once, instead of cancelling nothing before it starts.
            synth.SpeakAsync(text);
            await using (cancel.Register(() => Cancel(synth)))
                await done.Task.ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
                if (_current == synth)
                    _current = null;
        }
    }

    public void Stop()
    {
        lock (_gate)
            if (_current is { } synth)
                Cancel(synth);
    }

    static void Cancel(SpeechSynthesizer synth)
    {
        try
        {
            synth.SpeakAsyncCancelAll();
        }
        catch (ObjectDisposedException)
        {
            // Finished and disposed meanwhile: nothing left to stop.
        }
    }
}

/// <summary>
/// The microphone on Windows (design 29 phase 5): SAPI's desktop recogniser with a grammar of the given words,
/// offline, for a language whose recogniser the person installed (the spike: en, es, fr; none for pt-PT).
/// Audio goes from the device to the engine and nowhere else; nothing is kept. WinRT's recogniser is refused
/// to an unpackaged app, so it is not used.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class WindowsSpeechIn(ILogger<WindowsSpeechIn> logger) : ISpeechIn
{
    /// <summary>
    /// Below this a result is taken as not heard. Measured on the Windows test VM (phase 5c): every voice's
    /// words were heard as the right word, en at 0.84–0.99, fr 0.91–0.97, es only 0.59–0.79 (Helena's "parar"
    /// 0.59). Everything a heard word can do is on the safe side (stop, ask BR5, refuse a card; "yes"
    /// approves nothing), so the floor sits below Spanish's lowest.
    /// </summary>
    const float Confident = 0.5f;

    /// <summary>A recorded phrase to hear instead of the microphone: acceptance runs on a machine without one. The app never sets it.</summary>
    public string? WaveInput { get; init; }

    public string Engine => "SAPI";

    public bool Refused { get; private set; }

    public bool CanListen(string language) => RecogniserFor(language) is not null;

    static System.Speech.Recognition.RecognizerInfo? RecogniserFor(string language)
    {
        var all = System.Speech.Recognition.SpeechRecognitionEngine.InstalledRecognizers();
        var culture = VoiceMatch.Pick(all.Select(r => r.Culture.Name), language);
        return culture is null ? null : all.First(r => string.Equals(r.Culture.Name, culture, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<string?> ListenAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish = default)
    {
        try
        {
            return await HearAsync(choices, language, window, cancel, finish).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            // ISpeechIn never throws: an engine or microphone that fails later than SetInput (busy, taken by
            // privacy settings) is nothing heard, and the press says so.
            if (e is not OperationCanceledException)
                logger.LogWarning("Voice: SAPI failed ({Kind})", e.GetType().Name);
            return null;
        }
    }

    async Task<string?> HearAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish)
    {
        if (choices.Count == 0 || RecogniserFor(language) is not { } info)
            return null;
        using var engine = new System.Speech.Recognition.SpeechRecognitionEngine(info);
        engine.LoadGrammar(new System.Speech.Recognition.Grammar(
            new System.Speech.Recognition.GrammarBuilder(new System.Speech.Recognition.Choices([.. choices])) { Culture = info.Culture }));
        try
        {
            if (WaveInput is { } wave)
                engine.SetInputToWaveFile(wave);
            else
                engine.SetInputToDefaultAudioDevice();
            Refused = false;
        }
        catch (InvalidOperationException e)
        {
            // No microphone, or one the system will not give this app.
            Refused = true;
            logger.LogWarning("Voice: SAPI has no microphone ({Kind})", e.GetType().Name);
            return null;
        }
        var heard = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.SpeechRecognized += (_, e) =>
        {
            if (e.Result.Confidence >= Confident)
                heard.TrySetResult(e.Result.Text);
        };
        engine.RecognizeCompleted += (_, _) => heard.TrySetResult(null);
        engine.RecognizeAsync(System.Speech.Recognition.RecognizeMode.Multiple);
        // Let go (hold to talk): SAPI finishes the phrase it is hearing, then completes, never starting another.
        using var letGo = finish.Register(() => engine.RecognizeAsyncStop());
        try
        {
            return await heard.Task.WaitAsync(window, cancel).ConfigureAwait(false);
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException)
        {
            return null;
        }
        finally
        {
            engine.RecognizeAsyncCancel();
        }
    }
}

/// <summary>
/// The app's voice on Linux (design 29 phase 5): speech-dispatcher, spoken to on its own socket in its own
/// protocol (<see cref="SsipSession"/>), so the text is never a command-line argument and a stop cancels only
/// Peguwire's lines (<c>spd-say -S</c> would silence a screen reader too). Its voices are espeak-ng's when
/// that is installed; the app installs neither. A daemon not yet running is started the way its own
/// library does (<c>speech-dispatcher --spawn</c>), with no text on its command line.
/// </summary>
public sealed class LinuxSpeechOut(ILogger<LinuxSpeechOut> logger) : ISpeechOut
{
    static readonly TimeSpan ListFor = TimeSpan.FromMinutes(1);
    static readonly TimeSpan ConnectFor = TimeSpan.FromSeconds(8);
    readonly Lock _gate = new();
    IReadOnlyList<string> _languages = [];
    DateTimeOffset _listed = DateTimeOffset.MinValue;
    CancellationTokenSource? _current;

    public string Engine => "speech-dispatcher";

    public string HowToAddVoice => Tr.Speech_AddVoiceLinux;

    public bool HasVoice(string language) => LanguageFor(language) is not null;

    /// <summary>The voice language speech-dispatcher offers for <paramref name="language"/>, listed at most once a minute.</summary>
    string? LanguageFor(string language)
    {
        IReadOnlyList<string> languages;
        bool fresh;
        lock (_gate)
            (languages, fresh) = (_languages, DateTimeOffset.UtcNow - _listed < ListFor);
        if (!fresh) // an empty list is remembered too: with no daemon, each line does not wait for one again
        {
            languages = Run(async (s, c) => await s.LanguagesAsync(c).ConfigureAwait(false)) ?? [];
            lock (_gate)
                (_languages, _listed) = (languages, DateTimeOffset.UtcNow);
        }
        return VoiceMatch.Pick(languages, language);
    }

    public async Task SpeakAsync(string text, string language, CancellationToken cancel)
    {
        if (LanguageFor(language) is not { } voice)
            return;
        using var mine = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        lock (_gate)
            _current = mine;
        try
        {
            SsipSession? session;
            using (var connecting = CancellationTokenSource.CreateLinkedTokenSource(mine.Token))
            {
                connecting.CancelAfter(ConnectFor); // a daemon that accepts and never answers holds no line for the run
                session = await ConnectAsync(connecting.Token).ConfigureAwait(false);
            }
            if (session is null)
                return;
            await using var _ = session;
            await session.SpeakAsync(text, voice, mine.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
                if (_current == mine)
                    _current = null;
        }
    }

    public void Stop()
    {
        lock (_gate)
            _current?.Cancel();
    }

    T? Run<T>(Func<SsipSession, CancellationToken, Task<T>> work) where T : class
    {
        try
        {
            using var limit = new CancellationTokenSource(ConnectFor);
            return Task.Run(async () =>
            {
                await using var session = await ConnectAsync(limit.Token).ConfigureAwait(false);
                return session is null ? null : await work(session, limit.Token).ConfigureAwait(false);
            }).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is IOException or SocketException or OperationCanceledException)
        {
            logger.LogWarning("Speech: speech-dispatcher did not answer ({Kind})", e.GetType().Name);
            return null;
        }
    }

    /// <summary>A session on speech-dispatcher's socket, starting the daemon if it is installed and not running; null without it.</summary>
    async Task<SsipSession?> ConnectAsync(CancellationToken cancel)
    {
        if (SocketPath() is not { } path)
            return null;
        // A daemon that went idle exits, and may leave its socket behind (seen on the Linux VM): a refused or
        // missing socket starts it, once, as its own library does.
        if (await OpenAsync(path, cancel).ConfigureAwait(false) is not { } socket)
        {
            if (!await SpawnAsync(path, cancel).ConfigureAwait(false))
                return null;
            socket = await OpenAsync(path, cancel).ConfigureAwait(false);
            if (socket is null)
                return null;
        }
        try
        {
            var session = new SsipSession(new NetworkStream(socket, ownsSocket: true));
            await session.HelloAsync(cancel).ConfigureAwait(false);
            return session;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>A connected socket, or null when there is none to connect to or it refused.</summary>
    static async Task<Socket?> OpenAsync(string path, CancellationToken cancel)
    {
        if (!File.Exists(path))
            return null;
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), cancel).ConfigureAwait(false);
            return socket;
        }
        catch (SocketException)
        {
            socket.Dispose();
            return null;
        }
    }

    /// <summary>speech-dispatcher's per-user socket: <c>SPEECHD_ADDRESS</c> naming a Unix socket, else under the runtime folder.</summary>
    static string? SocketPath()
    {
        if (Environment.GetEnvironmentVariable("SPEECHD_ADDRESS") is { Length: > 0 } address)
            return address.StartsWith("unix_socket:", StringComparison.Ordinal) ? address["unix_socket:".Length..] : null;
        return Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime
            ? Path.Combine(runtime, "speech-dispatcher", "speechd.sock")
            : null;
    }

    async Task<bool> SpawnAsync(string path, CancellationToken cancel)
    {
        var daemon = new[] { "/usr/bin/speech-dispatcher", "/usr/local/bin/speech-dispatcher" }.FirstOrDefault(File.Exists);
        if (daemon is null)
            return false;
        var start = new ProcessStartInfo(daemon)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Common.ChildFolder.Path,
        };
        foreach (var a in new[] { "--spawn", "--communication-method", "unix_socket", "--socket-path", path })
            start.ArgumentList.Add(a);
        using (var p = Process.Start(start))
            if (p is not null)
                await p.WaitForExitAsync(cancel).ConfigureAwait(false);
        for (var i = 0; i < 50; i++)
        {
            if (await OpenAsync(path, cancel).ConfigureAwait(false) is { } answering)
            {
                answering.Dispose();
                logger.LogInformation("Speech: started speech-dispatcher");
                return true;
            }
            await Task.Delay(100, cancel).ConfigureAwait(false);
        }
        logger.LogWarning("Speech: speech-dispatcher did not start");
        return false;
    }
}
