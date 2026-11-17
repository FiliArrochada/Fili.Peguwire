namespace Fili.Peguwire.Transport.Relay.Server;

/// <summary>
/// The relay's paths and names. The app's relay client spells the same words on its own side (it
/// does not reference this server); the tests run one against the other.
/// </summary>
public static class RelayProtocol
{
    /// <summary>A computer's waiting socket (with the key).</summary>
    public const string Wait = "/wait";

    /// <summary>A device's socket, asking for a room.</summary>
    public const string Join = "/join";

    /// <summary>A computer's socket for one session (with the key).</summary>
    public const string Accept = "/accept";

    public const string RoomParameter = "room", SessionParameter = "session";

    /// <summary>The key travels as <c>Authorization: Bearer &lt;key&gt;</c>.</summary>
    public const string BearerPrefix = "Bearer ";

    /// <summary>A room id: 16 to 64 base64url characters (a computer makes one at random).</summary>
    public static bool IsRoom(string? room) =>
        room is { Length: >= 16 and <= 64 } && room.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
