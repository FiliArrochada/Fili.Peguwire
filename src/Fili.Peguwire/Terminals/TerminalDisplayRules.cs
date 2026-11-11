using System.Globalization;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>The one chip a terminal row shows. Never inferred from screen text (ADR-0007).</summary>
public enum TerminalDisplayState
{
    /// <summary>The program never reported a status (OSC 7501): it looks plain, not "idle".</summary>
    NoStatus,
    /// <summary>It reported something other than working, blocked or error, and nothing new is unread.</summary>
    Idle,
    /// <summary>A turn ended after the last one a person looked at.</summary>
    Done,
    /// <summary>It says it is working.</summary>
    Working,
    /// <summary>Blocked (a permission, a question, a login) or an error: it waits for a person.</summary>
    NeedsYou,
    /// <summary>The program ended; the record stays until removed.</summary>
    Ended,
}

/// <summary>
/// The display rules Herdr clients share, written from herdr-app's labels convention: <c>herdr.seen</c>
/// holds the last turn a person looked at, <c>herdr.pinned=1</c> pins.
/// </summary>
public static class TerminalDisplayRules
{
    /// <summary>The label holding the last turn a person looked at.</summary>
    public const string SeenLabel = "herdr.seen";

    /// <summary>The label that pins a terminal (value <c>1</c>).</summary>
    public const string PinnedLabel = "herdr.pinned";

    /// <summary>The chip for <paramref name="t"/>.</summary>
    public static TerminalDisplayState State(Terminal t)
    {
        if (t.State == TerminalStates.Finished)
            return TerminalDisplayState.Ended;
        switch (t.Status?.State)
        {
            case "blocked" or "error":
                return TerminalDisplayState.NeedsYou;
            case "working":
                return TerminalDisplayState.Working;
        }

        if (IsUnread(t))
            return TerminalDisplayState.Done;
        return t.Status is not null || t.Reported ? TerminalDisplayState.Idle : TerminalDisplayState.NoStatus;
    }

    /// <summary>How long a state has lasted, short: "&lt;1m", "5m", "2h", "3d" (a clock behind the core's reads as "&lt;1m").</summary>
    public static string AgeText(TimeSpan age) =>
        age.TotalMinutes < 1 ? "<1m"
        : age.TotalHours < 1 ? $"{(int)age.TotalMinutes}m"
        : age.TotalDays < 1 ? $"{(int)age.TotalHours}h"
        : $"{(int)age.TotalDays}d";

    /// <summary>
    /// How an ended terminal ended, in words, the same in its row and its pane: a known reason first
    /// (an exit code after a kill or a core stop belongs to the kill or the stop, not the program),
    /// then the exit code, then the core's own word with its underscores taken out.
    /// </summary>
    public static string EndedText(string? reason, int? exitCode) => reason switch
    {
        "killed" => Tr.Ended_Killed,
        "lost" => Tr.Ended_Lost,
        "server_stop" => Tr.Ended_CoreStopped,
        _ when exitCode is { } code => Fmt(Tr.Ended_Exited, code),
        null or "" => Tr.Ended_Ended,
        _ => reason.Replace('_', ' '),
    };

    /// <summary>A turn ended after the last one a person looked at.</summary>
    public static bool IsUnread(Terminal t) => t.Turn > Seen(t);

    /// <summary>The last turn a person looked at (0 when never).</summary>
    public static long Seen(Terminal t) =>
        t.Labels.TryGetValue(SeenLabel, out var v) && long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var seen) ? seen : 0;

    /// <summary>Pinned by any Herdr client.</summary>
    public static bool IsPinned(Terminal t) => t.Labels.TryGetValue(PinnedLabel, out var v) && v == "1";

    /// <summary>The number in an address (<c>t7</c> → 7, <c>rohan/t12</c> → 12) for ordering; long.MaxValue when none.</summary>
    public static long Number(string address)
    {
        var slash = address.LastIndexOf('/');
        var local = slash >= 0 ? address[(slash + 1)..] : address;
        return local.Length > 1 && local[0] == 't' && long.TryParse(local.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : long.MaxValue;
    }
}
