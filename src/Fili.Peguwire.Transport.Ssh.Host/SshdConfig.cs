using System.Text.RegularExpressions;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>Whether an SSH server lets this account log in (<see cref="SshdConfig.Access(IEnumerable{string}, IReadOnlyList{string}, bool)"/>).</summary>
public enum SshdAccess
{
    Allowed,

    /// <summary>A <c>DenyUsers</c> pattern names it.</summary>
    DeniedByName,

    /// <summary><c>AllowUsers</c> is set and names it nowhere.</summary>
    NotListed,

    /// <summary>Its name passes, and <c>AllowGroups</c> or <c>DenyGroups</c> may still turn it away.</summary>
    LimitedByGroup,
}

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

    /// <summary>
    /// The port sshd listens on: the first active <c>Port</c> line before any <c>Match</c> block (sshd
    /// takes the first value it reads), else 22, its default. A server listening on several ports is
    /// reached on its first.
    /// </summary>
    public static int Port(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            if (MatchBlock().IsMatch(line))
                break;
            if (PortLine().Match(line) is { Success: true } port && int.TryParse(port.Groups[1].Value, out var number) && number is > 0 and < 65536)
                return number;
        }

        return 22;
    }

    /// <summary>The port in this machine's sshd configuration (Windows' or Linux's file), else 22.</summary>
    public static int Port()
    {
        try
        {
            return File.Exists(ConfigFile) ? Port(File.ReadLines(ConfigFile)) : 22;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 22;
        }
    }

    /// <summary>
    /// Whether sshd lets this account log in, by its <c>DenyUsers</c>, <c>AllowUsers</c>,
    /// <c>DenyGroups</c> and <c>AllowGroups</c> lines before any <c>Match</c> block (checked in that
    /// order, as sshd does). A pattern may hold <c>*</c> and <c>?</c>, and <c>user@host</c> counts by its
    /// user. Groups are not looked up: their lines only say the server limits by group.
    /// </summary>
    /// <param name="names">The account's names as sshd may see them (<c>zoe</c>, <c>desk\zoe</c>).</param>
    /// <param name="ignoreCase">Windows' sshd compares names without case.</param>
    public static SshdAccess Access(IEnumerable<string> lines, IReadOnlyList<string> names, bool ignoreCase)
    {
        List<string> allow = [], deny = [];
        var groups = false;
        foreach (var line in lines)
        {
            if (MatchBlock().IsMatch(line))
                break;
            var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2)
                continue;
            switch (words[0].ToLowerInvariant())
            {
                case "allowusers":
                    allow.AddRange(words[1..]);
                    break;
                case "denyusers":
                    deny.AddRange(words[1..]);
                    break;
                case "allowgroups" or "denygroups":
                    groups = true;
                    break;
            }
        }

        bool Names(string pattern)
        {
            var user = pattern.Split('@')[0];
            var glob = new Regex("^" + Regex.Escape(user).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + "$",
                (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None) | RegexOptions.CultureInvariant);
            return names.Any(glob.IsMatch);
        }

        if (deny.Any(Names))
            return SshdAccess.DeniedByName;
        if (allow.Count > 0 && !allow.Any(Names))
            return SshdAccess.NotListed;
        return groups ? SshdAccess.LimitedByGroup : SshdAccess.Allowed;
    }

    /// <summary>Whether this machine's sshd lets this account in; allowed when its configuration cannot be read.</summary>
    public static SshdAccess Access()
    {
        var names = OperatingSystem.IsWindows()
            ? new[] { Environment.UserName, $@"{Environment.UserDomainName}\{Environment.UserName}" }
            : [Environment.UserName];
        try
        {
            return File.Exists(ConfigFile) ? Access(File.ReadLines(ConfigFile), names, OperatingSystem.IsWindows()) : SshdAccess.Allowed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return SshdAccess.Allowed;
        }
    }

    static string ConfigFile => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ssh", "sshd_config")
        : "/etc/ssh/sshd_config";

    [GeneratedRegex(@"^\s*Port\s+(\d+)\s*(#.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PortLine();

    [GeneratedRegex(@"^\s*Match\s", RegexOptions.IgnoreCase)]
    private static partial Regex MatchBlock();
}
