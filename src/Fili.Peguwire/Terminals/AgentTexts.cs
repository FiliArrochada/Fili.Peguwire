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

    /// <summary>The pane header's line: context and compactions, else the agent's name, so the details stay one click away.</summary>
    public static string Summary(AgentReport r) => Join(" · ", Context(r), Compactions(r)) is { Length: > 0 } s ? s : r.Agent;

    /// <summary>The row's tooltip lines below its own: model, tokens, compactions.</summary>
    public static string Tip(AgentReport r) => Join("\n", r.Model ?? "", Context(r), TokenLine(r), Compactions(r));

    /// <summary>Every reported fact as label and value, for the details dialog; times in <paramref name="clock"/>'s zone.</summary>
    public static IReadOnlyList<(string Label, string Value)> Details(AgentReport r, TimeProvider clock)
    {
        var rows = new List<(string, string)> { (Tr.Agent_Agent, r.Agent) };
        if (r.Model is { Length: > 0 } model)
            rows.Add((Tr.Agent_Model, model));
        if (ContextLine(r) is { Length: > 0 } ctx)
            rows.Add((Tr.Agent_ContextLabel, ctx));
        if (TokenLine(r) is { Length: > 0 } tokens)
            rows.Add((Tr.Agent_Tokens, tokens));
        if (r.Cost is { } cost)
            rows.Add((Tr.Agent_Cost, Fmt(Tr.Agent_CostValue, cost)));
        if (r.Premium is { } premium)
            rows.Add((Tr.Agent_Premium, Fmt("{0:0.##}", premium)));
        if (r.Compactions > 0)
            rows.Add((Tr.Agent_Compactions, r.LastCompact is { } last
                ? Fmt(Tr.Agent_CompactionsLast, r.Compactions, When(last, clock))
                : Fmt("{0}", r.Compactions)));
        foreach (var limit in r.Limits)
            if (LimitValue(limit, clock) is { Length: > 0 } value)
                rows.Add((Fmt(Tr.Agent_LimitWindow, WindowName(limit)), value));
        if (r.RateLimitedAt is { } limited)
            rows.Add((Tr.Agent_RateLimited, r.RateLimitedUntil is { } until
                ? Fmt(Tr.Agent_SinceUntil, When(limited, clock), When(until, clock))
                : Fmt(Tr.Agent_Since, When(limited, clock))));
        if (r.Session is { Length: > 0 } session)
            rows.Add((Tr.Agent_Session, session));
        if (r.At is { } at)
            rows.Add((Tr.Agent_Reported, When(at, clock)));
        return rows;
    }

    /// <summary>"claude · 5h 15% · 7d 46%": one agent's usage windows, short, for the sidebar's foot; empty when none has a share.</summary>
    public static string QuotaLine(AgentReport r)
    {
        var items = r.Limits.Where(l => l.Percent is not null).Select(l => Fmt(Tr.Agent_QuotaItem, WindowName(l), l.Percent)).ToList();
        return items.Count > 0 ? Join(" · ", [r.Agent, .. items]) : "";
    }

    /// <summary>The same line with every reset time, for its tooltip and a screen reader.</summary>
    public static string QuotaSpoken(AgentReport r, TimeProvider clock) =>
        Join(", ", [r.Agent, .. r.Limits.Where(l => l.Percent is not null).Select(l => $"{WindowName(l)} {LimitValue(l, clock)}")]);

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
            ? local.ToString("t", culture)
            : local.ToString("ddd ", culture) + local.ToString("t", culture);
    }

    static string ContextLine(AgentReport r) => (r.ContextUsed, r.ContextSize, r.ContextPercent) switch
    {
        ({ } used, { } size, { } pct) => Fmt(Tr.Agent_ContextOf, Tokens(used), Tokens(size), pct),
        ({ } used, _, _) => Fmt(Tr.Agent_ContextUsed, Tokens(used)),
        (_, _, { } pct) => Fmt(Tr.Agent_Context, pct),
        _ => "",
    };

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
