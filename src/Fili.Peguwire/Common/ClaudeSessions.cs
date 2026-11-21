namespace Fili.Peguwire.Common;

/// <summary>
/// Which Claude Code conversation a running Claude is in, for <i>Start again</i>: <c>claude --resume</c>
/// with a conversation picked from its list leaves no trace in its command line, and its status report
/// carries no id. Claude keeps the conversation it is in as <c>CLAUDE_CODE_SESSION_ID</c> in its own
/// environment and gives it to every program it starts, so the newest process Claude started that has
/// it says which (seen with Claude Code on Windows, 2026-11-20). Only what Claude started: Claude's own
/// environment is what it inherited, and a core started from inside a Claude passes that Claude's
/// conversation to every terminal and every Claude in them (seen 2026-11-21: a new conversation was
/// recorded as the one that had started the core).
/// </summary>
public static class ClaudeSessions
{
    const string Variable = "CLAUDE_CODE_SESSION_ID";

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
    /// <c>--resume &lt;id&gt;</c> at the end.
    /// </summary>
    public static IReadOnlyList<string> Resuming(IReadOnlyList<string> argv, string id)
    {
        var result = new List<string> { argv[0] };
        for (var i = 1; i < argv.Count; i++)
        {
            var a = argv[i];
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

        result.Add("--resume");
        result.Add(id);
        return result;
    }
}
