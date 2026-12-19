using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// The devices one way in lets in with a token (the web gateway, the relay, Remote Desktop), kept in that way's
/// list in the settings: a device is recorded with its token's hash only, found by that hash in constant time
/// (<see cref="DeviceTokens.Find"/>), and forgotten on unpair.
/// </summary>
public sealed class TokenDeviceRoster(SettingsStore settings, Func<AppSettings, List<TokenDevice>?> list,
    Func<AppSettings, List<TokenDevice>, AppSettings> withList)
{
    /// <summary>A new device's name (the one asked for, or "device"), id and token. Nothing is recorded yet.</summary>
    public static (string Name, string Id, string Token) New(string deviceName) =>
        (deviceName.Trim() is { Length: > 0 } n ? n : "device", Guid.NewGuid().ToString("N")[..10], DeviceTokens.New());

    /// <summary>Records the device by its token's hash, with <paramref name="also"/> made in the same write.</summary>
    public void Add(string id, string name, string token, Func<AppSettings, AppSettings>? also = null) =>
        settings.Update(s => withList(also?.Invoke(s) ?? s,
            (list(s) ?? []).Append(new TokenDevice(id, name, DeviceTokens.Hash(token))).ToList()));

    /// <summary>The devices let in this way.</summary>
    public IReadOnlyList<PairedDevice> Devices() =>
        (list(settings.Current) ?? []).Select(d => new PairedDevice(d.Id, d.Name)).ToList();

    /// <summary>Forgets device <paramref name="id"/>: its token no longer lets it in.</summary>
    public void Remove(string id) => settings.Update(s => withList(s, (list(s) ?? []).Where(d => d.Id != id).ToList()));

    /// <summary>The device a token belongs to; null when none.</summary>
    public string? Authorize(string token) => DeviceTokens.Find(list(settings.Current), token);
}
