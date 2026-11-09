using System.Text;

namespace Fili.Peguwire.Connection;

/// <summary>
/// A core reached through a command instead of this machine's own, such as
/// <c>ssh box hc connect --session work</c>: the command speaks hc's protocol on its input and output.
/// </summary>
/// <param name="Name">What the person calls it (the window title, <c>--profile</c>).</param>
/// <param name="Command">The command line; split into arguments by <see cref="CommandLine.Split"/>, never run by a shell.</param>
public sealed record ConnectionProfile(string Name, string Command)
{
    /// <summary>The arguments, program first; null when the line is empty or its quotes don't close.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string>? Arguments => CommandLine.Split(Command);
}

/// <summary>Which core this window shows: this machine's (no profile), or one reached through a profile.</summary>
public sealed record ActiveConnection(ConnectionProfile? Profile)
{
    /// <summary>A core on another machine (any profile): local folders, pickers and paths mean nothing there.</summary>
    public bool IsRemote => Profile is not null;
}

/// <summary>Splits a command line into arguments the way a POSIX shell would, without running anything.</summary>
public static class CommandLine
{
    /// <summary>
    /// Words separated by whitespace; <c>'…'</c> keeps everything literally, <c>"…"</c> keeps spaces and
    /// takes <c>\"</c> and <c>\\</c>. A backslash outside quotes is an ordinary character, so Windows paths
    /// (<c>C:\…\ssh.exe</c>) need no quoting. Null when the line has no words or a quote is left open.
    /// </summary>
    public static IReadOnlyList<string>? Split(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;
        var words = new List<string>();
        var word = new StringBuilder();
        var inWord = false;
        char? quote = null;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quote == '\'')
            {
                if (c == '\'')
                    quote = null;
                else
                    word.Append(c);
            }
            else if (quote == '"')
            {
                if (c == '"')
                    quote = null;
                else if (c == '\\' && i + 1 < line.Length && line[i + 1] is '"' or '\\')
                    word.Append(line[++i]);
                else
                    word.Append(c);
            }
            else if (char.IsWhiteSpace(c))
            {
                if (inWord)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    inWord = false;
                }
            }
            else
            {
                inWord = true;
                if (c is '\'' or '"')
                    quote = c;
                else
                    word.Append(c);
            }
        }

        if (quote is not null)
            return null;
        if (inWord)
            words.Add(word.ToString());
        return words.Count > 0 ? words : null;
    }
}
