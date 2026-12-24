using System.Text.RegularExpressions;

namespace Fili.Peguwire.Agents;

/// <summary>
/// The session ids an agent's resume takes, by the agent's reporting name (design 32 §3), as its
/// <see cref="AgentKind.SessionId"/> says. An id goes onto a command line, so only the exact shape its agent
/// makes passes: a dashed GUID for Claude, Copilot, Gemini and Codex (never braces, bare hex or spaces, which
/// <see cref="Guid.TryParse(string?, out Guid)"/> also takes), <c>ses_</c> and 26 letters and digits for
/// OpenCode and Kilo (seen live). Nothing that passes can start with <c>-</c>, so it is never read as an
/// option. Any other agent resumes by no id.
/// </summary>
public static partial class SessionIds
{
    /// <summary>Whether <paramref name="id"/> is a session <paramref name="agent"/>'s resume can take.</summary>
    public static bool Resumable(string? agent, string? id) => id is not null && AgentKinds.Find(agent)?.SessionId(id) == true;

    internal static bool Dashed(string id) => id.Length == 36 && Guid.TryParseExact(id, "D", out _);

    /// <summary>Kimi's: session_ and a dashed GUID (seen live 2026-12-12).</summary>
    internal static bool KimiId(string id) => id.StartsWith("session_", StringComparison.Ordinal) && Dashed(id["session_".Length..]);

    /// <summary>Kiro's: sess_ and a dashed GUID (seen live 2026-12-12).</summary>
    internal static bool KiroId(string id) => id.StartsWith("sess_", StringComparison.Ordinal) && Dashed(id["sess_".Length..]);

    /// <summary>OpenCode's and Kilo's: ses_, 12 hex digits and 14 letters or digits.</summary>
    internal static bool OpenCodeId(string id) => OpenCode().IsMatch(id);

    /// <summary>Junie's: session-, its start as yyMMdd-HHmmss and four letters and digits (seen live 2026-12-12: session-261212-120158-xlye).</summary>
    internal static bool JunieId(string id) => Junie().IsMatch(id);

    /// <summary>Goose's: the day it began and a count (seen live 2026-12-12: 20261212_5).</summary>
    internal static bool GooseId(string id) => Goose().IsMatch(id);

    /// <summary>
    /// Cline's sessionContext.rootSessionId: a time in milliseconds and five letters or digits (seen live
    /// 2026-12-12); its taskId (conv_…) is one turn's, which --id does not take.
    /// </summary>
    internal static bool ClineId(string id) => Cline().IsMatch(id);

    /// <summary>Hermes': local- and 64 hex digits for a session of its own command line (seen live 2026-12-12).</summary>
    internal static bool HermesId(string id) => Hermes().IsMatch(id);

    /// <summary>
    /// Reasonix's: the start's date, time and nanoseconds, then its model (seen live 2026-12-12); a planner's
    /// or subagent's &lt;id&gt;:&lt;role&gt; is not one --resume takes.
    /// </summary>
    internal static bool ReasonixId(string id) => Reasonix().IsMatch(id);

    /// <summary>Antigravity's conversationId: a GUID in lower case, as its --conversation takes it (seen live 2026-12-12).</summary>
    internal static bool AntigravityId(string id) => LowerGuid().IsMatch(id);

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
