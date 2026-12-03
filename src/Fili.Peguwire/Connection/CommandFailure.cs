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
    public enum Cause { KeyRefused, HostKeyChanged, NoHc, NoHelper, NoAnswer, Refused, NoRoute, NoSuchName, Other }

    /// <summary>The cause, from the newest line that names one; exit code 127 is a shell's "not found".</summary>
    public static Cause CauseOf(HerdrCommandException failure)
    {
        // An administrator's key on Windows runs Peguwire's helper (ADR-0022). PowerShell wraps its error
        // at the console's width, mid-word, so the helper's name is looked for in the lines joined again.
        var whole = string.Concat(failure.Output.Split('\n').Select(l => l.TrimEnd('\r')));
        if (Has(whole, HelperName) && Missing(whole))
            return Cause.NoHelper;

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
            if (NamesHc(line) && Missing(line))
                return Cause.NoHc;
        }

        return failure.ExitCode == 127 ? Cause.NoHc : Cause.Other;
    }

    /// <summary>
    /// The failure as a fixed English code for logs and details (<c>no-helper, exit 1</c>): its cause and
    /// exit code, never the command's words, which name paths and accounts.
    /// </summary>
    public static string Code(HerdrCommandException failure)
    {
        var cause = CauseOf(failure) switch
        {
            Cause.KeyRefused => "key-refused",
            Cause.HostKeyChanged => "host-key-changed",
            Cause.NoHc => "no-hc",
            Cause.NoHelper => "no-helper",
            Cause.NoAnswer => "no-answer",
            Cause.Refused => "refused",
            Cause.NoRoute => "no-route",
            Cause.NoSuchName => "no-such-name",
            _ => "command-ended",
        };
        return failure.ExitCode is { } code ? $"{cause}, exit {code}" : cause;
    }

    /// <summary>The command's failure in <paramref name="error"/> or anything it wraps (a loss after connecting), or null.</summary>
    public static HerdrCommandException? In(Exception? error)
    {
        for (var e = error; e is not null; e = e.InnerException)
            if (e is HerdrCommandException command)
                return command;
        return null;
    }

    /// <summary>
    /// What happened to <paramref name="where"/>'s command and what to check, in one banner, ending with
    /// the command's last line when it wrote one. A <paramref name="paired"/> computer's command is
    /// Peguwire's own (written there at pairing), so its hints never ask to edit one.
    /// </summary>
    public static string Explain(HerdrCommandException failure, string where, bool paired = false)
    {
        var said = Lines(failure.Output).LastOrDefault() is { } last
            ? " " + Fmt(Tr.Conn_CmdSaid, Transport.SafeText.OneLine(last, 200))
            : "";
        var (what, hint) = CauseOf(failure) switch
        {
            Cause.KeyRefused => (Fmt(Tr.Conn_CmdKeyRefused, where), Tr.Conn_CmdKeyRefusedHint),
            Cause.HostKeyChanged => (Fmt(Tr.Conn_CmdHostKey, where), Tr.Conn_CmdHostKeyHint),
            Cause.NoHc => (Fmt(Tr.Conn_CmdNoHc, where), paired ? Tr.Conn_CmdNoHcPairedHint : Tr.Conn_CmdNoHcHint),
            Cause.NoHelper => (Fmt(Tr.Conn_CmdNoHelper, where), Tr.Conn_CmdNoHelperHint),
            Cause.NoAnswer => (Fmt(Tr.Conn_CmdNoAnswer, where), Tr.Pair_NoAnswerHint),
            Cause.Refused => (Fmt(Tr.Conn_CmdRefused, where), Tr.Pair_RefusedSsh),
            Cause.NoRoute => (Fmt(Tr.Conn_CmdNoRoute, where), Tr.Pair_NoRouteHint),
            Cause.NoSuchName => (Fmt(Tr.Conn_CmdNoSuchName, where), Tr.Conn_CmdNoSuchNameHint),
            _ => (failure.ExitCode is { } code ? Fmt(Tr.Conn_CmdEnded, where, code) : Fmt(Tr.Conn_CmdNoReply, where), ""),
        };
        return string.Join(" ", new[] { what, hint }.Where(s => s.Length > 0)) + said;
    }

    // PowerShell (sshd's default shell on many Windows computers) ends an error with lines that say only
    // where it happened and its category; the line before them says what went wrong.
    static IEnumerable<string> Lines(string output) =>
        output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !PowerShellDecoration(l));

    static bool PowerShellDecoration(string line) =>
        line.StartsWith("+ ", StringComparison.Ordinal) || line == "+"
        || line.StartsWith("At line:", StringComparison.Ordinal) || line.StartsWith("At char:", StringComparison.Ordinal)
        || line.Trim('~', ' ').Length == 0;

    const string HelperName = "Fili.Peguwire.HcConnect";

    // sh: "hc: not found", bash: "hc: command not found", cmd and PowerShell: "'hc' is not recognized".
    static bool Missing(string text) => Has(text, "not found") || Has(text, "is not recognized") || Has(text, "No such file");

    static bool Has(string line, string words) => line.Contains(words, StringComparison.OrdinalIgnoreCase);

    static bool NamesHc(string line) =>
        line.StartsWith("hc:", StringComparison.Ordinal) || line.Contains("/hc:", StringComparison.Ordinal)
        || line.Contains(": hc:", StringComparison.Ordinal) || line.Contains("'hc'", StringComparison.Ordinal)
        || line.Contains("hc: command not found", StringComparison.Ordinal);
}
