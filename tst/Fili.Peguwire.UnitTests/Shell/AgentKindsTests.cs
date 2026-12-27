using Fili.Peguwire.Agents;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the command (its reporter), which the core tests do not reference.
public sealed class AgentKindsTests
{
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

}
