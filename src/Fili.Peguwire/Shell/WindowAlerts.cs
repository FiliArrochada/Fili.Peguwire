using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What the window says about the agents (docs/design/22 step 4): the alert desk, the head's voices and
/// notifications, agents in one working tree that began at once (design 26), agents that came to look stuck
/// (design 27), and the advice log (design 28), which only records. <see cref="MainViewModel"/> holds one and
/// tells it what it cannot see: whether the window is in front and what is focused, and how to show terminals:
/// <paramref name="showBoth"/> two side by side (D103), <paramref name="open"/> one as the sidebar opens it. UI thread.
/// </summary>
public sealed class WindowAlerts(SettingsStore settings, ILogger logger, IUiDispatcher ui, Action<string, NoticeAction?> showNotice,
    Func<bool> hasCompanion, Func<TerminalItemViewModel?> focused, Func<TerminalItemViewModel, string?> coreIdOf,
    Action<TerminalItemViewModel, TerminalItemViewModel> showBoth, Func<TerminalItemViewModel, Task> open)
{
    AlertDesk? _desk;
    Voice.Speaker? _speaker;
    readonly SharedTreeWatch _sharedTrees = new();
    readonly StuckWatch _stuck = new();
    readonly AdviceWatch _advice = new();
    Sessions.AdviceLog? _adviceLog;
    string? _openedKey;

    /// <summary>The window is in front: alerts stay in it, and the bleat waits.</summary>
    public bool InFront { get; set; } = true;

    /// <summary>
    /// Where alerts are decided, for the window and, while a phone's app is out of sight, for
    /// <see cref="HiddenAlerts"/> (whose platform sets <see cref="AlertDesk.Hidden"/>).
    /// </summary>
    public AlertDesk Desk => _desk ??= new AlertDesk(() => Notifications,
        () => Notifications is { } n && settings.Current.NotificationsOn(n.OnByDefault), logger,
        speaker: Speaker, speakOn: () => hasCompanion() && settings.Current.SpeakAlerts == true);

    /// <summary>The head's voices, where it has them (set by the app before the view shows, as <see cref="Notifications"/>).</summary>
    public ISpeechOut? Speech { get; set; }

    /// <summary>Says the app's lines through <see cref="Speech"/>, one after another (F5, the read-back).</summary>
    public Voice.Speaker Speaker
    {
        get
        {
            if (_speaker is null)
            {
                _speaker = new Voice.Speaker(() => Speech, logger);
                _speaker.NoVoice += notice => ui.Post(() => showNotice(notice, null));
            }
            return _speaker;
        }
    }

    /// <summary>The system's notifications, where the head has them (set by the app before the view shows).</summary>
    public ISystemNotifications? Notifications { get; set; }

    /// <summary>
    /// Says what changed that the person would want to hear (<see cref="AgentAlertWatch"/>): a usage
    /// limit that reset is a notice in the window (the reset notice); while the window is not in front,
    /// that and an agent coming to need the person are a system notification too, if they are on
    /// (D15). Runs at every refresh and on the window's timer, as a reset time passes with no report.
    /// </summary>
    public void Check(IEnumerable<TerminalItemViewModel> items, bool showsPasture)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        if (Desk.FromWindow(live.Select(AlertDesk.Of), InFront, showsPasture) is { } notice)
            showNotice(notice, null);
        var byKey = live.GroupBy(AdviceKey).ToDictionary(g => g.Key, g => g.First());
        // Agents in one working tree that began working at once (design 26): said in the window, never the system (D27 Q4).
        // Two of them: *Show both* puts them side by side (Â§3.3, D103); more have no one pair to show.
        foreach (var group in _sharedTrees.Started(live.Select(i => SharedTrees.MemberOf(i, i.Owner?.Key ?? "")).OfType<SharedTrees.Member>()))
        {
            var pair = group.Select(m => byKey.GetValueOrDefault(m.Key)).OfType<TerminalItemViewModel>().ToList();
            showNotice(Fmt(Tr.Notice_SharedTree, string.Join(", ", group.Select(m => m.Title))),
                pair.Count == 2 && group.Count == 2 ? new NoticeAction(Tr.Notice_ShowBoth, () => { showBoth(pair[0], pair[1]); return Task.CompletedTask; }) : null);
        }
        // An agent that came to look stuck (design 27): said in the window, never the system (D28 Q3); *Show* opens it (Â§3).
        foreach (var (key, title) in _stuck.Started(live.Where(i => i.MayBeStuck).Select(i => (AdviceKey(i), i.Title))))
            showNotice(Fmt(Tr.Notice_MayBeStuck, title),
                byKey.GetValueOrDefault(key) is { } stuck ? new NoticeAction(Tr.Ask_Show, () => open(stuck)) : null);
        // The advice log (design 28): what was shown and what followed, on this device only; it changes nothing shown.
        NoteOpened();
        var shares = SharedTrees.Of(live.Select(i => SharedTrees.MemberOf(i, i.Owner?.Key ?? "")).OfType<SharedTrees.Member>());
        LogAdvice(_advice.Look(live.Where(i => coreIdOf(i) is { Length: > 0 }).Select(i =>
        {
            var key = AdviceKey(i);
            return new AdviceWatch.Seen(key, coreIdOf(i)!, i.Agent, i.State == TerminalDisplayState.Working,
                i.HasFreshCue, i.MayBeStuck, shares.GetValueOrDefault(key));
        })));
    }

    // ---- The advice log (design 28, D29) ---------------------------------------------------------

    Sessions.AdviceLog AdviceLog => _adviceLog ??= new Sessions.AdviceLog(settings.Folder, logger);

    /// <summary>A terminal's key in the watches: its computer and address.</summary>
    static string AdviceKey(TerminalItemViewModel item) => $"{item.Owner?.Key}/{item.Address}";

    void LogAdvice(IReadOnlyList<(string CoreId, Sessions.AdviceEntry Entry)> changed)
    {
        if (changed.Count > 0)
            _ = AdviceLog.SaveAsync(changed, DateTimeOffset.Now);
    }

    /// <summary>The person acted through Peguwire on <paramref name="item"/> while it showed advice (<see cref="Sessions.AdviceEvents"/>).</summary>
    public void Acted(TerminalItemViewModel? item, string how)
    {
        if (item is not null)
            LogAdvice(_advice.Acted(AdviceKey(item), how));
    }

    /// <summary>
    /// The focused pane came to hold another terminal (the person opened it, from wherever): advice showing on
    /// it was acted on, *opened*. Focus coming back to the same terminal is not an opening.
    /// </summary>
    public void NoteOpened()
    {
        var item = focused();
        var key = item is null ? null : AdviceKey(item);
        if (key == _openedKey)
            return;
        _openedKey = key;
        Acted(item, Sessions.AdviceEvents.Opened);
    }

    /// <summary>Deletes this device's advice log (*Settings › Agents*); advice showing now is not written again.</summary>
    public async Task ClearAdviceLogAsync()
    {
        _advice.Forget();
        await AdviceLog.ClearAsync();
    }

    /// <summary>Keeps the app running in the background as the settings say, where the head can (Android).</summary>
    public void ApplyKeepRunning()
    {
        if (Notifications is { CanKeepRunning: true } system)
            system.KeepRunning(settings.Current.KeepRunning == true);
    }
}
