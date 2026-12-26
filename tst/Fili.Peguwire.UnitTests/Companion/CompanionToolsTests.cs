using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.UnitTests.Companion.Harness;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Peguwire's companion tools (design 29 phase 1; FR-22, 23, 30, 31, 34; NFR-6, 11).</summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the agent brain's assembly, which the core tests do not reference.
public class CompanionToolsTests
{
    [Fact]
    public void OnlyTheFacadeLogsAndItTakesNumbersAndEnumsOnly()
    {
        Assert.Empty(LogCallScan.Violations(typeof(CompanionTools).Assembly, ["Fili.Peguwire.Companion"], typeof(CompanionLog)));
        Assert.Empty(LogCallScan.Violations(typeof(Fili.Peguwire.Companion.Brain.Agent.AgentLog).Assembly, ["Fili.Peguwire.Companion"], typeof(Fili.Peguwire.Companion.Brain.Agent.AgentLog)));
    }
}
