using Fili.Peguwire.Sessions;
using System.Globalization;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// An <see cref="AgentReport"/> in words, the same in the row, the pane header, the details and the
/// usage-limits line. Only what was reported: a fact the agent left out is left out here too, never
/// shown as zero. Evidence, never a score (docs/design/22 §J).
/// </summary>
public static class AgentTexts
{
    /// <summary>"context 42%"; empty when the agent did not report how full its context is.</summary>
    public static string Context(AgentReport r) => r.ContextPercent is { } p ? Fmt(Tr.Agent_Context, p) : "";

    /// <summary>"compacted 3 times"; empty when it never compacted.</summary>
    public static string Compactions(AgentReport r) =>
        r.Compactions > 0 ? Count(r.Compactions, Tr.Agent_CompactedOnce, Tr.Agent_CompactedMany) : "";

    /// <summary>
    /// "52k tokens per request · last turn US$0.05" (design 22 D21): what every request to the model sends
    /// again (the whole conversation; a turn makes one per tool call), which is what a fresh start would
    /// cut, and what the latest turn cost; empty when neither is reported.
    /// </summary>
    public static string TurnLine(AgentReport r) => Join(" · ",
        r.ContextUsed is { } used and > 0 ? Fmt(Tr.Agent_ReReads, Tokens(used)) : "",
        LastTurn(r));

    /// <summary>"last turn US$0.05"; a turn's cost of nothing is a turn just begun, left out rather than shown as free.</summary>
    static string LastTurn(AgentReport r) =>
        r.TurnCost is { } cost and > 0 ? Fmt(Tr.Agent_LastTurn, Fmt(Tr.Agent_CostValue, cost)) : "";

    /// <summary>
    /// The cue to start fresh (design 22 D21 step 3) and its tooltip, or empty: due from the owner's yellow
    /// band (context <see cref="MidAt"/>%) or once the conversation was compacted, never sooner. With
    /// <paramref name="fresh"/> (a fresh session's tokens measured on that computer) it says what a request
    /// would come down to, "↻ ≈ 52k", and is left out unless the switch pays back within
    /// <see cref="FreshSizes.PaysBackWithin"/> requests, the cache counted (22d step 3,
    /// <see cref="FreshSizes.PaybackRequests"/>); unmeasured, it only says "start fresh". An explained
    /// offer, never an action: the person still confirms.
    /// </summary>
    public static (string Cue, string Tip) FreshCue(AgentReport r, long? fresh, TimeProvider? clock = null)
    {
        if (!(r.ContextPercent >= MidAt || r.Compactions > 0))
            return ("", "");
        var payback = fresh is { } f && r.ContextUsed is { } used ? PaybackOf(r, used, f) : null;
        if (fresh is not null && r.ContextUsed is not null && !(payback <= FreshSizes.PaysBackWithin))
            return ("", "");
        // What is re-read now, as precisely as reported: tokens, else the share, else only that it was compacted.
        var now = r.ContextUsed is { } u ? Fmt(Tr.Agent_ContextUsed, Tokens(u)) : Context(r) is { Length: > 0 } c ? c : Compactions(r);
        var cold = ColdNote(r, clock ?? TimeProvider.System);
        return fresh is { } size
            ? (Fmt(Tr.Agent_FreshCue, Tokens(size)), Join(" ", Fmt(Tr.Agent_FreshTip, now, Tokens(size)), Payback(payback), cold))
            : (Tr.Agent_FreshCueUnmeasured, Join(" ", Fmt(Tr.Agent_FreshTipUnmeasured, now), cold));
    }

    /// <summary>
    /// <see cref="FreshSizes.PaybackRequests"/> for this report: its cache's misses count as rewrites to come, and
    /// a cache write is priced by the cache's lifetime (Claude's one-hour cache at twice fresh input).
    /// </summary>
    static int? PaybackOf(AgentReport r, long used, long fresh) =>
        FreshSizes.PaybackRequests(used, r.ContextCacheRead, fresh, r.Cache?.MissRate ?? 0, FreshSizes.WriteWeight(r.Cache?.TtlMinutes));

    /// <summary>
    /// "The prompt cache has gone cold: going on would write 131k tokens again too.", or empty while it is warm
    /// or not said: a cold cache makes going on cost a rewrite as well, so now is no worse a time to switch.
    /// Taken when the cue is worked out; a cache going cold later shows at the next report.
    /// </summary>
    static string ColdNote(AgentReport r, TimeProvider clock) => r.Cache is { } c && c.WarmAt(clock.GetUtcNow()) == false
        ? c.Recache is { } n and > 0 ? Fmt(Tr.Agent_FreshCold, Tokens(n)) : Tr.Agent_FreshColdUnsized
        : "";

    /// <summary>"Writing the handoff and starting a new cache pays back after about 6 requests."; empty when not known.</summary>
    static string Payback(int? requests) => requests is { } n ? Fmt(Tr.Agent_FreshPayback, n) : "";

    /// <summary>
    /// The saving the cue offers, in the *Start fresh* confirmation ("Every request now sends 171k tokens;
    /// fresh, about 51.5k."), so the dialog opened from "↻ ≈ 51.5k"
    /// says what it is for; empty unless the cue is due and both sizes are known.
    /// </summary>
    public static string FreshSaving(AgentReport r, long? fresh, TimeProvider? clock = null) =>
        FreshCue(r, fresh, clock).Cue.Length > 0 && fresh is { } size && r.ContextUsed is { } used
            ? Join(" ", Fmt(Tr.Handoff_Saving, Tokens(used), Tokens(size)), Payback(PaybackOf(r, used, size)), ColdNote(r, clock ?? TimeProvider.System))
            : "";

    /// <summary>The pane header's line: context, turns and compactions, else the agent's name, so the details stay one click away.</summary>
    public static string Summary(AgentReport r) => Join(" · ", Context(r), TurnLine(r), Compactions(r)) is { Length: > 0 } s ? s : r.Agent;

    /// <summary>The row's tooltip lines below its own: model, context, turns, tokens, compactions.</summary>
    public static string Tip(AgentReport r) => Join("\n", r.Model ?? "", Context(r), TurnLine(r), TokenLine(r), Compactions(r));

    /// <summary>Every reported fact as label and value, for the details dialog; times in <paramref name="clock"/>'s zone.</summary>
    public static IReadOnlyList<(string Label, string Value)> Details(AgentReport r, TimeProvider clock) =>
        [.. DetailRows(r, clock).Select(d => (d.Label, d.Value))];

    /// <summary>
    /// One fact of the details dialog; <paramref name="Bar"/> the share a usage window's bar draws before
    /// its words (as the sidebar's limits line and a status line draw it), null for every other fact.
    /// </summary>
    public sealed record DetailRow(string Label, string Value, double? Bar = null);

    /// <summary><see cref="Details"/>, with the usage windows' shares for their bars.</summary>
    public static IReadOnlyList<DetailRow> DetailRows(AgentReport r, TimeProvider clock)
    {
        var rows = new List<DetailRow> { new(Tr.Agent_Agent, r.Agent) };
        if (r.Model is { Length: > 0 } model)
            rows.Add(new(Tr.Agent_Model, model));
        if (ContextLine(r) is { Length: > 0 } ctx)
            rows.Add(new(Tr.Agent_ContextLabel, ctx));
        if (TokenLine(r) is { Length: > 0 } tokens)
            rows.Add(new(Tr.Agent_Tokens, tokens));
        if (r.Cost is { } cost)
            rows.Add(new(Tr.Agent_Cost, Fmt(Tr.Agent_CostValue, cost)));
        if (r.ContextUsed is { } perRequest and > 0)
            rows.Add(new(Tr.Agent_PerRequest, Fmt(Tr.Agent_PerRequestValue, Tokens(perRequest))));
        if (LastRequestLine(r) is { Length: > 0 } request)
            rows.Add(new(Tr.Agent_LastRequest, request));
        if (r.Cache is { } cache)
        {
            if (CacheState(cache, clock) is { Length: > 0 } state)
                rows.Add(new(Tr.Agent_PromptCache, state));
            if (CacheSession(cache) is { Length: > 0 } fared)
                rows.Add(new(Tr.Agent_CacheSession, fared));
        }
        if (Join(" · ", r.Turns > 0 ? Fmt("{0}", r.Turns) : "", LastTurn(r)) is { Length: > 0 } turns)
            rows.Add(new(Tr.Agent_Turns, turns));
        if (r.Premium is { } premium)
            rows.Add(new(Tr.Agent_Premium, Fmt("{0:0.##}", premium)));
        if (r.Compactions > 0)
            rows.Add(new(Tr.Agent_Compactions, r.LastCompact is { } last
                ? Fmt(Tr.Agent_CompactionsLast, r.Compactions, When(last, clock))
                : Fmt("{0}", r.Compactions)));
        foreach (var limit in r.Limits)
            if (LimitValue(limit, clock) is { Length: > 0 } value)
                rows.Add(new(Fmt(Tr.Agent_LimitWindow, WindowName(limit)),
                    Left(limit.ResetsAt, clock) is { Length: > 0 } left ? Join(" · ", value, Fmt(Tr.Agent_LeftValue, left)) : value,
                    limit.Percent));
        if (r.RateLimitedAt is { } limited)
            rows.Add(new(Tr.Agent_RateLimited, r.RateLimitedUntil is { } until
                ? Fmt(Tr.Agent_SinceUntil, When(limited, clock), When(until, clock))
                : Fmt(Tr.Agent_Since, When(limited, clock))));
        if (r.Session is { Length: > 0 } session)
            rows.Add(new(Tr.Agent_Session, session));
        if (r.At is { } at)
            rows.Add(new(Tr.Agent_Reported, When(at, clock)));
        return rows;
    }

    /// <summary>
    /// The status bar's warning for an agent's account (design 22 D21 step 4), or null while it needs no
    /// one: stopped on a usage limit ("claude limited · until 15:00"), or a window not yet reset at
    /// <see cref="HighAt"/>% or more (the fullest: "claude 5h 84% · 1h12m left"), or one that at its pace
    /// so far fills before it resets (<see cref="FullAt"/>, the soonest: "claude 5h 62% · full ≈ 15:40").
    /// Spoken: every window with its reset, when one fills at this pace, then the sessions in
    /// <paramref name="fresh"/> (titles of those offering a fresh start), as a fresh start is what cuts
    /// what they re-read each turn.
    /// </summary>
    public static (string Text, string Spoken, bool Limited)? UsageWarning(AgentReport r, TimeProvider clock, IReadOnlyList<string> fresh,
        Func<AgentLimit, DateTimeOffset, (DateTimeOffset At, double Percent)?>? dayAgo = null)
    {
        var now = clock.GetUtcNow();
        var at = r.At ?? now;
        // Ordered, not MinBy: on value tuples MinBy throws when no window fills, where this gives the default.
        var filling = r.Limits.Select(l => (Limit: l, Full: FullAt(l, at, now, dayAgo?.Invoke(l, at))))
            .Where(f => f.Full is not null).OrderBy(f => f.Full).FirstOrDefault();
        string text;
        var limited = r.IsRateLimited(now);
        if (limited)
            text = r.RateLimitedUntil is { } until ? Fmt(Tr.Agent_UsageLimitedUntil, r.Agent, When(until, clock)) : Fmt(Tr.Agent_UsageLimited, r.Agent);
        else if (r.Limits.Where(l => l.Percent >= HighAt && !(l.ResetsAt <= now)).MaxBy(l => l.Percent) is { } worst)
            text = Join(" · ", Fmt(Tr.Agent_UsageNear, r.Agent, WindowName(worst), worst.Percent),
                Left(worst.ResetsAt, clock) is { Length: > 0 } left ? Fmt(Tr.Agent_LeftValue, left) : "");
        else if (filling.Full is { } full)
            text = Join(" · ", Fmt(Tr.Agent_UsageNear, r.Agent, WindowName(filling.Limit), filling.Limit.Percent),
                Fmt(Tr.Agent_FullAt, When(full, clock)));
        else
            return null;
        var windows = string.Join("; ", r.Limits.Where(l => l.Percent is not null).Select(l => $"{WindowName(l)} {LimitValue(l, clock)}"));
        var spoken = Join(" ", Fmt(Tr.Agent_UsageTip, r.Agent, windows),
            !limited && filling.Full is { } f ? Fmt(Tr.Agent_FullTip, WindowName(filling.Limit), When(f, clock)) : "",
            fresh.Count > 0 ? Fmt(Tr.Agent_UsageFresh, string.Join(", ", fresh)) : "");
        return (text, spoken, limited);
    }

    /// <summary>
    /// When a usage window fills if it goes on at its average pace since it opened (design 22 step 4's
    /// "full ≈ 15:40 at this pace"), or null: only from <see cref="MidAt"/>% (sooner, a few minutes'
    /// pace says little), only when that comes before the window resets, and never a time already
    /// passed (a report that old shows an agent no longer spending). The window's own numbers only: its
    /// share at <paramref name="at"/> (the report's time), its length and its reset; nothing reported, no forecast.
    /// Given <paramref name="dayAgo"/>, a reading of the same window about a day before (design 34), the pace is
    /// that day's instead: a night and a quiet day count, and a day with nothing spent forecasts nothing.
    /// </summary>
    public static DateTimeOffset? FullAt(AgentLimit l, DateTimeOffset at, DateTimeOffset now, (DateTimeOffset At, double Percent)? dayAgo = null)
    {
        if (l is not { Percent: { } p and >= MidAt and < 100, Minutes: { } minutes and > 0, ResetsAt: { } reset })
            return null;
        DateTimeOffset full;
        if (dayAgo is { } d && at > d.At)
        {
            var perHour = (p - d.Percent) / (at - d.At).TotalHours;
            if (perHour <= 0)
                return null;
            full = at + TimeSpan.FromHours((100 - p) / perHour);
        }
        else
        {
            var elapsed = at - (reset - TimeSpan.FromMinutes(minutes));
            if (elapsed <= TimeSpan.Zero)
                return null;
            full = at + elapsed * ((100 - p) / p);
        }
        return full < reset && full > now ? full : null;
    }

    /// <summary>
    /// A usage window's share as <paramref name="count"/> cells, filled as the owner's status line fills its
    /// bar: the nearest whole eighth, halves to even as <c>[math]::Round</c> does (4% none, 15% one, 52%
    /// four, 99.9% all), never more than all or fewer than none.
    /// </summary>
    public static IReadOnlyList<bool> QuotaCells(double percent, int count = 8)
    {
        // Out of range needs no clamp: below 0 fills none, above 100 all, as the cells are fixed.
        var filled = (int)Math.Round(percent / 100 * count);
        return [.. Enumerable.Range(0, count).Select(i => i < filled)];
    }

    /// <summary>From this share a bar is drawn yellow (the warning colour), as the owner's Claude status line does.</summary>
    public const double MidAt = 50;

    /// <summary>From this share it is drawn red (the error colour).</summary>
    public const double HighAt = 80;

    /// <summary>
    /// Which colour a share is drawn in, as the owner's Claude status line colours its context and usage
    /// windows (owner, 2026-11-30: "transpose" it): <see cref="QuotaBand.Low"/> green below
    /// <see cref="MidAt"/>, <see cref="QuotaBand.Mid"/> yellow, <see cref="QuotaBand.High"/> red from
    /// <see cref="HighAt"/>. The share is always written beside it, so colour is never the only cue.
    /// </summary>
    public static QuotaBand Band(double percent) => percent >= HighAt ? QuotaBand.High : percent >= MidAt ? QuotaBand.Mid : QuotaBand.Low;

    /// <summary>
    /// How long until a window resets, short as a status line says it: "1d8h", "4h10m", "37m", "&lt;1m";
    /// empty when the time is not reported or has passed (the agent's own numbers only, never a guess).
    /// </summary>
    public static string Left(DateTimeOffset? resetsAt, TimeProvider clock)
    {
        var left = resetsAt is { } at ? at - clock.GetUtcNow() : TimeSpan.Zero;
        if (left <= TimeSpan.Zero)
            return "";
        return left switch
        {
            { TotalDays: >= 1 } => Fmt(Tr.Agent_LeftDays, (int)left.TotalDays, left.Hours),
            { TotalHours: >= 1 } => Fmt(Tr.Agent_LeftHours, (int)left.TotalHours, left.Minutes),
            { TotalMinutes: >= 1 } => Fmt(Tr.Agent_LeftMinutes, (int)left.TotalMinutes),
            _ => Tr.Agent_LeftUnderMinute,
        };
    }

    /// <summary>"5h", "7d", "30d" in the current language, from the window's length; the reporter's own name when it gave none.</summary>
    public static string WindowName(AgentLimit l) => l.Minutes switch
    {
        { } m when m % 1440 == 0 => Fmt(Tr.Agent_WindowDays, m / 1440),
        { } m when m % 60 == 0 => Fmt(Tr.Agent_WindowHours, m / 60),
        _ => l.Name,
    };

    /// <summary>A token count, short: 950, 12.3k, 1.2M.</summary>
    public static string Tokens(long n) => n switch
    {
        < 1000 => Fmt("{0}", n),
        < 1_000_000 => Fmt("{0:0.#}k", n / 1000d),
        _ => Fmt("{0:0.#}M", n / 1_000_000d),
    };

    /// <summary>A time: "15:04" today, "Tue 09:00" another day, in <paramref name="clock"/>'s zone and the current language.</summary>
    public static string When(DateTimeOffset at, TimeProvider clock)
    {
        var culture = CultureInfo.GetCultureInfo(Tr.CultureName);
        var zone = clock.LocalTimeZone;
        var local = TimeZoneInfo.ConvertTime(at, zone);
        var today = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).Date;
        return local.Date == today
            ? ShortTime(local, culture)
            : local.ToString("ddd ", culture) + ShortTime(local, culture);
    }

    /// <summary>A clock time ("3:00 PM", "15:00") in <paramref name="culture"/>, the same on every OS: ICU on
    /// Linux puts a narrow no-break space before AM/PM where Windows puts a plain one.</summary>
    public static string ShortTime(DateTimeOffset local, CultureInfo culture) =>
        local.ToString("t", culture).Replace((char)0x202F, ' ');

    static string ContextLine(AgentReport r) => Join(" · ", (r.ContextUsed, r.ContextSize, r.ContextPercent) switch
    {
        ({ } used, { } size, { } pct) => Fmt(Tr.Agent_ContextOf, Tokens(used), Tokens(size), pct),
        ({ } used, _, _) => Fmt(Tr.Agent_ContextUsed, Tokens(used)),
        (_, _, { } pct) => Fmt(Tr.Agent_Context, pct),
        _ => "",
    }, r.Over200k ? Tr.Agent_Over200k : "");

    /// <summary>
    /// The last request split as the status line splits it, "1.2k new · 130k from cache · 0 written to cache ·
    /// 330 out"; empty unless the agent said the cache write or the output (else the <c>Each request</c> row
    /// already says it all). The new input is what is left of the context once the cache's parts are taken out.
    /// </summary>
    static string LastRequestLine(AgentReport r)
    {
        if (r.ContextCacheWrite is null && r.LastOut is null)
            return "";
        var fresh = r is { ContextUsed: { } used, ContextCacheRead: { } read, ContextCacheWrite: { } write } && used - read - write >= 0
            ? used - read - write
            : (long?)null;
        return Join(" · ",
            fresh is { } n ? Fmt(Tr.Agent_RequestNew, Tokens(n)) : "",
            r.ContextCacheRead is { } c ? Fmt(Tr.Agent_TokensCached, Tokens(c)) : "",
            r.ContextCacheWrite is { } w ? Fmt(Tr.Agent_RequestCacheWrite, Tokens(w)) : "",
            r.LastOut is { } o ? Fmt(Tr.Agent_RequestOut, Tokens(o)) : "");
    }

    /// <summary>
    /// Whether going on reads the conversation from the cache, "warm until 15:40 · 1h lifetime · 131k to write
    /// again once cold", or must write it all again, "cold since 15:40 · the next request writes 131k again".
    /// Cold follows the expiry time when said, with no new report needed.
    /// </summary>
    static string CacheState(AgentCache c, TimeProvider clock)
    {
        var warm = c.WarmAt(clock.GetUtcNow());
        if (warm is null)
            return "";
        var state = (warm.Value, c.ExpiresAt) switch
        {
            (true, { } at) => Fmt(Tr.Agent_CacheWarmUntil, When(at, clock)),
            (false, { } at) => Fmt(Tr.Agent_CacheColdSince, When(at, clock)),
            (true, null) => Tr.Agent_CacheWarm,
            (false, null) => Tr.Agent_CacheCold,
        };
        var ttl = c.TtlMinutes switch
        {
            { } m when m % 60 == 0 => Fmt(Tr.Agent_CacheTtl, Fmt(Tr.Agent_WindowHours, m / 60)),
            { } m => Fmt(Tr.Agent_CacheTtl, Fmt(Tr.Agent_LeftMinutes, m)),
            null => "",
        };
        var recache = c.Recache is { } n and > 0
            ? Fmt(warm.Value ? Tr.Agent_CacheRecacheIfCold : Tr.Agent_CacheRecacheNext, Tokens(n))
            : "";
        return Join(" · ", state, warm.Value ? ttl : "", recache);
    }

    /// <summary>"91% read from cache · 352k written · 2 misses · 14 requests"; empty when none is said.</summary>
    static string CacheSession(AgentCache c) => Join(" · ",
        c.HitPercent is { } hits ? Fmt(Tr.Agent_CacheHits, hits) : "",
        c.Writes is { } w and > 0 ? Fmt(Tr.Agent_CacheWritten, Tokens(w)) : "",
        c.Misses is { } m ? Count(m, Tr.Agent_CacheMissOnce, Tr.Agent_CacheMissMany) : "",
        c.Requests is { } q and > 0 ? Count(q, Tr.Agent_CacheRequestOnce, Tr.Agent_CacheRequestMany) : "");

    static string TokenLine(AgentReport r)
    {
        if (r.TokensIn is null && r.TokensOut is null)
            return "";
        var line = Fmt(Tr.Agent_TokensInOut, r.TokensIn is { } i ? Tokens(i) : "–", r.TokensOut is { } o ? Tokens(o) : "–");
        return r.TokensCacheRead is { } c and > 0 ? $"{line} · {Fmt(Tr.Agent_TokensCached, Tokens(c))}" : line;
    }

    static string LimitValue(AgentLimit l, TimeProvider clock) => (l.Percent, l.ResetsAt) switch
    {
        ({ } p, { } at) => Fmt(Tr.Agent_LimitResets, p, When(at, clock)),
        ({ } p, null) => Fmt(Tr.Agent_LimitUsed, p),
        _ => "",
    };

    static string Join(string separator, params string[] parts) => string.Join(separator, parts.Where(p => p.Length > 0));
}
