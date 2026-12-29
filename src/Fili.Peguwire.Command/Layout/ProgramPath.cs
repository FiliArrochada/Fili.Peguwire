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
    /// <summary>This computer's start of <paramref name="program"/>: <see cref="Command(string, string?, bool, string?, Func{string, bool}, Func{string, string?})"/> on its PATH and files.</summary>
    public static IReadOnlyList<string>? Command(string program) =>
        Command(program, Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsWindows(),
            Environment.GetEnvironmentVariable("PATHEXT"), File.Exists, FirstLine);

    /// <summary>
    /// What starts <paramref name="program"/> on a core whose PATH may lack the caller's: its full path, or, for a
    /// script run through <c>#!/usr/bin/env &lt;interpreter&gt;</c> off Windows, that interpreter found on the same
    /// PATH, its arguments, then the script. Seen live (2026-12-29): a core started with a bare PATH ran codex, an
    /// <c>env node</c> script, and env found no node. Null when the program or its interpreter is found nowhere, or
    /// <c>env</c> is given more than a program: refused, never guessed. An interpreter named by path is left to the
    /// system, which finds it whatever the PATH.
    /// </summary>
    public static IReadOnlyList<string>? Command(string program, string? path, bool windows, string? pathExt,
        Func<string, bool> exists, Func<string, string?> firstLine)
    {
        if (Find(program, path, windows, pathExt, exists) is not { } found)
            return null;
        if (windows || firstLine(found) is not { } line || !line.StartsWith("#!", StringComparison.Ordinal))
            return [found];
        var words = line[2..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count == 0 || words[0] != "/usr/bin/env" && words[0] != "/bin/env")
            return [found];
        var rest = words.Skip(1).SkipWhile(w => w == "-S").ToList();
        if (rest.Count == 0 || rest[0].StartsWith('-'))
            return null;
        return Find(rest[0], path, windows, pathExt, exists) is { } interpreter
            ? new[] { interpreter }.Concat(rest.Skip(1)).Append(found).ToList()
            : null;
    }

    /// <summary>A file's first line when it starts with <c>#!</c>, else null; unreadable is null.</summary>
    static string? FirstLine(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var buffer = new byte[256];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (read < 2 || buffer[0] != (byte)'#' || buffer[1] != (byte)'!')
                return null;
            var text = System.Text.Encoding.UTF8.GetString(buffer, 0, read);
            var end = text.IndexOf('\n');
            return (end >= 0 ? text[..end] : text).TrimEnd('\r');
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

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
