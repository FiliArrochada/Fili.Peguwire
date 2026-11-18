namespace Fili.Peguwire.Transport.Relay;

/// <summary>
/// A relay's address and its paths. The relay server spells the same words on its side (it references
/// nothing of the app); the tests run one against the other.
/// </summary>
public static class RelayAddress
{
    const string WaitPath = "wait", JoinPath = "join", AcceptPath = "accept", RoomParameter = "room", SessionParameter = "session";

    /// <summary>
    /// The relay at <paramref name="text"/> as a WebSocket address, or null when it is not one: what a
    /// person types (<c>https://relay.example.org</c>, <c>relay.example.org</c>) becomes <c>wss://</c>.
    /// Plain <c>ws://</c> only to this machine (tests, a relay beside the computer): elsewhere the relay
    /// key would cross the network unencrypted.
    /// </summary>
    public static Uri? Parse(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "wss://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
            return null;
        var scheme = uri.Scheme switch
        {
            "wss" or "https" => "wss",
            "ws" or "http" when uri.IsLoopback => "ws",
            _ => null,
        };
        if (scheme is null)
            return null;
        // The paths go below whatever path the proxy puts it under.
        var path = uri.AbsolutePath.EndsWith('/') ? uri.AbsolutePath : uri.AbsolutePath + "/";
        return new UriBuilder(uri) { Scheme = scheme, Port = uri.IsDefaultPort ? -1 : uri.Port, Path = path }.Uri;
    }

    /// <summary>Where a browser opens Peguwire's page on <paramref name="relay"/>: the same place over https (http only to this machine).</summary>
    public static Uri Page(Uri relay) =>
        new UriBuilder(relay) { Scheme = relay.Scheme == "ws" ? "http" : "https", Port = relay.IsDefaultPort ? -1 : relay.Port }.Uri;

    /// <summary>Where a device asks for <paramref name="room"/>.</summary>
    public static Uri Join(Uri relay, string room) => Below(relay, JoinPath, $"{RoomParameter}={room}");

    /// <summary>Where a computer waits on <paramref name="room"/>.</summary>
    public static Uri WaitOn(Uri relay, string room) => Below(relay, WaitPath, $"{RoomParameter}={room}");

    /// <summary>Where a computer opens the socket for <paramref name="session"/>.</summary>
    public static Uri AcceptFor(Uri relay, string session) => Below(relay, AcceptPath, $"{SessionParameter}={Uri.EscapeDataString(session)}");

    /// <summary>A room id: 16 to 64 base64url characters (a computer makes one at random).</summary>
    public static bool IsRoom(string? room) =>
        room is { Length: >= 16 and <= 64 } && room.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>A fresh room id.</summary>
    public static string NewRoom() => Transport.DeviceTokens.New()[..22];

    static Uri Below(Uri relay, string path, string query) => new UriBuilder(relay) { Path = relay.AbsolutePath + path, Query = query }.Uri;
}
