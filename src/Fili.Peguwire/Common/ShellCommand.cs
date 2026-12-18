namespace Fili.Peguwire.Common;

/// <summary>Program names and command lines as a shell reads them: pure text, no process started.</summary>
public static class ShellCommand
{
    /// <summary>
    /// The program's name without folder or extension, from a path of either kind of computer, read on
    /// either (<c>C:\x\pwsh.exe</c> and <c>/usr/bin/bash</c> give <c>pwsh</c> and <c>bash</c>; a name that
    /// is only an extension, <c>.bashrc</c>, stays as it is).
    /// </summary>
    public static string ProgramName(string path)
    {
        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.LastIndexOf('.') is > 0 and var dot ? name[..dot] : name;
    }

    /// <summary>
    /// <paramref name="value"/> as a PowerShell single-quoted literal: only a single quote is special,
    /// written twice. PowerShell takes the typographic ‘ ’ ‚ ‛ as single quotes too, so they are doubled
    /// as well; undoubled, a path such as <c>O’Brien</c> would end the literal.
    /// </summary>
    public static string PowerShellQuoted(string value) =>
        "'" + string.Concat(value.Select(c => c is '\'' or '‘' or '’' or '‚' or '‛' ? $"{c}{c}" : $"{c}")) + "'";

    /// <summary>
    /// <paramref name="argv"/> as a line to type into <paramref name="shell"/> (the terminal's own program):
    /// PowerShell, cmd or a POSIX shell, each quoting its own way; a word with nothing special stays bare.
    /// Null when an argument cannot be typed there as plain text (design 22d step 4): a control character
    /// anywhere (it would end the line early), and for cmd a <c>"</c> (it ends the quotes, so <c>&amp; …</c>
    /// after it runs) or <c>%</c>/<c>!</c> (expanded even inside quotes). Its arguments may come from the
    /// shared layout document, which any client of the core can write: refused, never escaped by guess.
    /// </summary>
    public static string? CommandLine(IReadOnlyList<string> argv, string? shell)
    {
        if (argv.Count == 0 || argv.Any(a => a.Any(char.IsControl)))
            return null;
        var kind = ProgramName(shell ?? "").ToLowerInvariant();
        if (kind is "pwsh" or "powershell")
        {
            static bool Bare(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./\\:=+".Contains(c));
            var line = string.Join(' ', argv.Select(a => Bare(a) ? a : PowerShellQuoted(a)));
            return Bare(argv[0]) ? line : "& " + line; // a quoted program is a string to PowerShell until called with &
        }

        if (kind is "cmd")
        {
            if (argv.Any(a => a.IndexOfAny(['"', '%', '!']) >= 0))
                return null;
            static bool Bare(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./\\:=+".Contains(c));
            // Inside quotes cmd takes & | < > ^ ( ) as text; the program then reads backslashes before the
            // closing quote as escaping it, so those are doubled.
            static string Quoted(string a) => "\"" + a + new string('\\', a.Length - a.TrimEnd('\\').Length) + "\"";
            return string.Join(' ', argv.Select(a => Bare(a) ? a : Quoted(a)));
        }

        static bool Plain(string a) => a.Length > 0 && a.All(c => char.IsLetterOrDigit(c) || "-_./:=+@%,".Contains(c));
        return string.Join(' ', argv.Select(a => Plain(a) ? a : "'" + a.Replace("'", "'\\''") + "'"));
    }
}
