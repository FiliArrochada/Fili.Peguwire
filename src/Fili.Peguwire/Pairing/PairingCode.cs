using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// What a computer gives a phone to reach its core: where its SSH server is, who to log in as, the
/// server's own key (so the phone recognises it from the first contact), and a key made for this one
/// phone, which that machine lets run nothing but <c>hc connect</c>. Carried as a link
/// (<c>peguwire-pair:1:ssh:…</c>) in a QR code, so a phone's camera app opens it in Peguwire.
/// </summary>
/// <param name="Name">The machine's name, shown on the phone.</param>
/// <param name="Host">An address the phone can reach (this network, or a VPN).</param>
/// <param name="Port">The SSH server's port.</param>
/// <param name="User">The account on that machine.</param>
/// <param name="HostKey">The server's public key as in <c>known_hosts</c> (<c>ssh-ed25519 AAAA…</c>).</param>
/// <param name="Key">The phone's private key (OpenSSH format). Secret: kept only in the phone's encrypted store.</param>
/// <param name="Id">This pairing's id: the computer finds and removes its key by it (unpair).</param>
/// <remarks>
/// Every way in shares the format: <c>peguwire-pair:1:&lt;kind&gt;:&lt;base64url JSON&gt;</c>, the JSON
/// being that kind's own fields. This record is SSH's (<see cref="PairingKinds.Ssh"/>).
/// </remarks>
public sealed record PairingCode(string Name, string Host, int Port, string User, string HostKey, string Key, string Id)
{
    /// <summary>The link's scheme and format version; the kind and a colon follow.</summary>
    public const string Scheme = "peguwire-pair", Prefix = Scheme + ":1:";

    /// <summary>The start of an SSH code's link.</summary>
    public const string SshPrefix = Prefix + PairingKinds.Ssh + ":";

    /// <summary>Which way in this code is for: in the link, before the JSON.</summary>
    [JsonIgnore]
    public string Kind => PairingKinds.Ssh;

    /// <summary>The link a QR code carries.</summary>
    public string ToLink() => SshPrefix + Base64Url(JsonSerializer.SerializeToUtf8Bytes(this, PairingJson.Default.PairingCode));

    /// <summary>
    /// Reads a link (or the same text pasted, with stray spaces or line breaks); null when it is not
    /// one, is from a newer format or another kind, or misses a part. Never throws on bad input: it
    /// comes from outside.
    /// </summary>
    public static PairingCode? Parse(string? text)
    {
        var link = new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (!link.StartsWith(SshPrefix, StringComparison.Ordinal))
            return null;
        try
        {
            var code = JsonSerializer.Deserialize(FromBase64Url(link[SshPrefix.Length..]), PairingJson.Default.PairingCode);
            return code is { Port: > 0 and < 65536 } && new[] { code.Name, code.Host, code.User, code.HostKey, code.Key, code.Id }.All(s => s is { Length: > 0 })
                   && code.HostKey.StartsWith("ssh-", StringComparison.Ordinal) && code.Key.Contains("PRIVATE KEY", StringComparison.Ordinal)
                ? code
                : null;
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
    }

    /// <summary>What the phone keeps in its settings: everything but the key, which goes to the encrypted store.</summary>
    public PairedMachine ToMachine() => new(Name, Host, Port, User, HostKey, Id, Kind);

    static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    static byte[] FromBase64Url(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
    }
}

/// <summary>A computer this phone is paired with (settings; its key is in the encrypted store under <see cref="Id"/>).</summary>
/// <param name="Kind">Its way in (<see cref="PairingKinds"/>): picks the transport that reaches it.</param>
public sealed record PairedMachine(string Name, string Host, int Port, string User, string HostKey, string Id, string Kind);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PairingCode))]
internal sealed partial class PairingJson : JsonSerializerContext;
