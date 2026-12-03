using System.Diagnostics;
using System.Text;
using Fili.Peguwire.Transport;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pairing;

/// <summary>What connecting to a computer takes, in order; a check that fails names the step it stopped at.</summary>
public enum PairingStep { Find, Reach, Check, LetIn, Open }

/// <summary>
/// A pairing check's outcome: connected, or the step it stopped at with what happened and what to check,
/// in the person's language. <see cref="Details"/> is the same in English, for whoever helps: built
/// from fixed fields only, never the code, a key, a token or an exception's message.
/// </summary>
public sealed record PairingCheckResult(bool Connected, PairingStep? FailedAt, string? Message, string? Hint, string Details, string Name = "")
{
    /// <summary>Not a pairing code at all: nothing was tried.</summary>
    public bool NotACode => !Connected && FailedAt is null;
}

/// <summary>
/// Tries a pairing code once before anything is kept (docs/design/26): makes the carrier its kind
/// names with the code's own secret, opens it and says hello to the core, then lets go (ending nothing).
/// Only on the person's Pair, never when a link arrives: a code names any address, and a check dials it.
/// Once only, within <see cref="Timeout"/>; the carrier's own attempt is logged (<see cref="LoggedCarrier"/>).
/// </summary>
public static class PairingCheck
{
    /// <summary>The longest a check takes, reaching and hello together.</summary>
    public static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long the arrival note may take once connected (DeviceArrival).</summary>
    internal static TimeSpan ArrivalLimit { get; set; } = TimeSpan.FromSeconds(5);

    public static async Task<PairingCheckResult> RunAsync(IEnumerable<IPairingTransport> transports, string link, ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var list = transports.ToList();
        if (PairingTransports.Read(list, link) is not { } code)
            return new(false, null, Tr.Pair_NotACode, null, "");
        var machine = code.Machine;
        var carrier = new OpenWatch(PairingTransports.For(list, machine, code.Secret, logger));
        var clock = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        try
        {
            await using var connection = await HerdrConnection.ConnectAsync(carrier, cancellationToken: limit.Token).ConfigureAwait(false);
            // The computer's dialog turns its code into "paired" as soon as this lands (DeviceArrival).
            // A few seconds at most: connected is what the check asked, and a core that answers hello and
            // then nothing must not hold the dialog.
            if (DeviceArrival.DocumentName(machine.Id) is { } arrival)
            {
                try
                {
                    await DeviceArrival.MarkAsync(connection, arrival, logger).WaitAsync(ArrivalLimit, limit.Token).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    logger.LogDebug("Pairing check {Id}: the computer did not take the arrival note in time", machine.Id);
                }
            }
            logger.LogInformation("Pairing check {Id}: connected in {Ms} ms", machine.Id, clock.ElapsedMilliseconds);
            return new(true, null, null, null, Details(machine, null, "connected", clock.ElapsedMilliseconds, carrier), machine.Name);
        }
        // Any failure is the check's answer (a carrier may let a socket's own exception through); only the
        // person closing the dialog ends it otherwise.
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var (step, message, hint) = Explain(e, machine, carrier.Opened);
            var cause = e is PairingRefusedException refused
                ? (refused.OtherComputer ? "other-computer" : "key-refused") + " [" + Unreachable.Chain(e) + "]"
                : e is OperationCanceledException ? $"timed-out after {Timeout.TotalSeconds:0} s"
                : Connection.CommandFailure.In(e) is { } command ? Connection.CommandFailure.Code(command) + " [" + Unreachable.Chain(e) + "]"
                : Unreachable.Code(e);
            logger.LogWarning("Pairing check {Id}: stopped at {Step} after {Ms} ms: {Cause}", machine.Id, step, clock.ElapsedMilliseconds, cause);
            return new(false, step, message, hint, Details(machine, step, cause, clock.ElapsedMilliseconds, carrier), machine.Name);
        }
    }

    /// <summary>The step a failure stopped at, and what to say about it.</summary>
    internal static (PairingStep Step, string Message, string Hint) Explain(Exception e, PairedMachine machine, bool opened)
    {
        var name = machine.Name;
        if (e is PairingRefusedException refused)
            return (refused.OtherComputer ? PairingStep.Check : PairingStep.LetIn, refused.Message, Tr.Pair_FailedHint);
        // The command ran there and ended: why, in words, with what it said last (shown, never logged).
        if (Connection.CommandFailure.In(e) is { } command)
            return (PairingStep.Open, Connection.CommandFailure.Explain(command, name, paired: true), "");
        if (opened)
            return (PairingStep.Open, Fmt(Tr.Pair_OpenFailed, name), Fmt(Tr.Pair_OpenFailedHint, name));
        // Not reached at all: the carriers say why in words (Unreachable); a time limit is no answer.
        var unreached = e as Transport.UnreachableException
                        ?? Unreachable.ExplainAny(e is OperationCanceledException ? new TimeoutException() : e, name, machine.Host, machine.Port, Tr.Pair_FailedHint);
        var step = Unreachable.CauseOf(unreached) is Unreachable.Cause.NoSuchName ? PairingStep.Find : PairingStep.Reach;
        return (step, unreached.Message, unreached.Hint);
    }

    /// <summary>
    /// What happened, in English, for whoever helps: version, the way in and where it went, each step,
    /// the cause code and how long it took. The address is there because the person sees it on screen
    /// too; the account, the key and the token never are.
    /// </summary>
    internal static string Details(PairedMachine machine, PairingStep? failedAt, string cause, long ms, OpenWatch carrier)
    {
        var text = new StringBuilder();
        text.AppendLine($"Peguwire {Common.Diagnostics.Version()} pairing check, {DateTimeOffset.Now:yyyy-MM-dd HH:mm zzz}");
        text.AppendLine($"Computer: {SafeText.OneLine(machine.Name, 100)}, {machine.Kind} at {SafeText.OneLine(machine.Host, 253)}:{machine.Port}");
        foreach (var step in Enum.GetValues<PairingStep>())
        {
            var state = failedAt is null || step < failedAt ? "done" : step == failedAt ? "FAILED" : "not tried";
            text.AppendLine($"  {step}: {state}");
        }

        text.AppendLine($"Result: {SafeText.OneLine(cause, 300)}, after {ms} ms");
        if (Carriers.Find<IDialNotes>(carrier)?.LastNote is { Length: > 0 } note)
            text.AppendLine($"Server: {SafeText.OneLine(note, 80)}");
        text.Append($"System: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        return text.ToString();
    }

    /// <summary>The carrier, noting when it opened: a failure after that is the core's, not the way there.</summary>
    internal sealed class OpenWatch(IHerdrTransport inner) : IHerdrTransport, IWrappedCarrier
    {
        public bool Opened { get; private set; }

        public IHerdrTransport Inner => inner;

        public string Description => inner.Description;

        public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            var stream = await inner.OpenAsync(cancellationToken).ConfigureAwait(false);
            Opened = true;
            return stream;
        }
    }
}
