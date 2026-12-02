using System.Text.RegularExpressions;

namespace Fili.Peguwire.Agents;

/// <summary>The <see cref="AgentRecord.Origin"/> words the reporter keeps; each frozen once published.</summary>
public static class Origins
{
    /// <summary>Started fresh by Peguwire from another session (<see cref="FromVariable"/>).</summary>
    public const string Handoff = "handoff";

    /// <summary>What a session-start event's <c>source</c> may say and be kept.</summary>
    public static readonly IReadOnlySet<string> Sources = new HashSet<string>(["startup", "clear", "resume", "compact", "fork"], StringComparer.Ordinal);

    /// <summary>Origins of a session seen from its very first moment: its first request is a fresh one.</summary>
    public static bool Fresh(string? origin) => origin is "startup" or "clear" or Handoff;

    /// <summary>
    /// The variable Peguwire sets on a terminal it starts fresh from another, holding the session it
    /// replaces as <see cref="SessionRef"/> writes it; Herdr Core adds it to the terminal's environment,
    /// which the agent typed into its shell inherits. The name is frozen once published.
    /// </summary>
    public const string FromVariable = "PEGUWIRE_FROM";
}

/// <summary>
/// One agent's session named across terminals, <c>&lt;agent&gt;:&lt;session&gt;</c>, as
/// <see cref="Origins.FromVariable"/> and <see cref="AgentRecord.From"/> carry it. Both sides are plain
/// ids (no <c>:</c>, no space), so it reads back unambiguously; anything else is no reference.
/// </summary>
public static partial class SessionRef
{
    /// <summary>The reference to <paramref name="session"/> of <paramref name="agent"/>; null unless both are plain ids.</summary>
    public static string? Format(string? agent, string? session) =>
        IsPlain(agent) && IsPlain(session) ? $"{agent}:{session}" : null;

    /// <summary>The agent and session <paramref name="value"/> names; null unless it is two plain ids.</summary>
    public static (string Agent, string Session)? Parse(string? value) =>
        value?.Split(':') is [var agent, var session] && IsPlain(agent) && IsPlain(session) ? (agent, session) : null;

    static bool IsPlain(string? id) => id is not null && Plain().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9._@+-]{1,128}$")]
    private static partial Regex Plain();
}
