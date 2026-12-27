using System.Diagnostics;
using Fili.Peguwire.Common;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>The hc connect helper's fixed path: kept up to date, even while a paired device runs it.</summary>
public sealed class FileSwapTests : IDisposable
{
    readonly TempFolder _root = new("peguwire-fileswap-");

    string Target => Path.Combine(_root.Path, "fixed", "helper.exe");

    public void Dispose() => _root.Dispose();

    string Source(string text)
    {
        var path = Path.Combine(_root.Path, Guid.NewGuid().ToString("n"));
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void The_file_is_put_once_and_replaced_only_when_it_differs()
    {
        Assert.True(FileSwap.Put(Source("one"), Target));
        Assert.False(FileSwap.Put(Source("one"), Target));
        Assert.True(FileSwap.Put(Source("two"), Target));

        Assert.Equal("two", File.ReadAllText(Target));
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(Target)!));
    }

    [Fact]
    public void A_copy_left_half_done_by_an_earlier_try_is_written_over()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Target)!);
        File.WriteAllText(Target + ".part", "torn");

        Assert.True(FileSwap.Put(Source("whole"), Target));

        Assert.Equal("whole", File.ReadAllText(Target));
    }

    [Fact]
    public void A_running_file_is_moved_aside_and_removed_once_it_stops()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete a running program.");
        // A real program running from the target, as a device's helper would be.
        var program = Path.Combine(Environment.SystemDirectory, "ping.exe");
        FileSwap.Put(program, Target);
        using var running = Process.Start(new ProcessStartInfo(Target, ["-n", "30", "127.0.0.1"]) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        try
        {
            Assert.True(FileSwap.Put(Source("new helper"), Target));

            Assert.Equal("new helper", File.ReadAllText(Target));
            Assert.Equal(1, FileSwap.RemoveAside(Target));
        }
        finally
        {
            running.Kill();
            running.WaitForExit();
        }

        Assert.Equal(0, FileSwap.RemoveAside(Target));
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(Target)!));
    }
}
