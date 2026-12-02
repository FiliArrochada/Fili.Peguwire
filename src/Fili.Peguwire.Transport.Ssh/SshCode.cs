using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Transport.Ssh;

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
/// being that kind's own fields. This record is SSH's (<see cref="Kind"/>).
/// </remarks>
public sealed record SshCode(string Name, string Host, int Port, string User, string HostKey, string Key, string Id)
{
    /// <summary>The kind SSH's codes and joined computers carry.</summary>
    public const string Kind = "ssh";

    /// <summary>The link a QR code carries.</summary>
    public string ToLink() => PairingLink.Write(Kind, JsonSerializer.SerializeToUtf8Bytes(this, SshJson.Default.SshCode));

    /// <summary>
    /// Reads a link (or the same text pasted, with stray spaces or line breaks); null when it is not
    /// one, is from a newer format or another kind, or misses a part. Never throws on bad input: it
    /// comes from outside.
    /// </summary>
    public static SshCode? Parse(string? text)
    {
        if (PairingLink.Body(PairingLink.Normalize(text), Kind) is not { } body)
            return null;
        try
        {
            var code = JsonSerializer.Deserialize(body, SshJson.Default.SshCode);
            // Names and the address are shown and logged: whoever made the code chose them (SafeText).
            return code is { Port: > 0 and < 65536 } && new[] { code.Name, code.Host, code.User, code.HostKey, code.Key, code.Id }.All(s => s is { Length: > 0 })
                   && SafeText.IsPlain(code.Name, 100) && SafeText.IsHost(code.Host) && SafeText.IsPlain(code.User, 128)
                   && SafeText.IsPlain(code.Id, 64) && SafeText.IsPlain(code.HostKey, 4096)
                   && code.HostKey.StartsWith("ssh-", StringComparison.Ordinal) && code.Key.Contains("PRIVATE KEY", StringComparison.Ordinal)
                ? code
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>What the phone keeps in its settings: everything but the key, which goes to the encrypted store.</summary>
    public PairedMachine ToMachine() => new(Name, Host, Port, User, HostKey, Id, Kind);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SshCode))]
internal sealed partial class SshJson : JsonSerializerContext;
