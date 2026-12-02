using System.Text.Json.Serialization;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// What an agent reported about itself, carried on its terminal as label <c>peguwire.agent</c>
/// (base64 of this JSON). Version 1; the names are frozen once published, as every viewer, phone and
/// another computer's included, reads them. Numbers and ids only: never a prompt, a message, a path
/// or any other text the agent wrote. A field left out means "not reported", never zero.
/// </summary>
internal sealed record AgentRecord
{
    public const string Label = "peguwire.agent";

    /// <summary>Format version.</summary>
    public int V { get; init; } = 1;

    /// <summary>Rises by one each time the label is set, so a viewer can tell order.</summary>
    public long Seq { get; init; }

    /// <summary>When the label was set, Unix ms.</summary>
    public long At { get; init; }

    /// <summary>Which adapter wrote it: claude, codex, gemini, opencode, copilot.</summary>
    public string? Agent { get; init; }

    /// <summary>The agent's own session or conversation id.</summary>
    public string? Session { get; init; }

    public string? Model { get; init; }

    public ContextUse? Ctx { get; init; }

    /// <summary>The session's tokens so far, where the agent says them.</summary>
    public TokenCounts? Tokens { get; init; }

    /// <summary>The session's cost in US dollars, where the agent says it.</summary>
    public double? Cost { get; init; }

    /// <summary>
    /// The session's <see cref="Cost"/> when the current turn's prompt went in: the reporter keeps it here,
    /// as it keeps nothing between calls but this record (design 22 D21).
    /// </summary>
    public double? TurnStartCost { get; init; }

    /// <summary>
    /// What the current turn has cost so far, US dollars: <see cref="Cost"/> less <see cref="TurnStartCost"/>,
    /// settling to the turn's cost when it ends. Absent until a prompt was seen with a cost known.
    /// </summary>
    public double? TurnCost { get; init; }

    /// <summary>Turns that ended in this session, as the reporter saw them end (its adapter's turn ends).</summary>
    public int Turns { get; init; }

    /// <summary>
    /// The reporter saw this session begin (Claude's <c>SessionStart</c> from a start or a clear, not a
    /// resume): only then is its first turn's context a "fresh" size (D21). Absent otherwise.
    /// </summary>
    public bool? FromStart { get; init; }

    /// <summary>
    /// How the session began, when the reporter saw it begin: the agent's own word (<c>startup</c>,
    /// <c>clear</c>, <c>resume</c>, <c>compact</c>, <c>fork</c>), or <see cref="Origins.Handoff"/> for one
    /// Peguwire started fresh from another (design 22d). Absent when not seen.
    /// </summary>
    public string? Origin { get; init; }

    /// <summary>The session a fresh start replaced, <c>&lt;agent&gt;:&lt;session&gt;</c> (only with <see cref="Origins.Handoff"/>).</summary>
    public string? From { get; init; }

    /// <summary>When the reporter first saw this session, Unix ms.</summary>
    public long? Began { get; init; }

    /// <summary>
    /// Tokens in the context at the session's first request seen, for a session seen from its start
    /// (<see cref="FromStart"/>): what any request of this agent here sends before work begins, the
    /// "fresh" size (design 22d). Absent otherwise.
    /// </summary>
    public long? BaseCtx { get; init; }

    /// <summary>When the current turn's prompt went in, Unix ms; cleared when the turn ends. Absent for an agent that says no prompt.</summary>
    public long? TurnStart { get; init; }

    /// <summary>Premium requests used in the session (Copilot).</summary>
    public double? Premium { get; init; }

    /// <summary>Compactions seen in this session.</summary>
    public int Compactions { get; init; }

    /// <summary>When the last compaction started, Unix ms.</summary>
    public long? LastCompact { get; init; }

    public IReadOnlyList<UsageLimit>? Limits { get; init; }

    /// <summary>When the agent last stopped on a rate limit, Unix ms; cleared by its next turn.</summary>
    public long? RateLimitedAt { get; init; }
}

/// <summary>The context window: tokens in it, its size, and the share the agent reports or that follows from both.</summary>
internal sealed record ContextUse(long? Used, long? Size, double? Pct)
{
    /// <summary>
    /// Of <see cref="Used"/>, the tokens the last request read from the prompt cache (billed at a fraction
    /// of fresh input), where the agent says them.
    /// </summary>
    public long? CacheRead { get; init; }
}

/// <summary>The <see cref="AgentRecord.Origin"/> words the reporter keeps; each frozen once published.</summary>
internal static class Origins
{
    /// <summary>Started fresh by Peguwire from another session (<see cref="FromVariable"/>).</summary>
    public const string Handoff = "handoff";

    /// <summary>What a session-start event's <c>source</c> may say and be kept.</summary>
    public static readonly IReadOnlySet<string> Sources = new HashSet<string>(["startup", "clear", "resume", "compact", "fork"], StringComparer.Ordinal);

    /// <summary>Origins of a session seen from its very first moment: its first request is a fresh one.</summary>
    public static bool Fresh(string? origin) => origin is "startup" or "clear" or Handoff;

    /// <summary>
    /// The variable Peguwire sets on a terminal it starts fresh from another (<c>&lt;agent&gt;:&lt;session&gt;</c>);
    /// the name is frozen once published.
    /// </summary>
    public const string FromVariable = "PEGUWIRE_FROM";
}

internal sealed record TokenCounts(long? In, long? Out, long? CacheRead, long? CacheWrite);

/// <summary>One usage window of the account: <c>5h</c>, <c>7d</c>, <c>30d</c> (named from its length).</summary>
internal sealed record UsageLimit(string Name, int? Minutes, double? Pct, long? ResetsAt);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AgentRecord))]
[JsonSerializable(typeof(StoredRecord))]
internal sealed partial class RecordJson : JsonSerializerContext;
