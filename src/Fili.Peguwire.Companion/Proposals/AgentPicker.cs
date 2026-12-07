namespace Fili.Peguwire.Companion.Proposals;

/// <summary>What the picker knows of an agent: free to start, stopped on a usage limit, or unknown.</summary>
public enum AgentAvailability
{
    Available,
    Limited,

    /// <summary>Never reported, or not since its usage window: shown as unknown, picked only by the person.</summary>
    Unknown,
}

public sealed record AgentChoice(string Agent, AgentAvailability Availability, long? ResetsAt);

/// <summary>The pick: <see cref="Agent"/> null when none is available, with the earliest reset when one is known.</summary>
public sealed record AgentPick(string? Agent, IReadOnlyList<AgentChoice> Choices, long? EarliestReset);

/// <summary>
/// Code picks the agent for a delegation (FR-5, 06 § Picking an agent); the brain may only suggest.
/// <list type="number">
/// <item>Available: its newest record reports usage windows, is no older than its longest window, and is not
/// stopped on a limit that has not reset (the reset being the fullest window resetting after the stop, as the
/// app reads it). No windows, or an older record, is unknown.</item>
/// <item>Among the available: the suggestion if it is one; else the most room in its fullest window, then
/// the agent last used for that project, then the person's default, then by name.</item>
/// <item>None available: no agent, and the earliest known reset.</item>
/// </list>
/// </summary>
public static class AgentPicker
{
    public static AgentPick Pick(
        IReadOnlyList<string> setUp,
        IReadOnlyList<AgentRecord> records,
        IReadOnlyList<HistoryEntry> history,
        string? project,
        string? suggested,
        string? preferred,
        long now)
    {
        var choices = setUp.Distinct(StringComparer.Ordinal).Select(agent => Judge(agent, records, now)).ToList();
        var available = choices.Where(c => c.Choice.Availability == AgentAvailability.Available).ToList();
        if (available.Count == 0)
        {
            var reset = choices.Where(c => c.Choice.Availability == AgentAvailability.Limited && c.Choice.ResetsAt is not null)
                .Select(c => c.Choice.ResetsAt).Min();
            return new AgentPick(null, [.. choices.Select(c => c.Choice)], reset);
        }
        if (suggested is not null && available.Any(c => c.Choice.Agent == suggested))
            return new AgentPick(suggested, [.. choices.Select(c => c.Choice)], null);

        var lastUsed = project is null ? null : history
            .Where(h => h.Project == project && h.Agent is not null)
            .OrderByDescending(h => h.End)
            .Select(h => h.Agent)
            .FirstOrDefault();
        var pick = available
            .OrderBy(c => c.Fullest)
            .ThenByDescending(c => c.Choice.Agent == lastUsed)
            .ThenByDescending(c => c.Choice.Agent == preferred)
            .ThenBy(c => c.Choice.Agent, StringComparer.Ordinal)
            .First();
        return new AgentPick(pick.Choice.Agent, [.. choices.Select(c => c.Choice)], null);
    }

    static (AgentChoice Choice, double Fullest) Judge(string agent, IReadOnlyList<AgentRecord> records, long now)
    {
        var newest = records.Where(r => r.Agent == agent).MaxBy(r => r.At);
        if (newest is not { Limits: { Count: > 0 } limits })
            return (new AgentChoice(agent, AgentAvailability.Unknown, null), 0);
        var longest = limits.Max(l => l.Minutes ?? 0);
        if (longest <= 0 || now - newest.At > longest * 60_000L)
            return (new AgentChoice(agent, AgentAvailability.Unknown, null), 0);
        if (newest.RateLimitedAt is { } at)
        {
            var until = limits.Where(l => l.ResetsAt > at).OrderByDescending(l => l.Pct ?? -1).ThenByDescending(l => l.ResetsAt).FirstOrDefault()?.ResetsAt;
            if (until is null || until > now)
                return (new AgentChoice(agent, AgentAvailability.Limited, until), 0);
        }
        // A window that reset since the record was made is empty again.
        var fullest = limits.Where(l => !(l.ResetsAt <= now)).Select(l => l.Pct ?? 0).DefaultIfEmpty(0).Max();
        return (new AgentChoice(agent, AgentAvailability.Available, null), fullest);
    }
}
