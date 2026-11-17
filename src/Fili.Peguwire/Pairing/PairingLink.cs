using System.Text.Json.Serialization;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// The link every pairing code travels as: <c>peguwire-pair:1:&lt;kind&gt;:&lt;base64url JSON&gt;</c>,
/// URL-safe so a QR scanner hands it over whole. The kind is a word each transport project names
/// for itself (<see cref="IPairingTransport.Kind"/>): the base knows none of them, and a kind this
/// build carries no transport for is read as no code at all.
/// </summary>
public static class PairingLink
{
    /// <summary>The link's scheme and format version; the kind and a colon follow.</summary>
    public const string Scheme = "peguwire-pair", Prefix = Scheme + ":1:";

    /// <summary>The text with every space and line break taken out (a pasted link may be broken over lines).</summary>
    public static string Normalize(string? text) => new((text ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());

    /// <summary>The kind a link names, or null when it is not a link of this format.</summary>
    public static string? KindOf(string link)
    {
        if (!link.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        var end = link.IndexOf(':', Prefix.Length);
        return end > Prefix.Length ? link[Prefix.Length..end] : null;
    }

    /// <summary>The link for <paramref name="kind"/> carrying <paramref name="json"/>.</summary>
    public static string Write(string kind, byte[] json) =>
        Prefix + kind + ":" + Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>The JSON a link of <paramref name="kind"/> carries; null when it is another kind or not base64url.</summary>
    public static byte[]? Body(string link, string kind)
    {
        var prefix = Prefix + kind + ":";
        if (!link.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        var s = link[prefix.Length..].Replace('-', '+').Replace('_', '/');
        try
        {
            return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>A computer this phone is paired with (settings; its key is in the encrypted store under <see cref="Id"/>).</summary>
/// <param name="User">The account it logs in as (SSH); empty where a way in has none.</param>
/// <param name="HostKey">The server's identity the device checks: SSH's host key; empty where a way in has none yet.</param>
/// <param name="Kind">Its way in, as its code named it: picks the transport that reaches it.</param>
public sealed record PairedMachine(string Name, string Host, int Port, string User, string HostKey, string Id, string Kind)
{
    /// <summary>Where it is reached, as shown: <c>user@host</c>, or <c>host:port</c> without an account.</summary>
    [JsonIgnore]
    public string Reach => User.Length > 0 ? $"{User}@{Host}" : $"{Host}:{Port}";
}
