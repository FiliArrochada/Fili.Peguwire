using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Transport.Relay;

/// <summary>
/// What a computer gives a device to reach its core through a relay: the relay's address, the room
/// the computer waits on there, the fingerprint of the computer's own certificate (the device speaks
/// TLS to the computer through the relay and accepts that certificate and no other), and a token made
/// for this one device. Carried as <c>peguwire-pair:1:relay:…</c>.
/// </summary>
/// <param name="Name">The machine's name, shown on the device.</param>
/// <param name="Relay">The relay's address (<c>wss://relay.example.org</c>).</param>
/// <param name="Room">The computer's room on the relay.</param>
/// <param name="Fingerprint">The SHA-256 of the computer's certificate, 64 hex digits.</param>
/// <param name="Token">The device's token. Secret: kept only in the device's encrypted store.</param>
/// <param name="Id">This pairing's id: the computer finds and removes the token by it (unpair).</param>
public sealed record RelayCode(string Name, string Relay, string Room, string Fingerprint, string Token, string Id)
{
    /// <summary>The kind relay codes and joined computers carry.</summary>
    public const string Kind = "relay";

    /// <summary>The link a QR code carries.</summary>
    public string ToLink() => PairingLink.Write(Kind, JsonSerializer.SerializeToUtf8Bytes(this, RelayJson.Default.RelayCode));

    /// <summary>Reads a relay code's link; null when it is not one or misses a part. Never throws on bad input.</summary>
    public static RelayCode? Parse(string? text)
    {
        if (PairingLink.Body(PairingLink.Normalize(text), Kind) is not { } body)
            return null;
        try
        {
            var code = JsonSerializer.Deserialize(body, RelayJson.Default.RelayCode);
            return code is not null && new[] { code.Name, code.Id }.All(s => s is { Length: > 0 }) && RelayAddress.Parse(code.Relay) is not null
                   && SafeText.IsPlain(code.Name, 100) && SafeText.IsPlain(code.Id, 64)
                   && RelayAddress.IsRoom(code.Room) && code.Token is { Length: >= DeviceTokens.MinLength }
                   && ComputerCertificate.IsFingerprint(code.Fingerprint)
                ? code
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>What the device keeps in its settings: everything but the token; the address names the relay and the room.</summary>
    public PairedMachine ToMachine()
    {
        var relay = RelayAddress.Parse(Relay)!;
        return new(Name, relay.Host, relay.Port, User: "", HostKey: Fingerprint, Id, Kind, Address: RelayAddress.Join(relay, Room).AbsoluteUri);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RelayCode))]
internal sealed partial class RelayJson : JsonSerializerContext;
