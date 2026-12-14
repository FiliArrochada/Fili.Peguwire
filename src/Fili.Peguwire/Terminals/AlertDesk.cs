using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// Where every alert is decided (docs/design/22 step 4, D15), from any thread: the window's look (its
/// sidebar rows, on the UI thread) and, while the app is out of sight on a phone, <see cref="HiddenAlerts"/>'
/// look (the computers' own lists, on its own thread). Out of sight, a phone's UI thread does no work at
/// all (seen on Android 17, 2026-11-30: work posted to it ran only once the app came back, so nothing was
/// ever announced), and the rows stand still. One <see cref="AgentAlertWatch"/> serves both, under a lock,
/// so a change is said once whoever sees it first.
/// </summary>
/// <param name="speaker">Spoken alerts (F5), where the head speaks; <paramref name="speakOn"/> is the person's setting.</param>
public sealed class AlertDesk(Func<ISystemNotifications?> notifications, Func<bool> systemOn, ILogger? logger = null, TimeProvider? clock = null,
    Voice.Speaker? speaker = null, Func<bool>? speakOn = null)
{
    readonly AgentAlertWatch _watch = new(clock);
    readonly Lock _gate = new();
    readonly ILogger _logger = logger ?? NullLogger.Instance;
    volatile bool _hidden;

    /// <summary>The app is out of sight (a phone's home screen, another app): set from the platform's own event, on any thread.</summary>
    public bool Hidden
    {
        get => _hidden;
        set
        {
            if (_hidden == value)
                return;
            _hidden = value;
            _back = !value;
            _logger.LogInformation("Out of sight: {Hidden}", value);
        }
    }

    /// <summary>
    /// Back on screen, and the window has not said so yet: it hears it posted, after the work that waited while
    /// the phone held its UI thread, whose looks would otherwise send notifications to an app in front (22d #25).
    /// </summary>
    volatile bool _back;

    /// <summary>A terminal row as the watch sees it.</summary>
    public static AlertSubject Of(TerminalItemViewModel item) =>
        new($"{item.Owner?.Key}/{item.Address}", item.Title, item.State, item.StateText, item.Agent, item.HasFreshCue,
            Voice.SpokenWords.Name(item.DisplayName, item.Address), item.Terminal.CreatedMs);

    /// <summary>
    /// The window's look at its rows: what to say in the window (a usage limit's reset), and a system
    /// notification while it is not in front. Nothing while the app is hidden: its rows stand still then,
    /// and the hidden look sees the computers' lists instead. While the Pasture shows, needing the person is
    /// said in the window too (<see cref="AgentAlertWatch.Route"/>).
    /// </summary>
    public string? FromWindow(IEnumerable<AlertSubject> subjects, bool inFront, bool pastureShows = false)
    {
        if (_hidden)
            return null;
        if (inFront)
            _back = false; // the window has caught up
        inFront |= _back;
        string? missed;
        lock (_gate)
        {
            missed = _missed.Count == 0 ? null : string.Join(" · ", _missed);
            _missed.Clear();
        }
        var notice = Look(subjects, inFront, pastureShows);
        return missed is null ? notice : notice is null ? missed : $"{missed} · {notice}";
    }

    /// <summary>
    /// The hidden look: a system notification for what changed, as the window is not in front, and a spoken line
    /// where speech is on. What the window would have said is kept for its first look once the app is back: a
    /// spoken alert is always also shown (design 29 phase 5). Nothing once the app is back.
    /// </summary>
    public void FromHidden(IEnumerable<AlertSubject> subjects)
    {
        if (!_hidden || Look(subjects, inFront: false) is not { } notice)
            return;
        lock (_gate)
        {
            _missed.Enqueue(notice);
            while (_missed.Count > MissedKept)
                _missed.Dequeue();
        }
    }

    /// <summary>The hidden looks' notices kept for the window's first look: the newest few, so a long absence shows no wall of text.</summary>
    internal const int MissedKept = 3;

    readonly Queue<string> _missed = new();

    string? Look(IEnumerable<AlertSubject> subjects, bool inFront, bool pastureShows = false)
    {
        IReadOnlyList<AgentAlert> alerts;
        IReadOnlyList<string> answered;
        lock (_gate)
        {
            alerts = _watch.Next(subjects);
            answered = _watch.Answered;
        }
        // Answered, here or elsewhere: a notification saying it needs you is no longer so (22d step 5).
        foreach (var key in answered)
            notifications()?.Withdraw(AgentAlertWatch.SystemKey(AgentAlertKind.NeedsYou, key));
        if (alerts.Count == 0)
            return null;
        var on = systemOn();
        var (notice, toSystem) = AgentAlertWatch.Route(alerts, inFront, on, pastureShows);
        // Counts and flags only, never names (the logging rule).
        _logger.LogInformation("Alerts: {NeedsYou} needing you, {Resets} limits reset; in front {InFront}, hidden {Hidden}, system notifications {SystemOn}, sent {Sent}",
            alerts.Count(a => a.Kind == AgentAlertKind.NeedsYou), alerts.Count(a => a.Kind == AgentAlertKind.LimitReset), inFront, _hidden, on, toSystem.Count);
        foreach (var s in toSystem)
            notifications()?.Show(s.Key, s.Title, s.Body, s.Open);
        if (speaker is null)
            return notice;
        var (spoken, spokenNotice) = AgentAlertWatch.Speak(alerts, inFront, speakOn?.Invoke() == true);
        speaker.Say(spoken, Localization.Texts.Tr.CultureName);
        if (pastureShows)
            return notice; // it already says each one needing you
        return notice is null ? spokenNotice : spokenNotice is null ? notice : $"{notice} · {spokenNotice}";
    }
}
