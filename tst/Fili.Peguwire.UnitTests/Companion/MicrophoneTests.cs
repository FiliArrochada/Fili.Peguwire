using Fili.Peguwire.Voice.Whisper;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// The microphone's reading loop and its samples, as Linux's ALSA microphone runs them; the device itself was heard on
/// the Linux test machine (docs/design/29-companion/18 § Record).
/// </summary>
public sealed class MicrophoneTests
{
    [Fact]
    public void A_piece_read_is_heard_as_samples_an_overrun_is_recovered_and_an_error_that_is_not_ends_reading()
    {
        var reads = new Queue<Func<short[], int>>(
        [
            buffer => { Array.Fill(buffer, (short)16384, 0, 800); return 800; },
            _ => -32, // EPIPE: the reader fell behind
            buffer => { Array.Fill(buffer, short.MinValue, 0, 400); return 400; },
            _ => 0,
            _ => -19, // ENODEV: the microphone went away
        ]);
        var (heard, recovered) = (new List<float[]>(), new List<int>());

        Pcm16.Pump(buffer => reads.Dequeue()(buffer), error => { recovered.Add(error); return error == -32; }, heard.Add, () => false);

        Assert.Empty(reads); // it stopped at the error it could not recover, and read nothing after
        Assert.Equal([-32, -19], recovered);
        Assert.Equal([800, 400], heard.Select(h => h.Length));
        Assert.All(heard[0], s => Assert.Equal(0.5f, s));
        Assert.All(heard[1], s => Assert.Equal(-1f, s));
    }

    [Fact]
    public void Reading_stops_once_told_and_little_endian_bytes_read_as_the_same_samples()
    {
        var (reads, stop) = (0, false);
        Pcm16.Pump(_ => { stop = ++reads == 3; return 800; }, _ => true, _ => { }, () => stop);
        Assert.Equal(3, reads);

        Assert.Equal([0.5f, -1f, 0f], Pcm16.Samples(new byte[] { 0x00, 0x40, 0x00, 0x80, 0x00, 0x00, 0x7F }));
    }
}
