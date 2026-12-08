using System.Diagnostics;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Voice;

/// <summary>
/// Says the app's lines one after another through the head's <see cref="ISpeechOut"/>, in the app's
/// language's voice or not at all (docs/design/29-companion/07), off the caller's thread: finding a voice
/// may take a moment (listing them, starting speech-dispatcher). <see cref="Speaking"/> is the line being
/// said, which the spoken stop checks (<see cref="SpokenWords.StopCounts"/>). Logs lengths, durations and
/// the engine, never the text.
/// </summary>
public sealed class Speaker(Func<ISpeechOut?> output, ILogger? logger = null)
{
    readonly Lock _gate = new();
    readonly Queue<(string Text, string Language)> _queue = new();
    readonly HashSet<string> _toldNoVoice = new(StringComparer.OrdinalIgnoreCase);
    readonly ILogger _logger = logger ?? NullLogger.Instance;
    CancellationTokenSource? _cancel;
    Task _draining = Task.CompletedTask;
    string? _speaking;
    string? _said;
    long _saidAt;
    long _stops;
    bool _running;

    /// <summary>How long a line ended counts as still heard: a recogniser reports a word after the silence that follows it.</summary>
    internal TimeSpan EchoWindow { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// No voice speaks the language of a line asked for: the notice to show, naming how to add one. Raised
    /// once per language per run, on the speaker's own thread; the lines are not spoken.
    /// </summary>
    public event Action<string>? NoVoice;

    /// <summary>Speech started or ended (<see cref="Speaking"/> changed), on the speaker's own thread.</summary>
    public event Action? SpeakingChanged;

    /// <summary>The line being said now; null when silent.</summary>
    public string? Speaking { get { lock (_gate) return _speaking; } }

    /// <summary>
    /// What a microphone may still be hearing of the app: the line being said, else the last one if it ended within
    /// <see cref="EchoWindow"/>; null when neither. The spoken stop checks this (<see cref="SpokenWords.StopCounts"/>).
    /// </summary>
    public string? Heard
    {
        get
        {
            lock (_gate)
                return _speaking ?? (Environment.TickCount64 - _saidAt < EchoWindow.TotalMilliseconds ? _said : null);
        }
    }

    /// <summary>Completes when everything queued has been said, stopped or dropped (tests).</summary>
    internal Task Idle { get { lock (_gate) return _draining; } }

    /// <summary>Queues <paramref name="lines"/> in <paramref name="language"/>'s voice. Without head speech, nothing.</summary>
    public void Say(IReadOnlyList<string> lines, string language)
    {
        if (lines.Count == 0 || output() is not { } engine)
            return;
        lock (_gate)
        {
            foreach (var line in lines)
                _queue.Enqueue((line, language));
            if (_running)
                return;
            _running = true;
            _draining = Task.Run(() => DrainAsync(engine));
        }
    }

    /// <summary>Stops the line being said and drops the rest (the stop: chord, button or spoken).</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _queue.Clear();
            _stops++;
            try
            {
                _cancel?.Cancel();
            }
            catch (AggregateException e)
            {
                _logger.LogWarning("Speech: stopping failed ({Kind})", e.InnerException?.GetType().Name);
            }
        }
        try
        {
            output()?.Stop();
        }
        catch (Exception e)
        {
            _logger.LogWarning("Speech: stopping failed ({Kind})", e.GetType().Name);
        }
    }

    async Task DrainAsync(ISpeechOut engine)
    {
        while (true)
        {
            (string Text, string Language) next;
            long stopsAt;
            lock (_gate)
            {
                stopsAt = _stops;
                if (!_queue.TryDequeue(out next))
                {
                    _speaking = null;
                    _running = false;
                    return;
                }
            }
            if (!HasVoice(engine, next.Language))
            {
                lock (_gate)
                {
                    if (!_toldNoVoice.Add(next.Language))
                        continue;
                }
                _logger.LogInformation("Speech: no {Engine} voice for {Language}; shown only", engine.Engine, next.Language);
                NoVoice?.Invoke(Fmt(Tr.Speech_NoVoice, engine.HowToAddVoice));
                continue;
            }
            CancellationToken cancel;
            lock (_gate)
            {
                if (_stops != stopsAt)
                    continue; // stopped while the voice was looked for: this line was taken before the queue was cleared
                _speaking = next.Text;
                _cancel?.Dispose();
                _cancel = new CancellationTokenSource();
                cancel = _cancel.Token;
            }
            SpeakingChanged?.Invoke();
            var took = Stopwatch.StartNew();
            try
            {
                await engine.SpeakAsync(next.Text, next.Language, cancel).ConfigureAwait(false);
                _logger.LogInformation("Speech: {Engine} said {Length} characters in {Ms} ms{Stopped}", engine.Engine, next.Text.Length,
                    took.ElapsedMilliseconds, cancel.IsCancellationRequested ? ", stopped" : "");
            }
            catch (Exception e)
            {
                _logger.LogWarning("Speech: {Engine} failed ({Kind})", engine.Engine, e.GetType().Name);
            }
            lock (_gate)
            {
                _speaking = null;
                _said = next.Text;
                _saidAt = Environment.TickCount64;
            }
            SpeakingChanged?.Invoke();
        }
    }

    bool HasVoice(ISpeechOut engine, string language)
    {
        try
        {
            return engine.HasVoice(language);
        }
        catch (Exception e)
        {
            _logger.LogWarning("Speech: {Engine} could not list voices ({Kind})", engine.Engine, e.GetType().Name);
            return false;
        }
    }
}
