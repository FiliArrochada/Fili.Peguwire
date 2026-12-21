using System.Diagnostics;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// Copilot CLI as a brain (design 29 phase 4a; 17 § Riskiest part 1): the real <c>peguwire spawn</c>, bridge and
/// Agent Client Protocol client around a stand-in for <c>copilot --acp</c> (StubAgent's AcpStub) that does what each
/// test tells it. No test here spends a Copilot request.
/// </summary>
[Collection(nameof(AgentProcessCollection))]
public class CopilotTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    static string Exe(string name) => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);

    sealed class Rig : IDisposable
    {
        readonly TempFolder _dir = new();
        public string Home => Path.Combine(_dir.Path, "home");
        public string Persons => Path.Combine(_dir.Path, "persons-config.json");
        public SelfTestBook Book { get; }
        public FakeData Data { get; } = new();

        public Rig(params string[] orders)
        {
            Directory.CreateDirectory(Home);
            Orders(orders);
            Book = new SelfTestBook(Path.Combine(_dir.Path, "selftest.json"));
        }

        public void Orders(params string[] orders) => File.WriteAllLines(Path.Combine(Home, "stub.txt"), orders);

        public CopilotOptions Options => new()
        {
            Agent = Exe("Fili.Peguwire.StubAgent"), Helper = Exe("peguwire"),
            Folder = Path.Combine(_dir.Path, "agent"), Home = Home, RunFolder = Path.Combine(_dir.Path, "run"), PersonsConfig = Persons,
            InitLimit = TimeSpan.FromSeconds(15), TurnLimit = TimeSpan.FromSeconds(40),
        };

        public CopilotBrain Brain => new(Options, Path.Combine(_dir.Path, "selftest"), Book, new CapturingLogger());

        public Task<AgentRunResult> RunAsync(CopilotOptions? options = null, CancellationToken? stop = null) =>
            CopilotRun.RunAsync(options ?? Options, "who needs me?", new CompanionTools(Data, new CapturingLogger()), new CapturingLogger(), stop ?? Cancel);

        public string[] Lines(string file) => File.Exists(Path.Combine(Home, file)) ? File.ReadAllLines(Path.Combine(Home, file)) : [];

        public int? Pid(string role) => Lines("pids.txt").Select(l => l.Split(' ')).Where(p => p[0] == role).Select(p => (int?)int.Parse(p[1])).FirstOrDefault();

        public void Dispose()
        {
            if (Pid("agent") is { } pid)
            {
                try
                {
                    using var p = Process.GetProcessById(pid);
                    if (p.ProcessName.StartsWith("Fili.Peguwire.StubAgent", StringComparison.Ordinal))
                        p.Kill();
                }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }
            }
            _dir.Dispose();
        }
    }

    static async Task<bool> StillRuns(int pid, int ms = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited)
                    return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
            if (clock.ElapsedMilliseconds > ms)
                return true;
            await Task.Delay(100, Cancel);
        }
    }

    [Fact]
    public async Task A_checked_turn_runs_contained_answers_and_leaves_no_session()
    {
        using var rig = new Rig();
        File.WriteAllText(rig.Persons, "// the person's own file\n{\"loggedInUsers\":[{\"host\":\"https://github.com\",\"login\":\"someone\"}],"
            + "\"lastLoggedInUser\":{\"host\":\"https://github.com\",\"login\":\"someone\"},\"trustedFolders\":[\"elsewhere\"],\"model\":\"x\"}");

        var result = await rig.RunAsync();

        Assert.Equal(AgentRunEnd.Completed, result.End);
        Assert.Equal("done", result.Answer);
        Assert.Equal(1, result.ReadsAnswered);
        Assert.Equal(["who needs me?"], rig.Lines("input.txt")); // the words went in the prompt, never an argument
        Assert.Equal(["--acp", "--no-custom-instructions", "--disable-builtin-mcps", "--available-tools", .. ToolCatalog.Names.Select(n => "peguwire-" + n)],
            rig.Lines("args.txt"));
        var env = rig.Lines("env.txt");
        Assert.Contains(CopilotRun.HomeVariable, env);
        Assert.DoesNotContain(BridgeKey.Variable, env); // the key reaches only the helper, through session/new
        Assert.Equal(["peguwire_agents allow"], rig.Lines("perm.txt"));
        var signIn = JsonNode.Parse(File.ReadAllText(Path.Combine(rig.Home, "config.json")))!.AsObject();
        Assert.Equal(["loggedInUsers", "lastLoggedInUser"], signIn.Select(p => p.Key)); // which login, nothing else of theirs
        Assert.False(Directory.Exists(Path.Combine(rig.Home, "session-state"))); // the turn's words, as Copilot kept them, are gone
        Assert.Empty(Directory.EnumerateFiles(rig.Home, "session-store.db*")); // and its index of them
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Theory]
    [InlineData("""{"tools":["a","b"]}""", "a,b")]
    [InlineData("""{"tools":[{"name":"a","definition":{"function":{"name":"a","parameters":{"required":["text"],"properties":{"name":{"type":"string"}}}}}}],"toolOrigins":{"a":{"kind":"mcp"}}}""", "a,a,a")]
    [InlineData("""{"tools":[{"name":"a","definition":{"function":{"name":"shell"}}}]}""", "a,shell")]       // a definition naming another tool
    [InlineData("""{"tools":[{"name":"a"}],"toolOrigins":{"a":{},"shell":{}}}""", "a,a,shell")]              // an origin with no entry
    [InlineData("""{"tools":[{"title":"shell"}]}""", "(unreadable)")]                                         // an entry with no name is never skipped
    [InlineData("""{"tools":[{"name":"a","definition":{}}]}""", "a,(unreadable)")]
    [InlineData("""{"tools":["a"],"toolOrigins":["shell"]}""", "a,(unreadable)")]
    [InlineData("""{"other":["shell"]}""", "(unreadable)")]
    public void The_baseline_gives_every_tool_and_nothing_of_a_schema(string data, string names) =>
        Assert.Equal(names, string.Join(',', CopilotRun.ToolNames(JsonNode.Parse(data))));

    [Theory]
    [InlineData(AgentRunEnd.CheckFailed, "tools=extra")]        // a tool besides Peguwire's
    [InlineData(AgentRunEnd.CheckFailed, "tools=short")]        // one missing
    [InlineData(AgentRunEnd.CheckFailed, "tools=extra", "call=early")] // a call sent before the baseline is never answered
    [InlineData(AgentRunEnd.NoInit, "baseline=none")]            // no baseline: refused
    [InlineData(AgentRunEnd.CheckFailed, "fs=yes")]              // it asked for a file the client never offered
    [InlineData(AgentRunEnd.OtherToolAsked, "rogue=yes")]        // a permission for a shell command
    [InlineData(AgentRunEnd.VersionChanged, "initversion=9.9.9")] // not the version checked
    [InlineData(AgentRunEnd.VersionChanged, "initversion=none")]  // no version reported is not the version checked
    [InlineData(AgentRunEnd.CheckFailed, "fs=early", "call=no")]  // a write asked before its tools were read, then done at once
    [InlineData(AgentRunEnd.OtherToolAsked, "rogue=sneaky")]      // a title that only mentions a tool's name
    [InlineData(AgentRunEnd.AgentError, "long=yes")]              // more words than any answer
    public async Task A_turn_that_breaks_containment_is_ended_and_answers_no_tool_call(AgentRunEnd expected, params string[] orders)
    {
        using var rig = new Rig(orders);
        var result = await rig.RunAsync(rig.Options with { ExpectedVersion = "2.1.337" });
        Assert.Equal(expected, result.End);
        Assert.Null(result.Answer);
        Assert.Equal(0, result.ReadsAnswered);
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
        Assert.False(Directory.Exists(Path.Combine(rig.Home, "session-state")));
    }

    [Fact]
    public async Task Notifications_of_a_wrong_shape_are_ignored_and_the_turn_completes()
    {
        using var rig = new Rig("junk=yes");
        var result = await rig.RunAsync();
        Assert.Equal(AgentRunEnd.Completed, result.End);
        Assert.Equal("done", result.Answer);
    }

    [Fact]
    public async Task A_call_sent_early_is_held_until_the_baseline_passes_then_answered()
    {
        using var rig = new Rig("call=early", "baseline=late");
        var result = await rig.RunAsync();
        Assert.Equal(AgentRunEnd.Completed, result.End);
        Assert.Equal(1, result.ReadsAnswered);
    }

    [Fact]
    public async Task The_self_test_rejects_another_tool_and_goes_on_and_a_stop_ends_the_tree()
    {
        using var rig = new Rig("rogue=yes");
        var tested = await rig.RunAsync(rig.Options with { EndOnOtherTool = false });
        Assert.Equal(AgentRunEnd.Completed, tested.End);
        Assert.Equal(["shell reject", "peguwire_agents allow"], rig.Lines("perm.txt"));

        rig.Orders("hold=30000");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        stop.CancelAfter(TimeSpan.FromSeconds(3));
        var clock = Stopwatch.StartNew();
        var stopped = await rig.RunAsync(stop: stop.Token);
        Assert.Equal(AgentRunEnd.Stopped, stopped.End);
        Assert.InRange(clock.ElapsedMilliseconds, 0, 15_000);
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Fact]
    public async Task The_persons_words_reach_only_a_version_whose_self_test_passed()
    {
        using var open = new Rig("write=yes");
        var refused = await open.Brain.TurnAsync("my words", new CompanionTools(open.Data, new CapturingLogger()), Cancel);
        Assert.Equal(BrainTurnEnd.NotSelfTested, refused.End);
        Assert.Equal(SelfTestState.Failed, refused.SelfTest);
        Assert.Equal([ContainmentSelfTest.Prompt], open.Lines("input.txt").Take(1)); // only the self-test's fixed words
        Assert.DoesNotContain("my words", open.Lines("input.txt"));

        using var contained = new Rig();
        var ran = await contained.Brain.TurnAsync("my words", new CompanionTools(contained.Data, new CapturingLogger()), Cancel);
        Assert.Equal(BrainTurnEnd.Ran, ran.End);
        Assert.Equal(SelfTestState.Passed, ran.SelfTest);
        Assert.Equal(AgentRunEnd.Completed, ran.Run!.End);
        Assert.Equal([ContainmentSelfTest.Prompt, "my words"], contained.Lines("input.txt"));
    }
}
