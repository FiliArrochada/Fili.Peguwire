using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Speech;
using Android.Speech.Tts;
using Fili.Peguwire.Common;
using Fili.Peguwire.Voice;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

#if PEGUWIRE_COMPANION
// The microphone, only in a build with the companion (design 29 phase 6): a release never declares it.
[assembly: global::Android.App.UsesPermission(global::Android.Manifest.Permission.RecordAudio)]
#endif

namespace Fili.Peguwire.Android;

/// <summary>
/// The app's voice on Android (design 29 phase 6; 07 § Per language and head): the phone's own text-to-speech, with
/// a voice that is installed on the phone and needs no network, in the app's language or none (never another
/// language's voice, never a network voice). Logs lengths, durations and kinds, never the text.
/// </summary>
public sealed class AndroidSpeechOut : Java.Lang.Object, ISpeechOut, TextToSpeech.IOnInitListener
{
    static readonly TimeSpan InitFor = TimeSpan.FromSeconds(5);
    readonly ILogger _logger;
    readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly Lock _gate = new();
    readonly Dictionary<string, TaskCompletionSource> _speaking = new(StringComparer.Ordinal);
    readonly TextToSpeech _tts;

    public AndroidSpeechOut(Context context, ILogger<AndroidSpeechOut> logger)
    {
        _logger = logger;
        _tts = new TextToSpeech(context, this);
        _tts.SetOnUtteranceProgressListener(new Progress(this));
    }

    public string Engine => "Android";

    public string HowToAddVoice => Tr.Speech_AddVoiceAndroid;

    public void OnInit([GeneratedEnum] OperationResult status)
    {
        if (status != OperationResult.Success)
            _logger.LogWarning("Speech: Android's text-to-speech did not start ({Status})", status);
        _ready.TrySetResult(status == OperationResult.Success);
    }

    public bool HasVoice(string language) => VoiceFor(language) is not null;

    /// <summary>An installed voice that needs no network, for the language; null when none. Waits for the engine to start (never on the UI thread: the speaker's own).</summary>
    global::Android.Speech.Tts.Voice? VoiceFor(string language)
    {
        if (!_ready.Task.Wait(InitFor) || !_ready.Task.Result)
            return null;
        var local = (_tts.Voices ?? []).Where(v => !v.IsNetworkConnectionRequired
            && !(v.Features?.Contains(TextToSpeech.Engine.KeyFeatureNotInstalled) ?? false)).ToList();
        var tag = VoiceMatch.Pick(local.Select(v => v.Locale?.ToLanguageTag() ?? ""), language);
        return tag is null ? null : local.First(v => string.Equals(v.Locale?.ToLanguageTag(), tag, StringComparison.OrdinalIgnoreCase));
    }

    public async Task SpeakAsync(string text, string language, CancellationToken cancel)
    {
        if (VoiceFor(language) is not { } voice)
            return;
        var id = Guid.NewGuid().ToString("N");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
            _speaking[id] = done;
        try
        {
            _tts.SetVoice(voice);
            if (_tts.Speak(text, QueueMode.Flush, null, id) != OperationResult.Success)
            {
                _logger.LogWarning("Speech: Android refused a line");
                return;
            }
            // Queued first, then the stop registered: a stop already made cancels the queued line at once.
            await using (cancel.Register(() => _tts.Stop()))
            {
                try
                {
                    await done.Task.WaitAsync(TimeSpan.FromSeconds(30 + text.Length / 5)).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("Speech: Android never ended a line of {Length} characters", text.Length);
                    _tts.Stop();
                }
            }
        }
        finally
        {
            lock (_gate)
                _speaking.Remove(id);
        }
    }

    public void Stop() => _tts.Stop();

    void Ended(string? id)
    {
        if (id is null)
            return;
        lock (_gate)
            if (_speaking.TryGetValue(id, out var done))
                done.TrySetResult();
    }

    sealed class Progress(AndroidSpeechOut owner) : UtteranceProgressListener
    {
        public override void OnStart(string? utteranceId)
        {
        }

        public override void OnDone(string? utteranceId) => owner.Ended(utteranceId);

        [Obsolete("Android's own; the newer overload is also handled.")]
        public override void OnError(string? utteranceId) => owner.Ended(utteranceId);

        public override void OnError(string? utteranceId, [GeneratedEnum] TextToSpeechError errorCode) => owner.Ended(utteranceId);

        public override void OnStop(string? utteranceId, bool interrupted) => owner.Ended(utteranceId);
    }
}

/// <summary>
/// The microphone on Android (design 29 phase 6): only the phone's on-device recogniser (Android 12 and later), never
/// a network one, and only for a language Android 13+ says is installed on the device (Android 12 cannot say, so it
/// is tried, and a language it lacks is heard as nothing). It takes no list of words, so its free results are turned
/// into a choice by <see cref="ChoiceMatch"/>. The microphone is asked for at the first press. Audio goes from the
/// microphone to the recogniser and nowhere else; nothing is kept.
/// </summary>
public sealed class AndroidSpeechIn(Context context, ILogger<AndroidSpeechIn> logger) : ISpeechIn
{
    /// <summary>Below this a result is not taken (the Windows floor; unmeasured on a phone, D26).</summary>
    const float Confident = 0.5f;

    /// <summary>A language found missing is asked about again at most this often: one downloaded meanwhile shows at a later press.</summary>
    static readonly TimeSpan RecheckEvery = TimeSpan.FromSeconds(10);

    readonly Handler _main = new(Looper.MainLooper!);
    readonly Lock _gate = new();
    IReadOnlyList<string> _installed = [];
    IReadOnlyList<string> _downloadable = [];
    string[] _languages = [];
    DateTimeOffset _askedAt;
    bool _checked;

    public string Engine => "Android";

    public bool Refused { get; private set; }

    internal ILogger Log => logger;

    /// <summary>Asks Android 13+ which languages its on-device recogniser has installed and can download, at start (the answer comes later, on the main thread).</summary>
    public void Prepare(IEnumerable<string> languages)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33) || !SpeechRecognizer.IsOnDeviceRecognitionAvailable(context))
            return;
        lock (_gate)
            _languages = languages.ToArray();
        Ask(done: null);
    }

    /// <summary>Asks Android again which languages it has, on the main thread; <paramref name="done"/> when it answered (or failed).</summary>
    void Ask(TaskCompletionSource? done)
    {
        string[] list;
        lock (_gate)
        {
            list = _languages;
            _askedAt = DateTimeOffset.UtcNow;
        }
        if (list.Length == 0)
        {
            done?.TrySetResult();
            return;
        }
        _main.Post(() =>
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
                CheckSupport(list, done);
            else
                done?.TrySetResult();
        });
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    void CheckSupport(string[] languages, TaskCompletionSource? done)
    {
        try
        {
            var recognizer = SpeechRecognizer.CreateOnDeviceSpeechRecognizer(context);
            recognizer.CheckRecognitionSupport(Intent(languages[0]), context.MainExecutor!, new Support(this, recognizer, languages, done));
        }
        catch (Exception e)
        {
            logger.LogWarning("Voice: Android could not say which languages it hears ({Kind})", e.GetType().Name);
            done?.TrySetResult();
        }
    }

    public bool CanListen(string language)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(31) || !SpeechRecognizer.IsOnDeviceRecognitionAvailable(context))
            return false;
        // Matched as voices are (the app asks in es-ES; Android may list es-ES, es-US or es): never another region.
        bool missing;
        lock (_gate)
        {
            if (!_checked || VoiceMatch.Pick(_installed, language) is not null)
                return true;
            missing = DateTimeOffset.UtcNow - _askedAt >= RecheckEvery;
        }
        // Not there: asked again, so one downloaded since (by Peguwire's offer or another app) shows at a later press.
        if (missing)
            Ask(done: null);
        return false;
    }

    public bool CanDownload(string language)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return false;
        lock (_gate)
            return _checked && VoiceMatch.Pick(_installed, language) is null && VoiceMatch.Pick(_downloadable, language) is not null;
    }

    public async Task<SpeechDownload> DownloadAsync(string language, CancellationToken cancel)
    {
        string? tag;
        lock (_gate)
            tag = VoiceMatch.Pick(_downloadable, language);
        if (tag is null || !OperatingSystem.IsAndroidVersionAtLeast(33))
            return SpeechDownload.Failed;
        var outcome = new TaskCompletionSource<SpeechDownload>(TaskCreationOptions.RunContinuationsAsynchronously);
        _main.Post(() =>
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(33))
                return; // checked above; repeated for the analyser, which cannot see into the lambda
            try
            {
                var recognizer = SpeechRecognizer.CreateOnDeviceSpeechRecognizer(context);
                if (OperatingSystem.IsAndroidVersionAtLeast(34))
                    recognizer.TriggerModelDownload(Intent(tag), context.MainExecutor!, new Downloading(recognizer, outcome));
                else if (OperatingSystem.IsAndroidVersionAtLeast(33))
                {
                    // Android 13 takes the request and says nothing more: asked again at the next press.
                    recognizer.TriggerModelDownload(Intent(tag));
                    recognizer.Destroy();
                    outcome.TrySetResult(SpeechDownload.Scheduled);
                }
            }
            catch (Exception e)
            {
                logger.LogWarning("Voice: Android did not take the download ({Kind})", e.GetType().Name);
                outcome.TrySetResult(SpeechDownload.Failed);
            }
        });
        SpeechDownload result;
        try
        {
            result = await outcome.Task.WaitAsync(cancel).ConfigureAwait(false);
        }
        catch (System.OperationCanceledException)
        {
            return SpeechDownload.Scheduled; // still Android's to finish: asked again at the next press
        }
        if (result == SpeechDownload.Done)
        {
            // Installed: Android is asked again, so the press that follows listens.
            var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Ask(asked);
            await asked.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
        logger.LogInformation("Voice: Android's download of a recogniser language: {Outcome}", result);
        return result;
    }

    public async Task<string?> ListenAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish = default)
    {
        if (choices.Count == 0 || !CanListen(language) || !OperatingSystem.IsAndroidVersionAtLeast(31))
            return null;
        bool allowed;
        try
        {
            allowed = context.CheckSelfPermission(global::Android.Manifest.Permission.RecordAudio) == Permission.Granted
                || await MainActivity.AskAsync(global::Android.Manifest.Permission.RecordAudio, cancel).ConfigureAwait(false);
        }
        catch (System.OperationCanceledException)
        {
            return null; // cancelled while Android asked: ListenAsync never throws
        }
        if (!allowed)
        {
            Refused = true;
            logger.LogInformation("Voice: the microphone was refused");
            return null;
        }
        Refused = false;
        // Android's recogniser gives up after about 5 s without speech, well inside a press's window: it is
        // started again until the window is spent, so a person who starts speaking late is still heard.
        // Let go (hold to talk): the recogniser is told to stop, which ends its listen with what it heard so far,
        // and it is not started again. Both run on the main thread, so a stop that comes before the start still
        // finds it.
        var ends = DateTime.UtcNow + window;
        var finished = false;
        SpeechRecognizer? recognizer = null;
        using var letGo = finish.Register(() => _main.Post(() =>
        {
            finished = true;
            recognizer?.StopListening();
        }));
        while (true)
        {
            var heard = new TaskCompletionSource<Heard>(TaskCreationOptions.RunContinuationsAsynchronously);
            _main.Post(() =>
            {
                recognizer = null;
                if (finished)
                    heard.TrySetResult(new Heard(null, false));
                else if (OperatingSystem.IsAndroidVersionAtLeast(31))
                    recognizer = Start(heard, choices, language);
            });
            Heard got;
            try
            {
                var left = ends - DateTime.UtcNow;
                if (left <= TimeSpan.Zero)
                    return null;
                got = await heard.Task.WaitAsync(left, cancel).ConfigureAwait(false);
            }
            catch (Exception e) when (e is TimeoutException or System.OperationCanceledException)
            {
                return null;
            }
            finally
            {
                _main.Post(() =>
                {
                    recognizer?.Cancel();
                    recognizer?.Destroy();
                    recognizer = null;
                });
            }
            if (!got.NoSpeech || finish.IsCancellationRequested || ends - DateTime.UtcNow < RestartAtLeast)
                return got.Choice;
        }
    }

    /// <summary>What is left of a press's window for the recogniser to be started again: less, and the press ends.</summary>
    static readonly TimeSpan RestartAtLeast = TimeSpan.FromSeconds(2);

    /// <summary>One listen's end: the choice heard, if any, and whether it ended for want of any speech.</summary>
    readonly record struct Heard(string? Choice, bool NoSpeech);

    /// <summary>On the main thread: the on-device recogniser, listening; null when it could not start (said as nothing heard).</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("android31.0")]
    SpeechRecognizer? Start(TaskCompletionSource<Heard> heard, IReadOnlyList<string> choices, string language)
    {
        try
        {
            var recognizer = SpeechRecognizer.CreateOnDeviceSpeechRecognizer(context);
            recognizer.SetRecognitionListener(new Listening(this, heard, choices));
            // The installed pack's own tag ("en-US"), not the app's bare language ("en"): some recognisers refuse a
            // bare language as LanguageNotSupported even with its pack installed (seen on Android 17).
            string? tag;
            lock (_gate)
                tag = VoiceMatch.Pick(_installed, language);
            recognizer.StartListening(Intent(tag ?? language));
            return recognizer;
        }
        catch (Exception e)
        {
            logger.LogWarning("Voice: Android's recogniser failed ({Kind})", e.GetType().Name);
            heard.TrySetResult(new Heard(null, false));
            return null;
        }
    }

    static Intent Intent(string language)
    {
        var intent = new Intent(RecognizerIntent.ActionRecognizeSpeech);
        intent.PutExtra(RecognizerIntent.ExtraLanguageModel, RecognizerIntent.LanguageModelFreeForm);
        intent.PutExtra(RecognizerIntent.ExtraLanguage, language);
        intent.PutExtra(RecognizerIntent.ExtraPreferOffline, true);
        intent.PutExtra(RecognizerIntent.ExtraMaxResults, 5);
        return intent;
    }

    sealed class Listening(AndroidSpeechIn owner, TaskCompletionSource<Heard> heard, IReadOnlyList<string> choices) : Java.Lang.Object, IRecognitionListener
    {
        bool _spoke;
        float _loudest = float.NegativeInfinity;

        public void OnResults(Bundle? results)
        {
            var texts = results?.GetStringArrayList(SpeechRecognizer.ResultsRecognition)?.ToList() ?? [];
            var scores = results?.GetFloatArray(SpeechRecognizer.ConfidenceScores);
            var choice = ChoiceMatch.Pick(texts, scores, choices, Confident);
            // Why none was a choice, as a kind (never the words): tells a strict floor from a mumble.
            owner.Log.LogInformation("Voice: Android gave {Results} results, {Outcome}", texts.Count,
                choice is null ? "none a choice: " + ChoiceMatch.Why(texts, scores, choices, Confident) : "a choice");
            heard.TrySetResult(new Heard(choice, texts.Count == 0 && !_spoke));
        }

        public void OnError([GeneratedEnum] SpeechRecognizerError error)
        {
            if (error == SpeechRecognizerError.InsufficientPermissions)
                owner.Refused = true;
            // The loudest level says whether the microphone picked up any sound at all (a level, never what).
            owner.Log.LogInformation("Voice: Android heard nothing ({Error}; speech began: {Spoke}; loudest {Loudest:0.#} dB)", error, _spoke, _loudest);
            heard.TrySetResult(new Heard(null, !_spoke && error is SpeechRecognizerError.SpeechTimeout or SpeechRecognizerError.NoMatch));
        }

        public void OnBeginningOfSpeech() => _spoke = true;
        public void OnBufferReceived(byte[]? buffer) { }
        public void OnEndOfSpeech() { }
        public void OnEvent(int eventType, Bundle? @params) { }
        public void OnPartialResults(Bundle? partialResults) { }
        public void OnReadyForSpeech(Bundle? @params) { }
        public void OnRmsChanged(float rmsdB) => _loudest = Math.Max(_loudest, rmsdB);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    sealed class Support(AndroidSpeechIn owner, SpeechRecognizer recognizer, string[] languages, TaskCompletionSource? done)
        : Java.Lang.Object, IRecognitionSupportCallback
    {
        public void OnSupportResult(RecognitionSupport support)
        {
            IReadOnlyList<string> installed = (support.InstalledOnDeviceLanguages ?? []).ToList();
            IReadOnlyList<string> downloadable = (support.SupportedOnDeviceLanguages ?? []).ToList();
            lock (owner._gate)
                (owner._installed, owner._downloadable, owner._checked) = (installed, downloadable, true);
            owner.Log.LogInformation("Voice: Android hears {Count} of the app's languages on the device, and can download {More} more",
                languages.Count(l => VoiceMatch.Pick(installed, l) is not null),
                languages.Count(l => VoiceMatch.Pick(installed, l) is null && VoiceMatch.Pick(downloadable, l) is not null));
            recognizer.Destroy();
            done?.TrySetResult();
        }

        public void OnError(int error)
        {
            owner.Log.LogWarning("Voice: Android could not say which languages it hears ({Error})", error);
            recognizer.Destroy();
            done?.TrySetResult();
        }
    }

    /// <summary>Android 14+'s word on a download it was asked for: installed, scheduled for later, or failed.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("android34.0")]
    sealed class Downloading(SpeechRecognizer recognizer, TaskCompletionSource<SpeechDownload> outcome) : Java.Lang.Object, IModelDownloadListener
    {
        public void OnProgress(int completedPercent)
        {
        }

        public void OnScheduled() => End(SpeechDownload.Scheduled);

        public void OnSuccess() => End(SpeechDownload.Done);

        public void OnError([GeneratedEnum] SpeechRecognizerError error) => End(SpeechDownload.Failed);

        void End(SpeechDownload result)
        {
            outcome.TrySetResult(result);
            recognizer.Destroy();
        }
    }
}
