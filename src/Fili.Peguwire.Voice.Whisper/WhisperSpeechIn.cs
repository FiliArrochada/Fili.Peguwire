using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Brain.Local;
using Fili.Peguwire.Companion.Brains;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Voice.Whisper;

/// <summary>
/// Voice input for every language the app has (D75): the system's own recogniser where it knows the language,
/// otherwise Whisper on this computer, once the person has downloaded its model. Audio is held in memory while a
/// press listens and is never written down; logs hold kinds and timings, never words.
/// </summary>
public sealed class WhisperSpeechIn : ISpeechIn, ISpeechModel
{
    /// <summary>The languages the app has, which are the ones offered. Only Portuguese was measured on a real voice.</summary>
    static readonly string[] Languages = ["en", "pt-PT", "es", "fr"];

    readonly ISpeechIn? _system;
    readonly IMicrophone _microphone;
    readonly ISpeechEngine _engine;
    readonly LocalModel _model;
    readonly LocalModelStore _store;
    readonly bool _supported;
    readonly ILogger _logger;
    bool _refused;
    bool _lastWasSystem;

    /// <param name="system">The system's own recogniser, asked first; null where there is none.</param>
    /// <param name="folder">Where the model is kept; made at the download.</param>
    /// <param name="supported">Whether this processor runs the engine (<see cref="WhisperEngine.Supported"/>); if not, nothing is offered.</param>
    public WhisperSpeechIn(ISpeechIn? system, IMicrophone microphone, ISpeechEngine engine, string folder, bool supported, ILogger logger,
        LocalModel? model = null, HttpMessageHandler? handler = null)
    {
        (_system, _microphone, _engine, _supported, _logger) = (system, microphone, engine, supported, logger);
        _model = model ?? VoiceModels.Small;
        _store = new LocalModelStore(folder, _model, handler);
    }

    public string Engine => _system is null ? "Whisper" : _system.Engine + ", Whisper";

    public bool Refused => _lastWasSystem ? _system?.Refused == true : _refused;

    public LocalModelInfo Info => _model.Info;

    public bool Downloaded => _supported && _store.Downloaded;

    bool SystemKnows(string language) => _system?.CanListen(language) == true;

    bool Takes(string language) => _supported && VoiceMatch.Pick(Languages, language) is not null;

    public bool CanListen(string language) => SystemKnows(language) || Takes(language) && _store.Downloaded;

    /// <summary>Only with the system's recogniser: Whisper would have to run again and again for as long as a turn does (D75).</summary>
    public bool CanWatchStop(string language) => SystemKnows(language);

    public bool CanDownload(string language) => !SystemKnows(language) && Takes(language) && !_store.Downloaded;

    public ISpeechModel? Model => _supported ? this : null;

    public async Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
    {
        LocalDownload outcome;
        try
        {
            outcome = await _store.DownloadAsync(progress, cancel).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
            outcome = LocalDownload.Failed; // the folder cannot be written
        }
        _logger.LogInformation("Voice: the speech model's download, {Outcome}", outcome);
        return outcome;
    }

    public void Remove()
    {
        _store.Remove();
        _logger.LogInformation("Voice: the speech model removed, {Outcome}", _store.Downloaded ? "still there" : "gone");
    }

    public async Task<string?> ListenAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish = default)
    {
        _lastWasSystem = SystemKnows(language);
        if (_lastWasSystem)
            return await _system!.ListenAsync(choices, language, window, cancel, finish).ConfigureAwait(false);
        _refused = false;
        if (choices.Count == 0 || !CanListen(language))
            return null;
        try
        {
            return await HearAsync(choices, language, window, cancel, finish).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception e)
        {
            // ISpeechIn never throws: a library that does not load or a model that does not read is nothing heard.
            _logger.LogWarning("Voice: Whisper failed ({Kind})", e.GetType().Name);
            return null;
        }
    }

    async Task<string?> HearAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish)
    {
        // The model loads while the person speaks, so the press waits for neither.
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var opening = _engine.OpenAsync(_store.Path, language, choices, ended.Token);
        try
        {
            if (await RecordAsync(window, cancel, finish).ConfigureAwait(false) is not { } phrase)
                return null;
            var session = await opening.ConfigureAwait(false);
            var started = DateTimeOffset.UtcNow;
            var text = await session.HearAsync(phrase, cancel).ConfigureAwait(false);
            var choice = ChoiceMatch.PickNear(text, choices);
            _logger.LogInformation("Voice: Whisper took {Took} ms over {Length} ms of speech, {Outcome}",
                (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds, phrase.Length * 1000L / PhraseCapture.Rate,
                choice is null ? "none a choice" : "a choice");
            return choice;
        }
        finally
        {
            await ended.CancelAsync().ConfigureAwait(false);
            try
            {
                await (await opening.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // it never opened: said already when it was waited for, and nothing to free
            }
        }
    }

    /// <summary>One phrase from the microphone: until quiet follows it, the person lets go, or the window passes. Null when nothing was said.</summary>
    async Task<float[]?> RecordAsync(TimeSpan window, CancellationToken cancel, CancellationToken finish)
    {
        var capture = new PhraseCapture();
        var gate = new Lock();
        var said = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IDisposable open;
        try
        {
            open = _microphone.Open(samples =>
            {
                lock (gate)
                    if (!said.Task.IsCompleted && capture.Add(samples))
                        said.TrySetResult();
            });
        }
        catch (Exception e)
        {
            _refused = true;
            _logger.LogWarning("Voice: no microphone ({Kind})", e.GetType().Name);
            return null;
        }
        using (open)
        using (finish.Register(() => said.TrySetResult()))
        {
            try
            {
                await said.Task.WaitAsync(window, cancel).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // a room too loud to hear the quiet after a phrase: what was said is still tried
            }
        }
        lock (gate)
            return capture.Phrase();
    }
}
