using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// What a computer gives the device that reaches it by Remote Desktop: the computer's id, which its
/// channels name (<see cref="RdpWire.Hello"/>), so the device finds its pipe among every open session's,
/// and a token made for this one device. Carried as <c>peguwire-pair:1:rdp:…</c>.
/// </summary>
/// <param name="Name">The machine's name, shown on the device.</param>
/// <param name="User">The Windows account whose session runs Peguwire there, shown as <c>user@name</c>.</param>
/// <param name="Computer">The computer's id (<see cref="RdpWire.IsComputerId"/>).</param>
/// <param name="Token">The device's token. Secret: kept only in the device's encrypted store.</param>
/// <param name="Id">This pairing's id: the computer finds and removes the token by it (unpair).</param>
public sealed record RdpCode(string Name, string User, string Computer, string Token, string Id)
{
    /// <summary>The kind Remote Desktop codes and joined computers carry.</summary>
    public const string Kind = "rdp";

    /// <summary>The link a QR code carries.</summary>
    public string ToLink() => PairingLink.Write(Kind, JsonSerializer.SerializeToUtf8Bytes(this, RdpJson.Default.RdpCode));

    /// <summary>Reads a Remote Desktop code's link; null when it is not one or misses a part. Never throws on bad input.</summary>
    public static RdpCode? Parse(string? text)
    {
        if (PairingLink.Body(PairingLink.Normalize(text), Kind) is not { } body)
            return null;
        try
        {
            var code = JsonSerializer.Deserialize(body, RdpJson.Default.RdpCode);
            return code is not null && new[] { code.Name, code.Id }.All(s => s is { Length: > 0 }) && code.User is not null
                   && SafeText.IsPlain(code.Name, 100) && SafeText.IsPlain(code.Id, 64) && (code.User.Length == 0 || SafeText.IsPlain(code.User, 128))
                   && RdpWire.IsComputerId(code.Computer) && code.Token is { Length: >= DeviceTokens.MinLength }
                ? code
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// What the device keeps in its settings: everything but the token. No address or port: the
    /// session is reached through whichever Remote Desktop window is open to it, so the computer's id
    /// stands as the identity the device checks (<see cref="PairedMachine.HostKey"/>).
    /// </summary>
    public PairedMachine ToMachine() => new(Name, Name, 0, User, HostKey: Computer, Id, Kind);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RdpCode))]
internal sealed partial class RdpJson : JsonSerializerContext;
