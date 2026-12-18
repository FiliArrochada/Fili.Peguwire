using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// Claude Code as an <see cref="IBrain"/> (16 § 3a): the desktop head registers it, so the app never references
/// this project. Every turn goes through <see cref="ClaudeCodeBrain"/>: the self-test gate, containment, a new
/// session each turn.
/// </summary>
public sealed class ClaudeCodeBrainAdapter(ClaudeCodeBrain brain) : IBrain
{
    /// <summary>Where the words go: Anthropic, through the person's own Claude Code (D28: the path's destination).</summary>
    public const string Destination = "Anthropic, through Claude Code";

    public BrainCapabilities Capabilities { get; } = new()
    {
        Kind = ClaudeCodeBrain.Kind,
        Path = new BrainPath(ClaudeCodeBrain.Kind, Destination, LeavesDevice: true),
        UsesTools = true,
        Streams = false,
        Cost = brain.Profile == "api-key" ? BrainCost.PersonsKey : BrainCost.PersonsPlan,
        Contained = true,
        TakesEarlier = true,
    };

    public async Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel)
    {
        var result = await brain.TurnAsync(words, tools, cancel, turn.Release, turn.Clock).ConfigureAwait(false);
        return Answer(result);
    }

    internal static BrainAnswer Answer(BrainTurnResult result) => result switch
    {
        { End: BrainTurnEnd.AgentMissing } => new(BrainFailure.Missing),
        { End: BrainTurnEnd.NotSelfTested } => new(BrainFailure.NotSelfTested),
        { Run: { End: AgentRunEnd.Completed, Answer: { } text } run } => new(BrainFailure.None, text, run.Usage),
        { Run: { } run } => new(FailureOf(run.End), Usage: run.Usage),
        _ => new(BrainFailure.Missing),
    };

    static BrainFailure FailureOf(AgentRunEnd end) => end switch
    {
        AgentRunEnd.Completed or AgentRunEnd.AgentError => BrainFailure.BrainError, // completed with no text counts as an error
        AgentRunEnd.CheckFailed or AgentRunEnd.NoInit or AgentRunEnd.VersionChanged or AgentRunEnd.OtherToolAsked => BrainFailure.Contained,
        AgentRunEnd.FolderRefused or AgentRunEnd.StartFailed => BrainFailure.StartFailed,
        AgentRunEnd.TimedOut => BrainFailure.TimedOut,
        AgentRunEnd.Stopped => BrainFailure.Stopped,
        _ => BrainFailure.BrainError,
    };
}
