using System.Diagnostics;
using System.Runtime.InteropServices;
using Fili.Peguwire.Pasture;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The Pasture's bleat on Windows: winmm's <c>PlaySound</c> from memory, without waiting. The sound's bytes stay pinned
/// while Windows may still be reading them (it plays asynchronously from the buffer it is given).
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class WindowsPastureSound(ILogger<WindowsPastureSound> logger) : IPastureSound
{
    const uint SndAsync = 0x0001, SndNoDefault = 0x0002, SndMemory = 0x0004;

    GCHandle _playing;

    public void Play(byte[] wav)
    {
        try
        {
            // The one bleat's bytes, pinned for good: the next play reuses them (and stops a bleat still sounding).
            if (!_playing.IsAllocated)
                _playing = GCHandle.Alloc(wav, GCHandleType.Pinned);
            else if (!ReferenceEquals(_playing.Target, wav))
            {
                PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
                _playing.Free();
                _playing = GCHandle.Alloc(wav, GCHandleType.Pinned);
            }
            if (!PlaySound(_playing.AddrOfPinnedObject(), IntPtr.Zero, SndAsync | SndNoDefault | SndMemory))
                logger.LogDebug("Bleat not played");
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            logger.LogDebug("Bleat not played: {Message}", e.Message);
        }
    }

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("winmm.dll", SetLastError = true)]
    static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
}

/// <summary>
/// The Pasture's bleat on Linux: the sound written once to a file of this run's own, played by the desktop's player
/// (<c>paplay</c>, PipeWire's or PulseAudio's; else ALSA's <c>aplay</c>), without waiting. No player, no sound.
/// </summary>
public sealed class LinuxPastureSound(ILogger<LinuxPastureSound> logger) : IPastureSound
{
    string? _file;

    public void Play(byte[] wav)
    {
        try
        {
            if (_file is null)
            {
                _file = Path.Combine(Path.GetTempPath(), $"peguwire-bleat-{Environment.ProcessId}.wav");
                File.WriteAllBytes(_file, wav);
            }
            foreach (var player in new[] { "paplay", "aplay" })
            {
                try
                {
                    using var started = Process.Start(new ProcessStartInfo(player) { ArgumentList = { _file }, UseShellExecute = false, RedirectStandardError = true, WorkingDirectory = Common.ChildFolder.Path });
                    if (started is not null)
                        return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Not installed: try the next.
                }
            }
            logger.LogDebug("Bleat not played: no sound player");
        }
        catch (IOException e)
        {
            logger.LogDebug("Bleat not played: {Message}", e.Message);
        }
    }
}
