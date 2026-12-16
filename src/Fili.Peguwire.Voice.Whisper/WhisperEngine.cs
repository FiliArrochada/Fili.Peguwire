using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using Whisper.net;

namespace Fili.Peguwire.Voice.Whisper;

/// <summary>whisper.cpp in this process. Loaded for one listen and freed after it, so nothing stays in memory between presses.</summary>
public sealed class WhisperEngine : ISpeechEngine
{
    /// <summary>
    /// How much audio the model looks at, in its own units of 20 ms: 512 is about 10 s in place of Whisper's 30, which
    /// made a phrase take 0.8 s in place of 2.7 on the desktop it was measured on.
    /// </summary>
    const int ShortContext = 512;

    /// <summary>The whole of a press's window (15 s), for the rare phrase that does not fit the short one.</summary>
    const int WindowContext = 800;

    /// <summary>The shipped build of whisper.cpp needs a 64-bit Intel or AMD processor with these instructions (about 2013 on).</summary>
    public static bool Supported => RuntimeInformation.ProcessArchitecture == Architecture.X64 && Avx2.IsSupported && Fma.IsSupported;

    public Task<ISpeechSession> OpenAsync(string model, string language, IReadOnlyList<string> choices, CancellationToken cancel) =>
        Task.Run<ISpeechSession>(() => new Session(WhisperFactory.FromPath(model), language, choices), cancel);

    /// <summary>The phrases as Whisper is told to expect them: each ends as a sentence does.</summary>
    internal static string Prompt(IReadOnlyList<string> choices) =>
        string.Join(" ", choices.Select(c => c.EndsWith('?') || c.EndsWith('.') ? c : c + "."));

    sealed class Session(WhisperFactory factory, string language, IReadOnlyList<string> choices) : ISpeechSession
    {
        public async Task<string> HearAsync(float[] samples, CancellationToken cancel)
        {
            var whisper = factory.CreateBuilder()
                .WithLanguage(language.Split('-')[0])
                .WithPrompt(Prompt(choices))
                .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 1, 6))
                .WithAudioContextSize(samples.Length <= 10 * PhraseCapture.Rate ? ShortContext : WindowContext)
                .Build();
            await using var _ = whisper.ConfigureAwait(false);
            var text = new StringBuilder();
            await foreach (var segment in whisper.ProcessAsync(samples, cancel).ConfigureAwait(false))
                text.Append(segment.Text);
            return text.ToString().Trim();
        }

        public ValueTask DisposeAsync()
        {
            factory.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
