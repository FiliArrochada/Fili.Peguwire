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
            await using (cancel.Register(() => Cancel(synth)))
            {
                synth.SpeakAsync(text);
                await done.Task.ConfigureAwait(false);
            }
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
/// The app's voice on Linux (design 29 phase 5): speech-dispatcher, spoken to on its own socket in its own
/// protocol (<see cref="SsipSession"/>), so the text is never a command-line argument and a stop cancels only
/// Peguwire's lines (<c>spd-say -S</c> would silence a screen reader too). Its voices are espeak-ng's when
/// that is installed; the app installs neither. A daemon not yet running is started the way its own
/// library does (<c>speech-dispatcher --spawn</c>), with no text on its command line.
/// </summary>
public sealed class LinuxSpeechOut(ILogger<LinuxSpeechOut> logger) : ISpeechOut
{
    static readonly TimeSpan ListFor = TimeSpan.FromMinutes(1);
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
        lock (_gate)
            languages = DateTimeOffset.UtcNow - _listed < ListFor ? _languages : [];
        if (languages.Count == 0)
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
            await using var session = await ConnectAsync(CancellationToken.None).ConfigureAwait(false);
            if (session is null)
                return;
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
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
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
        if (!File.Exists(path) && !await SpawnAsync(path, cancel).ConfigureAwait(false))
            return null;
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), cancel).ConfigureAwait(false);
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
        var start = new ProcessStartInfo(daemon) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "--spawn", "--communication-method", "unix_socket", "--socket-path", path })
            start.ArgumentList.Add(a);
        using (var p = Process.Start(start))
            if (p is not null)
                await p.WaitForExitAsync(cancel).ConfigureAwait(false);
        for (var i = 0; i < 50 && !File.Exists(path); i++)
            await Task.Delay(100, cancel).ConfigureAwait(false);
        logger.LogInformation("Speech: started speech-dispatcher; socket {Present}", File.Exists(path) ? "present" : "missing");
        return File.Exists(path);
    }
}
