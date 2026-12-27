using System.Diagnostics;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.UnitTests.Companion.Harness;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>An agent and everything it starts end as one (FR-28): on Windows, by the tree's job object.</summary>
public sealed class AgentTreeTests
{
    /// <summary><c>cmd</c> starting <c>ping</c>: a child that starts a grandchild of its own, as an agent starts its tools.</summary>
    static ProcessStartInfo ChildWithGrandchild() => new("cmd.exe", "/c ping -n 120 127.0.0.1 >nul")
    {
        RedirectStandardInput = true, // the tree writes its go-ahead byte there
        UseShellExecute = false,
        CreateNoWindow = true,
    };

    static int GrandchildOf(Process child)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (ProcessProbe.Descendants(child.Id).FirstOrDefault(p => p.Exe.EndsWith("PING.EXE", StringComparison.OrdinalIgnoreCase)) is { } ping)
                return ping.Pid;
            Thread.Sleep(100);
        }
        throw new TimeoutException("The child never started its grandchild.");
    }

    static bool Gone(int pid, TimeSpan within)
    {
        var deadline = DateTime.UtcNow + within;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited)
                    return true;
            }
            catch (ArgumentException)
            {
                return true;
            }
            Thread.Sleep(100);
        }
        return false;
    }

    [Fact]
    public void Ending_the_tree_ends_the_grandchild_the_agent_started_too()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The job object is Windows'; Linux ends a process group.");
        using var tree = AgentTree.Start(ChildWithGrandchild());
        var grandchild = GrandchildOf(tree.Process);
        try
        {
            tree.End();

            Assert.True(Gone(tree.Process.Id, TimeSpan.FromSeconds(10)), "the child outlived its tree");
            Assert.True(Gone(grandchild, TimeSpan.FromSeconds(10)), "the grandchild outlived its tree");
            tree.End(); // a second end changes nothing and throws nothing
        }
        finally
        {
            try { Process.GetProcessById(grandchild).Kill(); } catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
    }
}
