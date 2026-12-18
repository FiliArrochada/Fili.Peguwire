using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion.Brains;

/// <summary>The brain kinds, frozen once published (stored with each conversation and in settings).</summary>
public static class BrainKinds
{
    /// <summary>BR5: answers from code, on this device.</summary>
    public const string Br5 = "br5";

    /// <summary>Claude Code, through the desktop head.</summary>
    public const string Claude = "agent.claude";

    /// <summary>Copilot CLI over ACP, through the desktop head.</summary>
    public const string Copilot = "agent.copilot";

    /// <summary>BR3: a model server the person runs, over the OpenAI-compatible API.</summary>
    public const string Server = "model.server";

    /// <summary>BR2: a provider reached with the person's own key, over the OpenAI-compatible API.</summary>
    public const string Keyed = "model.key";

    /// <summary>BR6: a model on this device, run by Peguwire (ADR-0032).</summary>
    public const string Local = "model.local";
}

/// <summary>
/// Which brains may be offered (NFR-2, design 29 phase 4): a kind whose turns were measured within the latency
/// budget, over at least 20 turns (Claude Code, the model server). BR5 and the scripted brain answer from code and
/// are always offered. Copilot (measured 2026-12-15: its first text came a second late, D72) stays unoffered. BR2 is offered by the owner's decision
/// (2026-12-08) though it missed the budget on a free-tier key, the provider's queueing: its declaration says it may
/// be slow (<see cref="MaySlow"/>). BR6 (ADR-0032) is built but not offered: no model within
/// 2.5 GB passed S1, and the owner stopped it there (D70).
/// </summary>
public static class BrainOffer
{
    static readonly HashSet<string> OfferedKinds = new(StringComparer.Ordinal) { BrainKinds.Claude, BrainKinds.Server, BrainKinds.Keyed };

    public static bool Offered(string kind) => OfferedKinds.Contains(kind);

    /// <summary>Offered without meeting NFR-2's budget everywhere: its declaration says its answers may be slow.</summary>
    public static bool MaySlow(string kind) => kind == BrainKinds.Keyed;
}

/// <summary>Who pays for a brain's turns, as its declaration says (FR-10).</summary>
public enum BrainCost
{
    /// <summary>Nothing: it runs here, from code (BR5).</summary>
    None,

    /// <summary>The person's own plan with the provider (an agent signed in with a subscription).</summary>
    PersonsPlan,

    /// <summary>The person's own API key, billed per use.</summary>
    PersonsKey,
}

/// <summary>
/// A brain's declaration (FR-10), shown in Settings › Companion before it is chosen: what it can do, where the
/// person's words and data go, who pays and how it is contained. Nothing here is a guess about a provider.
/// </summary>
public sealed record BrainCapabilities
{
    /// <summary>Its kind, frozen once published (stored with each conversation): <c>br5</c>, <c>agent.claude</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>The path its data takes (D28): its destination, and whether it leaves the device.</summary>
    public required BrainPath Path { get; init; }

    /// <summary>It calls Peguwire's tools (otherwise it answers from code).</summary>
    public bool UsesTools { get; init; }

    /// <summary>Its answer arrives in pieces while it is written.</summary>
    public bool Streams { get; init; }

    public BrainCost Cost { get; init; }

    /// <summary>It runs as a contained process whose offered tools are checked each turn (phase 1).</summary>
    public bool Contained { get; init; }

    /// <summary>
    /// It is given the conversation's earlier questions and answers with each new question (D77,
    /// <see cref="Turns.EarlierTurns"/>), so a follow-up means something. Off for BR5, which matches the words
    /// themselves, and for BR6, whose fact check traces every name to this turn's tools.
    /// </summary>
    public bool TakesEarlier { get; init; }
}

/// <summary>Why a turn gave no answer (FR-24): a typed state, said in words by the view, never a provider's message.</summary>
public enum BrainFailure
{
    None,

    /// <summary>The brain's program is missing or did not answer.</summary>
    Missing,

    /// <summary>This version has not passed its containment self-test: the words did not go.</summary>
    NotSelfTested,

    /// <summary>The path's consent is off, or its destination changed: the words did not go (D28).</summary>
    PathOff,

    /// <summary>The brain ended the turn with an error of its own (signed out, a limit, a refusal).</summary>
    BrainError,

    /// <summary>Containment ended it: other tools offered, another version, no start report, a tool off the list.</summary>
    Contained,

    /// <summary>It could not be started, or its folder was refused.</summary>
    StartFailed,

    /// <summary>The turn ran past its limit (FR-33).</summary>
    TimedOut,

    /// <summary>The person stopped it (FR-17).</summary>
    Stopped,

    /// <summary>The provider refused for its rate limit or quota (S2: a 429): said as such, with the reset if it gave one.</summary>
    QuotaUsed,

    /// <summary>
    /// The answer named something this turn's tools did not show (BR6's fact check, D55, D56): nothing of it is
    /// shown, and BR5 answers beside it.
    /// </summary>
    Unchecked,
}

/// <summary>
/// A turn's answer: its text for the person's eyes, or why there is none, and what the brain reported it cost.
/// <paramref name="ResetsAt"/> is when a <see cref="BrainFailure.QuotaUsed"/> lifts, only if the provider said so.
/// </summary>
public sealed record BrainAnswer(BrainFailure Failure, string? Text = null, ReportedUsage? Usage = null, DateTimeOffset? ResetsAt = null)
{
    public bool Answered => Failure == BrainFailure.None;
}

/// <summary>
/// One brain (ADR-0025): BR5 in the app, Claude Code through the desktop head. A turn takes the person's words,
/// Peguwire's tools and the turn (its clock and release gate) and returns the answer; it never writes the store
/// and never touches a terminal. Cancelling <c>cancel</c> is the stop (FR-17): the turn ends as
/// <see cref="BrainFailure.Stopped"/> or throws <see cref="OperationCanceledException"/>.
/// </summary>
public interface IBrain
{
    BrainCapabilities Capabilities { get; }

    Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel);
}
