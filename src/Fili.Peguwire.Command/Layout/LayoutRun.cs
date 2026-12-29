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
        if (rest is ["inbox", ..] && rest.Contains("--wait") && WaitTimeout(rest) is { } total)
            return RunWait(rest, total, session, caller, json);
        // A lease's wait rides out a lost core the same way, and waits up to a day unless told otherwise (design 39 §2).
        if (rest is ["lease", "take", ..] && rest.Contains("--wait") && WaitTimeout(rest, LayoutVerbs.WaitLongest) is { } leaseTotal)
            return RunWait(rest, leaseTotal, session, caller, json);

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
        return await Verbs(core, session, caller, json).RunAsync(args, cancel).ConfigureAwait(false);
    }

    static LayoutVerbs Verbs(HerdrConnection core, string? session, string? caller, bool json) =>
        new(new HerdrLayoutCore(core), Console.Out, Console.Error, caller, json, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            askedQuestions: AskedQuestionsFiles.For(session));

    // ── inbox --wait (design 37 §2.1) ───────────────────────────────────────────────────────────────────────────

    /// <summary>The first pause before connecting again after a loss, doubled each time up to <see cref="LongestPause"/>.</summary>
    internal static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(5), LongestPause = TimeSpan.FromMinutes(1);

    /// <summary><c>--timeout</c>'s duration, or null when it is not one (the verb then says how it should read).</summary>
    static TimeSpan? WaitTimeout(List<string> args, TimeSpan? none = null) =>
        args.IndexOf("--timeout") is var at and >= 0 ? (at + 1 < args.Count ? LayoutVerbs.ParseWait(args[at + 1]) : null) : none ?? LayoutVerbs.WaitDefault;

    /// <summary>
    /// A wait outlives the usual deadline and rides out a lost core: each attempt waits for what is left of the whole
    /// timeout, and a loss connects again after a pause. An agent is woken once, by mail, the timeout, or a core that
    /// stayed away to the end, never by each loss, so a stopped core does not wake it over and over.
    /// </summary>
    static int RunWait(List<string> args, TimeSpan total, string? session, string? caller, bool json)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            return WaitAcrossLossesAsync(async left =>
                {
                    using var connecting = new CancellationTokenSource(Deadline);
                    await using var core = await HerdrConnection.ConnectAsync(session, cancellationToken: connecting.Token).ConfigureAwait(false);
                    return await Verbs(core, session, caller, json).RunAsync(WithTimeout(args, left), CancellationToken.None).ConfigureAwait(false);
                },
                total, () => clock.Elapsed, d => Task.Delay(d), Console.Error, session).GetAwaiter().GetResult();
        }
        catch (HerdrException e)
        {
            Console.Error.WriteLine($"peguwire: Herdr Core refused it ({e.GetType().Name}).");
            return LayoutVerbs.NotDone;
        }
    }

    /// <summary>The arguments with <c>--timeout</c> set to what is left, in whole seconds (at least one).</summary>
    internal static string[] WithTimeout(List<string> args, TimeSpan left)
    {
        var copy = new List<string>(args);
        var at = copy.IndexOf("--timeout");
        if (at >= 0)
            copy.RemoveRange(at, 2);
        copy.Add("--timeout");
        copy.Add($"{Math.Max(1, (long)Math.Ceiling(left.TotalSeconds))}s");
        return copy.ToArray();
    }

    /// <summary>
    /// Runs <paramref name="attempt"/> with the time left until it returns; a lost or absent core pauses
    /// (<see cref="FirstPause"/>, doubling to <see cref="LongestPause"/>) and tries again. When the time runs out
    /// before a core answers, says so and returns <see cref="NoCore"/>.
    /// </summary>
    internal static async Task<int> WaitAcrossLossesAsync(Func<TimeSpan, Task<int>> attempt, TimeSpan total, Func<TimeSpan> elapsed,
        Func<TimeSpan, Task> pause, TextWriter error, string? session)
    {
        var next = FirstPause;
        while (true)
        {
            try
            {
                return await attempt(total - elapsed()).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HerdrCoreUnavailableException or IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
            {
                var left = total - elapsed();
                if (left <= next)
                {
                    error.WriteLine("peguwire: no Herdr Core answered by the end of the wait" + (session is null ? "." : $" for session {session}."));
                    return NoCore;
                }
                await pause(next).ConfigureAwait(false);
                next = next * 2 < LongestPause ? next * 2 : LongestPause;
            }
        }
    }
}
