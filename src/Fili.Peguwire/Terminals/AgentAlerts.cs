using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>What an alert is about: an agent that came to need the person, or a usage limit that reset.</summary>
public enum AgentAlertKind
{
    NeedsYou,
    LimitReset,
}

/// <summary>One thing worth telling the person (docs/design/22 step 4): which terminal, and what in words.</summary>
/// <param name="Key">The terminal across computers (computer key and address): a phone or desktop notification replaces the last one with the same key.</param>
/// <param name="Name">The terminal's name as the sidebar shows it.</param>
/// <param name="Text">What happened: the state word ("needs you: permission"), or "usage limit reset at 15:00".</param>
public sealed record AgentAlert(AgentAlertKind Kind, string Key, string Name, string Text);

/// <summary>A terminal as the watch sees it: its key, name, state, state word and report.</summary>
/// <param name="OffersFresh">Its pane offers to start it fresh (the "↻ ≈" cue): a reset notice names it.</param>
public sealed record AlertSubject(string Key, string Name, TerminalDisplayState State, string StateText, AgentReport? Report, bool OffersFresh = false);

/// <summary>
/// Finds what changed since it last looked that the person would want to hear while looking elsewhere:
/// a terminal whose state became <i>needs you</i>, and an agent stopped on a usage limit whose reset time
/// has passed. Each is said once, and only when it was seen happening: a terminal first seen already
/// needing you, or a stop whose reset had already passed when it was first seen (the app opening, a
/// computer coming back, terminals arriving after the first look), is shown by the sidebar, not
/// announced. Pure: the caller decides whether and how to tell (an in-app notice, a system notification).
/// </summary>
public sealed class AgentAlertWatch(TimeProvider? clock = null)
{
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Dictionary<string, TerminalDisplayState> _states = new(StringComparer.Ordinal);
    /// <summary>Stops seen while their reset was still to come: each is said when it passes, then dropped.</summary>
    readonly HashSet<(string Key, DateTimeOffset At)> _waiting = [];

    /// <summary>The alerts since the last call, in <paramref name="subjects"/>' order; none on the first.</summary>
    public IReadOnlyList<AgentAlert> Next(IEnumerable<AlertSubject> subjects)
    {
        var now = _clock.GetUtcNow();
        var alerts = new List<AgentAlert>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var all = subjects.ToList();
        foreach (var s in all)
        {
            if (!seen.Add(s.Key))
                continue;
            // Only a change seen happening: a terminal first seen already needing you is not announced.
            if (_states.TryGetValue(s.Key, out var before) && before != TerminalDisplayState.NeedsYou && s.State == TerminalDisplayState.NeedsYou)
                alerts.Add(new AgentAlert(AgentAlertKind.NeedsYou, s.Key, s.Name, s.StateText));
            _states[s.Key] = s.State;

            if (s.Report is { RateLimitedAt: { } at, RateLimitedUntil: { } until })
            {
                if (until > now)
                    _waiting.Add((s.Key, at));
                else if (_waiting.Remove((s.Key, at)))
                    alerts.Add(new AgentAlert(AgentAlertKind.LimitReset, s.Key, s.Name, ResetText(s.Report, until, all)));
            }
        }
        foreach (var gone in _states.Keys.Where(k => !seen.Contains(k)).ToList())
            _states.Remove(gone);
        // A stop no longer reported (its next turn cleared it, the terminal left) waits for nothing.
        _waiting.RemoveWhere(w => !all.Any(s => s.Key == w.Key && s.Report?.RateLimitedAt == w.At));
        return alerts;
    }

    /// <summary>
    /// "usage limit reset at 15:00", and when sessions of the same agent offer a fresh start, those
    /// first that send the most each request: the quota just came back, and they are where it goes.
    /// </summary>
    string ResetText(AgentReport report, DateTimeOffset until, IReadOnlyList<AlertSubject> all)
    {
        var at = AgentTexts.When(until, _clock);
        var fresh = all.Where(o => o.OffersFresh && o.Report?.Agent == report.Agent)
            .DistinctBy(o => o.Key, StringComparer.Ordinal)
            .OrderByDescending(o => o.Report!.ContextUsed ?? 0)
            .Select(o => o.Name).ToList();
        return fresh.Count > 0 ? Fmt(Tr.Agent_LimitResetFresh, at, string.Join(", ", fresh)) : Fmt(Tr.Agent_LimitResetAt, at);
    }

    /// <summary>
    /// A notification's title and body for <paramref name="alerts"/> seen at once: one alert names its
    /// terminal; several are one notification, a line each (at most <paramref name="lines"/>, then how many more).
    /// </summary>
    public static (string Title, string Body) Words(IReadOnlyList<AgentAlert> alerts, int lines = 3)
    {
        if (alerts.Count == 1)
            return (alerts[0].Name, alerts[0].Text);
        var shown = alerts.Take(lines).Select(Line).ToList();
        if (alerts.Count > lines)
            shown.Add(Fmt(Tr.Agent_AndMore, alerts.Count - lines));
        return ("Peguwire", string.Join("\n", shown)); // the wordmark, never translated
    }

    /// <summary>
    /// Where <paramref name="alerts"/> go (docs/design/22 step 4, D15): a usage limit that reset is a
    /// notice in the window, which shows nothing else about it (the reset notice; needing the person
    /// already shows in the sidebar, the title and the badge). While the window is not in front, and
    /// the person has system notifications on, all of them are one system notification too: keyed by
    /// the terminal when there is one, so a newer one about it replaces the last. A click on it opens the
    /// first terminal it says needs the person (all of them came to need you at the same look, so none has
    /// waited longer); one only about resets opens none.
    /// </summary>
    public static (string? Notice, (string Key, string Title, string Body, string? Open)? System) Route(
        IReadOnlyList<AgentAlert> alerts, bool inFront, bool systemOn)
    {
        var resets = alerts.Where(a => a.Kind == AgentAlertKind.LimitReset).Select(Line).ToList();
        var notice = resets.Count > 0 ? string.Join(" · ", resets) : null;
        if (alerts.Count == 0 || inFront || !systemOn)
            return (notice, null);
        var (title, body) = Words(alerts);
        var open = alerts.FirstOrDefault(a => a.Kind == AgentAlertKind.NeedsYou)?.Key;
        return (notice, (alerts.Count == 1 ? alerts[0].Key : "peguwire", title, body, open));
    }

    /// <summary>"claude-review: needs you": one alert on one line (the in-app notice, a line of a notification).</summary>
    public static string Line(AgentAlert a) => Fmt(Tr.Agent_AlertLine, a.Name, a.Text);
}
