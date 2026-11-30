namespace Fili.Peguwire.Common;

/// <summary>
/// What a click on one of Peguwire's system notifications opens (docs/design/22 step 4): the link
/// <c>filiarrochada-peguwire:open/&lt;terminal&gt;</c> for a notification about a terminal needing the
/// person, else <c>filiarrochada-peguwire:show</c> (the window only). Windows opens it as a link, Android
/// hands it to the app as an activation; Linux has the terminal in the process already. The terminal is
/// the alert's key (computer key and address), escaped. The scheme is frozen once published: the person's
/// computer registers it.
/// <para>
/// Anyone can open a link (a web page too), so it can do no more than a click could: bring the window
/// forward and open a terminal that is already in the list. Anything else in it is ignored.
/// </para>
/// </summary>
public static class NotificationLink
{
    /// <summary>The link's scheme, registered for the person on Windows. Frozen once published.</summary>
    public const string Scheme = "filiarrochada-peguwire";

    const string Show = Scheme + ":show";
    const string Open = Scheme + ":open/";

    /// <summary>Longer than any terminal's key; a longer link is not ours.</summary>
    const int MaxLength = 1024;

    /// <summary>The argument a notification's link starts the desktop app with (Windows: <c>"&lt;app&gt;" --open "%1"</c>).</summary>
    public const string OpenArgument = "--open";

    /// <summary>
    /// The link of a start from a notification (<c>--open &lt;link&gt;</c>), and that start's arguments
    /// emptied: a plain start. The link comes from outside (any page can open one), so a line with
    /// anything beside it, which a quote in a link could smuggle in, is a plain start with no link, and
    /// only a link <see cref="TryRead"/> reads is kept. Null, arguments untouched, for any other start.
    /// </summary>
    public static string? FromArguments(ref string[] args)
    {
        if (!args.Contains(OpenArgument))
            return null;
        var link = args is [OpenArgument, var only] && TryRead(only, out _) ? only : null;
        args = [];
        return link;
    }

    /// <summary>The link for a notification that opens <paramref name="terminal"/>, or only shows the window (null).</summary>
    public static string For(string? terminal) => terminal is { Length: > 0 } t ? Open + Uri.EscapeDataString(t) : Show;

    /// <summary>
    /// True for one of these links, with the terminal it opens (null: the window only); false for anything
    /// else, a link too long or not escaped as <see cref="For"/> makes it included.
    /// </summary>
    public static bool TryRead(string? link, out string? terminal)
    {
        terminal = null;
        if (link is null || link.Length > MaxLength)
            return false;
        if (link == Show)
            return true;
        if (!link.StartsWith(Open, StringComparison.Ordinal))
            return false;
        var escaped = link[Open.Length..];
        // Only what EscapeDataString writes: a quote, a space or a line break never came from Peguwire.
        if (escaped.Length == 0 || !escaped.All(c => char.IsAsciiLetterOrDigit(c) || c is '%' or '-' or '_' or '.' or '~'))
            return false;
        try
        {
            terminal = Uri.UnescapeDataString(escaped);
        }
        catch (UriFormatException)
        {
            return false;
        }
        return terminal.Length > 0;
    }
}
