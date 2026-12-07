using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Fili.Peguwire.Companion.Bridge;

/// <summary>
/// The bridge's framing between <c>peguwire mcp --pipe</c> and the app (ADR-0029): each message is a
/// 4-byte little-endian length and that many bytes, at most <see cref="MaxMessage"/>. The helper's first
/// message is the secret; the app answers <see cref="Accepted"/> or closes. After that every message is one
/// JSON-RPC message, as the agent wrote it or as the app answers it. Base library only: the NativeAOT
/// command uses it too.
/// </summary>
public static class BridgeWire
{
    /// <summary>The largest message either side sends or accepts (64 KiB, provisional).</summary>
    public const int MaxMessage = 64 * 1024;

    /// <summary>The app's one-byte answer to a right secret.</summary>
    public const byte Accepted = 1;

    public static async ValueTask WriteAsync(Stream stream, ReadOnlyMemory<byte> message, CancellationToken cancel)
    {
        if (message.Length is 0 or > MaxMessage)
            throw new InvalidDataException("A bridge message is empty or too large.");
        var head = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(head, message.Length);
        await stream.WriteAsync(head, cancel).ConfigureAwait(false);
        await stream.WriteAsync(message, cancel).ConfigureAwait(false);
        await stream.FlushAsync(cancel).ConfigureAwait(false);
    }

    /// <summary>The next message, or null when the other side closed between messages.</summary>
    /// <exception cref="InvalidDataException">A length out of bounds, or the stream ended inside a message.</exception>
    public static async ValueTask<byte[]?> ReadAsync(Stream stream, CancellationToken cancel)
    {
        var head = new byte[4];
        var got = await stream.ReadAtLeastAsync(head, 4, throwOnEndOfStream: false, cancel).ConfigureAwait(false);
        if (got == 0)
            return null;
        if (got < 4)
            throw new InvalidDataException("A bridge message ended early.");
        var length = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (length is <= 0 or > MaxMessage)
            throw new InvalidDataException("A bridge message is empty or too large.");
        var body = new byte[length];
        if (await stream.ReadAtLeastAsync(body, length, throwOnEndOfStream: false, cancel).ConfigureAwait(false) < length)
            throw new InvalidDataException("A bridge message ended early.");
        return body;
    }
}

/// <summary>
/// What reaches the helper through its environment (never its arguments): the app's process id, for the
/// server identity check before anything is sent, and the secret, both new for each agent process
/// (FR-25). The variable's name is frozen once published (05 § Names frozen); its value is
/// <c>1.&lt;app pid&gt;.&lt;secret, base64url&gt;</c>.
/// </summary>
public readonly record struct BridgeKey(int AppProcessId, byte[] Secret)
{
    public const string Variable = "PEGUWIRE_COMPANION_BRIDGE";

    public const int SecretBytes = 32;

    public static BridgeKey New(int appProcessId) => new(appProcessId, RandomNumberGenerator.GetBytes(SecretBytes));

    /// <summary>The variable's value. Never logged: it holds the secret.</summary>
    public string Encode() => $"1.{AppProcessId}.{Convert.ToBase64String(Secret).TrimEnd('=').Replace('+', '-').Replace('/', '_')}";

    public static BridgeKey? Parse(string? value)
    {
        var parts = value?.Split('.');
        if (parts is not ["1", var pid, var secret] || !int.TryParse(pid, System.Globalization.NumberStyles.None, null, out var id) || id <= 0)
            return null;
        var b64 = secret.Replace('-', '+').Replace('_', '/');
        b64 += new string('=', (4 - b64.Length % 4) % 4);
        Span<byte> bytes = stackalloc byte[SecretBytes + 3];
        return Convert.TryFromBase64String(b64, bytes, out var n) && n == SecretBytes
            ? new BridgeKey(id, bytes[..n].ToArray())
            : null;
    }
}
