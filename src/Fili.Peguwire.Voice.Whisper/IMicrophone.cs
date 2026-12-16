namespace Fili.Peguwire.Voice.Whisper;

/// <summary>A microphone giving 16 kHz mono samples (−1 to 1) as they come. Nothing it gives is ever written down.</summary>
public interface IMicrophone
{
    /// <summary>Opens it and calls <paramref name="heard"/> with each piece until disposed. Throws when there is none, or it is refused.</summary>
    IDisposable Open(Action<float[]> heard);
}

/// <summary>Turns recorded speech into words, told which phrases to expect.</summary>
public interface ISpeechEngine
{
    /// <summary>Loads <paramref name="model"/>; disposing the result frees it.</summary>
    Task<ISpeechSession> OpenAsync(string model, string language, IReadOnlyList<string> choices, CancellationToken cancel);
}

public interface ISpeechSession : IAsyncDisposable
{
    Task<string> HearAsync(float[] samples, CancellationToken cancel);
}
