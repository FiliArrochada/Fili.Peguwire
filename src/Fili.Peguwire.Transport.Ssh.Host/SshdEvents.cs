using System.Diagnostics.Eventing.Reader;
using System.Net;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>What sshd did with a connection, as its log says.</summary>
public enum SshdOutcome
{
    /// <summary>It got to the server; nothing more is said (closed, reset, timed out before logging in).</summary>
    Reached,

    /// <summary>Logged in.</summary>
    LetIn,

    /// <summary>Its key was not accepted (not in the keys file sshd reads, or refused).</summary>
    KeyRefused,

    /// <summary>It asked for an account the server does not have.</summary>
    UnknownAccount,
}

/// <summary>One attempt sshd logged: when, from where, and how it went.</summary>
public sealed record SshdAttempt(DateTimeOffset At, string From, SshdOutcome Outcome);

/// <summary>
/// What this computer's SSH server logged about attempts from other machines, so a device that never
/// arrives can be told apart: nothing reached the server (the network, the firewall, the address), or
/// it did and its key or account was turned away. Windows only (OpenSSH/Operational, which an
/// interactive user may read); loopback attempts are this app's own checks and left out. Only the
/// address and outcome are kept, never the account or key a line names.
/// </summary>
public static partial class SshdEvents
{
    /// <summary>An attempt from one of sshd's INFO lines, or null when the line names no remote address.</summary>
    public static SshdAttempt? Parse(DateTimeOffset at, string message)
    {
        if (Address().Match(message) is not { Success: true } match || !IPAddress.TryParse(match.Groups[1].Value, out var address))
            return null;
        // This computer's own checks, and the server saying where it listens (0.0.0.0, ::), are no attempt.
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return null;
        var outcome = message.StartsWith("Accepted ", StringComparison.Ordinal) ? SshdOutcome.LetIn
            : message.StartsWith("Invalid user ", StringComparison.Ordinal) ? SshdOutcome.UnknownAccount
            : message.StartsWith("Failed ", StringComparison.Ordinal) || message.Contains("by authenticating user ", StringComparison.Ordinal)
                ? SshdOutcome.KeyRefused
            // After a login (a disconnect, a reset): the device was let in.
            : message.EndsWith("[postauth]", StringComparison.Ordinal) ? SshdOutcome.LetIn
            : SshdOutcome.Reached;
        return new(at, address.ToString(), outcome);
    }

    /// <summary>
    /// The line without what comes in front, first line only: the program's name (<c>sshd: </c>,
    /// <c>sshd[412]: </c>, and since OpenSSH 9.8 <c>sshd-session: </c>) and the account the session
    /// runs as (<c>user: (null): </c>).
    /// </summary>
    internal static string Unprefixed(string text) => Prefix().Replace(text.Split('\n')[0].TrimEnd('\r'), "");

    [GeneratedRegex(@"^\s*sshd(-session)?(\[\d+\])?:\s*(user: [^:]*:\s*)?")]
    private static partial Regex Prefix();

    [SupportedOSPlatform("windows")]
    static string? Description(EventRecord record)
    {
        try
        {
            return record.FormatDescription();
        }
        catch (EventLogException)
        {
            return null;
        }
    }

    /// <summary>"&lt;address&gt; port &lt;n&gt;", as every sshd line about a connection has it.</summary>
    [GeneratedRegex(@"(\S+) port \d+")]
    private static partial Regex Address();

    /// <summary>The attempts logged since <paramref name="since"/>, oldest first; null when the log cannot be read.</summary>
    [SupportedOSPlatform("windows")]
    public static IReadOnlyList<SshdAttempt>? Since(DateTimeOffset since)
    {
        try
        {
            var time = since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture);
            var query = new EventLogQuery("OpenSSH/Operational", PathType.LogName, $"*[System[TimeCreated[@SystemTime>='{time}']]]");
            using var reader = new EventLogReader(query);
            var attempts = new List<SshdAttempt>();
            for (var record = reader.ReadEvent(); record is not null && attempts.Count < 500; record = reader.ReadEvent())
            {
                using (record)
                {
                    // The formatted message ("sshd: <line>"), else the event's last data item.
                    var text = Description(record) ?? (record.Properties.Count > 0 ? record.Properties[^1].Value as string : null);
                    if (text is null || record.TimeCreated is not { } created)
                        continue;
                    if (Parse(new DateTimeOffset(created), Unprefixed(text)) is { } attempt)
                        attempts.Add(attempt);
                }
            }

            return attempts;
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }
}
