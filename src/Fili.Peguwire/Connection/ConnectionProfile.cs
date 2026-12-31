using System.Text;

namespace Fili.Peguwire.Connection;

/// <summary>
/// A core reached through a command instead of this machine's own, such as
/// <c>ssh box hc connect --session work</c>: the command speaks hc's protocol on its input and output.
/// Or a computer joined by a pairing code (<see cref="Paired"/>, docs/design/17), with no command.
/// </summary>
/// <param name="Name">What the person calls it (the window title, <c>--profile</c>).</param>
/// <param name="Command">The command line; split into arguments by <see cref="CommandLine.Split"/>, never run by a shell. Empty for a joined computer.</param>
public sealed record ConnectionProfile(string Name, string Command)
{
    /// <summary>
    /// A computer joined by a pairing code: reached over SSH with the key the code carried, which is
    /// kept in the platform's secret store under <see cref="Transport.PairedMachine.Id"/>, never here.
    /// </summary>
    public Transport.PairedMachine? Paired { get; init; }

    /// <summary>Its computer's badge: up to three letters or digits; null: the name's initials.</summary>
    public string? Badge { get; init; }

    /// <summary>Its computer's badge colour, 0–5; null: its own by default.</summary>
    public int? Accent { get; init; }

    /// <summary>
    /// A joined computer the person let this computer's terminals reach (*Pair*'s Link, confirmed): true only
    /// then. The bridge, which finds a computer by name, carries hc's dial only for one marked so, so a link
    /// left on the core (forgotten while the core was out of reach) never reaches another computer joined
    /// later under that name. Unlink and a rename clear it.
    /// </summary>
    public bool? Linked { get; init; }

    /// <summary>
    /// The person disconnected it (owner, D124): true until they connect it again. Meanwhile it is never dialled, by
    /// a start, a restart or anything that dials by itself, and none of its terminals shows anywhere.
    /// </summary>
    public bool? Off { get; init; }

    /// <summary>The same core reached the same way (the badge may differ): changing only the badge keeps the connection.</summary>
    public bool SameReach(ConnectionProfile? other) => other is not null && other.Name == Name && other.Command == Command && other.Paired == Paired;

    /// <summary><paramref name="all"/> with <paramref name="profile"/>'s computer disconnected (<paramref name="off"/>) or connected again.</summary>
    public static List<ConnectionProfile> Turned(IReadOnlyList<ConnectionProfile> all, ConnectionProfile profile, bool off) =>
        all.Select(c => c.SameReach(profile) ? c with { Off = off ? true : null } : c).ToList();

    /// <summary>The arguments, program first; null when the line is empty or its quotes don't close.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string>? Arguments => Paired is null ? CommandLine.Split(Command) : null;
}

/// <summary>Which core this window shows: this machine's (no profile), or one reached through a profile.</summary>
/// <param name="Elsewhere">
/// This device has no core of its own (a phone, a browser: <see cref="CoreAccess.OnComputer"/> false), so
/// whatever it reaches, a joined computer included, is another machine even without a profile.
/// </param>
public sealed record ActiveConnection(ConnectionProfile? Profile, bool Elsewhere = false)
{
    /// <summary>A core on another machine (any profile, or any core from a device without one): local folders, pickers and paths mean nothing there.</summary>
    public bool IsRemote => Profile is not null || Elsewhere;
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

/// <summary>
/// Whether this platform can reach a core at all. A browser cannot (the core listens only on a local
/// socket or pipe, or through <c>hc connect</c>, and a page can start no program); <see cref="Unavailable"/>
/// then says so in the banner, and the head never starts the connection.
/// <see cref="OnComputer"/> is false on a phone or in a browser: no local <c>hc</c>, no connection
/// commands, no self-update, so Settings does not offer them.
/// </summary>
public sealed record CoreAccess(string? Unavailable = null, bool OnComputer = true)
{
    /// <summary>Every desktop: a local core, or a profile's command.</summary>
    public static CoreAccess Available { get; } = new();
}
