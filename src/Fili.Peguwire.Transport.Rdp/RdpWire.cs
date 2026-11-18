using System.Text;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// What the two ends of the Remote Desktop channel agree on. Compiled into the mstsc plug-in too, so
/// it uses nothing but the base library.
/// <para>
/// The session (<c>Fili.Peguwire.Transport.Rdp.Host</c>) opens dynamic channel <see cref="ChannelName"/>
/// and sends <see cref="Hello"/> with its computer's id first; the plug-in then offers that channel to
/// one client on the local pipe <see cref="PipeName"/>. From there the bytes are the device's: its
/// token line, the computer's one-byte answer, then the protocol.
/// </para>
/// </summary>
internal static class RdpWire
{
    /// <summary>The dynamic virtual channel's name (ASCII; never changes once published).</summary>
    public const string ChannelName = "Peguwire::Core";

    const string HelloPrefix = "peguwire-rdp:1:";

    /// <summary>The longest computer id: 32 lowercase hex digits are made, fewer are read.</summary>
    const int MaxIdLength = 32;

    /// <summary>A fresh computer id: 16 random bytes, lowercase hex.</summary>
    public static string NewComputerId() => Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));

    /// <summary>Whether <paramref name="id"/> is a computer id: 8 to 32 lowercase hex digits (it goes into a pipe's name).</summary>
    public static bool IsComputerId(string? id) =>
        id is { Length: >= 8 and <= MaxIdLength } && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>The first message on every channel: which computer is at the other end.</summary>
    public static byte[] Hello(string computerId) => Encoding.ASCII.GetBytes(HelloPrefix + computerId);

    /// <summary>The computer id a hello names; null when it is no hello.</summary>
    public static string? ParseHello(ReadOnlySpan<byte> message)
    {
        if (message.Length > HelloPrefix.Length + MaxIdLength)
            return null;
        var text = Encoding.ASCII.GetString(message);
        return text.StartsWith(HelloPrefix, StringComparison.Ordinal) && text[HelloPrefix.Length..] is var id && IsComputerId(id) ? id : null;
    }

    /// <summary>The local pipe the plug-in offers a computer's channels on, for this Windows user only.</summary>
    public static string PipeName(string computerId) => "peguwire-rdp-" + computerId;

    /// <summary>
    /// Whether a pipe of that name is offered now, found by listing the pipes, never by opening one
    /// (opening would take the channel behind it). Elsewhere .NET's pipes are sockets in the temp folder.
    /// </summary>
    public static bool PipeExists(string name)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                return File.Exists(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + name));
            foreach (var pipe in Directory.EnumerateFiles(@"\\.\pipe\"))
                if (string.Equals(Path.GetFileName(pipe), name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }
}
