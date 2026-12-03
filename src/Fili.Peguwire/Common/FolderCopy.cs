namespace Fili.Peguwire.Common;

/// <summary>Copies a folder's files into another, leaving out some top-level folders.</summary>
public static class FolderCopy
{
    /// <summary>
    /// Copies every file of <paramref name="from"/> that <paramref name="to"/> lacks, folders included
    /// (but not the top-level ones named in <paramref name="leaveOut"/>), and returns how many. A file
    /// already there is never overwritten: a program may be running from it. Filling in what is missing
    /// makes a new copy and repairs a half-removed one alike.
    /// </summary>
    public static int FillMissing(string from, string to, IReadOnlyCollection<string> leaveOut) => Fill(from, to, leaveOut, top: true);

    static int Fill(string from, string to, IReadOnlyCollection<string> leaveOut, bool top)
    {
        Directory.CreateDirectory(to);
        var copied = 0;
        foreach (var file in Directory.EnumerateFiles(from))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (File.Exists(target))
                continue;
            File.Copy(file, target);
            copied++;
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            var name = Path.GetFileName(folder);
            if (top && leaveOut.Contains(name, StringComparer.OrdinalIgnoreCase))
                continue;
            copied += Fill(folder, Path.Combine(to, name), leaveOut, top: false);
        }

        return copied;
    }
}
