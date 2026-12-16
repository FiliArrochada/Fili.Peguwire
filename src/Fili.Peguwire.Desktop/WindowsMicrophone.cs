using Fili.Peguwire.Voice.Whisper;
using NAudio.Wave;

namespace Fili.Peguwire.Desktop;

/// <summary>Windows' default microphone, for the recogniser that is not Windows' own.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
sealed class WindowsMicrophone : IMicrophone
{
    public IDisposable Open(Action<float[]> heard)
    {
        if (WaveIn.DeviceCount == 0)
            throw new InvalidOperationException("no microphone");
        var wave = new WaveIn { WaveFormat = new WaveFormat(PhraseCapture.Rate, 16, 1), BufferMilliseconds = 50 };
        wave.DataAvailable += (_, e) => heard(Samples(e.Buffer.AsSpan(0, e.BytesRecorded)));
        try
        {
            wave.StartRecording();
        }
        catch
        {
            wave.Dispose();
            throw;
        }
        return wave;
    }

    internal static float[] Samples(ReadOnlySpan<byte> pcm)
    {
        var samples = new float[pcm.Length / 2];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = BitConverter.ToInt16(pcm[(i * 2)..]) / 32768f;
        return samples;
    }
}

/// <summary>Plays a folder's recordings in name order, one each time it is opened, at the speed they were said, then quiet.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
sealed class RecordedMicrophone(string folder) : IMicrophone
{
    int _next;

    public IDisposable Open(Action<float[]> heard)
    {
        var files = Directory.GetFiles(folder, "*.wav").Order(StringComparer.OrdinalIgnoreCase).ToList();
        var file = files[_next++ % files.Count];
        var stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            using var reader = new WaveFileReader(file);
            if (reader.WaveFormat is not { SampleRate: PhraseCapture.Rate, BitsPerSample: 16, Channels: 1 })
                throw new InvalidDataException("a recording must be 16 kHz, 16-bit, mono");
            var buffer = new byte[PhraseCapture.Rate / 20 * 2];
            while (!stop.IsCancellationRequested)
            {
                var read = reader.Read(buffer, 0, buffer.Length);
                heard(WindowsMicrophone.Samples(read > 0 ? buffer.AsSpan(0, read) : new byte[buffer.Length]));
                await Task.Delay(50);
            }
        });
        return new Stop(stop);
    }

    sealed class Stop(CancellationTokenSource source) : IDisposable
    {
        public void Dispose() => source.Cancel();
    }
}
