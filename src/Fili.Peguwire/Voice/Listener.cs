using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Voice;

/// <summary>
/// The microphone, through the head's <see cref="ISpeechIn"/> (docs/design/29-companion/07 § Listening):
/// push to talk only, never an open microphone, a fixed list of words, on the device. The one exception is
/// the spoken stop (F9), which listens while a companion turn or the app's speech runs, and only once the
/// person has used the microphone this run and it was not refused. Logs counts and outcomes, never words.
/// </summary>
public sealed class Listener(Func<ISpeechIn?> input, Speaker speaker, ILogger? logger = null)
{
    /// <summary>How long a press listens (07: 15 s, provisional).</summary>
    public static readonly TimeSpan PressWindow = TimeSpan.FromSeconds(15);

    /// <summary>One listen of the stop's watch; it listens again until the turn and speech are over.</summary>
    static readonly TimeSpan StopWindow = TimeSpan.FromSeconds(10);

    readonly Lock _gate = new();
    readonly ILogger _logger = logger ?? NullLogger.Instance;
    CancellationTokenSource? _press;
    CancellationTokenSource? _letGo;
    CancellationTokenSource? _watch;
    Task _watchRun = Task.CompletedTask;
    bool _allowed;

    /// <summary>A press is listening now.</summary>
    public bool Listening { get { lock (_gate) return _press is not null; } }

    /// <summary>The microphone was refused at the last listen: typing and buttons remain.</summary>
    public bool Refused => input()?.Refused == true;

    /// <summary>The stop's watch is listening (tests).</summary>
    internal bool Watching { get { lock (_gate) return _watch is not null; } }

    /// <summary>Why voice input cannot be used in <paramref name="language"/> here, in words; null when it can.</summary>
    public string? Unavailable(string language) => input() is { } i && i.CanListen(language) ? null : Tr.Voice_Unavailable;

    /// <summary>The device's recogniser lacks <paramref name="language"/> but its system can download it (Android 13+).</summary>
    public bool CanDownload(string language) => input() is { } i && !i.CanListen(language) && i.CanDownload(language);

    /// <summary>The speech model Peguwire can download here, or has; null where there is none (the system's own is asked for instead).</summary>
    public ISpeechModel? Model => input()?.Model;

    /// <summary>Asks the system to download <paramref name="language"/> for its recogniser, at the person's request.</summary>
    public async Task<SpeechDownload> DownloadAsync(string language, CancellationToken cancel)
    {
        if (input() is not { } engine)
            return SpeechDownload.Failed;
        var result = await engine.DownloadAsync(language, cancel).ConfigureAwait(false);
        _logger.LogInformation("Voice: a recogniser language asked for, {Outcome}", result);
        return result;
    }

    /// <summary>
    /// The person pressed to talk: the app's speech stops (it never listens over itself) and the stop's watch
    /// pauses, then one of <paramref name="choices"/> is listened for, for <see cref="PressWindow"/> at most.
    /// The choice heard, or null (nothing, cancelled, refused, no engine).
    /// </summary>
    public async Task<string?> PressAsync(IReadOnlyList<string> choices, string language, CancellationToken cancel)
    {
        if (input() is not { } engine || !engine.CanListen(language))
            return null;
        speaker.Stop();
        var press = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var letGo = new CancellationTokenSource();
        Task watching;
        lock (_gate)
        {
            _press?.Cancel();
            _press = press;
            _letGo = letGo;
            _watch?.Cancel();
            _watch = null;
            watching = _watchRun;
        }
        try
        {
            // The watch's engine lets go of the microphone before the press opens its own.
            await Task.WhenAny(watching, Task.Delay(TimeSpan.FromSeconds(1), press.Token)).ConfigureAwait(false);
            press.Token.ThrowIfCancellationRequested();
            var heard = await engine.ListenAsync(choices, language, PressWindow, press.Token, letGo.Token);
            lock (_gate)
                _allowed = !engine.Refused;
            _logger.LogInformation("Voice: press with {Choices} choices{Held}, {Outcome}", choices.Count,
                letGo.IsCancellationRequested ? ", held and let go" : "",
                heard is not null ? "heard one" : engine.Refused ? "microphone refused" : "nothing heard");
            return heard;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            lock (_gate)
                if (_press == press)
                    (_press, _letGo) = (null, null);
            press.Dispose();
            letGo.Dispose();
        }
    }

    /// <summary>A second press, or the panel closing: the press listens no more.</summary>
    public void CancelPress()
    {
        lock (_gate)
            _press?.Cancel();
    }

    /// <summary>
    /// The person let go of a held button (hold to talk): the press stops listening and takes what was said
    /// so far, never waiting for silence. Nothing when no press listens.
    /// </summary>
    public void FinishPress()
    {
        lock (_gate)
            _letGo?.Cancel();
    }

    /// <summary>
    /// The spoken stop (F9): listens for the language's stop word while <paramref name="active"/> (a turn or
    /// the app's speech runs), and calls <paramref name="stop"/> once when it is heard and counts
    /// (<see cref="SpokenWords.StopCounts"/>). Not before the microphone was used this run, not while a press
    /// listens, not where the language has no recogniser or one too heavy to leave running (<see cref="ISpeechIn.CanWatchStop"/>): the chord and the button are the stop there.
    /// </summary>
    public void WatchStop(bool active, string language, Action stop)
    {
        ISpeechIn? engine;
        CancellationTokenSource watch;
        lock (_gate)
        {
            engine = input();
            if (!active || !_allowed || _press is not null || engine is null || !engine.CanListen(language) || !engine.CanWatchStop(language))
            {
                _watch?.Cancel();
                _watch = null;
                return;
            }
            if (_watch is not null)
                return;
            watch = _watch = new CancellationTokenSource();
        }
        var word = Tr.Speech_StopWord;
        var run = Task.Run(async () =>
        {
            try
            {
                while (!watch.IsCancellationRequested)
                {
                    var started = DateTimeOffset.UtcNow;
                    var heard = await engine.ListenAsync([word], language, StopWindow, watch.Token).ConfigureAwait(false);
                    if (watch.IsCancellationRequested || engine.Refused)
                        break;
                    if (heard is not null && SpokenWords.StopCounts(speaker.Heard, word))
                    {
                        lock (_gate)
                            if (_watch == watch)
                                _watch = null; // a watch asked for after this one is its own
                        _logger.LogInformation("Voice: the spoken stop");
                        stop();
                        break;
                    }
                    if (heard is not null)
                        _logger.LogInformation("Voice: a stop heard during the app's own line holding the word, not taken");
                    // An engine that answers at once (it failed) is not asked again in a tight loop.
                    if (DateTimeOffset.UtcNow - started < TimeSpan.FromMilliseconds(300))
                        await Task.Delay(500, watch.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                _logger.LogWarning("Voice: the stop's watch failed ({Kind})", e.GetType().Name);
            }
            finally
            {
                lock (_gate)
                    if (_watch == watch)
                        _watch = null;
                watch.Dispose();
            }
        });
        lock (_gate)
            _watchRun = run;
    }
}
