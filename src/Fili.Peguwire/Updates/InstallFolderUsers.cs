namespace Fili.Peguwire.Updates;

/// <summary>A running process, with the folder it works in and its executable, when they could be read.</summary>
public sealed record RunningProcess(int Pid, string Name, string? Folder, string? Executable);

/// <summary>
/// The processes that keep the install folder from being renamed: Windows refuses to rename or delete a
/// folder any running process works in, and Velopack renames the install to update it and deletes it to
/// uninstall. Its own check only looks for executables inside the folder, so a process merely working
/// there (a core, a terminal's holder, its shell) goes unseen and the update fails with "Access denied".
/// A process is never stopped here: it may be a terminal the person is using (ADR-0009). They are named,
/// and the person decides.
/// </summary>
public static class InstallFolderUsers
{
    /// <summary>
    /// The install root for an app running from <paramref name="appFolder"/>: Velopack's root, the parent
    /// of <c>current</c>; null for a build that was not installed.
    /// </summary>
    public static string? Root(string appFolder)
    {
        var app = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appFolder));
        return string.Equals(Path.GetFileName(app), "current", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(app) : null;
    }

    /// <summary>
    /// The processes of <paramref name="all"/> working in <paramref name="root"/> or a folder under it
    /// while run from elsewhere, except <paramref name="self"/> (which is about to exit): the ones
    /// Velopack's own check misses. One run from inside (another Peguwire window) is Velopack's to close.
    /// A sibling folder that only starts with the same name (<c>PeguwireBridge</c> beside
    /// <c>Peguwire</c>) is not inside.
    /// </summary>
    public static IReadOnlyList<RunningProcess> Within(string root, IEnumerable<RunningProcess> all, int self, bool ignoreCase)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var top = Path.TrimEndingDirectorySeparator(root);
        bool Inside(string? path)
        {
            if (path is not { Length: > 0 })
                return false;
            var p = Path.TrimEndingDirectorySeparator(path);
            return p.Equals(top, comparison) || p.StartsWith(top + Path.DirectorySeparatorChar, comparison)
                || p.StartsWith(top + Path.AltDirectorySeparatorChar, comparison);
        }

        return all.Where(p => p.Pid != self && Inside(p.Folder) && !Inside(p.Executable)).OrderBy(p => p.Pid).ToList();
    }

    /// <summary>One line naming them: <c>hc.exe (1234), pwsh.exe (5678)</c>.</summary>
    public static string Describe(IEnumerable<RunningProcess> users) => string.Join(", ", users.Select(p => $"{p.Name} ({p.Pid})"));
}
