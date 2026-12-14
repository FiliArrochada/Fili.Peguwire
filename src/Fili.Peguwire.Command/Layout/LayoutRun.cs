using HerdrNet;

namespace Fili.Peguwire.Command.Layout;

/// <summary>
/// Runs a layout verb against a core: the session from <c>--session</c>, else <c>HC_SESSION</c> (the
/// core of the terminal it runs in), else the default one; the caller is <c>HC_TERMINAL_ID</c>. JSON when
/// <c>--json</c> or when the output is piped, as <c>hc</c> does.
/// </summary>
internal static class LayoutRun
{
    /// <summary>No Herdr Core answered.</summary>
    internal const int NoCore = 3;

    static readonly TimeSpan Deadline = TimeSpan.FromSeconds(15);

    internal static int Run(string[] args)
    {
        var rest = new List<string>(args);
        string? session = Environment.GetEnvironmentVariable("HC_SESSION") is { Length: > 0 } s ? s : null;
        if (rest.IndexOf("--session") is var at and >= 0)
        {
            if (at + 1 >= rest.Count)
            {
                Console.Error.WriteLine("peguwire: --session needs a name.");
                return LayoutVerbs.Usage;
            }
            session = rest[at + 1];
            rest.RemoveRange(at, 2);
        }
        var json = rest.Remove("--json") || Console.IsOutputRedirected;
        var caller = Caller(Environment.GetEnvironmentVariable("HC_TERMINAL_ID"), Environment.GetEnvironmentVariable("HC_SESSION"), session);

        using var cancel = new CancellationTokenSource(Deadline);
        try
        {
            return RunAsync(rest.ToArray(), session, caller, json, cancel.Token).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is HerdrCoreUnavailableException or IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("peguwire: no Herdr Core answered" + (session is null ? "." : $" for session {session}."));
            return NoCore;
        }
        catch (HerdrException e)
        {
            Console.Error.WriteLine($"peguwire: Herdr Core refused it ({e.GetType().Name}).");
            return LayoutVerbs.NotDone;
        }
    }

    /// <summary>
    /// The terminal the command runs in, only when it talks to that terminal's own core: with
    /// <c>--session</c> naming another, <c>HC_TERMINAL_ID</c> is an address on a different core.
    /// </summary>
    internal static string? Caller(string? terminal, string? terminalSession, string? session) =>
        terminal is { Length: > 0 } && (session ?? "") == (terminalSession ?? "") ? terminal : null;

    static async Task<int> RunAsync(string[] args, string? session, string? caller, bool json, CancellationToken cancel)
    {
        await using var core = await HerdrConnection.ConnectAsync(session, cancellationToken: cancel).ConfigureAwait(false);
        return await new LayoutVerbs(new HerdrLayoutCore(core), Console.Out, Console.Error, caller, json,
            () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).RunAsync(args, cancel).ConfigureAwait(false);
    }
}
