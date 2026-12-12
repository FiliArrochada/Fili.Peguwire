namespace Fili.Peguwire.Common;

/// <summary>
/// Which Claude Code conversation a running Claude is in, for <i>Start again</i>: <c>claude --resume</c>
/// with a conversation picked from its list leaves no trace in its command line, and its status report
/// carries no id. First choice is the file Claude keeps about each running process
/// (<see cref="FromSessionFile"/>), which is there while it sits idle. Failing that, Claude keeps the
/// conversation it is in as <c>CLAUDE_CODE_SESSION_ID</c> in its own
/// environment and gives it to every program it starts, so the newest process Claude started that has
/// it says which (seen with Claude Code on Windows, 2026-11-20). Only what Claude started: Claude's own
/// environment is what it inherited, and a core started from inside a Claude passes that Claude's
/// conversation to every terminal and every Claude in them (seen 2026-11-21: a new conversation was
/// recorded as the one that had started the core).
/// </summary>
public static class ClaudeSessions
{
    /// <summary>The conversation Claude passes to what it starts.</summary>
    public const string Variable = "CLAUDE_CODE_SESSION_ID";

    /// <summary>Where a Claude keeps its files when not in <c>~/.claude</c>.</summary>
    public const string ConfigVariable = "CLAUDE_CONFIG_DIR";

    /// <summary>
    /// The file a running Claude keeps about itself, <c>sessions/&lt;pid&gt;.json</c> in its folder (its own
    /// <c>CLAUDE_CONFIG_DIR</c>, else <c>.claude</c> in <paramref name="home"/>); null without a process number.
    /// </summary>
    public static string? SessionFile(LocalProcess agent, string home)
    {
        if (agent.Pid <= 0)
            return null;
        var folder = agent.Environment?.GetValueOrDefault(ConfigVariable) is { Length: > 0 } configured
            ? configured
            : Path.Combine(home, ".claude");
        return Path.Combine(folder, "sessions", agent.Pid + ".json");
    }

    /// <summary>
    /// The conversation in a Claude's session file (<see cref="SessionFile"/>), when the file is
    /// <paramref name="agent"/>'s own: the same process number and the same start (<c>procStart</c>, the
    /// process's creation time as a Windows file time), so a file left by an earlier process whose number
    /// Windows gave again says nothing. Claude writes it at start and keeps it while it runs, idle or not,
    /// and a <c>/resume</c> moves its <c>sessionId</c> (seen with Claude Code on Windows, 2026-11-28).
    /// </summary>
    public static string? FromSessionFile(string json, LocalProcess agent)
    {
        if (agent.Pid <= 0 || agent.Started is not { } started)
            return null;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object
                || !root.TryGetProperty("pid", out var pid) || !pid.TryGetInt32(out var number) || number != agent.Pid
                || !root.TryGetProperty("procStart", out var start) || start.ToString() != started.ToFileTime().ToString(System.Globalization.CultureInfo.InvariantCulture)
                || !root.TryGetProperty("sessionId", out var session) || session.ValueKind != System.Text.Json.JsonValueKind.String
                || !Guid.TryParse(session.GetString(), out _))
                return null;
            return session.GetString();
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The conversation of the newest process under <paramref name="agent"/> (at any depth, never the
    /// agent itself) that names one, or null: none started yet, or the process tree is not known.
    /// </summary>
    public static string? Of(IReadOnlyList<LocalProcess> processes, LocalProcess agent)
    {
        if (agent.Pid == 0)
            return null;
        var below = new HashSet<int> { agent.Pid };
        // Nearest first (Under's order), so a parent is always met before its children.
        var started = processes.Where(p => p.Pid != 0 && p.Pid != agent.Pid && below.Contains(p.Parent) && below.Add(p.Pid)).ToList();
        return started
            .Select(p => (p.Started, Id: p.Environment?.GetValueOrDefault(Variable)))
            .Where(p => Guid.TryParse(p.Id, out _))
            .OrderByDescending(p => p.Started ?? DateTimeOffset.MinValue)
            .Select(p => p.Id)
            .FirstOrDefault();
    }

}
