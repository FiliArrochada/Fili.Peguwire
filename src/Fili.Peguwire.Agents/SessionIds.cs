using System.Text.RegularExpressions;

namespace Fili.Peguwire.Agents;

/// <summary>
/// The session ids an agent's resume takes, by the agent's reporting name (design 32 §3). An id goes onto
/// a command line, so only the exact shape its agent makes passes: a dashed GUID for Claude, Copilot,
/// Gemini and Codex (never braces, bare hex or spaces, which <see cref="Guid.TryParse(string?, out Guid)"/>
/// also takes), <c>ses_</c> and 26 letters and digits for OpenCode and Kilo (seen live). Nothing that
/// passes can start with <c>-</c>, so it is never read as an option. Any other agent resumes by no id.
/// </summary>
public static partial class SessionIds
{
    /// <summary>Whether <paramref name="id"/> is a session <paramref name="agent"/>'s resume can take.</summary>
    public static bool Resumable(string? agent, string? id) => id is not null && agent switch
    {
        "claude" or "copilot" or "gemini" or "codex" or "qwen" or "droid" or "grok" or "vibe" or "cursor" or "pi" or "openhands" => Dashed(id),
        // Kimi's: session_ and a dashed GUID (seen live 2026-12-12).
        "kimi" => id.StartsWith("session_", StringComparison.Ordinal) && Dashed(id["session_".Length..]),
        // Kiro's: sess_ and a dashed GUID (seen live 2026-12-12).
        "kiro" => id.StartsWith("sess_", StringComparison.Ordinal) && Dashed(id["sess_".Length..]),
        // Kilo's are OpenCode's (seen live 2026-12-12: ses_d963e2d5bffezWPRjjnZQdNYyz).
        "opencode" or "kilo" => OpenCode().IsMatch(id),
        // Junie's: session-, its start as yyMMdd-HHmmss and four letters and digits (seen live 2026-12-12:
        // session-261212-120158-xlye).
        "junie" => Junie().IsMatch(id),
        // Goose's: the day it began and a count (seen live 2026-12-12: 20261212_5).
        "goose" => Goose().IsMatch(id),
        // Cline's sessionContext.rootSessionId: a time in milliseconds and five letters or digits (seen live
        // 2026-12-12); its taskId (conv_…) is one turn's, which --id does not take.
        "cline" => Cline().IsMatch(id),
        // Hermes': local- and 64 hex digits for a session of its own command line (seen live 2026-12-12).
        "hermes" => Hermes().IsMatch(id),
        // Reasonix's: the start's date, time and nanoseconds, then its model (seen live 2026-12-12); a planner's
        // or subagent's <id>:<role> is not one --resume takes.
        "reasonix" => Reasonix().IsMatch(id),
        // Antigravity's conversationId: a GUID in lower case, as its --conversation takes it (seen live 2026-12-12).
        "antigravity" => LowerGuid().IsMatch(id),
        _ => false,
    };

    static bool Dashed(string id) => id.Length == 36 && Guid.TryParseExact(id, "D", out _);

    [GeneratedRegex(@"\Ases_[0-9a-f]{12}[0-9A-Za-z]{14}\z", RegexOptions.CultureInvariant)]
    private static partial Regex OpenCode();

    [GeneratedRegex(@"\Asession-[0-9]{6}-[0-9]{6}-[0-9a-z]{4}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Junie();

    [GeneratedRegex(@"\A[0-9]{8}_[0-9]{1,6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Goose();

    [GeneratedRegex(@"\A[0-9]{13}_[0-9a-z]{5}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Cline();

    [GeneratedRegex(@"\Alocal-[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Hermes();

    [GeneratedRegex(@"\A[0-9]{8}-[0-9]{6}\.[0-9]{1,9}-[A-Za-z0-9][A-Za-z0-9._+-]{0,95}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Reasonix();

    [GeneratedRegex(@"\A[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LowerGuid();
}
