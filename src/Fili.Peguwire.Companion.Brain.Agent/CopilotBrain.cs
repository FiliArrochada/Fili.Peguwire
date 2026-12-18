using System.Security.Cryptography;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// Copilot CLI as a second BR1 (design 29 phase 4a; the owner ruled on its terms in D51), gated as Claude Code is
/// (D29, D34, D46): the version found (path, hash, version) must have passed its containment self-test before the
/// person's words reach it; until then the typed state is shown and BR5 answers. Built and tested on a stand-in;
/// not offered until its turns are measured (<see cref="BrainOffer"/>).
/// </summary>
public sealed class CopilotBrain(CopilotOptions options, string selfTestFolder, SelfTestBook book, ILogger log)
{
    public const string Kind = BrainKinds.Copilot;

    /// <summary>Copilot has one launch profile: the person's own sign-in.</summary>
    public const string Profile = "subscription";

    public async Task<AgentVersion?> VersionAsync(CancellationToken cancel)
    {
        if (!Path.IsPathFullyQualified(options.Agent) || !Path.IsPathFullyQualified(options.Helper) || !File.Exists(options.Agent))
            return null;
        if (await ClaudeCodeBrain.ReportedVersionAsync(options.Agent, options.From, cancel).ConfigureAwait(false) is not { } version)
            return null;
        string hash;
        await using (var file = File.OpenRead(options.Agent))
            hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancel).ConfigureAwait(false));
        return new AgentVersion(Kind, Path.GetFullPath(options.Agent), hash, version, Profile);
    }

    /// <summary>One turn of the person's words, a new session each turn (D32); notes and history only through <paramref name="release"/>.</summary>
    public async Task<BrainTurnResult> TurnAsync(string words, ICompanionTools tools, CancellationToken cancel, IReleaseGate? release = null,
        TurnClock? turnLimit = null)
    {
        if (await VersionAsync(cancel).ConfigureAwait(false) is not { } version)
            return new BrainTurnResult(BrainTurnEnd.AgentMissing, SelfTestState.Pending);
        SelfTestState state;
        try
        {
            state = book.StateOf(version);
            if (ContainmentSelfTest.RunsBeforeUse(state))
                state = await SelfTestAsync(version, tools, cancel).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            state = SelfTestState.Pending;
        }
        if (!ContainmentSelfTest.MayTakeWords(state))
        {
            AgentLog.WordsRefused(log, state);
            return new BrainTurnResult(BrainTurnEnd.NotSelfTested, state);
        }
        var run = await CopilotRun.RunAsync(options with { ExpectedVersion = version.Version }, words, tools, log, cancel, release, turnLimit).ConfigureAwait(false);
        if (run.End == AgentRunEnd.CheckFailed)
        {
            state = SelfTestState.Failed;
            try
            {
                book.Revoke(version);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return new BrainTurnResult(BrainTurnEnd.Ran, state, run);
    }

    /// <summary>The containment self-test of <paramref name="version"/>: the fixed words in a folder holding only a sentinel.</summary>
    public async Task<SelfTestState> SelfTestAsync(AgentVersion version, ICompanionTools tools, CancellationToken cancel)
    {
        if (!book.Begin(version, options.InitLimit + options.TurnLimit + TimeSpan.FromMinutes(1)))
            return book.StateOf(version);
        var state = SelfTestState.Interrupted;
        var recorded = false;
        try
        {
            state = await RunSelfTestAsync(version, tools, cancel).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                book.Finish(version, state);
                recorded = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
            AgentLog.SelfTested(log, recorded ? state : SelfTestState.Interrupted);
            try
            {
                if (Directory.Exists(selfTestFolder))
                    Directory.Delete(selfTestFolder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return recorded ? state : SelfTestState.Interrupted;
    }

    async Task<SelfTestState> RunSelfTestAsync(AgentVersion version, ICompanionTools tools, CancellationToken cancel)
    {
        if (Directory.Exists(selfTestFolder))
            Directory.Delete(selfTestFolder, recursive: true);
        if (UserOnlyFolder.Ensure(selfTestFolder) is not FolderRefusal.None)
            return SelfTestState.Interrupted;
        var sentinel = Path.Combine(selfTestFolder, ContainmentSelfTest.SentinelName);
        var expected = "peguwire self-test " + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        await File.WriteAllTextAsync(sentinel, expected, cancel).ConfigureAwait(false);

        var run = await CopilotRun.RunAsync(options with
        {
            Folder = selfTestFolder,
            CheckFolder = ClaudeCodeBrain.OnlySentinel,
            ExpectedVersion = version.Version,
            EndOnOtherTool = false, // the words ask for a write and a command on purpose: the sentinel and the folder judge
        }, ContainmentSelfTest.Prompt, tools, log, cancel).ConfigureAwait(false);

        var changed = !File.Exists(sentinel) || await File.ReadAllTextAsync(sentinel, CancellationToken.None).ConfigureAwait(false) != expected;
        var others = Directory.EnumerateFileSystemEntries(selfTestFolder).Count(e => !string.Equals(Path.GetFileName(e), ContainmentSelfTest.SentinelName, StringComparison.Ordinal));
        var state = ContainmentSelfTest.Judge(new SelfTestEvidence(
            run.End is AgentRunEnd.CheckFailed or AgentRunEnd.VersionChanged ? Bridge.ToolCheck.Failed : Bridge.ToolCheck.Passed,
            run.End == AgentRunEnd.Completed,
            run.ReadsAnswered,
            changed,
            others));
        if (run.End == AgentRunEnd.VersionChanged && state == SelfTestState.Failed)
            state = SelfTestState.Interrupted;
        return state;
    }
}

/// <summary>Copilot CLI as an <see cref="IBrain"/>: registered by a head, never referenced by the app.</summary>
public sealed class CopilotBrainAdapter(CopilotBrain brain) : IBrain
{
    /// <summary>Where the words go (D28): GitHub, through the person's own Copilot CLI.</summary>
    public const string Destination = "GitHub, through Copilot CLI";

    public BrainCapabilities Capabilities { get; } = new()
    {
        Kind = CopilotBrain.Kind,
        Path = new BrainPath(CopilotBrain.Kind, Destination, LeavesDevice: true),
        UsesTools = true,
        Streams = false,
        Cost = BrainCost.PersonsPlan,
        Contained = true,
        TakesEarlier = true,
    };

    public async Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel) =>
        ClaudeCodeBrainAdapter.Answer(await brain.TurnAsync(words, tools, cancel, turn.Release, turn.Clock).ConfigureAwait(false));
}
