using System.Text;

namespace Fili.Peguwire.Transport;

/// <summary>
/// Text from outside (a pairing code's names and address, a server's banner) made safe to show and to
/// log: a code is written by whoever made it, so a name could carry a line break that forges a log
/// line, a terminal escape, or a direction mark that makes "Copy details" read other than it is.
/// </summary>
public static class SafeText
{
    /// <summary>
    /// True when <paramref name="text"/> has no control character and no direction mark, and is at most
    /// <paramref name="max"/> characters: what a code's name, account and id must be.
    /// </summary>
    public static bool IsPlain(string? text, int max) =>
        text is { Length: > 0 } && text.Length <= max && !text.Any(IsHidden);

    /// <summary>
    /// True when <paramref name="host"/> is a host name or an IP address a connection can be made to (no
    /// spaces, no path, at most 253 characters).
    /// </summary>
    public static bool IsHost(string? host) =>
        IsPlain(host, 253) && Uri.CheckHostName(host) != UriHostNameType.Unknown;

    /// <summary>
    /// <paramref name="text"/> on one line, every control character and direction mark shown as <c>?</c>,
    /// cut at <paramref name="max"/> characters: for a log line or details to copy.
    /// </summary>
    public static string OneLine(string? text, int max = 2000)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var builder = new StringBuilder(Math.Min(text.Length, max + 1));
        foreach (var c in text)
        {
            if (builder.Length >= max)
            {
                builder.Append('…');
                break;
            }

            builder.Append(IsHidden(c) ? '?' : c);
        }

        return builder.ToString();
    }

    /// <summary>A control character (line breaks, escapes) or a mark that changes the direction text is drawn in.</summary>
    // By number: C# reads unicode escapes before anything else, so the line separator written as an escape
    // breaks the source line it is on, even in a comment.
    static bool IsHidden(char c) =>
        char.IsControl(c)
        || (int)c is 0x061C or 0x200E or 0x200F or 0x2028 or 0x2029
        || (int)c is >= 0x202A and <= 0x202E
        || (int)c is >= 0x2066 and <= 0x2069;
}
