using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>
/// A saved connection's command (<c>ssh box hc connect</c>) that ended before Herdr Core answered, said
/// in words: why, read from what ssh or the shell wrote last, and what to check. The command's own last
/// line is quoted as written (ssh's words are never translated); it names hosts and accounts, so it is
/// shown and never logged.
/// </summary>
public static class CommandFailure
{
    /// <summary>What the command's words say happened.</summary>
    public enum Cause { KeyRefused, HostKeyChanged, NoHc, NoAnswer, Refused, NoRoute, NoSuchName, Other }

    /// <summary>The cause, from the newest line that names one; exit code 127 is a shell's "not found".</summary>
    public static Cause CauseOf(HerdrCommandException failure)
    {
        foreach (var line in Lines(failure.Output).Reverse())
        {
            if (Has(line, "Permission denied ("))
                return Cause.KeyRefused;
            if (Has(line, "Host key verification failed") || Has(line, "REMOTE HOST IDENTIFICATION HAS CHANGED"))
                return Cause.HostKeyChanged;
            if (Has(line, "Could not resolve hostname"))
                return Cause.NoSuchName;
            if (Has(line, "Connection timed out") || Has(line, "Operation timed out"))
                return Cause.NoAnswer;
            if (Has(line, "Connection refused"))
                return Cause.Refused;
            if (Has(line, "No route to host") || Has(line, "Network is unreachable"))
                return Cause.NoRoute;
            // sh: "hc: not found", bash: "hc: command not found", cmd and PowerShell: "'hc' is not recognized".
            if (NamesHc(line) && (Has(line, "not found") || Has(line, "is not recognized") || Has(line, "No such file")))
                return Cause.NoHc;
        }

        return failure.ExitCode == 127 ? Cause.NoHc : Cause.Other;
    }

    /// <summary>
    /// What happened to <paramref name="where"/>'s command and what to check, in one banner, ending with
    /// the command's last line when it wrote one.
    /// </summary>
    public static string Explain(HerdrCommandException failure, string where)
    {
        var said = Lines(failure.Output).LastOrDefault() is { } last
            ? " " + Fmt(Tr.Conn_CmdSaid, Transport.SafeText.OneLine(last, 200))
            : "";
        var (what, hint) = CauseOf(failure) switch
        {
            Cause.KeyRefused => (Fmt(Tr.Conn_CmdKeyRefused, where), Tr.Conn_CmdKeyRefusedHint),
            Cause.HostKeyChanged => (Fmt(Tr.Conn_CmdHostKey, where), Tr.Conn_CmdHostKeyHint),
            Cause.NoHc => (Fmt(Tr.Conn_CmdNoHc, where), Tr.Conn_CmdNoHcHint),
            Cause.NoAnswer => (Fmt(Tr.Conn_CmdNoAnswer, where), Tr.Pair_NoAnswerHint),
            Cause.Refused => (Fmt(Tr.Conn_CmdRefused, where), Tr.Pair_RefusedSsh),
            Cause.NoRoute => (Fmt(Tr.Conn_CmdNoRoute, where), Tr.Pair_NoRouteHint),
            Cause.NoSuchName => (Fmt(Tr.Conn_CmdNoSuchName, where), Tr.Conn_CmdNoSuchNameHint),
            _ => (failure.ExitCode is { } code ? Fmt(Tr.Conn_CmdEnded, where, code) : Fmt(Tr.Conn_CmdNoReply, where), ""),
        };
        return string.Join(" ", new[] { what, hint }.Where(s => s.Length > 0)) + said;
    }

    static IEnumerable<string> Lines(string output) =>
        output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);

    static bool Has(string line, string words) => line.Contains(words, StringComparison.OrdinalIgnoreCase);

    static bool NamesHc(string line) =>
        line.StartsWith("hc:", StringComparison.Ordinal) || line.Contains("/hc:", StringComparison.Ordinal)
        || line.Contains(": hc:", StringComparison.Ordinal) || line.Contains("'hc'", StringComparison.Ordinal)
        || line.Contains("hc: command not found", StringComparison.Ordinal);
}
