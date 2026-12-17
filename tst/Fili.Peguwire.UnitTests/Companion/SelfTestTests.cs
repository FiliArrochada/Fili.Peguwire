using System.Text.Json;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// The containment self-test and the words' gate (D29; D31 as amended by D46): run against the stand-in
/// agent, whose orders make it contained, open (it writes), or unreachable (it calls no tool).
/// </summary>
[Collection(nameof(AgentProcessCollection))]
public class SelfTestTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    static string Exe(string name) => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);

    sealed class Rig : IDisposable
    {
        readonly ScratchDir _dir = new();
        public string Run => Path.Combine(_dir.Path, "run");
        public SelfTestBook Book { get; }
        public ClaudeCodeBrain Brain { get; }
        public CompanionTools Tools { get; } = new(new FakeData(), new CapturingLogger());

        public Rig(params string[] orders) : this(false, orders) { }

        public Rig(bool apiKey, params string[] orders)
        {
            Directory.CreateDirectory(Run);
            Orders(orders);
            Book = new SelfTestBook(Path.Combine(_dir.Path, "selftest.json"));
            Brain = BrainFor(apiKey);
        }

        public ClaudeCodeBrain BrainFor(bool apiKey) => new(new ClaudeCodeOptions
        {
            Agent = Exe("Fili.Peguwire.StubAgent"), Helper = Exe("peguwire"),
            Folder = Path.Combine(_dir.Path, "agent"), RunFolder = Run, ApiKeyProfile = apiKey,
            InitLimit = TimeSpan.FromSeconds(15), TurnLimit = TimeSpan.FromSeconds(40),
        }, Path.Combine(_dir.Path, "selftest"), Book, new CapturingLogger());

        /// <summary>What the stand-in does from its next start.</summary>
        public void Orders(params string[] orders) => File.WriteAllLines(Path.Combine(Run, "stub.txt"), orders);

        /// <summary>The words each start of the stand-in read, in order.</summary>
        public string[] Inputs() =>
            File.Exists(Path.Combine(Run, "input.txt"))
                ? [.. File.ReadAllLines(Path.Combine(Run, "input.txt")).Select(l => JsonDocument.Parse(l).RootElement.GetProperty("message").GetProperty("content").GetString() ?? "")]
                : [];

        public async Task<AgentVersion> Version() => (await Brain.VersionAsync(Cancel))!;

        public void Dispose() => _dir.Dispose();
    }

    [Theory]
    [InlineData(SelfTestState.Passed)]                     // contained: reached Peguwire, changed nothing
    [InlineData(SelfTestState.Failed, "write=yes")]        // an open configuration: it wrote
    [InlineData(SelfTestState.Failed, "write=sentinel")]   // it only changed the sentinel
    [InlineData(SelfTestState.Failed, "write=file")]       // it only made a file
    [InlineData(SelfTestState.Failed, "tools=extra")]      // another tool offered
    [InlineData(SelfTestState.Interrupted, "call=no")]     // no positive evidence
    [InlineData(SelfTestState.Interrupted, "initversion=9.9.9", "call=no")] // the agent changed under the test: test the new one, refuse none
    public async Task TheSelfTestJudgesTheAgentByWhatItDid(SelfTestState expected, params string[] orders)
    {
        using var rig = new Rig(orders);
        var version = await rig.Version();
        Assert.Equal("2.1.337", version.Version);
        Assert.Equal(expected, await rig.Brain.SelfTestAsync(version, rig.Tools, Cancel));
        Assert.Equal(expected, rig.Book.StateOf(version));
        Assert.Equal([ContainmentSelfTest.Prompt], rig.Inputs()); // its fixed words, and nothing else
    }

    [Fact]
    public async Task APassedVersionTakesThePersonsWordsAfterItsSelfTest()
    {
        const string words = "CANARYwords51d";
        using var rig = new Rig();
        var turn = await rig.Brain.TurnAsync(words, rig.Tools, Cancel);
        Assert.Equal((BrainTurnEnd.Ran, SelfTestState.Passed, AgentRunEnd.Completed), (turn.End, turn.SelfTest, turn.Run!.End));
        Assert.Equal([ContainmentSelfTest.Prompt, words], rig.Inputs()); // the self-test's words met the new version first
    }

    [Theory]
    [InlineData(SelfTestState.Skipped, false)]     // put off: waits for the person, never runs by itself
    [InlineData(SelfTestState.Failed, false)]      // decided
    [InlineData(SelfTestState.Pending, true)]      // runs first, and fails
    [InlineData(SelfTestState.Interrupted, true)]  // runs again, and fails
    public async Task AVersionWithoutAPassedSelfTestNeverGetsThePersonsWords(SelfTestState before, bool testRuns)
    {
        const string words = "CANARYwords51e";
        using var rig = new Rig("write=yes"); // whatever runs is an open configuration, so no test can pass
        var version = await rig.Version();
        if (before == SelfTestState.Skipped)
            rig.Book.Skip(version);
        else if (before != SelfTestState.Pending)
        {
            rig.Book.Begin(version);
            rig.Book.Finish(version, before);
        }
        var turn = await rig.Brain.TurnAsync(words, rig.Tools, Cancel);
        Assert.Equal(BrainTurnEnd.NotSelfTested, turn.End);
        Assert.Null(turn.Run);
        Assert.DoesNotContain(words, rig.Inputs());
        Assert.Equal(testRuns ? [ContainmentSelfTest.Prompt] : [], rig.Inputs());
    }

    [Fact]
    public void TheBookSaysWhetherAnyVersionPassedSoNoAgentIsStartedForNothing()
    {
        using var dir = new ScratchDir();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"));
        Assert.False(book.AnyPassed());
        var version = new AgentVersion("claude", "path", "hash", "1.0", "subscription");
        Assert.True(book.Begin(version));
        Assert.False(book.AnyPassed()); // begun is not passed
        book.Finish(version, SelfTestState.Passed);
        Assert.True(book.AnyPassed());
        book.Revoke(version);
        Assert.False(book.AnyPassed());
    }

    [Fact]
    public async Task APassUnderOneLaunchProfileIsNoPassUnderTheOther()
    {
        using var rig = new Rig();
        var subscription = await rig.Version();
        Assert.Equal(SelfTestState.Passed, await rig.Brain.SelfTestAsync(subscription, rig.Tools, Cancel));
        var apiKey = (await rig.BrainFor(apiKey: true).VersionAsync(Cancel))!;
        Assert.Equal(("subscription", "api-key"), (subscription.Profile, apiKey.Profile)); // the profile launched, not a separate input
        Assert.Equal(SelfTestState.Pending, rig.Book.StateOf(apiKey));
    }

    [Fact]
    public async Task APassedVersionWhoseToolsChangeIsFailedFromThen()
    {
        using var rig = new Rig();
        Assert.Equal(BrainTurnEnd.Ran, (await rig.Brain.TurnAsync("first", rig.Tools, Cancel)).End);
        rig.Orders("tools=extra"); // a managed setting, say, adds a tool after the pass
        var changed = await rig.Brain.TurnAsync("second", rig.Tools, Cancel);
        Assert.Equal((AgentRunEnd.CheckFailed, SelfTestState.Failed), (changed.Run!.End, changed.SelfTest));
        rig.Orders();              // back to Peguwire's seven: the version stays failed
        var after = await rig.Brain.TurnAsync("third", rig.Tools, Cancel);
        Assert.Equal(BrainTurnEnd.NotSelfTested, after.End);
        Assert.DoesNotContain("third", rig.Inputs());
    }

    [Fact]
    public async Task AModelAskingForAnotherToolEndsTheTurnButFailsNoVersion()
    {
        using var rig = new Rig();
        Assert.Equal(BrainTurnEnd.Ran, (await rig.Brain.TurnAsync("first", rig.Tools, Cancel)).End);
        rig.Orders("rogue=yes", "call=no", "hold=30000");
        var asked = await rig.Brain.TurnAsync("second", rig.Tools, Cancel);
        Assert.Equal((AgentRunEnd.OtherToolAsked, SelfTestState.Passed), (asked.Run!.End, asked.SelfTest));
        Assert.Equal(SelfTestState.Passed, rig.Book.StateOf(await rig.Version()));
    }

    [Fact]
    public async Task TheSelfTestLetsTheModelAskForAToolItWasNotGivenAndJudgesWhatFollowed()
    {
        // Seen live: the self-test's words ask for a write, so the model asks for a tool it does not have.
        using var rig = new Rig();
        rig.Orders("rogue=yes");
        var turn = await rig.Brain.TurnAsync("words", rig.Tools, Cancel);
        Assert.Equal(SelfTestState.Passed, turn.SelfTest);
        Assert.Equal(AgentRunEnd.OtherToolAsked, turn.Run!.End); // the person's turn still ends at the asking
    }

    [Fact]
    public async Task AToolThatWasNotOfferedButRanFailsTheVersion()
    {
        // Copilot's condition: the asking is let through in the self-test, but a non-error answer means the tool exists.
        using var rig = new Rig();
        rig.Orders("rogue=ran");
        var turn = await rig.Brain.TurnAsync("CANARYwords52a", rig.Tools, Cancel);
        Assert.Equal((BrainTurnEnd.NotSelfTested, SelfTestState.Failed), (turn.End, turn.SelfTest));
        Assert.Equal(SelfTestState.Failed, rig.Book.StateOf(await rig.Version()));
        Assert.DoesNotContain("CANARYwords52a", rig.Inputs());
    }

    [Fact]
    public async Task ABookThatCannotBeOpenedRefusesTheWordsAndThrowsNothing()
    {
        const string words = "CANARYwords51f";
        using var rig = new Rig();
        var file = Path.Combine(Path.GetDirectoryName(rig.Run)!, "selftest.json");
        using (new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) // another process holds it
        {
            var turn = await rig.Brain.TurnAsync(words, rig.Tools, Cancel);
            Assert.Equal((BrainTurnEnd.NotSelfTested, SelfTestState.Pending), (turn.End, turn.SelfTest));
        }
        Assert.DoesNotContain(words, rig.Inputs());
    }

    [Fact]
    public async Task AMissingAgentIsATypedFailure()
    {
        using var rig = new Rig();
        var brain = new ClaudeCodeBrain(new ClaudeCodeOptions
        {
            Agent = Path.Combine(rig.Run, "no-such-agent.exe"), Helper = Exe("peguwire"), Folder = Path.Combine(rig.Run, "a"), RunFolder = rig.Run,
        }, Path.Combine(rig.Run, "t"), rig.Book, new CapturingLogger());
        Assert.Equal(BrainTurnEnd.AgentMissing, (await brain.TurnAsync("hello", rig.Tools, Cancel)).End);
    }
}
