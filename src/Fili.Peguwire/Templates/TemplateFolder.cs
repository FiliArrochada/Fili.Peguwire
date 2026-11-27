namespace Fili.Peguwire.Templates;

/// <summary>
/// Where a computer's Herdr Core reads its templates: its config folder's <c>templates</c>. On Windows
/// that is <c>%APPDATA%\herdr-core\templates</c>; elsewhere <c>$XDG_CONFIG_HOME/herdr-core/templates</c>,
/// else <c>~/.config/herdr-core/templates</c> (seen with hc 0.1.21). The core expands no <c>~</c> and starts
/// a relative path in the folder of whatever connected to it, so the folder is asked of that computer's
/// shell (<c>machine.exec</c>): Windows' first, as <c>sh</c> echoes it unexpanded.
/// </summary>
public static class TemplateFolder
{
    /// <summary>Run by <c>%COMSPEC% /d /s /c</c> on Windows: the roaming app-data folder.</summary>
    public const string WindowsLine = "echo %APPDATA%";

    /// <summary>Run by <c>sh -c</c>: the XDG config folder.</summary>
    public const string UnixLine = "printf '%s' \"${XDG_CONFIG_HOME:-$HOME/.config}\"";

    /// <summary>The folder from <see cref="WindowsLine"/>'s output; null when it was not Windows' shell.</summary>
    public static string? FromWindows(string output) =>
        output.Trim() is { Length: > 0 } appData && !appData.Contains('%') && !appData.StartsWith('/')
            ? appData.TrimEnd('\\') + @"\herdr-core\templates"
            : null;

    /// <summary>The folder from <see cref="UnixLine"/>'s output; null unless it is an absolute path.</summary>
    public static string? FromUnix(string output) =>
        output.Trim() is { Length: > 1 } config && config.StartsWith('/')
            ? config.TrimEnd('/') + "/herdr-core/templates"
            : null;

    /// <summary>The template's file in <paramref name="folder"/>, with that computer's separator.</summary>
    public static string FileOf(string folder, string name) =>
        folder + (folder.Contains('\\') ? '\\' : '/') + name + ".md";
}
