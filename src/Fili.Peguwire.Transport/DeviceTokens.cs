using System.Security.Cryptography;
using System.Text;

namespace Fili.Peguwire.Transport;

/// <summary>
/// The tokens a computer gives the devices it lets in by a way of its own (the web gateway, a relay):
/// random, carried only by the pairing code, and kept on the computer only as a SHA-256 hash, checked
/// in constant time.
/// </summary>
public static class DeviceTokens
{
    /// <summary>Shortest token a code may carry: 32 random bytes are 43 base64url characters.</summary>
    public const int MinLength = 43;

    /// <summary>A fresh token: 32 random bytes, base64url.</summary>
    public static string New() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>What the computer keeps of a token.</summary>
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>The device <paramref name="token"/> belongs to among <paramref name="devices"/>; null when none.</summary>
    public static string? Find(IEnumerable<TokenDevice>? devices, string token)
    {
        var hash = Encoding.ASCII.GetBytes(Hash(token));
        return (devices ?? []).FirstOrDefault(d => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(d.TokenHash), hash))?.Id;
    }
}
