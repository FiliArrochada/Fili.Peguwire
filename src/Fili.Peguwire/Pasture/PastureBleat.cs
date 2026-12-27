namespace Fili.Peguwire.Pasture;

/// <summary>Plays a sound where the head can (the desktop's); the phone and browser heads register none.</summary>
public interface IPastureSound
{
    /// <summary>Plays <paramref name="wav"/> (a whole RIFF WAVE file) once, without waiting; a failure is swallowed.</summary>
    void Play(byte[] wav);
}

/// <summary>
/// The Pasture's one sound (design 20 §3, design 23 G8): an opt-in bleat when an agent comes to need the person while
/// no Peguwire window is active, so it is never heard while they are looking. Made here, not taken from a file: a
/// sheep's "baa" is a buzzy tone that wavers, so the sound needs no licence and no asset. Pure, so a test can read it.
/// </summary>
public static class PastureBleat
{
    /// <summary>Samples a second.</summary>
    public const int Rate = 22050;

    /// <summary>How long a bleat lasts.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromMilliseconds(650);

    /// <summary>The least time between two bleats: several agents stopping together bleat once.</summary>
    public static readonly TimeSpan Apart = TimeSpan.FromSeconds(10);

    static byte[]? _wav;

    /// <summary>The bleat as a 16-bit mono WAVE file, made once.</summary>
    public static byte[] Wav => _wav ??= Make();

    /// <summary>The bleat made afresh: <see cref="Wav"/> keeps the first, so a test that needs its own calls this.</summary>
    internal static byte[] Make()
    {
        var count = (int)(Rate * Length.TotalSeconds);
        var samples = new short[count];
        double phase = 0;
        for (var i = 0; i < count; i++)
        {
            var t = (double)i / Rate;
            // The pitch falls a little and wavers (a sheep's tremble); harmonics at 1/n make it buzzy, a voice not a whistle.
            var pitch = 360 - 70 * t + 18 * Math.Sin(2 * Math.PI * 6.5 * t);
            phase += 2 * Math.PI * pitch / Rate;
            double voice = 0;
            for (var n = 1; n <= 7; n++)
                voice += Math.Sin(n * phase) / n;
            // In quickly, out slowly; the loudness trembles with the pitch.
            var envelope = Math.Min(1, t / 0.04) * Math.Clamp((Length.TotalSeconds - t) / 0.25, 0, 1);
            var tremble = 0.75 + 0.25 * Math.Sin(2 * Math.PI * 6.5 * t);
            samples[i] = (short)Math.Round(voice / 2.6 * envelope * tremble * 0.5 * short.MaxValue);
        }

        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream))
        {
            var data = count * 2;
            w.Write("RIFF"u8);
            w.Write(36 + data);
            w.Write("WAVE"u8);
            w.Write("fmt "u8);
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write((short)1); // mono
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data"u8);
            w.Write(data);
            foreach (var s in samples)
                w.Write(s);
        }
        return stream.ToArray();
    }
}
