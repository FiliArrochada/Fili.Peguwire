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
    bool _running;

    /// <summary>
    /// No voice speaks the language of a line asked for: the notice to show, naming how to add one. Raised
    /// once per language per run, on the speaker's own thread; the lines are not spoken.
    /// </summary>
    public event Action<string>? NoVoice;

    /// <summary>The line being said now; null when silent.</summary>
    public string? Speaking { get { lock (_gate) return _speaking; } }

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

            _cancel?.Cancel();
        }
        output()?.Stop();
    }

    async Task DrainAsync(ISpeechOut engine)
    {
        while (true)
        {
            (string Text, string Language) next;
            lock (_gate)
            {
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
                _speaking = next.Text;
                _cancel?.Dispose();
                _cancel = new CancellationTokenSource();
                cancel = _cancel.Token;
            }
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
                _speaking = null;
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
