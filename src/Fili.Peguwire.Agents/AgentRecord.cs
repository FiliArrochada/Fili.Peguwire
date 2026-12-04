using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Agents;

/// <summary>
/// What an agent reported about itself, carried on its terminal as label <see cref="Label"/> (base64 of
/// this JSON, <see cref="ToLabel"/>). Version 1; the names are frozen once published, as every viewer,
/// phone and another computer's included, reads them. Numbers and ids only: never a prompt, a message, a
/// path or any other text the agent wrote. A field left out means "not reported", never zero.
/// </summary>
public sealed record AgentRecord
{
    public const string Label = "peguwire.agent";

    /// <summary>The one record version written and read; another is ignored, not half-read.</summary>
    public const int Version = 1;

    /// <summary>Format version.</summary>
    public int V { get; init; } = Version;

    /// <summary>Rises by one each time the label is set, so a viewer can tell order.</summary>
    public long Seq { get; init; }

    /// <summary>When the label was set, Unix ms.</summary>
    public long At { get; init; }

    /// <summary>Which adapter wrote it: claude, codex, gemini, opencode, copilot.</summary>
    public string? Agent { get; init; }

    /// <summary>The agent's own session or conversation id.</summary>
    public string? Session { get; init; }

    public string? Model { get; init; }

    [JsonConverter(typeof(LenientObject<ContextUse>))]
    public ContextUse? Ctx { get; init; }

    /// <summary>
    /// The session's tokens so far, where the agent says them. Claude says none: its status line's
    /// <c>total_input_tokens</c> is the last request's (<see cref="Ctx"/> holds it).
    /// </summary>
    [JsonConverter(typeof(LenientObject<TokenCounts>))]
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
    /// The reporter saw this session begin (from a start, a clear or a handoff, not a resume): only then is
    /// its first request's context a "fresh" size (D21). Absent otherwise.
    /// </summary>
    public bool? FromStart { get; init; }

    /// <summary>
    /// How the session began, when the reporter saw it begin: the agent's own word (<c>startup</c>,
    /// <c>clear</c>, <c>resume</c>, <c>compact</c>, <c>fork</c>), or <see cref="Origins.Handoff"/> for one
    /// Peguwire started fresh from another (design 22d). Absent when not seen.
    /// </summary>
    public string? Origin { get; init; }

    /// <summary>The session a fresh start replaced, as <see cref="SessionRef"/> writes it (only with <see cref="Origins.Handoff"/>).</summary>
    public string? From { get; init; }

    /// <summary>When the reporter first saw this session, Unix ms.</summary>
    public long? Began { get; init; }

    /// <summary>
    /// The project the session works in, as an id: 16 hex digits of an HMAC of its folder under a salt kept
    /// on that computer beside the reporter (owner, 2026-12-02, D24). The same folder gives the same id on
    /// that computer; the folder cannot be read back or guessed from it. Never the path itself.
    /// </summary>
    public string? Project { get; init; }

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

    [JsonConverter(typeof(LenientList<UsageLimit>))]
    public IReadOnlyList<UsageLimit>? Limits { get; init; }

    /// <summary>When the agent last stopped on a usage limit, Unix ms; cleared by its next turn.</summary>
    public long? RateLimitedAt { get; init; }

    /// <summary>
    /// The working tree the session works in, as an id (design 26, D27): <see cref="ProjectId"/> of the
    /// nearest folder up from <see cref="Project"/>'s that holds <c>.git</c>, so an agent in <c>repo/src</c>
    /// and one in <c>repo</c> share it. Absent outside a repository, and from reporters older than it, whose
    /// <see cref="Project"/> a viewer compares instead. Live only: not kept in the history.
    /// </summary>
    public string? Tree { get; init; }

    /// <summary>
    /// How many times the call failing most often in the current turn has failed (design 27, D28): the same
    /// tool with the same input, counted by the reporter under a key that never leaves the computer. Absent
    /// below 2, and cleared when a turn begins. A viewer reads 3 or more, while the agent works, as "may be
    /// stuck"; never which call it was.
    /// </summary>
    public int? SameFails { get; init; }

    /// <summary>The session's prompt cache, where the agent says it (Claude). Live only: not kept in the history.</summary>
    [JsonConverter(typeof(LenientObject<PromptCache>))]
    public PromptCache? Cache { get; init; }

    /// <summary>The label's value: base64 of the record's JSON.</summary>
    public string ToLabel() => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this, AgentJson.Default.AgentRecord));

    /// <summary>
    /// A label's value read back; null for anything but a <see cref="Version"/> record that names its agent.
    /// A field not of its type reads as not reported, the rest still read; the reader checks ranges.
    /// </summary>
    public static AgentRecord? FromLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(value.Trim()));
            return JsonSerializer.Deserialize(json, AgentJson.Default.AgentRecord) is { V: Version, Agent.Length: > 0 } record ? record : null;
        }
        catch (Exception e) when (e is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>The context window: tokens in it, its size, and the share the agent reports or that follows from both.</summary>
public sealed record ContextUse(long? Used, long? Size, double? Pct)
{
    /// <summary>
    /// Of <see cref="Used"/>, the tokens the last request read from the prompt cache (billed at a fraction
    /// of fresh input), where the agent says them.
    /// </summary>
    public long? CacheRead { get; init; }

    /// <summary>Of <see cref="Used"/>, the tokens the last request wrote to the prompt cache, where the agent says them.</summary>
    public long? CacheWrite { get; init; }

    /// <summary>The tokens the last response put out, where the agent says them.</summary>
    public long? Out { get; init; }

    /// <summary>
    /// The last request and its response together came to more than 200k tokens, as the agent says it (Claude's
    /// <c>exceeds_200k_tokens</c>: a fixed line, whatever the window's size).
    /// </summary>
    public bool? Over200k { get; init; }
}

/// <summary>
/// The prompt cache of the session's main conversation, as the agent says it (Claude's <c>prompt_cache</c>):
/// whether continuing still reads the conversation from the cache, or must write it all again. Live only.
/// </summary>
public sealed record PromptCache
{
    /// <summary>The cached conversation was still within its lifetime at the last response.</summary>
    public bool? Warm { get; init; }

    /// <summary>The cache's lifetime in minutes (5 or 60).</summary>
    public int? Ttl { get; init; }

    /// <summary>When the cached conversation goes cold if no request comes first, Unix ms.</summary>
    public long? ExpiresAt { get; init; }

    /// <summary>Requests of the main conversation this session.</summary>
    public int? Requests { get; init; }

    /// <summary>Of those, the ones that wrote again what the cache already held, with no compaction to explain it.</summary>
    public int? Misses { get; init; }

    /// <summary>Of all input tokens this session, the share read from the cache, 0–1.</summary>
    public double? HitRatio { get; init; }

    /// <summary>Tokens written to the cache this session.</summary>
    public long? Writes { get; init; }

    /// <summary>Tokens the next request writes again if the cache has gone cold by then.</summary>
    public long? Recache { get; init; }
}

public sealed record TokenCounts(long? In, long? Out, long? CacheRead, long? CacheWrite);

/// <summary>One usage window of the account: <c>5h</c>, <c>7d</c>, <c>30d</c> (named from its length).</summary>
public sealed record UsageLimit(string Name, int? Minutes, double? Pct, long? ResetsAt);
