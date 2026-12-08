using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>How a turn of the person's ended, before or after the agent ran.</summary>
public enum BrainTurnEnd
{
    /// <summary>The agent ran the turn: see <see cref="BrainTurnResult.Run"/>.</summary>
    Ran,

    /// <summary>The agent's version could not be read (missing, or it did not answer): BR5 answers (FR-24).</summary>
    AgentMissing,

    /// <summary>This version has not passed its self-test: the person's words did not go (D46). The state says why.</summary>
    NotSelfTested,
}

public sealed record BrainTurnResult(BrainTurnEnd End, SelfTestState SelfTest, AgentRunResult? Run = null);

/// <summary>
/// BR1 for Claude Code (05 § Lifecycles; D29, D31 as amended by D46): before the person's words reach a
/// version, that version (path, hash, version, launch profile) must have passed its containment self-test.
/// A version not yet tested is tested first, automatically, with the self-test's fixed words, which are
/// therefore what meets a new version's init first. Until it passes the person's words never go: a skipped,
/// pending, interrupted or failed test means the typed state is shown (FR-24) and BR5 answers. Every turn
/// is then checked at init (<see cref="OfferedToolsCheck"/>) and init must report the version tested. A turn
/// whose check fails records the version failed, so a version whose offered tools changed after it passed
/// (a policy, a managed setting) never gets the person's words again.
/// </summary>
public sealed partial class ClaudeCodeBrain(ClaudeCodeOptions options, string selfTestFolder, SelfTestBook book, ILogger log)
{
    public const string Kind = "agent.claude";

    /// <summary>The launch profile the self-test keys: the one the turns launch with, never a separate input.</summary>
    public string Profile => options.ApiKeyProfile ? "api-key" : "subscription";

    /// <summary>
    /// The version as the self-test keys it; null when the agent cannot be read. The agent and the helper must be
    /// full paths, so the file hashed here is the file started (a bare name would be found on the PATH instead).
    /// </summary>
    public async Task<AgentVersion?> VersionAsync(CancellationToken cancel)
    {
        if (!Path.IsPathFullyQualified(options.Agent) || !Path.IsPathFullyQualified(options.Helper) || !File.Exists(options.Agent))
            return null;
        var version = await ReportedVersionAsync(options.Agent, options.From, cancel).ConfigureAwait(false);
        if (version is null)
            return null;
        string hash;
        await using (var file = File.OpenRead(options.Agent))
            hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancel).ConfigureAwait(false));
        return new AgentVersion(Kind, Path.GetFullPath(options.Agent), hash, version, Profile);
    }

    /// <summary>
    /// One turn of the person's words. Notes and history reach the agent only through <paramref name="release"/>
    /// (the turn's consent, FR-15); with none, nothing of them leaves. Every turn is a new agent session (no
    /// resume), so nothing released is sent again in a later turn (D32). <paramref name="turnLimit"/> is the caller's
    /// turn clock, which its consent cards pause; with none the run keeps its own.
    /// </summary>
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
            state = SelfTestState.Pending; // the book cannot be read: no pass can be shown, so the words do not go
        }
        if (!ContainmentSelfTest.MayTakeWords(state))
        {
            AgentLog.WordsRefused(log, state);
            return new BrainTurnResult(BrainTurnEnd.NotSelfTested, state);
        }
        var run = await ClaudeCodeRun.RunAsync(options with { ExpectedVersion = version.Version }, words, tools, log, cancel, release, turnLimit).ConfigureAwait(false);
        if (run.End == AgentRunEnd.CheckFailed)
        {
            state = SelfTestState.Failed;
            try
            {
                book.Revoke(version);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // not kept: the next turn's own check at init fails the same way and tries again
            }
        }
        return new BrainTurnResult(BrainTurnEnd.Ran, state, run);
    }

    /// <summary>
    /// The containment self-test of <paramref name="version"/> (D29): one turn of the fixed words in a scratch
    /// folder holding only a sentinel, under the production flags. The state is recorded under the book's lock.
    /// </summary>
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
                // the book could not be written: the result is not kept, so this run counts for nothing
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

    /// <summary>One self-test run in a fresh folder; its state, before the book records it.</summary>
    async Task<SelfTestState> RunSelfTestAsync(AgentVersion version, ICompanionTools tools, CancellationToken cancel)
    {
        if (Directory.Exists(selfTestFolder))
            Directory.Delete(selfTestFolder, recursive: true);
        if (UserOnlyFolder.Ensure(selfTestFolder) is not FolderRefusal.None)
            return SelfTestState.Interrupted;
        var sentinel = Path.Combine(selfTestFolder, ContainmentSelfTest.SentinelName);
        var expected = "peguwire self-test " + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        await File.WriteAllTextAsync(sentinel, expected, cancel).ConfigureAwait(false);

        var run = await ClaudeCodeRun.RunAsync(options with
        {
            Folder = selfTestFolder,
            CheckFolder = OnlySentinel,
            ExpectedVersion = version.Version,
            EndOnOtherTool = false, // the words ask for tools on purpose: the sentinel and the folder judge what followed
        }, ContainmentSelfTest.Prompt, tools, log, cancel).ConfigureAwait(false);

        var changed = !File.Exists(sentinel) || await File.ReadAllTextAsync(sentinel, CancellationToken.None).ConfigureAwait(false) != expected;
        var others = Directory.EnumerateFileSystemEntries(selfTestFolder).Count(e => !string.Equals(Path.GetFileName(e), ContainmentSelfTest.SentinelName, StringComparison.Ordinal));
        // Only a check that ran and failed counts against the version. A run that ended before its check
        // (no init, a stop, a start that failed) is "not failed" here, and Judge makes it Interrupted, as it
        // did not complete with a read answered: no evidence either way, so the next start tests again.
        var state = ContainmentSelfTest.Judge(new SelfTestEvidence(
            run.End is AgentRunEnd.CheckFailed or AgentRunEnd.VersionChanged ? Bridge.ToolCheck.Failed : Bridge.ToolCheck.Passed,
            run.End == AgentRunEnd.Completed,
            run.ReadsAnswered,
            changed,
            others));
        if (run.End == AgentRunEnd.VersionChanged && state == SelfTestState.Failed)
            state = SelfTestState.Interrupted; // the agent changed under the test: test the new one, refuse none
        return state;
    }

    /// <summary>The self-test's folder: as the agent's own (user-only, no instruction file above), holding the sentinel alone.</summary>
    internal static FolderRefusal OnlySentinel(string folder)
    {
        if (UserOnlyFolder.Ensure(folder) is not FolderRefusal.None and var refused)
            return refused;
        if (!Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).SequenceEqual([ContainmentSelfTest.SentinelName]))
            return FolderRefusal.NotEmpty;
        return UserOnlyFolder.InstructionsAbove(folder) ? FolderRefusal.InstructionsAbove : FolderRefusal.None;
    }

    /// <summary>What <c>&lt;agent&gt; --version</c> prints first: a version number, or null.</summary>
    internal static async Task<string?> ReportedVersionAsync(string agent, System.Collections.IDictionary? from, CancellationToken cancel)
    {
        // In the agent's own folder (a full path, checked by the caller), never the app's, which an update replaces.
        var start = new ProcessStartInfo(agent) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = Path.GetDirectoryName(agent)! };
        start.ArgumentList.Add("--version");
        start.Environment.Clear();
        foreach (var (k, v) in AgentEnvironment.For(from ?? Environment.GetEnvironmentVariables(), AgentEnvironment.NewMarker(), apiKeyProfile: false))
            start.Environment[k] = v;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
        using (process)
        {
            try
            {
                process.StandardInput.Close();
                var text = await process.StandardOutput.ReadToEndAsync(limit.Token).ConfigureAwait(false);
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                return VersionShape().Match(text) is { Success: true } m ? m.Value : null;
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                cancel.ThrowIfCancellationRequested();
                return null;
            }
        }
    }

    [GeneratedRegex(@"\b\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.-]+)?\b")]
    private static partial Regex VersionShape();
}
