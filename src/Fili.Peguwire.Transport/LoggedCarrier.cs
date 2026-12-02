using System.Diagnostics;
using System.Net;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Transport;

/// <summary>A carrier wrapped by another (<see cref="LoggedCarrier"/>): what it wraps.</summary>
public interface IWrappedCarrier
{
    IHerdrTransport Inner { get; }
}

/// <summary>Finds what a carrier can do through any wrapping.</summary>
public static class Carriers
{
    /// <summary><paramref name="carrier"/> as a <typeparamref name="T"/>, or what it wraps, or null.</summary>
    public static T? Find<T>(IHerdrTransport? carrier) where T : class
    {
        for (var c = carrier; c is not null; c = (c as IWrappedCarrier)?.Inner)
            if (c is T found)
                return found;
        return null;
    }
}

/// <summary>
/// Writes one log line per attempt to reach a paired computer, so a failure can be told apart afterwards
/// from what a person pastes: the attempt's number, the kind of way in, the address and port tried, what
/// the name resolved to, how long it took, and the cause as a fixed English code
/// (<see cref="Unreachable.Code"/>). Never the account, a key, a token or an exception's message.
/// The same failure again and again (a computer asleep, retried) is written once, then at the 10th,
/// 100th… with its count, so the log stays small.
/// </summary>
public sealed class LoggedCarrier(IHerdrTransport inner, PairedMachine machine, ILogger logger) : IHerdrTransport, IWrappedCarrier
{
    static int _attempts;

    readonly Lock _gate = new();
    string? _lastOutcome;
    int _repeats;

    public IHerdrTransport Inner => inner;

    public string Description => inner.Description;

    string Where => $"{machine.Kind} {SafeText.OneLine(machine.Host, 253)}:{machine.Port}";

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        var attempt = "d" + Interlocked.Increment(ref _attempts);
        if (Carriers.Find<IRefusingCarrier>(inner) is { Refusing: true })
        {
            // Refused before: it fails at once without dialling, until the person asks again.
            Write("not dialled, refused before", () => logger.LogDebug("Dial {Attempt} {Where}: not dialled, refused before; waiting for the person", attempt, Where));
            return await inner.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        var clock = Stopwatch.StartNew();
        try
        {
            var stream = await inner.OpenAsync(cancellationToken).ConfigureAwait(false);
            var ms = clock.ElapsedMilliseconds;
            Write("connected", () => logger.LogInformation("Dial {Attempt} {Where}: connected in {Ms} ms{Note}", attempt, Where, ms, Note()));
            return stream;
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var ms = clock.ElapsedMilliseconds;
            var code = e is PairingRefusedException ? "refused-by-computer [" + Unreachable.Chain(e) + "]" : Unreachable.Code(e);
            var resolved = Unreachable.CauseOf(e) is Unreachable.Cause.NoSuchName ? "" : await ResolvedAsync().ConfigureAwait(false);
            Write(code, repeats => logger.Log(repeats == 0 ? LogLevel.Warning : LogLevel.Information,
                "Dial {Attempt} {Where}: failed in {Ms} ms: {Code}{Resolved}{Note}{Repeats}",
                attempt, Where, ms, code, resolved, Note(), repeats == 0 ? "" : $" (the same {repeats + 1} times in a row)"));
            throw;
        }
    }

    /// <summary>The server's own words about the attempt (an SSH banner), on one line.</summary>
    string Note() => Carriers.Find<IDialNotes>(inner)?.LastNote is { Length: > 0 } note ? $"; server {SafeText.OneLine(note, 80)}" : "";

    void Write(string outcome, Action log) => Write(outcome, _ => log());

    /// <summary>Writes the line unless it repeats the last one; a repeat is written at the 10th, 100th… with its count.</summary>
    void Write(string outcome, Action<int> log)
    {
        int repeats;
        lock (_gate)
        {
            if (outcome == _lastOutcome)
                repeats = ++_repeats;
            else
                (_lastOutcome, _repeats, repeats) = (outcome, 0, 0);
        }

        if (repeats == 0 || IsPowerOfTen(repeats + 1))
            log(repeats);
    }

    static bool IsPowerOfTen(int n)
    {
        while (n >= 10 && n % 10 == 0)
            n /= 10;
        return n == 1;
    }

    /// <summary>What a host name resolved to here (a name that resolves elsewhere than meant is a cause of its own), or nothing.</summary>
    async Task<string> ResolvedAsync()
    {
        if (OperatingSystem.IsBrowser() || machine.Host.Length == 0 || IPAddress.TryParse(machine.Host, out _))
            return "";
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var addresses = await Dns.GetHostAddressesAsync(machine.Host, limit.Token).ConfigureAwait(false);
            return "; resolved to " + (addresses.Length == 0 ? "nothing" : string.Join(", ", addresses.Take(4).Select(a => a.ToString())));
        }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or OperationCanceledException or ArgumentException)
        {
            return "; resolved to nothing (" + Unreachable.Chain(e) + ")";
        }
    }
}
