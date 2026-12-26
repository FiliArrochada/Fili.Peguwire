using System.Diagnostics.Tracing;
using System.Net;
using System.Net.Sockets;

namespace Fili.Peguwire.UnitTests.Companion.Harness;

/// <summary>
/// Records every outbound connection this process starts while it is open: a socket connect to an
/// address that is not loopback, and every host name looked up, from the runtime's own networking
/// events. A test opens one around the code under test and asserts nothing went out. It sees this
/// process only, and connects and lookups only (a UDP send with no connect is not seen); a child's connections are the brain-level runs' to check. Events are process-wide,
/// so tests using it join <see cref="NetworkCollection"/>, which runs alone.
/// </summary>
public sealed class NetworkGuard : EventListener
{
    readonly List<string> _outbound = [];
    readonly bool _ready;

    public NetworkGuard() => _ready = true;

    /// <summary>What went out: "connect InterNetwork 192.0.2.1:9" or "resolve example.org"; never a payload.</summary>
    public IReadOnlyList<string> Outbound { get { lock (_outbound) return [.. _outbound]; } }

    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name is "System.Net.Sockets" or "System.Net.NameResolution")
            EnableEvents(source, EventLevel.Informational);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (!_ready || e.Payload is null)
            return;
        string? seen = (e.EventSource.Name, e.EventName) switch
        {
            ("System.Net.Sockets", "ConnectStart") => Outward(e.Payload.Count > 0 ? e.Payload[0] as string : null),
            ("System.Net.NameResolution", "ResolutionStart") => e.Payload.Count > 0 && e.Payload[0] is string host && !IsLoopbackName(host) ? "resolve " + host : null,
            _ => null,
        };
        if (seen is not null)
            lock (_outbound) _outbound.Add(seen);
    }

    static bool IsLoopbackName(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip));

    /// <summary>
    /// The runtime writes the address as SocketAddress text: "InterNetwork:16:{p,p,a,b,c,d,…}" (port
    /// big-endian, then the address). Unix sockets and loopback are not outbound.
    /// </summary>
    internal static string? Outward(string? address)
    {
        if (address is null)
            return null;
        var parts = address.Split(':', 3);
        if (parts.Length < 3 || !Enum.TryParse<AddressFamily>(parts[0], out var family))
            return "connect (unreadable address)";
        if (family is AddressFamily.Unix)
            return null;
        var bytes = parts[2].Trim('{', '}').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(byte.Parse).ToArray();
        var port = bytes.Length >= 2 ? (bytes[0] << 8) | bytes[1] : 0;
        IPAddress? ip = family switch
        {
            AddressFamily.InterNetwork when bytes.Length >= 6 => new IPAddress(bytes[2..6]),
            AddressFamily.InterNetworkV6 when bytes.Length >= 22 => new IPAddress(bytes[6..22]),
            _ => null,
        };
        if (ip is null)
            return $"connect {family} (unreadable address)";
        if (IPAddress.IsLoopback(ip) || (ip.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(ip.MapToIPv4())))
            return null;
        return $"connect {family} {ip}:{port}";
    }
}

/// <summary>Tests that watch the process's network events run alone.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class NetworkCollection
{
    public const string Name = "Companion network guard";
}
