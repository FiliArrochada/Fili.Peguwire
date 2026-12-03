using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// Sees Peguwire's own advice start and stop on each terminal, and what followed (design 28, D29), for the
/// <see cref="AdviceLog"/>: it only records, and changes nothing the advice does. As the other watches, what
/// was so at the first look (opening the app, a computer coming back) is not taken as shown then.
/// </summary>
/// <remarks>
/// One entry per piece of advice seen starting on a terminal. *Start fresh* is offered between turns only,
/// so it comes and goes each turn: its entry lasts the session (one per session), its <see cref="AdviceEntry.Cleared"/>
/// the first time it went. *May be stuck* and a shared tree last until they stop showing; showing again is a new entry.
/// </remarks>
public sealed class AdviceWatch(TimeProvider? clock = null)
{
    /// <summary>
    /// A live terminal as the window shows it: <paramref name="Key"/> is unique across computers,
    /// <paramref name="CoreId"/> its computer's, and which advice it shows.
    /// </summary>
    public sealed record Seen(string Key, string CoreId, AgentReport? Agent, bool Working, bool Fresh, bool Stuck, SharedTrees.Share? Share);

    sealed class Open(string coreId, AdviceEntry entry, bool working)
    {
        public string CoreId { get; } = coreId;
        public AdviceEntry Entry { get; set; } = entry;
        public bool Showing { get; set; } = true;
        public bool Working { get; set; } = working;
    }

    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly Dictionary<(string Key, string Advice), Open> _open = [];
    HashSet<(string, string)>? _showing;

    /// <summary>Entries open now (for tests).</summary>
    internal int OpenCount => _open.Count;

    /// <summary>
    /// Takes in every live terminal as it is now (an ended or vanished one is simply not there), and gives back
    /// each entry begun or changed since the last call, with its computer's core id.
    /// </summary>
    public IReadOnlyList<(string CoreId, AdviceEntry Entry)> Look(IEnumerable<Seen> seen)
    {
        var now = _clock.GetUtcNow().ToUnixTimeMilliseconds();
        var current = new Dictionary<string, Seen>(StringComparer.Ordinal);
        foreach (var s in seen)
            current.TryAdd(s.Key, s);
        var showing = current.Values.Where(s => s.Agent is not null).SelectMany(s => Shown(s).Select(a => (s.Key, a))).ToHashSet();
        var changed = new List<(string, AdviceEntry)>();
        var anew = new HashSet<(string, string)>(); // a session that ended in a terminal: its next one starts afresh

        foreach (var (key, open) in _open.ToList())
        {
            var s = current.GetValueOrDefault(key.Key);
            var e = open.Entry;
            var ended = s?.Agent is null;
            var newSession = !ended && (s!.Agent!.Agent != e.Agent || s.Agent.Session != e.Session);
            var after = new Dictionary<string, long>(e.After, StringComparer.Ordinal);
            void Happened(string what) => after.TryAdd(what, now);
            if (ended)
                Happened(AdviceEvents.SessionEnded);
            else if (newSession)
                Happened(AdviceEvents.NewSession);
            else
            {
                if (open.Working && !s!.Working)
                    Happened(AdviceEvents.TurnEnded);
                if (key.Advice == AdviceKinds.SharedTree && s!.Share is null)
                    Happened(AdviceEvents.Apart);
            }
            var shows = showing.Contains(key) && !newSession;
            var next = e with { After = after };
            if (open.Showing && !shows && e.Cleared is null)
                next = next with
                {
                    ClearedAt = now,
                    Cleared = ended ? AdviceEvents.SessionEnded
                        : newSession ? AdviceEvents.NewSession
                        : key.Advice == AdviceKinds.Stuck && !s!.Working ? AdviceEvents.TurnEnded
                        : key.Advice == AdviceKinds.Fresh && s!.Working ? AdviceEvents.Working
                        : key.Advice == AdviceKinds.SharedTree && s!.Share is null ? AdviceEvents.Apart
                        : AdviceEvents.Gone,
                };
            if (!Same(next, e))
            {
                open.Entry = next;
                changed.Add((open.CoreId, next));
            }
            (open.Showing, open.Working) = (shows, s?.Working == true);
            // Followed while it can still be acted on: *Start fresh* through its session, the others while they show.
            if (ended || newSession || key.Advice != AdviceKinds.Fresh && next.Cleared is not null)
            {
                _open.Remove(key);
                if (newSession)
                    anew.Add(key);
            }
        }

        var before = _showing;
        _showing = showing;
        if (before is null)
            return changed; // the first look: what shows now was not seen starting
        foreach (var (key, advice) in showing)
        {
            if (before.Contains((key, advice)) && !anew.Contains((key, advice)) || _open.ContainsKey((key, advice)))
                continue;
            var s = current[key];
            var a = s.Agent!;
            var entry = new AdviceEntry
            {
                Advice = advice,
                At = now,
                Agent = a.Agent,
                Session = a.Session,
                Model = a.Model,
                Facts = new AdviceFacts
                {
                    Context = a.ContextPercent is { } pct ? (int)Math.Round(pct) : null,
                    Compactions = a.Compactions,
                    SameFails = advice == AdviceKinds.Stuck ? a.SameFails : 0,
                    Shared = advice == AdviceKinds.SharedTree ? s.Share?.Others.Count ?? 0 : 0,
                    BothWorking = advice == AdviceKinds.SharedTree && s.Share?.BothWorking == true,
                    Turns = a.Turns,
                    Cost = a.Cost,
                },
            };
            _open[(key, advice)] = new Open(s.CoreId, entry, s.Working);
            changed.Add((s.CoreId, entry));
        }
        return changed;
    }

    /// <summary>
    /// The person acted on <paramref name="key"/>'s terminal through Peguwire (<see cref="AdviceEvents.StartedFresh"/>,
    /// <see cref="AdviceEvents.Opened"/>): each of its open entries not yet acted on takes it; a fresh start
    /// only *Start fresh*'s, and over an opening (it is the stronger).
    /// </summary>
    public IReadOnlyList<(string CoreId, AdviceEntry Entry)> Acted(string key, string how)
    {
        var now = _clock.GetUtcNow().ToUnixTimeMilliseconds();
        var changed = new List<(string, AdviceEntry)>();
        foreach (var ((k, advice), open) in _open)
        {
            if (k != key)
                continue;
            var take = how == AdviceEvents.StartedFresh
                ? advice == AdviceKinds.Fresh && open.Entry.Acted != AdviceEvents.StartedFresh
                : open.Entry.Acted is null;
            if (!take)
                continue;
            open.Entry = open.Entry with { Acted = how, ActedAt = now };
            changed.Add((open.CoreId, open.Entry));
        }
        return changed;
    }

    /// <summary>Forgets every open entry (the log was cleared): nothing is written for them again.</summary>
    public void Forget() => _open.Clear();

    static IEnumerable<string> Shown(Seen s)
    {
        if (s.Fresh)
            yield return AdviceKinds.Fresh;
        if (s.Stuck)
            yield return AdviceKinds.Stuck;
        if (s.Share is not null)
            yield return AdviceKinds.SharedTree;
    }

    static bool Same(AdviceEntry a, AdviceEntry b) =>
        a.Cleared == b.Cleared && a.ClearedAt == b.ClearedAt && a.After.Count == b.After.Count;
}
