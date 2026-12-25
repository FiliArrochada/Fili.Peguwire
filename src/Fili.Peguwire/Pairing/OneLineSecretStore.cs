using System.Text;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// Keeps every secret on one line in a store that cannot take several (D105): GNOME Keyring writes a
/// secret raw into a keyring kept without a password and cannot read that file back when a secret
/// spans lines, which loses every key in it. A secret goes in as <see cref="Mark"/> and its UTF-8 in
/// base64. A secret kept before this (several lines, no mark) is read as it is and rewritten on one
/// line, once; if that rewrite fails, the secret is still returned and the next read tries again.
/// </summary>
public sealed class OneLineSecretStore(ISecretStore inner) : ISecretStore
{
    /// <summary>Frozen once published: keyrings already hold secrets written with it.</summary>
    public const string Mark = "peguwire-b64:";

    public void Save(string id, string secret) => inner.Save(id, Encode(secret));

    public string? Load(string id)
    {
        var kept = inner.Load(id);
        if (kept is null)
            return null;
        if (kept.StartsWith(Mark, StringComparison.Ordinal))
            return Decode(kept);

        try
        {
            inner.Save(id, Encode(kept));
        }
        catch (InvalidOperationException)
        {
            // A locked keyring or a failed secret-tool: the key still works; the next read rewrites it.
        }

        return kept;
    }

    public void Delete(string id) => inner.Delete(id);

    internal static string Encode(string secret) => Mark + Convert.ToBase64String(Encoding.UTF8.GetBytes(secret));

    static string? Decode(string kept)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(kept[Mark.Length..]));
        }
        catch (FormatException)
        {
            return null; // not ours to guess at: the computer is joined again
        }
    }
}
