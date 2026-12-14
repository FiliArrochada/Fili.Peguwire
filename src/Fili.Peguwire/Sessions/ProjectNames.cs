using Fili.Peguwire.Agents;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// How the *Agents* window names a project, when the history keeps only an id (design 22 D24, design 25
/// Q1). On this computer the reporter's salt sits beside it, so the id of every folder a terminal here
/// works in can be worked out and matched: that folder's last name is the project's name. The id is never
/// reversed, only matched, and only the last name is kept, never the path. Elsewhere, and for a folder
/// never seen here, a project is numbered, and the person can name it; a name given is never replaced.
/// </summary>
public static class ProjectNames
{
    /// <summary>The key a name is kept under (<see cref="Settings.AppSettings.ProjectNames"/>): ids mean something only on their computer.</summary>
    public static string Key(string coreId, string projectId) => $"{coreId}/{projectId}";

    /// <summary>
    /// The salt's file on this computer: beside the reporter, where setup put it
    /// (<see cref="ComputerPlaces.Reporter"/>, found as that computer's shell finds it).
    /// </summary>
    public static string LocalSaltFile(bool windows, Func<string, string?> env)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var data = windows
            ? env("LOCALAPPDATA") is { Length: > 0 } local ? local : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify)
            : env("XDG_DATA_HOME") is { } xdg && xdg.StartsWith('/') ? xdg : home + "/.local/share";
        var places = new ComputerPlaces(windows, "", home, data, "", null, null, null);
        return places.Join(places.Peguwire, "bin", ProjectId.SaltFile);
    }

    /// <summary>
    /// The names <paramref name="folders"/> give, by key, for the ids not already named in
    /// <paramref name="known"/>: each folder's last name under the id this computer's
    /// <paramref name="salt"/> gives it. Two folders of one name both keep it.
    /// </summary>
    public static Dictionary<string, string> Learn(string coreId, byte[] salt, IEnumerable<string?> folders, bool windows,
        IReadOnlyDictionary<string, string> known)
    {
        var learnt = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var folder in folders.OfType<string>().Where(f => f.Length > 0).Distinct(StringComparer.Ordinal))
        {
            var key = Key(coreId, ProjectId.Of(folder, salt, windows));
            if (!known.ContainsKey(key) && LastName(folder, windows) is { Length: > 0 } name)
                learnt.TryAdd(key, name);
        }
        return learnt;
    }

    /// <summary>A folder's last name; a root (<c>/</c>, <c>C:\</c>) is named as it is.</summary>
    internal static string LastName(string folder, bool windows)
    {
        var separators = windows ? new[] { '\\', '/' } : ['/'];
        var trimmed = folder.TrimEnd(separators);
        if (trimmed.Length == 0 || (windows && trimmed.EndsWith(':')))
            return folder;
        var at = trimmed.LastIndexOfAny(separators);
        return at < 0 ? trimmed : trimmed[(at + 1)..];
    }
}
