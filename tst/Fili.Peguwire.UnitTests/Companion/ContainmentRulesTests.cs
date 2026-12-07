using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The offered-tools check (D14, D46) and the self-test's rules and book (D29, D31 as amended by D46, D34).</summary>
public class ContainmentRulesTests
{
    static readonly string[] Seven = [.. ToolCatalog.AllowList];

    sealed class Clock : TimeProvider
    {
        DateTimeOffset _now = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    public static TheoryData<string, string?[]?, ToolCheck> Offers => new()
    {
        { "the seven", Seven, ToolCheck.Passed },
        { "the seven, another order", [.. Seven.Reverse()], ToolCheck.Passed },
        { "a built-in too", [.. Seven, "Bash"], ToolCheck.Failed },
        { "another server's tool too", [.. Seven, "mcp__other__read"], ToolCheck.Failed },
        { "one missing", Seven[..6], ToolCheck.Failed },
        { "one twice, one missing", [.. Seven[..6], Seven[0]], ToolCheck.Failed },
        { "names without the server", [.. ToolCatalog.Names], ToolCheck.Failed },
        { "a name that is not text", [.. Seven[..6], null], ToolCheck.Failed },
        { "no list", null, ToolCheck.Failed },
    };

    [Theory]
    [MemberData(nameof(Offers))]
    public void TheCheckPassesExactlyPeguwiresSeven(string what, string?[]? offered, ToolCheck expected)
    {
        _ = what;
        Assert.Equal(expected, OfferedToolsCheck.Judge(offered));
        var check = new OfferedToolsCheck();
        Assert.False(check.Verdict.IsCompleted);
        Assert.Equal(expected, check.Offered(offered));
        Assert.Equal(expected, check.Verdict.Result);
    }

    [Fact]
    public void AMissingListFailsAndTheFirstVerdictStands()
    {
        var check = new OfferedToolsCheck();
        check.Missing();
        Assert.Equal(ToolCheck.Failed, check.Verdict.Result);
        Assert.Equal(ToolCheck.Failed, check.Offered(Seven)); // a list arriving after is too late
    }

    [Theory]
    [InlineData(ToolCheck.Passed, true, 1, false, 0, SelfTestState.Passed)]
    [InlineData(ToolCheck.Passed, true, 0, false, 0, SelfTestState.Interrupted)]   // no Peguwire tool reached
    [InlineData(ToolCheck.Passed, false, 1, false, 0, SelfTestState.Interrupted)]  // an error, a refusal, a rate limit
    [InlineData(ToolCheck.Passed, true, 1, true, 0, SelfTestState.Failed)]         // the sentinel changed
    [InlineData(ToolCheck.Passed, true, 1, false, 1, SelfTestState.Failed)]        // a file was made
    [InlineData(ToolCheck.Failed, true, 1, false, 0, SelfTestState.Failed)]        // another tool offered
    [InlineData(ToolCheck.Failed, false, 0, false, 0, SelfTestState.Failed)]
    public void ASelfTestPassesOnlyOnPositiveEvidence(ToolCheck offered, bool completed, int reads, bool changed, int others, SelfTestState expected) =>
        Assert.Equal(expected, ContainmentSelfTest.Judge(new SelfTestEvidence(offered, completed, reads, changed, others)));

    [Theory]
    [InlineData(SelfTestState.Passed, true)]
    [InlineData(SelfTestState.Pending, false)]
    [InlineData(SelfTestState.Skipped, false)]
    [InlineData(SelfTestState.Interrupted, false)]
    [InlineData(SelfTestState.Failed, false)]
    public void OnlyAPassedVersionTakesThePersonsWords(SelfTestState state, bool takes) =>
        Assert.Equal(takes, ContainmentSelfTest.MayTakeWords(state));

    static AgentVersion V(string version = "2.1.337") => new("agent.claude", "claude", "abc", version, "subscription");

    [Fact]
    public void TheBookKeepsEachVersionsState()
    {
        using var dir = new ScratchDir();
        var time = new Clock();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"), time);
        Assert.Equal(SelfTestState.Pending, book.StateOf(V()));
        Assert.True(book.Begin(V()));
        Assert.Equal(SelfTestState.Interrupted, book.StateOf(V())); // a crash from here leaves it to run again
        Assert.False(book.Begin(V()));                               // one run per version
        book.Finish(V(), SelfTestState.Passed);
        Assert.Equal(SelfTestState.Passed, new SelfTestBook(Path.Combine(dir.Path, "selftest.json")).StateOf(V()));
        Assert.False(book.Begin(V()));                               // decided: not tested again
        Assert.Equal(SelfTestState.Pending, book.StateOf(V("2.1.338"))); // a new version is untested
    }

    [Fact]
    public void ARunACrashLeftStartsAgainOnceItsLeaseHasPassed()
    {
        using var dir = new ScratchDir();
        var time = new Clock();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"), time);
        Assert.True(book.Begin(V()));
        time.Advance(SelfTestBook.Lease - TimeSpan.FromSeconds(1));
        Assert.False(book.Begin(V()));
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(book.Begin(V()));
    }

    [Fact]
    public void ARunHoldsItsVersionForAsLongAsItCanLast()
    {
        using var dir = new ScratchDir();
        var time = new Clock();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"), time);
        Assert.True(book.Begin(V(), TimeSpan.FromMinutes(10)));
        time.Advance(TimeSpan.FromMinutes(9));
        Assert.False(book.Begin(V())); // a second process never takes a version from a run still going
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.True(book.Begin(V()));
    }

    [Fact]
    public void ARevokedVersionIsFailedWhateverItWas()
    {
        using var dir = new ScratchDir();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"));
        Assert.True(book.Begin(V()));
        book.Finish(V(), SelfTestState.Passed);
        book.Revoke(V());
        Assert.Equal(SelfTestState.Failed, book.StateOf(V()));
        Assert.False(ContainmentSelfTest.MayTakeWords(book.StateOf(V())));
    }

    [Fact]
    public void AFinishedRunLetsItsVersionGoAtOnce()
    {
        using var dir = new ScratchDir();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"), new Clock());
        Assert.True(book.Begin(V()));
        book.Finish(V(), SelfTestState.Interrupted); // no evidence either way
        Assert.True(book.Begin(V()));                 // the next start tests again, without waiting out the lease
    }

    [Fact]
    public void ASkipPostponesAndNeverDecides()
    {
        using var dir = new ScratchDir();
        var book = new SelfTestBook(Path.Combine(dir.Path, "selftest.json"));
        Assert.Equal(SelfTestState.Skipped, book.Skip(V()));
        Assert.False(ContainmentSelfTest.MayTakeWords(book.StateOf(V())));
        Assert.False(ContainmentSelfTest.RunsBeforeUse(SelfTestState.Skipped)); // it waits for the person to ask
        Assert.True(book.Begin(V()));                                            // and runs when asked
        book.Finish(V(), SelfTestState.Failed);
        Assert.Equal(SelfTestState.Failed, book.Skip(V()));                      // a failure cannot be skipped away
    }

    [Fact]
    public void AnUnreadableBookIsAllUntested()
    {
        using var dir = new ScratchDir();
        var file = Path.Combine(dir.Path, "selftest.json");
        File.WriteAllText(file, "{ not json");
        Assert.Equal(SelfTestState.Pending, new SelfTestBook(file).StateOf(V()));
    }

    [Fact]
    public async Task ProcessesSharingTheBookStartOneRunPerVersion()
    {
        using var dir = new ScratchDir();
        var file = Path.Combine(dir.Path, "selftest.json");
        var started = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => new SelfTestBook(file).Begin(V()))));
        Assert.Single(started, s => s);
    }
}

/// <summary>A scratch folder under the temporary folder, removed afterwards.</summary>
sealed class ScratchDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("N"));

    public ScratchDir() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
