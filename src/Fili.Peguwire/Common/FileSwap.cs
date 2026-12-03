using System.Security.Cryptography;

namespace Fili.Peguwire.Common;

/// <summary>
/// Keeps a file at a path that never changes, up to date with another, even while a program runs from
/// it: Windows refuses to delete or overwrite a running executable but lets it be renamed, so the old
/// one is moved aside under a name of its own and removed once nothing runs it.
/// </summary>
public static class FileSwap
{
    const string Aside = ".old";

    /// <summary>
    /// Makes <paramref name="target"/> a copy of <paramref name="source"/> unless it already is one, and
    /// says whether it changed. A target in use is renamed aside first (<see cref="RemoveAside"/> clears it later).
    /// </summary>
    public static bool Put(string source, string target)
    {
        if (File.Exists(target) && Same(source, target))
            return false;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var part = target + ".part";
        File.Copy(source, part, overwrite: true);
        if (File.Exists(target))
        {
            try
            {
                File.Delete(target);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Running: renaming is allowed where deleting is not.
                File.Move(target, $"{target}.{Guid.NewGuid():n}{Aside}");
            }
        }

        File.Move(part, target);
        return true;
    }

    /// <summary>Removes the copies <see cref="Put"/> moved aside that nothing runs any more; returns how many are left.</summary>
    public static int RemoveAside(string target)
    {
        var left = 0;
        foreach (var old in Directory.EnumerateFiles(Path.GetDirectoryName(target)!, Path.GetFileName(target) + ".*" + Aside))
        {
            try
            {
                File.Delete(old);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                left++;
            }
        }

        return left;
    }

    static bool Same(string a, string b)
    {
        if (new FileInfo(a).Length != new FileInfo(b).Length)
            return false;
        using var one = File.OpenRead(a);
        using var two = File.OpenRead(b);
        return SHA256.HashData(one).AsSpan().SequenceEqual(SHA256.HashData(two));
    }
}
