using System.Text;
using System.Text.Json;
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
    /// <summary>The label the reporter sets.</summary>
    public const string Label = "peguwire.agent";

    /// <summary>The one record version this app reads; another is ignored, not half-read.</summary>
    public const int Version = 1;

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

    /// <summary>The context window's size in tokens.</summary>
    public long? ContextSize { get; init; }

    /// <summary>How full the context window is, 0–100, as reported or as follows from used and size.</summary>
    public double? ContextPercent { get; init; }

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

    /// <summary>Reads a label's value; null for anything but a version 1 record that names its agent.</summary>
    public static AgentReport? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(value.Trim())));
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object || Long(r, "v") != Version || Str(r, "agent") is not { Length: > 0 } agent)
                return null;
            var ctx = Obj(r, "ctx");
            var tokens = Obj(r, "tokens");
            var percent = ctx is { } c ? Num(c, "pct") : null;
            return new AgentReport
            {
                Seq = Long(r, "seq") ?? 0,
                At = Time(Long(r, "at")),
                Agent = agent,
                Session = Str(r, "session"),
                Model = Str(r, "model"),
                ContextUsed = ctx is { } u ? Long(u, "used") : null,
                ContextSize = ctx is { } s ? Long(s, "size") : null,
                // A share outside 0–100 is not one (a bad size); left out rather than drawn wrong.
                ContextPercent = percent is >= 0 and <= 100 ? percent : null,
                TokensIn = tokens is { } ti ? Long(ti, "in") : null,
                TokensOut = tokens is { } to ? Long(to, "out") : null,
                TokensCacheRead = tokens is { } tc ? Long(tc, "cacheRead") : null,
                Cost = Num(r, "cost"),
                Premium = Num(r, "premium"),
                Turns = (int)Math.Clamp(Long(r, "turns") ?? 0, 0, int.MaxValue),
                // A cost below nothing is not one; left out rather than shown.
                TurnCost = Num(r, "turnCost") is >= 0 and var turnCost ? turnCost : null,
                Compactions = (int)Math.Clamp(Long(r, "compactions") ?? 0, 0, int.MaxValue),
                LastCompact = Time(Long(r, "lastCompact")),
                Limits = ReadLimits(r),
                RateLimitedAt = Time(Long(r, "rateLimitedAt")),
            };
        }
        catch (Exception e) when (e is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    static List<AgentLimit> ReadLimits(JsonElement r)
    {
        var list = new List<AgentLimit>();
        if (!r.TryGetProperty("limits", out var limits) || limits.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var l in limits.EnumerateArray())
        {
            if (l.ValueKind != JsonValueKind.Object || Str(l, "name") is not { Length: > 0 } name)
                continue;
            var pct = Num(l, "pct");
            list.Add(new AgentLimit(name, Long(l, "minutes") is { } m and > 0 and <= int.MaxValue ? (int)m : null,
                pct is >= 0 and <= 100 ? pct : null, Time(Long(l, "resetsAt"))));
        }
        return list;
    }

    static JsonElement? Obj(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static double? Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;

    static long? Long(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;

    static DateTimeOffset? Time(long? ms) =>
        ms is > 0 and < 253402300800000 ? DateTimeOffset.FromUnixTimeMilliseconds(ms.Value) : null;
}

/// <summary>One usage window of the agent's account (5 hours, 7 days, 30 days): how much is used and when it resets.</summary>
public sealed record AgentLimit(string Name, int? Minutes, double? Percent, DateTimeOffset? ResetsAt);
