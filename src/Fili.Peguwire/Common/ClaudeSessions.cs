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

    /// <summary>The conversation id after <c>--resume</c>, if it is one.</summary>
    public static string? ResumedIn(IReadOnlyList<string> argv)
    {
        for (var i = argv.Count - 2; i >= 1; i--)
            if (argv[i] is "--resume" or "-r" && Guid.TryParse(argv[i + 1], out _))
                return argv[i + 1];
        return null;
    }

    /// <summary>
    /// <paramref name="argv"/> resuming conversation <paramref name="id"/>: any <c>--resume</c>/<c>-r</c>
    /// (and the value after it), <c>--continue</c>/<c>-c</c> or <c>--session-id</c> it had gives way to
    /// <c>--resume &lt;id&gt;</c> at the end, and a starting prompt that is then all that follows the
    /// program (<c>claude "do X"</c>) is dropped, so the conversation does not get it twice. Copilot takes the
    /// same <c>--resume &lt;id&gt;</c>; its starting prompt, <c>-i &lt;prompt&gt;</c>, is dropped too.
    /// </summary>
    public static IReadOnlyList<string> Resuming(IReadOnlyList<string> argv, string id)
    {
        var result = new List<string> { argv[0] };
        var copilot = argv[0][(argv[0].LastIndexOfAny(['\\', '/']) + 1)..].StartsWith("copilot", StringComparison.OrdinalIgnoreCase);
        for (var i = 1; i < argv.Count; i++)
        {
            var a = argv[i];
            // Copilot's starting prompt (copilot -i "do X") would be sent again into the resumed session.
            if (copilot && a is "-i" or "--interactive")
            {
                i++;
                continue;
            }
            if (copilot && a.StartsWith("--interactive=", StringComparison.Ordinal))
                continue;
            if (a is "--resume" or "-r")
            {
                // Its optional value (an id, or words to search for) goes with it, as Claude reads it.
                if (i + 1 < argv.Count && !argv[i + 1].StartsWith('-'))
                    i++;
                continue;
            }

            if (a is "--session-id")
            {
                i++;
                continue;
            }

            if (a is "--continue" or "-c" || a.StartsWith("--resume=", StringComparison.Ordinal) || a.StartsWith("--session-id=", StringComparison.Ordinal))
                continue;
            result.Add(a);
        }

        // A starting prompt (claude "do X") would be sent again into the resumed conversation. Only the
        // plain case is dropped, a lone word right after claude: further along, telling a prompt from an
        // option's value needs Claude's options (some take several), so that stays (owner, 2026-11-30).
        if (result.Count == 2 && !result[1].StartsWith('-'))
            result.RemoveAt(1);

        result.Add("--resume");
        result.Add(id);
        return result;
    }
}
