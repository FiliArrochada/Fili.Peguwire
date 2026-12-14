using System.Text.RegularExpressions;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// A computer this desktop joined, for Herdr Core here: <c>hc machine add --name desk --via "&lt;Peguwire&gt; bridge desk"</c>
/// makes <c>desk/t3</c> an address for <c>hc read</c>, <c>send</c>, <c>run --on</c> and the rest, through
/// whichever way the computer was paired (SSH, the web gateway, a relay, Remote Desktop) with the key or
/// token kept for it. The far end of every way already runs <c>hc connect</c> on the session it offered,
/// so the bridge only carries bytes; hc's own line for the far side (its last argument) is checked to ask
/// for that connection and nothing else (a copy of hc, say), which no way can run.
/// </summary>
public static partial class ComputerBridge
{
    /// <summary>The desktop's first argument that runs the bridge instead of the app.</summary>
    public const string Verb = "bridge";

    /// <summary>Exit codes: carried and ended; the computer could not be reached; asked wrongly; asked to run something else (as a shell's "not found").</summary>
    public const int Ended = 0, Unreachable = 1, Usage = 2, NotConnect = 127;

    /// <summary>
    /// Carries <paramref name="input"/> to the computer called <paramref name="computer"/> and its answers to
    /// <paramref name="output"/> until either side ends; says what went wrong on <paramref name="error"/>.
    /// </summary>
    /// <param name="line">hc's line for the far side, or null when run by hand.</param>
    public static async Task<int> RunAsync(string? computer, string? line, IReadOnlyList<ConnectionProfile> connections,
        ISecretStore? secrets, IEnumerable<IPairingTransport> transports, Stream input, Stream output, TextWriter error,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(computer))
        {
            await error.WriteLineAsync(Tr.Bridge_Usage).ConfigureAwait(false);
            return Usage;
        }

        var joined = connections.Where(c => c.Paired is not null).ToList();
        if (joined.FirstOrDefault(c => string.Equals(c.Name, computer, StringComparison.OrdinalIgnoreCase)) is not { } profile)
        {
            await error.WriteLineAsync(Fmt(Tr.Bridge_NoComputer, computer,
                joined.Count == 0 ? Tr.Bridge_NoneJoined : string.Join(", ", joined.Select(c => c.Name)))).ConfigureAwait(false);
            return Usage;
        }

        if (line is not null && !AsksForConnection(line))
        {
            await error.WriteLineAsync(Fmt(Tr.Bridge_OnlyConnect, profile.Name)).ConfigureAwait(false);
            return NotConnect;
        }

        // hc's dial goes only to a computer the person let in (Link, confirmed): a link left on the core by a
        // computer forgotten meanwhile names it only by name, which another computer joined later may have.
        if (line is not null && profile.Linked != true)
        {
            await error.WriteLineAsync(Fmt(Tr.Bridge_NotLinked, profile.Name)).ConfigureAwait(false);
            return Usage;
        }

        if (secrets is null)
        {
            await error.WriteLineAsync(Tr.Bridge_NoStore).ConfigureAwait(false);
            return Unreachable;
        }

        var machine = profile.Paired! with { Name = profile.Name };
        Stream remote;
        try
        {
            remote = await PairingTransports.For(transports, machine, secrets.Load(machine.Id)).OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Each carrier words its failures (not reachable, refused, no key); nothing else is said.
            await error.WriteLineAsync(e.Message).ConfigureAwait(false);
            return Unreachable;
        }

        await using (remote.ConfigureAwait(false))
            await CarryAsync(input, output, remote, cancellationToken).ConfigureAwait(false);
        return Ended;
    }

    /// <summary>
    /// Whether hc's line starts Herdr Core's connection there (<c>… herdr-core connect</c>, perhaps with a
    /// session), as every line hc sends to reach a machine does; anything else is another command.
    /// </summary>
    internal static bool AsksForConnection(string line) => ConnectLine().IsMatch(line);

    [GeneratedRegex("""(?:herdr-core(?:\.exe)?|\bhc(?:\.exe)?|"\$p")"?\s+connect(?:\s+--session[\s=][^\s'")]+)?\s*(?:['")]|$)""")]
    private static partial Regex ConnectLine();

    /// <summary>
    /// Both ways until either ends. A read of hc's pipe may not stop when cancelled, so once one way ends
    /// the other is left to the process's exit rather than waited for.
    /// </summary>
    static async Task CarryAsync(Stream input, Stream output, Stream remote, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var up = CopyAsync(input, remote, stop.Token);
        var down = CopyAsync(remote, output, stop.Token);
        await Task.WhenAny(up, down).ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
    }

    static async Task CopyAsync(Stream from, Stream to, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            int read;
            while ((read = await from.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                await to.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException
                                      or System.Net.WebSockets.WebSocketException or System.Security.Authentication.AuthenticationException)
        {
            // The other side went: the bridge ends.
        }
    }
}
