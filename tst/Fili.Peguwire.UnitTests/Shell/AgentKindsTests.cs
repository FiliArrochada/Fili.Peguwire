using Fili.Peguwire.Agents;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

public sealed class AgentKindsTests
{
    [Fact]
    public void Each_agent_is_known_once_by_its_name_and_by_every_program_that_runs_it()
    {
        Assert.Equal(AgentKinds.All.Count, AgentKinds.All.Select(k => k.Name).Distinct().Count());
        foreach (var kind in AgentKinds.All)
        {
            Assert.Same(kind, AgentKinds.Find(kind.Name));
            foreach (var program in kind.Session.Programs)
                Assert.Same(kind.Session, AgentSessions.Of([program]));
        }
        Assert.Null(AgentKinds.Find("aider"));
        Assert.Equal(AgentKinds.All.Select(k => k.Session), AgentSessions.Rows);
    }

    /// <summary>
    /// The reporter's adapters live in the command, which the agents library cannot reach, so they stay a list
    /// of their own: held here to the same agents, so one cannot be added without the other.
    /// </summary>
    [Fact]
    public void The_reporter_reads_every_agent_peguwire_knows_and_no_other()
    {
        Assert.Equal(AgentKinds.All.Select(k => k.Name).Order(), Fili.Peguwire.Command.Reporting.Reporter.Adapters.Keys.Order());
        Assert.All(Fili.Peguwire.Command.Reporting.Reporter.Adapters, a => Assert.Equal(a.Key, a.Value.Agent));
    }

    [Fact]
    public void What_each_agents_reporter_counts_and_its_colour_stay_as_they_were()
    {
        Assert.Equal(["claude", "copilot", "codex", "opencode", "kilo"], AgentKinds.All.Where(k => k.CountsCompactions).Select(k => k.Name));
        Assert.Equal(["claude", "codex"], AgentKinds.All.Where(k => k.CountsLimits).Select(k => k.Name));
        Assert.Equal([5, 0, 4, 1, 3], new[] { "claude", "codex", "gemini", "copilot", "opencode" }.Select(CompareViewModel.AgentAccent));
        Assert.Equal(AgentKinds.All.Where(k => k.Accent is not null).Select(k => k.Name), ["claude", "copilot", "gemini", "codex", "opencode"]);
    }
}
