using System.Diagnostics;
using Fili.Peguwire.Companion.Brain.Agent;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The sweep at the app's start (design 29 phase 2; FR-28): what a crashed run left goes.</summary>
public class StartupSweepTests
{
    /// <summary>The number of a process that has ended: a crashed app's.</summary>
    static int DeadPid()
    {
        using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--version") { UseShellExecute = false, RedirectStandardOutput = true, WorkingDirectory = AppContext.BaseDirectory })!;
        p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return p.Id;
    }

    [Fact]
    public async Task ALeftoverConfigurationFileIsRemovedAtTheAppsStart()
    {
        var folder = Directory.CreateTempSubdirectory("peguwire-sweep-").FullName;
        try
        {
            var left = Path.Combine(folder, $"mcp-{DeadPid()}-0123456789abcdef.json");
            var ours = Path.Combine(folder, $"mcp-{Environment.ProcessId}-0123456789abcdef.json"); // a run still going
            File.WriteAllText(left, "{}");
            File.WriteAllText(ours, "{}");
            var (configs, _) = await CompanionFolders.SweepAtStartAsync(folder, new CapturingLogger());
            Assert.Equal(1, configs);
            Assert.False(File.Exists(left));
            Assert.True(File.Exists(ours));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task NoRunFolderMeansNothingRanAndNothingIsMade()
    {
        var folder = Path.Combine(Path.GetTempPath(), "peguwire-sweep-none-" + Guid.NewGuid().ToString("N"));
        Assert.Equal((0, 0), await CompanionFolders.SweepAtStartAsync(folder, new CapturingLogger()));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void TheRunFolderIsTheUsersOwnNeverTheSharedTemporaryFolder()
    {
        Assert.True(Path.IsPathFullyQualified(CompanionFolders.Run));
        Assert.False(CompanionFolders.Run.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase));
        Assert.False(CompanionFolders.Run.StartsWith("/tmp", StringComparison.Ordinal));
    }
}
