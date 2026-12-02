using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Transport.Web;

/// <summary>
/// What a computer gives a device to reach its core through its web gateway: where the gateway
/// listens, the fingerprint of its certificate (so the device recognises it from the first contact,
/// with no certificate authority), and a token made for this one device, which the gateway accepts
/// until the device is unpaired. Carried as <c>peguwire-pair:1:web:…</c>.
/// </summary>
/// <param name="Name">The machine's name, shown on the device.</param>
/// <param name="Host">An address the device can reach (this network, or a VPN).</param>
/// <param name="Port">The gateway's port.</param>
/// <param name="Fingerprint">The SHA-256 of the gateway's certificate, 64 hex digits.</param>
/// <param name="Token">The device's token. Secret: kept only in the device's encrypted store.</param>
/// <param name="Id">This pairing's id: the computer finds and removes the token by it (unpair).</param>
public sealed record WebCode(string Name, string Host, int Port, string Fingerprint, string Token, string Id)
{
    /// <summary>The kind web codes and joined computers carry.</summary>
    public const string Kind = "web";

    /// <summary>The query parameter that carries the token to <c>/connect</c> (a browser's WebSocket cannot set headers).</summary>
    public const string TokenParameter = "token";

    /// <summary>The gateway's path for a connection.</summary>
    public const string ConnectPath = "/connect";

    /// <summary>
    /// The close status the gateway ends a socket with when its device was unpaired (4000–4999 are the
    /// application's own): the device forgets the computer. Fixed once published, like <see cref="Kind"/>.
    /// </summary>
    public const int UnpairedCloseStatus = 4001;

    /// <summary>The close description sent with <see cref="UnpairedCloseStatus"/>.</summary>
    public const string UnpairedCloseReason = "unpaired";

    /// <summary>The link a QR code carries.</summary>
    public string ToLink() => PairingLink.Write(Kind, JsonSerializer.SerializeToUtf8Bytes(this, WebJson.Default.WebCode));

    /// <summary>Reads a web code's link; null when it is not one or misses a part. Never throws on bad input.</summary>
    public static WebCode? Parse(string? text)
    {
        if (PairingLink.Body(PairingLink.Normalize(text), Kind) is not { } body)
            return null;
        try
        {
            var code = JsonSerializer.Deserialize(body, WebJson.Default.WebCode);
            return code is { Port: > 0 and < 65536 } && new[] { code.Name, code.Host, code.Id }.All(s => s is { Length: > 0 })
                   && SafeText.IsPlain(code.Name, 100) && SafeText.IsHost(code.Host) && SafeText.IsPlain(code.Id, 64)
                   && code.Token is { Length: >= DeviceTokens.MinLength } && ComputerCertificate.IsFingerprint(code.Fingerprint)
                ? code
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>What the device keeps in its settings: everything but the token; the fingerprint is the server's identity.</summary>
    public PairedMachine ToMachine() => new(Name, Host, Port, User: "", HostKey: Fingerprint, Id, Kind);

    /// <summary>The address a carrier connects to for <paramref name="machine"/> (TLS), the token in its query.</summary>
    public static Uri ConnectUri(PairedMachine machine, string token) =>
        new UriBuilder("wss", machine.Host, machine.Port, ConnectPath) { Query = $"{TokenParameter}={Uri.EscapeDataString(token)}" }.Uri;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WebCode))]
internal sealed partial class WebJson : JsonSerializerContext;
