using System.Text.RegularExpressions;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>What Windows' OpenSSH server configuration means for pairing.</summary>
public static partial class SshdConfig
{
    /// <summary>
    /// True when an active <c>Match Group administrators</c> block sends administrators' keys to
    /// <c>administrators_authorized_keys</c> (Windows' default): sshd then never reads an
    /// administrator's own <c>~/.ssh/authorized_keys</c>, where pairing writes. A commented-out block
    /// does not count; neither does a <c>Match</c> for other groups.
    /// </summary>
    public static bool SendsAdministratorsElsewhere(IEnumerable<string> lines) =>
        lines.Any(l => MatchAdministrators().IsMatch(l));

    [GeneratedRegex(@"^\s*Match\s+Group\s+(""?)administrators\1(\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex MatchAdministrators();
}
