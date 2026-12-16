using Fili.Peguwire.Companion.Brains;

namespace Fili.Peguwire.Common;

/// <summary>
/// Text to speech through the device's own voices (docs/design/29-companion/07, ADR-0031): one
/// implementation per head that has speech, as <see cref="ISystemNotifications"/> is. Local voices only;
/// a voice is never installed by the app. Without one registered the app speaks nothing.
/// </summary>
public interface ISpeechOut
{
    /// <summary>The engine's name, for logs ("SAPI", "speech-dispatcher").</summary>
    string Engine { get; }

    /// <summary>
    /// Whether a local voice speaks <paramref name="language"/> (a culture name: "en", "pt-PT"). The app
    /// language's own voice or silence: never another language's voice.
    /// </summary>
    bool HasVoice(string language);

    /// <summary>How the person adds a voice on this system, in the app's language (shown with "no voice").</summary>
    string HowToAddVoice { get; }

    /// <summary>
    /// Speaks <paramref name="text"/> in <paramref name="language"/>'s voice and completes when it has been
    /// said, stopped or cancelled. The text reaches the engine through its library or on standard input,
    /// never as a command-line argument. Never throws for the engine's failures: they end it early and are
    /// logged as a kind, never with the text.
    /// </summary>
    Task SpeakAsync(string text, string language, CancellationToken cancel);

    /// <summary>Stops what is being said now, at once. Nothing when silent. Never throws.</summary>
    void Stop();
}

/// <summary>
/// Speech to text from a fixed list, on the device (docs/design/29-companion/07): yes/no, fixed answers
/// and the stop. Push to talk only; audio is never kept. A head without a local recogniser for a language
/// says so, and the person types or presses instead.
/// </summary>
public interface ISpeechIn
{
    /// <summary>The engine's name, for logs.</summary>
    string Engine { get; }

    /// <summary>Whether a local recogniser takes <paramref name="language"/>.</summary>
    bool CanListen(string language);

    /// <summary>
    /// Listens for one of <paramref name="choices"/> for at most <paramref name="window"/>: the choice heard,
    /// or null for nothing recognised, the window passed, cancelled or the microphone refused
    /// (<see cref="Refused"/> then says so). Never throws for the engine's failures. <paramref name="finish"/>
    /// is the person letting go of a held button: the engine stops listening and gives what it heard so far,
    /// never waiting for more.
    /// </summary>
    Task<string?> ListenAsync(IReadOnlyList<string> choices, string language, TimeSpan window, CancellationToken cancel, CancellationToken finish = default);

    /// <summary>The microphone was refused at the last listen: typing and buttons remain.</summary>
    bool Refused { get; }

    /// <summary>
    /// Whether the spoken stop can be watched for in <paramref name="language"/> (F9): not with a recogniser too heavy
    /// to run for as long as a turn does. The stop is its button, its chord, and the word after a press there.
    /// </summary>
    bool CanWatchStop(string language) => true;

    /// <summary>
    /// The speech model Peguwire itself downloads for a language the system cannot hear (D75), where this head has
    /// one; null: <see cref="DownloadAsync"/> asks the system instead.
    /// </summary>
    ISpeechModel? Model => null;

    /// <summary>
    /// The device's own recogniser lacks <paramref name="language"/> but can get it from its maker (Android 13+
    /// offers to download it, at the person's request: owner, 2026-12-09). Never another region's: a language
    /// the recogniser offers only for another region is not offered. False where the system cannot say.
    /// </summary>
    bool CanDownload(string language) => false;

    /// <summary>
    /// Asks the system to download <paramref name="language"/> for its recogniser (it may ask the person to
    /// approve, or wait for Wi-Fi); the app downloads nothing itself. Never throws for the system's failures.
    /// </summary>
    Task<SpeechDownload> DownloadAsync(string language, CancellationToken cancel) => Task.FromResult(SpeechDownload.Failed);
}

/// <summary>A speech model Peguwire downloads at the person's request, checks by its hash and removes at their request.</summary>
public interface ISpeechModel
{
    /// <summary>Its name, size, licence and publisher, shown before anything is downloaded.</summary>
    LocalModelInfo Info { get; }

    bool Downloaded { get; }

    /// <summary>Downloads it, reporting the share done (0–1); never kept unless its hash matches. Never throws for the network or the disk.</summary>
    Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel);

    void Remove();
}

/// <summary>What became of asking the system to download a recogniser language.</summary>
public enum SpeechDownload
{
    /// <summary>Installed: voice input works in it now.</summary>
    Done,

    /// <summary>The system took the request and will download later (on Wi-Fi, or once the person approves); it cannot say when.</summary>
    Scheduled,

    /// <summary>The system refused or failed.</summary>
    Failed,
}
