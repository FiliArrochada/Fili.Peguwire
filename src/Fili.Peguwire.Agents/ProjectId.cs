using System.Security.Cryptography;
using System.Text;

namespace Fili.Peguwire.Agents;

/// <summary>
/// A project's id (design 22 D24): the first 16 hex digits of HMAC-SHA256 of its folder under a salt made
/// once on that computer and kept beside the reporter, so equal folders give equal ids there and nobody
/// without the salt can tell, or guess, which folder it is (the label is any core client's to read).
/// The reporter makes the salt and the id; the app, on the same computer, only reads the salt to tell
/// which of the folders it knows an id is (design 25 Q1). Both compute it here, so they always agree.
/// </summary>
public static class ProjectId
{
    /// <summary>The salt's file, beside the reporter. Frozen once published.</summary>
    public const string SaltFile = "project.salt";

    /// <summary>The salt's length; a file of another length is not a salt.</summary>
    public const int SaltBytes = 32;

    public static string Of(string folder, byte[] salt, bool windows) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(salt, Encoding.UTF8.GetBytes(Normal(folder, windows))))[..16];

    /// <summary>One spelling per folder: no trailing separator; on Windows one separator and no case.</summary>
    internal static string Normal(string folder, bool windows)
    {
        var f = windows ? folder.Replace('/', '\\').ToLowerInvariant() : folder;
        var trimmed = f.TrimEnd(windows ? '\\' : '/');
        return trimmed.Length == 0 || (windows && trimmed.EndsWith(':')) ? f : trimmed; // a root keeps its separator
    }

    /// <summary>The salt in <paramref name="file"/>, read only; null when there is none, or not one a reporter wrote.</summary>
    public static byte[]? ReadSalt(string file)
    {
        try
        {
            if (!File.Exists(file))
                return null;
            var salt = File.ReadAllBytes(file);
            return salt.Length == SaltBytes ? salt : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
