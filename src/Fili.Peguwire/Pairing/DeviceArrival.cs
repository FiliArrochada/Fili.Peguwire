using System.Text.Json;
using System.Text.RegularExpressions;
using HerdrNet;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// How the computer learns that a device it let in has arrived, whatever the way in: once connected,
/// the device writes a small document named after its pairing (<c>peguwire.dev.&lt;id&gt;</c>) in the
/// computer's core, which the Give access dialog watches for. A device from an older build writes
/// nothing; the dialog then keeps waiting, and *Done* still closes it.
/// </summary>
public static partial class DeviceArrival
{
    const string Prefix = "peguwire.dev.";

    /// <summary>The document a pairing's device writes, or null for an id the core's name rules refuse.</summary>
    public static string? DocumentName(string pairingId) => Id().IsMatch(pairingId) ? Prefix + pairingId : null;

    // Herdr Core names: 1 to 32 of a-z 0-9 - _ . ; the prefix takes 13.
    [GeneratedRegex("^[a-z0-9_-]{1,19}$")]
    private static partial Regex Id();

    /// <summary>
    /// The device's side: each time <paramref name="supervisor"/> connects, writes its pairing's document
    /// once (only when the core has none yet). <paramref name="pairingId"/> is read at that moment: a
    /// phone switches computers. Failures are logged and dropped; they cost the computer a confirmation, nothing else.
    /// </summary>
    public static void Announce(ConnectionSupervisor supervisor, Func<string?> pairingId, ILogger logger)
    {
        supervisor.StateChanged += change =>
        {
            if (change.State == HerdrConnectionState.Connected && supervisor.Current is { } connection && pairingId() is { } id
                && DocumentName(id) is { } name)
                _ = MarkAsync(connection, name, logger);
        };
    }

    internal static async Task MarkAsync(HerdrConnection connection, string name, ILogger logger)
    {
        try
        {
            var got = await connection.Documents.GetAsync(name).ConfigureAwait(false);
            if (got.Version > 0)
                return;
            // When it first arrived, in Unix milliseconds: written without reflection (trimmed heads).
            using var json = JsonDocument.Parse(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
            await connection.Documents.SetAsync(name, json.RootElement.Clone(), 0).ConfigureAwait(false);
            logger.LogInformation("Told the computer this device arrived");
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException or ObjectDisposedException or OperationCanceledException or IOException)
        {
            logger.LogDebug("Could not tell the computer this device arrived: {Kind}", e.GetType().Name);
        }
    }
}

/// <summary>The computer's side: waits until the device of a pairing has arrived.</summary>
public interface IDeviceArrivals
{
    /// <summary>Completes once the device of <paramref name="pairingId"/> has connected; never throws but on cancellation.</summary>
    Task WaitAsync(string pairingId, CancellationToken cancellationToken);
}

/// <summary>Watches this computer's own core for a pairing's document, asking every two seconds while the dialog waits.</summary>
public sealed class CoreDeviceArrivals(ConnectionSupervisor supervisor) : IDeviceArrivals
{
    internal static TimeSpan Every { get; set; } = TimeSpan.FromSeconds(2);

    public async Task WaitAsync(string pairingId, CancellationToken cancellationToken)
    {
        if (DeviceArrival.DocumentName(pairingId) is not { } name)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return;
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (supervisor.Current is { } connection)
            {
                try
                {
                    if ((await connection.Documents.GetAsync(name, cancellationToken).ConfigureAwait(false)).Version > 0)
                        return;
                }
                catch (Exception e) when (e is HerdrException or InvalidOperationException or ObjectDisposedException or IOException)
                {
                    // Between connections: ask again on the next round.
                }
            }

            await Task.Delay(Every, cancellationToken).ConfigureAwait(false);
        }
    }
}
