using Fili.Peguwire.Agents;
using HerdrNet.Model;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// What an agent's own hooks reported about it (docs/design/22 §I), read from label
/// <c>peguwire.agent</c> (base64 of JSON, record version 1), which the <c>peguwire report</c> command
/// sets. Numbers and ids only. A field the agent did not report is null, never zero: no label means
/// no data, and nothing here is ever guessed from the screen (ADR-0007).
/// </summary>
public sealed record AgentReport
{
    /// <summary>The label the reporter sets (<see cref="AgentRecord.Label"/>).</summary>
    public const string Label = AgentRecord.Label;

    /// <summary>Rises by one each time the label is set.</summary>
    public long Seq { get; init; }

    /// <summary>When the label was set.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>claude, codex, gemini, opencode, copilot.</summary>
    public required string Agent { get; init; }

    public string? Session { get; init; }
    public string? Model { get; init; }

    /// <summary>Tokens in the context window now.</summary>
    public long? ContextUsed { get; init; }

    /// <summary>Of <see cref="ContextUsed"/>, the tokens the last request read from the prompt cache, where the agent says them.</summary>
    public long? ContextCacheRead { get; init; }

    /// <summary>The context window's size in tokens.</summary>
    public long? ContextSize { get; init; }

    /// <summary>How full the context window is, 0–100, as reported or as follows from used and size.</summary>
    public double? ContextPercent { get; init; }

    /// <summary>Of <see cref="ContextUsed"/>, the tokens the last request wrote to the prompt cache.</summary>
    public long? ContextCacheWrite { get; init; }

    /// <summary>The tokens the last response put out.</summary>
    public long? LastOut { get; init; }

    /// <summary>The last request and its response came to more than 200k tokens, as the agent says it.</summary>
    public bool Over200k { get; init; }

    /// <summary>The session's prompt cache, where the agent says it (Claude); null otherwise.</summary>
    public AgentCache? Cache { get; init; }

    public long? TokensIn { get; init; }
    public long? TokensOut { get; init; }
    public long? TokensCacheRead { get; init; }

    /// <summary>The session's cost in US dollars.</summary>
    public double? Cost { get; init; }

    /// <summary>Premium requests used (Copilot).</summary>
    public double? Premium { get; init; }

    /// <summary>Turns the reporter saw end in this session.</summary>
    public int Turns { get; init; }

    /// <summary>
    /// What the turn under way, or else the last one, has cost so far in US dollars (the session's cost
    /// since its prompt; design 22 D21); null where the agent says no cost.
    /// </summary>
    public double? TurnCost { get; init; }

    public int Compactions { get; init; }
    public DateTimeOffset? LastCompact { get; init; }
    public IReadOnlyList<AgentLimit> Limits { get; init; } = [];
    public DateTimeOffset? RateLimitedAt { get; init; }

    /// <summary>
    /// Where its edits land, as an id (design 26): the working tree's (<see cref="AgentRecord.Tree"/>), or,
    /// from a reporter older than that or outside a repository, its folder's (<see cref="AgentRecord.Project"/>).
    /// Both are the same HMAC of a folder, so a tree's root and a folder there agree. Null when neither was
    /// reported. Comparable only on one computer: each has its own salt.
    /// </summary>
    public string? Workplace { get; init; }

    /// <summary>
    /// How many times the call failing most often in the current turn failed (<see cref="AgentRecord.SameFails"/>,
    /// design 27); 0 when not said. Never which call.
    /// </summary>
    public int SameFails { get; init; }

    /// <summary>The same call failing this often in a turn may mean a loop (OpenHands' "same action with errors 3+ times", design 27 Q2).</summary>
    public const int StuckAfter = 3;

    /// <summary>
    /// The agent may be stuck: the same call failed <see cref="StuckAfter"/> times or more this turn. Only while
    /// it works (<paramref name="working"/>): a turn that ended is over, and the next prompt clears the count.
    /// </summary>
    public bool MayBeStuck(bool working) => working && SameFails >= StuckAfter;

    /// <summary>
    /// When the agent can go on after stopping on a usage limit (docs/design/22 step 4): the reset of
    /// the usage window that ran out, which is the fullest one resetting after the stop (the latest of
    /// those equally full). Only from the agent's own numbers: null when it is not rate limited or none
    /// of its windows resets after the stop, never a guess.
    /// </summary>
    public DateTimeOffset? RateLimitedUntil => RateLimitedAt is { } at
        ? Limits.Where(l => l.ResetsAt > at).OrderByDescending(l => l.Percent ?? -1).ThenByDescending(l => l.ResetsAt).FirstOrDefault()?.ResetsAt
        : null;

    /// <summary>Stopped on a usage limit that has not reset by <paramref name="now"/> (or whose reset is not known).</summary>
    public bool IsRateLimited(DateTimeOffset now) => RateLimitedAt is not null && !(RateLimitedUntil <= now);

    /// <summary>
    /// The report on <paramref name="terminal"/>; null when it has none, it is not one this app can
    /// read, or the terminal has ended (the label outlives the program that set it).
    /// </summary>
    public static AgentReport? Of(Terminal terminal) =>
        terminal.State != TerminalStates.Finished && terminal.Labels.TryGetValue(Label, out var value) ? Parse(value) : null;

    /// <summary>
    /// Reads a label's value (<see cref="AgentRecord.FromLabel"/>): null for anything but a version 1 record
    /// that names its agent. What is out of range is left out rather than shown wrong.
    /// </summary>
    public static AgentReport? Parse(string? value) => AgentRecord.FromLabel(value) is { } r ? From(r) : null;

    static AgentReport From(AgentRecord r) => new()
    {
        Seq = r.Seq,
        At = Time(r.At),
        Agent = r.Agent!,
        Session = r.Session,
        Model = r.Model,
        ContextUsed = r.Ctx?.Used,
        ContextSize = r.Ctx?.Size,
        ContextCacheRead = r.Ctx?.CacheRead is >= 0 and { } cached ? cached : null,
        // A share outside 0–100 is not one (a bad size); left out rather than drawn wrong.
        ContextPercent = Share(r.Ctx?.Pct),
        ContextCacheWrite = Count(r.Ctx?.CacheWrite),
        LastOut = Count(r.Ctx?.Out),
        Over200k = r.Ctx?.Over200k == true,
        Cache = r.Cache is { } c ? new AgentCache(c.Warm, c.Ttl is > 0 ? c.Ttl : null, Time(c.ExpiresAt),
            c.Requests is >= 0 ? c.Requests : null, c.Misses is >= 0 ? c.Misses : null,
            Finite(c.HitRatio) is >= 0 and <= 1 and { } hits ? hits * 100 : null, Count(c.Writes), Count(c.Recache)) : null,
        TokensIn = r.Tokens?.In,
        TokensOut = r.Tokens?.Out,
        TokensCacheRead = r.Tokens?.CacheRead,
        Cost = Finite(r.Cost),
        Premium = Finite(r.Premium),
        Turns = Math.Max(r.Turns, 0),
        // A cost below nothing is not one; left out rather than shown.
        TurnCost = Finite(r.TurnCost) is >= 0 and var turnCost ? turnCost : null,
        Compactions = Math.Max(r.Compactions, 0),
        LastCompact = Time(r.LastCompact),
        Limits = [.. (r.Limits ?? []).Where(l => l is { Name.Length: > 0 })
            .Select(l => new AgentLimit(l.Name, l.Minutes is > 0 ? l.Minutes : null, Share(l.Pct), Time(l.ResetsAt)))],
        RateLimitedAt = Time(r.RateLimitedAt),
        Workplace = Hex(r.Tree) ?? Hex(r.Project),
        SameFails = r.SameFails is > 0 and var fails ? fails : 0,
    };

    /// <summary>An id as <see cref="ProjectId"/> writes it (16 lowercase hex digits), else null.</summary>
    static string? Hex(string? id) => id is { Length: 16 } && id.All(char.IsAsciiHexDigitLower) ? id : null;

    static double? Share(double? pct) => pct is >= 0 and <= 100 ? pct : null;

    static long? Count(long? n) => n is >= 0 ? n : null;

    static double? Finite(double? n) => n is { } d && double.IsFinite(d) ? d : null;

    static DateTimeOffset? Time(long? ms) =>
        ms is > 0 and < 253402300800000 ? DateTimeOffset.FromUnixTimeMilliseconds(ms.Value) : null;
}

/// <summary>One usage window of the agent's account (5 hours, 7 days, 30 days): how much is used and when it resets.</summary>
public sealed record AgentLimit(string Name, int? Minutes, double? Percent, DateTimeOffset? ResetsAt);

/// <summary>
/// The session's prompt cache (<see cref="PromptCache"/>): whether going on reads the conversation from the
/// cache or writes it all again, and how the cache fared this session. Each part null where not said.
/// </summary>
public sealed record AgentCache(bool? Warm, int? TtlMinutes, DateTimeOffset? ExpiresAt, int? Requests, int? Misses,
    double? HitPercent, long? Writes, long? Recache)
{
    /// <summary>
    /// Whether the cached conversation is still warm at <paramref name="now"/>: by its expiry time when said (it
    /// goes cold then with no new report), else as last reported; null when neither is known.
    /// </summary>
    public bool? WarmAt(DateTimeOffset now) => ExpiresAt is { } at ? now < at : Warm;

    /// <summary>The share of the session's requests that wrote again what the cache held (misses of requests), 0–1; null when not said.</summary>
    public double? MissRate => Requests is > 0 and { } n && Misses is { } m ? Math.Clamp((double)m / n, 0, 1) : null;
}
