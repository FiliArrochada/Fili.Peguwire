using Fili.Peguwire.Companion.Brain.Local;
using Fili.Peguwire.Companion.Brains;

namespace Fili.Peguwire.Voice.Whisper;

/// <summary>The speech model, pinned: its publisher's address at one revision, exact size and SHA-256, its licence.</summary>
public static class VoiceModels
{
    /// <summary>
    /// Whisper small, quantised. One model for every language the app has. Measured on a European Portuguese voice
    /// (docs/design/29-companion/19 § Voice input in Portuguese); another model means measuring again.
    /// </summary>
    public static LocalModel Small { get; } = new(
        new LocalModelInfo("Whisper small (q5_1)", 190_085_487, "MIT", "OpenAI, via whisper.cpp on Hugging Face"),
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-small-q5_1.bin"),
        "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb",
        "ggml-small-q5_1.bin");
}
