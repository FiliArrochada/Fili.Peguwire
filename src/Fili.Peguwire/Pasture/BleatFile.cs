namespace Fili.Peguwire.Pasture;

/// <summary>
/// The bleat written to a file for a player that only reads files (Linux, PR-19): in the user's own folder,
/// never the shared <c>/tmp</c>, where another user could have put a file or a link under a name known in
/// advance. The name is new each run and the file is made only if it does not exist yet, readable by the user
/// alone; it is deleted again on <see cref="Dispose"/> (the app closing).
/// </summary>
public sealed class BleatFile : IDisposable
{
    BleatFile(string path) => Path = path;

    /// <summary>Where the file is.</summary>
    public string Path { get; }

    /// <summary>
    /// The user's own folder: <c>$XDG_RUNTIME_DIR</c> (the user's alone, emptied at logout), else
    /// <c>~/.cache/peguwire</c>, made for the user alone.
    /// </summary>
    public static string Folder(string? runtime, string home) =>
        runtime is { Length: > 0 } && System.IO.Path.IsPathRooted(runtime) ? runtime : System.IO.Path.Combine(home, ".cache", "peguwire");

    /// <summary>The user's own folder for this system.</summary>
    public static string DefaultFolder => Folder(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>Writes <paramref name="wav"/> to a new file in <paramref name="folder"/>; throws <see cref="IOException"/> if it cannot.</summary>
    public static BleatFile Write(string folder, byte[] wav)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }
        var path = System.IO.Path.Combine(folder, $"peguwire-bleat-{Guid.NewGuid():N}.wav");
        using (var stream = new FileStream(path, options))
            stream.Write(wav);
        return new BleatFile(path);
    }

    public void Dispose()
    {
        try
        {
            File.Delete(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A player may still hold it on a system that locks open files; it is the user's own folder.
        }
    }
}
