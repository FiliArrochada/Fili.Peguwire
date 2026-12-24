using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fili.Peguwire.Voice.Whisper;

/// <summary>
/// The default microphone on Linux, through ALSA's own library (<c>libasound.so.2</c>, on every desktop; PipeWire and
/// PulseAudio answer behind its <c>default</c> device). Read on a thread of its own in 50 ms pieces; nothing it
/// hears is kept. No child process: the audio goes from the library to the recogniser and nowhere else.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class AlsaMicrophone : IMicrophone
{
    const string Library = "libasound.so.2";
    const int Capture = 1;               // SND_PCM_STREAM_CAPTURE
    const int SignedLittle16 = 2;        // SND_PCM_FORMAT_S16_LE
    const int Interleaved = 3;           // SND_PCM_ACCESS_RW_INTERLEAVED
    const uint Latency = 100_000;        // µs the library may buffer

    public IDisposable Open(Action<float[]> heard)
    {
        IntPtr pcm;
        try
        {
            if (snd_pcm_open(out pcm, "default", Capture, 0) < 0)
                throw new InvalidOperationException("no microphone");
        }
        catch (DllNotFoundException)
        {
            throw new InvalidOperationException("no ALSA library");
        }
        if (snd_pcm_set_params(pcm, SignedLittle16, Interleaved, 1, PhraseCapture.Rate, 1, Latency) < 0)
        {
            snd_pcm_close(pcm);
            throw new InvalidOperationException("the microphone refused 16 kHz mono");
        }
        return new Reading(pcm, heard);
    }

    sealed class Reading : IDisposable
    {
        readonly IntPtr _pcm;
        readonly Thread _thread;
        volatile bool _stop;

        public Reading(IntPtr pcm, Action<float[]> heard)
        {
            _pcm = pcm;
            _thread = new Thread(() => Pcm16.Pump(
                buffer => (int)snd_pcm_readi(_pcm, buffer, (nuint)buffer.Length),
                error => snd_pcm_recover(_pcm, error, 1) >= 0,
                heard,
                () => _stop)) { IsBackground = true, Name = "Microphone" };
            _thread.Start();
        }

        /// <summary>The thread ends within a piece (a read waits at most 50 ms); only then is the device closed under it.</summary>
        public void Dispose()
        {
            _stop = true;
            if (Thread.CurrentThread != _thread)
                _thread.Join();
            snd_pcm_close(_pcm);
        }
    }

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport(Library, CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
    static extern int snd_pcm_open(out IntPtr pcm, string name, int stream, int mode);

    [DllImport(Library)]
    static extern int snd_pcm_set_params(IntPtr pcm, int format, int access, uint channels, uint rate, int softResample, uint latency);

    [DllImport(Library)]
    static extern nint snd_pcm_readi(IntPtr pcm, [Out] short[] buffer, nuint frames);

    [DllImport(Library)]
    static extern int snd_pcm_recover(IntPtr pcm, int error, int silent);

    [DllImport(Library)]
    static extern int snd_pcm_close(IntPtr pcm);
}

/// <summary>16-bit PCM as the recogniser takes it: samples from −1 to 1, read from a device in 50 ms pieces.</summary>
public static class Pcm16
{
    /// <summary>
    /// Reads until <paramref name="stopped"/>, handing each piece on as samples. A negative count is the library's
    /// error: an overrun (the reader fell behind) is recovered and reading goes on; one it cannot recover ends it.
    /// </summary>
    internal static void Pump(Func<short[], int> read, Func<int, bool> recover, Action<float[]> heard, Func<bool> stopped)
    {
        var buffer = new short[PhraseCapture.Rate / 20];
        while (!stopped())
        {
            var got = read(buffer);
            if (got < 0)
            {
                if (!recover(got))
                    return;
                continue;
            }
            if (got > 0)
                heard(Samples(buffer.AsSpan(0, got)));
        }
    }

    public static float[] Samples(ReadOnlySpan<short> pcm)
    {
        var samples = new float[pcm.Length];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = pcm[i] / 32768f;
        return samples;
    }

    /// <summary>Little-endian bytes, as a device or a WAV file gives them.</summary>
    public static float[] Samples(ReadOnlySpan<byte> pcm) => Samples(MemoryMarshal.Cast<byte, short>(pcm[..(pcm.Length & ~1)]));
}
