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
/// <param name="Spoken">The terminal's name as it may be spoken (<see cref="Voice.SpokenWords.Name"/>); null: "a terminal".</param>
public sealed record AgentAlert(AgentAlertKind Kind, string Key, string Name, string Text, string? Spoken = null);

/// <summary>One system notification: its key (<see cref="AgentAlertWatch.SystemKey"/>), title, body and the terminal a click opens (none: only brings the app forward).</summary>
public sealed record SystemNote(string Key, string Title, string Body, string? Open);

/// <summary>A terminal as the watch sees it: its key, name, state, state word and report.</summary>
/// <param name="OffersFresh">Its pane offers to start it fresh (the "↻ ≈" cue): a reset notice names it.</param>
/// <param name="Spoken">Its name as it may be spoken (<see cref="Voice.SpokenWords.Name"/>).</param>
public sealed record AlertSubject(string Key, string Name, TerminalDisplayState State, string StateText, AgentReport? Report, bool OffersFresh = false, string? Spoken = null, long? Started = null);

/// <summary>
/// Finds what changed since it last looked that the person would want to hear while looking elsewhere:
/// a terminal whose state became <i>needs you</i>, and an agent stopped on a usage limit whose reset time
/// has passed. Each is said once, and only when it was seen happening: a terminal first seen already
/// needing you, or a stop whose reset had already passed when it was first seen (the app opening,
/// terminals arriving after the first look), is shown by the sidebar, not announced. A terminal that
/// went out of sight (its computer's line lost) is remembered as it was for <see cref="AwayFor"/>: back
/// needing you when it did not before, it is announced (owner, 2026-12-14: what needed the person while
/// a phone's line was lost is said on return). Pure: the caller decides whether and how to tell (an
/// in-app notice, a system notification).
/// </summary>
public sealed class AgentAlertWatch(TimeProvider? clock = null)
{
    /// <summary>How long a terminal out of sight is remembered; longer, it is new again when it comes back.</summary>
    public static readonly TimeSpan AwayFor = TimeSpan.FromDays(1);

    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Dictionary<string, TerminalDisplayState> _states = new(StringComparer.Ordinal);
    /// <summary>When each terminal listed started: a new one at an old address is another terminal.</summary>
    readonly Dictionary<string, long?> _started = new(StringComparer.Ordinal);
    /// <summary>Terminals no longer listed: their last state, and since when.</summary>
    readonly Dictionary<string, (TerminalDisplayState State, long? Started, DateTimeOffset Since)> _away = new(StringComparer.Ordinal);
    /// <summary>Stops seen while their reset was still to come: each is said when it passes, then dropped.</summary>
    readonly HashSet<(string Key, DateTimeOffset At)> _waiting = [];

    /// <summary>
    /// The terminals the last <see cref="Next"/> saw stop needing the person (answered, here or on another
    /// device): a notification saying they need you is no longer so. A terminal no longer listed is not
    /// among them: its computer may only be out of reach, and it may still be waiting.
    /// </summary>
    public IReadOnlyList<string> Answered { get; private set; } = [];

    /// <summary>The alerts since the last call, in <paramref name="subjects"/>' order; none on the first.</summary>
    public IReadOnlyList<AgentAlert> Next(IEnumerable<AlertSubject> subjects)
    {
        var now = _clock.GetUtcNow();
        var alerts = new List<AgentAlert>();
        var answered = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var all = subjects.ToList();
        foreach (var s in all)
        {
            if (!seen.Add(s.Key))
                continue;
            // Only a change seen happening: a terminal first seen already needing you is not announced.
            var known = _states.TryGetValue(s.Key, out var before);
            // Back in sight: compared with how it left; a new terminal at that address (a core started again) is not.
            if (!known && _away.Remove(s.Key, out var away) && away.Started == s.Started)
                (known, before) = (true, away.State);
            if (known && before != TerminalDisplayState.NeedsYou && s.State == TerminalDisplayState.NeedsYou)
                alerts.Add(new AgentAlert(AgentAlertKind.NeedsYou, s.Key, s.Name, s.StateText, s.Spoken));
            else if (known && before == TerminalDisplayState.NeedsYou && s.State != TerminalDisplayState.NeedsYou)
                answered.Add(s.Key);
            _states[s.Key] = s.State;
            _started[s.Key] = s.Started;

            if (s.Report is { RateLimitedAt: { } at, RateLimitedUntil: { } until })
            {
                if (until > now)
                    _waiting.Add((s.Key, at));
                else if (_waiting.Remove((s.Key, at)))
                    alerts.Add(new AgentAlert(AgentAlertKind.LimitReset, s.Key, s.Name, ResetText(s.Report, until, all), s.Spoken));
            }
        }
        foreach (var gone in _states.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _away[gone] = (_states[gone], _started.GetValueOrDefault(gone), now);
            _states.Remove(gone);
            _started.Remove(gone);
        }
        foreach (var old in _away.Where(a => now - a.Value.Since > AwayFor).Select(a => a.Key).ToList())
            _away.Remove(old);
        // A stop no longer reported (its next turn cleared it, the terminal left) waits for nothing.
        _waiting.RemoveWhere(w => !all.Any(s => s.Key == w.Key && s.Report?.RateLimitedAt == w.At));
        Answered = answered;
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
    /// Where <paramref name="alerts"/> go (docs/design/22 step 4, D15): a usage limit that reset is a
    /// notice in the window, which shows nothing else about it (the reset notice; needing the person
    /// already shows in the sidebar, the title and the badge). While the window is not in front, and
    /// the person has system notifications on, each is a system notification of its own (design 22d
    /// step 5): keyed by its terminal and kind (<see cref="SystemKey"/>), so a newer one replaces only
    /// the last about the same thing, never another terminal's still unanswered, and it can be taken
    /// back once answered. A click opens the terminal that needs the person; a reset's opens none.
    /// While the Pasture shows (<paramref name="pastureShows"/>), an agent coming to need the person is a
    /// notice too, in the order seen (PR-02): the Pasture has no live region of its own, and its sheep
    /// show the change only as a picture.
    /// </summary>
    public static (string? Notice, IReadOnlyList<SystemNote> System) Route(IReadOnlyList<AgentAlert> alerts, bool inFront, bool systemOn, bool pastureShows = false)
    {
        var said = alerts.Where(a => a.Kind == AgentAlertKind.LimitReset || pastureShows).Select(Line).ToList();
        var notice = said.Count > 0 ? string.Join(" · ", said) : null;
        if (alerts.Count == 0 || inFront || !systemOn)
            return (notice, []);
        return (notice, [.. alerts.Select(a => new SystemNote(SystemKey(a.Kind, a.Key), a.Name, a.Text, a.Kind == AgentAlertKind.NeedsYou ? a.Key : null))]);
    }

    /// <summary>
    /// What is said aloud (F5, docs/design/29-companion/07): with spoken alerts on and the window not in
    /// front, as system notifications go, each alert as a code-made line (<see cref="Voice.SpokenWords.Line"/>).
    /// Speech is never the only cue: whatever is spoken is also a notice in the window (resets already are,
    /// through <see cref="Route"/>; the rest come back here).
    /// </summary>
    public static (IReadOnlyList<string> Spoken, string? Notice) Speak(IReadOnlyList<AgentAlert> alerts, bool inFront, bool speakOn)
    {
        if (alerts.Count == 0 || inFront || !speakOn)
            return ([], null);
        var needs = alerts.Where(a => a.Kind == AgentAlertKind.NeedsYou).Select(Line).ToList();
        return ([.. alerts.Select(Voice.SpokenWords.Line)], needs.Count > 0 ? string.Join(" · ", needs) : null);
    }

    /// <summary>
    /// A system notification's key: the terminal's own (computer key and address) for needing the person,
    /// which <see cref="Answered"/> withdraws, and a key of its own for its usage limit's reset, which
    /// must not replace it.
    /// </summary>
    public static string SystemKey(AgentAlertKind kind, string terminal) => kind == AgentAlertKind.NeedsYou ? terminal : terminal + "#reset";

    /// <summary>"claude-review: needs you": one alert on one line (the in-app notice, a line of a notification).</summary>
    public static string Line(AgentAlert a) => Fmt(Tr.Agent_AlertLine, a.Name, a.Text);
}
