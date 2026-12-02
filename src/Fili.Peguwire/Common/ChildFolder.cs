using System.Diagnostics;

namespace Fili.Peguwire.Common;

/// <summary>
/// The working folder every process Peguwire starts is given, never inherited: the person's home
/// (the system's temporary folder when there is none). Windows will not rename or delete a folder a
/// running process works in, and the installer renames the install folder to update or remove it. A
/// child inheriting the app's folder, or a core and its terminal holders inheriting the child's, kept
/// <c>%LOCALAPPDATA%\Peguwire\current</c> locked for weeks and failed an update.
/// </summary>
public static class ChildFolder
{
    /// <summary>The folder to start a child in.</summary>
    public static string Path
    {
        get
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return home.Length > 0 && Directory.Exists(home) ? home : System.IO.Path.GetTempPath();
        }
    }

    /// <summary><paramref name="start"/>, set to start in <see cref="Path"/>.</summary>
    public static ProcessStartInfo Outside(this ProcessStartInfo start)
    {
        start.WorkingDirectory = Path;
        return start;
    }
}
