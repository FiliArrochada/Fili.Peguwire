namespace Fili.Peguwire.Command.Layout;

/// <summary>
/// The full path of a recorded program, found as a shell would find it (design 36 §7, spike 2026-12-22).
/// <c>again</c> starts an agent as the terminal's own program, and a Windows core takes a bare name with no
/// extension (<c>claude</c>, <c>copilot</c>) for a script and runs it through <c>sh</c>, which fails; given
/// the full path, or <c>node</c> and its script, it starts. A core's own PATH may also lack what the
/// person's shell adds (<c>~/.local/bin</c>). So the name is looked up here, in the asking terminal, whose
/// PATH is the shell's, and a name found nowhere is refused, never guessed.
/// </summary>
internal static class ProgramPath
{
    /// <summary>This computer's lookup: its PATH, and PATHEXT on Windows.</summary>
    public static string? Find(string program) =>
        Find(program, Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsWindows(),
            Environment.GetEnvironmentVariable("PATHEXT"), File.Exists);

    /// <summary>
    /// <paramref name="program"/> as a path the core can start: a path is kept when the file is there; a name
    /// is looked for in each folder of <paramref name="path"/>, on Windows with each of
    /// <paramref name="pathExt"/>'s extensions unless it has one. Null when found nowhere.
    /// </summary>
    public static string? Find(string program, string? path, bool windows, string? pathExt, Func<string, bool> exists)
    {
        if (program.Length == 0)
            return null;
        var separators = windows ? new[] { '\\', '/' } : ['/'];
        if (program.IndexOfAny(separators) >= 0)
            return exists(program) ? program : null;
        var extensions = windows && Path.GetExtension(program).Length == 0
            ? (pathExt ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [""];
        foreach (var folder in (path ?? "").Split(windows ? ';' : ':', StringSplitOptions.RemoveEmptyEntries))
            foreach (var extension in extensions)
            {
                var candidate = Path.Join(folder.Trim('"'), program + extension.ToLowerInvariant());
                if (exists(candidate))
                    return candidate;
            }
        return null;
    }
}
