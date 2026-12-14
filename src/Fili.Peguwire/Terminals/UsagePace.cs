using Fili.Peguwire.Settings;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// One usage reading kept for the pace of a window longer than a day (design 34, option C): an agent's
/// window, which reset it belongs to, its share and when, in Unix seconds. Numbers and the agent's and
/// window's names only.
/// </summary>
public sealed record UsageReading(string Agent, string Window, long ResetsAt, double Percent, long At);

/// <summary>
/// The pace of a usage window longer than a day from the last day's use, not the window's average (design 34):
/// a reading an hour, per agent and window, kept 25 hours in settings on this device. A day's pace counts its
/// night; the 5-hour window keeps its average, its own length being recent enough.
/// </summary>
public sealed class UsagePace(SettingsStore settings)
{
    /// <summary>How far back counts as recent.</summary>
    public static readonly TimeSpan Day = TimeSpan.FromHours(24);

    /// <summary>The youngest reading a day's pace is taken from: younger, the window's average stands.</summary>
    public static readonly TimeSpan Oldest = TimeSpan.FromHours(20);

    /// <summary>Kept this long, then dropped.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromHours(25);

    /// <summary>A reading at most this often per window.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromHours(1);

    /// <summary>Whether a window is long enough for a day's pace (the 7-day one, not the 5-hour one).</summary>
    public static bool Counts(AgentLimit l) => l.Minutes > Day.TotalMinutes;

    /// <summary>Keeps a reading of each of <paramref name="r"/>'s long windows, at most one an hour. UI thread.</summary>
    public void Saw(AgentReport r)
    {
        if (r.At is not { } at || r.Limits.Count == 0)
            return;
        var kept = settings.Current.UsageReadings ?? [];
        if (Next(kept, r.Agent, r.Limits, at) is { } next)
            settings.Update(s => s with { UsageReadings = next });
    }

    /// <summary>The reading a day's pace is taken from for <paramref name="l"/> reported at <paramref name="at"/>, or null.</summary>
    public (DateTimeOffset At, double Percent)? DayAgo(string agent, AgentLimit l, DateTimeOffset at) =>
        DayAgo(settings.Current.UsageReadings ?? [], agent, l, at);

    /// <summary>
    /// The readings after one more report, or null when nothing changes: those older than <see cref="Kept"/> go,
    /// and so do those whose window has reset since; a long window with a share and a reset gets one, unless it
    /// had one within <see cref="Every"/>. Readings are kept per reset, not per agent and window alone: two
    /// accounts of one agent (on two computers, say) report the same window with different resets, and each
    /// would otherwise wipe the other's day and rewrite the settings at every report.
    /// </summary>
    public static List<UsageReading>? Next(IReadOnlyList<UsageReading> kept, string agent, IEnumerable<AgentLimit> limits, DateTimeOffset at)
    {
        var now = at.ToUnixTimeSeconds();
        var windows = limits.Where(l => Counts(l) && l is { Percent: not null, ResetsAt: not null })
            .GroupBy(l => (l.Name, l.ResetsAt!.Value.ToUnixTimeSeconds())).Select(g => g.First()).ToList();
        var next = kept.Where(k => now - k.At <= Kept.TotalSeconds && k.ResetsAt > now).ToList();
        foreach (var w in windows)
        {
            var reset = w.ResetsAt!.Value.ToUnixTimeSeconds();
            if (!next.Any(k => k.Agent == agent && k.Window == w.Name && k.ResetsAt == reset && Math.Abs(now - k.At) < Every.TotalSeconds))
                next.Add(new UsageReading(agent, w.Name, reset, w.Percent!.Value, now));
        }
        return next.SequenceEqual(kept) ? null : next;
    }

    /// <summary>
    /// The newest of <paramref name="kept"/> for this agent's window, since its last reset, at least
    /// <see cref="Oldest"/> before <paramref name="at"/>; null for a window not longer than a day.
    /// </summary>
    public static (DateTimeOffset At, double Percent)? DayAgo(IReadOnlyList<UsageReading> kept, string agent, AgentLimit l, DateTimeOffset at)
    {
        if (!Counts(l) || l.ResetsAt is not { } reset)
            return null;
        var latest = at.ToUnixTimeSeconds() - (long)Oldest.TotalSeconds;
        return kept.Where(k => k.Agent == agent && k.Window == l.Name && k.ResetsAt == reset.ToUnixTimeSeconds() && k.At <= latest)
            .OrderByDescending(k => k.At)
            .Select(k => ((DateTimeOffset At, double Percent)?)(DateTimeOffset.FromUnixTimeSeconds(k.At), k.Percent))
            .FirstOrDefault();
    }
}
