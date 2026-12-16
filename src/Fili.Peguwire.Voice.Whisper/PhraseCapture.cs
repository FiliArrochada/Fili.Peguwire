namespace Fili.Peguwire.Voice.Whisper;

/// <summary>
/// Finds one spoken phrase in a microphone's samples as they come: where speech starts, and that it ended once quiet
/// followed it. Speech is what stands above the quietest the microphone has been, so a noisy room needs a louder
/// voice, not a setting. Samples live in memory only, for as long as the listen does.
/// </summary>
public sealed class PhraseCapture
{
    public const int Rate = 16_000;

    /// <summary>One level is taken per 20 ms.</summary>
    const int Frame = Rate / 50;

    /// <summary>Quiet this long after speech ends the phrase: 0.7 s, longer than a breath inside one.</summary>
    const int QuietFrames = 35;

    /// <summary>Speech shorter than this (0.14 s) is a click or a key, not a word.</summary>
    const int SpeechFrames = 7;

    /// <summary>Kept before and after the speech, for soft first and last sounds: 0.3 s.</summary>
    const int PadFrames = 15;

    /// <summary>The least level taken for speech, however silent the microphone.</summary>
    const double LeastSpeech = 0.004;

    readonly List<float> _samples = [];
    readonly List<double> _levels = [];
    int _first = -1, _last = -1, _loud;

    /// <summary>Takes the next samples; true once a phrase has been said and quiet followed it.</summary>
    public bool Add(ReadOnlySpan<float> samples)
    {
        _samples.AddRange(samples);
        while ((_levels.Count + 1) * Frame <= _samples.Count)
        {
            Level();
            if (_loud >= SpeechFrames && _levels.Count - 1 - _last >= QuietFrames)
                return true;
            // Quiet after too little speech: a click. What follows is judged afresh.
            if (_first >= 0 && _loud < SpeechFrames && _levels.Count - 1 - _last >= QuietFrames)
                (_first, _last, _loud) = (-1, -1, 0);
        }
        return false;
    }

    void Level()
    {
        double sum = 0;
        for (var i = _levels.Count * Frame; i < (_levels.Count + 1) * Frame; i++)
            sum += _samples[i] * (double)_samples[i];
        var level = Math.Sqrt(sum / Frame);
        _levels.Add(level);
        // The quietest so far: the low tenth, so one dropped buffer of zeros does not count as the room.
        var sorted = _levels.Order().ToList();
        var quiet = sorted[sorted.Count / 10];
        if (level <= Math.Max(LeastSpeech, Math.Min(quiet * 3, 0.05)))
            return;
        if (_first < 0)
            _first = _levels.Count - 1;
        _last = _levels.Count - 1;
        _loud++;
    }

    /// <summary>The phrase said so far, with a little around it and at least 1.5 s long (Whisper wants a second); null when nothing was.</summary>
    public float[]? Phrase()
    {
        if (_loud < SpeechFrames)
            return null;
        var from = Math.Max(0, _first - PadFrames) * Frame;
        var to = Math.Min(_samples.Count, (_last + 1 + PadFrames) * Frame);
        var phrase = new float[Math.Max(to - from, Rate * 3 / 2)];
        _samples.CopyTo(from, phrase, 0, to - from);
        return phrase;
    }
}
