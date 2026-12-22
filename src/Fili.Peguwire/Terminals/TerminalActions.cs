using System.Globalization;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// What the app asks the core to do to a terminal. Labels only change how clients show it; <see cref="EndAsync"/>
/// and <see cref="RemoveAsync"/> end a program or drop its record, and are reached only from a confirmation
/// dialog (ADR-0009). Failures come back as a message for the person, never as an exception.
/// </summary>
public interface ITerminalActions
{
    /// <summary>Sets labels (an empty value removes one).</summary>
    Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels);

    /// <summary>
    /// Keeps a live terminal after its program is lost (<c>terminal.keep</c>): the core puts a shell in its
    /// place. An exit with a code, or an end, still closes it. Changes no program.
    /// </summary>
    Task<string?> KeepAsync(string address, bool keep);

    /// <summary>Ends the program (<c>terminal.kill</c>). Only after the person confirmed.</summary>
    Task<string?> EndAsync(string address);

    /// <summary>Removes a finished terminal's record (<c>terminal.rm</c>). Only after the person confirmed.</summary>
    Task<string?> RemoveAsync(string address);

    /// <summary>Starts a terminal; its address, or the reason it did not start.</summary>
    Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options);

    /// <summary>
    /// Types <paramref name="line"/> and presses Enter (<c>terminal.send</c>, once nobody has typed for a
    /// moment): a terminal started again runs the command its agent ran, in its shell.
    /// </summary>
    Task<string?> SendAsync(string address, string line);

    /// <summary>
    /// Types <paramref name="line"/> as <see cref="SendAsync"/> does, never into a program that is blocked,
    /// then waits for the turn it started to end (docs/design/22 S4), through the core's check-ins, for at
    /// most <paramref name="limit"/>. Ended: the program stopped working (any other word, or it exited);
    /// false: still working then. Error: why it was not typed.
    /// </summary>
    Task<(bool Ended, string? Error)> SendAndWaitAsync(string address, string line, TimeSpan limit, CancellationToken cancellationToken = default) =>
        Task.FromResult<(bool, string?)>((false, Tr.Core_NotConnected));

    /// <summary>
    /// Waits for at most <paramref name="limit"/> until <paramref name="address"/> reports a word other than
    /// working (an agent typed into a shell that came up); that word, or null when none came in time.
    /// </summary>
    Task<string?> WaitNotWorkingAsync(string address, TimeSpan limit, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    /// <summary>
    /// Whether <paramref name="path"/> (from <paramref name="cwd"/>, on machine <paramref name="on"/>) is a
    /// file there, learnt without any of its text (D19); null when the core cannot say.
    /// </summary>
    Task<bool?> FileExistsAsync(string path, string? cwd, string? on) => Task.FromResult<bool?>(null);

    /// <summary>
    /// Writes <paramref name="text"/> to <paramref name="path"/> (from <paramref name="cwd"/>), making its folders: an
    /// agent's task, the person's own words (design 33 §4.3). Null when written, else why not.
    /// </summary>
    Task<string?> WriteFileAsync(string path, string text, string? cwd) => Task.FromResult<string?>(Tr.Core_NotConnected);

    /// <summary>
    /// <paramref name="address"/> as the core says it is now (<c>terminal.get</c>, never the mirror): a
    /// companion's answer is checked against it at confirmation (design 29). Null when gone or unreachable.
    /// </summary>
    Task<Terminal?> GetLiveAsync(string address) => Task.FromResult<Terminal?>(null);
}

/// <summary>Label helpers shared by the views.</summary>
public static class TerminalLabels
{
    /// <summary>Marks <paramref name="terminal"/> read up to its current turn.</summary>
    public static IReadOnlyDictionary<string, string> Seen(Terminal terminal) =>
        new Dictionary<string, string> { [TerminalDisplayRules.SeenLabel] = terminal.Turn.ToString(CultureInfo.InvariantCulture) };

    /// <summary>Pins or unpins (an empty value removes the label).</summary>
    public static IReadOnlyDictionary<string, string> Pinned(bool pinned) =>
        new Dictionary<string, string> { [TerminalDisplayRules.PinnedLabel] = pinned ? "1" : "" };

    /// <summary>Gives a role (design 35, D86); an empty one removes the label.</summary>
    public static IReadOnlyDictionary<string, string> Role(string role) =>
        new Dictionary<string, string> { [TerminalRoles.Label] = role };
}

/// <summary><see cref="ITerminalActions"/> on the supervisor's current connection.</summary>
public sealed class CoreTerminalActions(ConnectionSupervisor supervisor, ILogger<CoreTerminalActions> logger) : ITerminalActions
{
    static string NotConnected => Tr.Core_NotConnected;

    public Task<string?> LabelAsync(string address, IReadOnlyDictionary<string, string> labels) =>
        Call(HerdrMethods.TerminalLabel, address, c => c.Terminals.LabelAsync(address, labels));

    public Task<string?> KeepAsync(string address, bool keep) =>
        Call(HerdrMethods.TerminalKeep, address, c => c.Terminals.KeepAsync(address, keep));

    public Task<string?> EndAsync(string address) =>
        Call(HerdrMethods.TerminalKill, address, c => c.Terminals.KillAsync(address));

    public Task<string?> RemoveAsync(string address) =>
        Call(HerdrMethods.TerminalRm, address, c => c.Terminals.RemoveAsync(address));

    public async Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options)
    {
        if (supervisor.Current is not { } core)
            return (null, NotConnected);
        try
        {
            var run = await core.Terminals.RunAsync(options).ConfigureAwait(false);
            logger.LogInformation("{Method} started {Terminal}", HerdrMethods.TerminalRun, run.Address);
            return (run.Address, null);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", HerdrMethods.TerminalRun, (e as HerdrRpcException)?.Kind ?? "connection");
            return (null, Describe(e));
        }
    }

    public Task<string?> SendAsync(string address, string line) =>
        Call(HerdrMethods.TerminalSend, address, c => c.Terminals.SendAsync(address, line)); // never the text: Call logs the method and address only

    /// <summary>How often a long wait checks in with the core: a lost connection is noticed by then.</summary>
    static readonly TimeSpan CheckIn = TimeSpan.FromMinutes(1);

    /// <summary>How often a turn stopped on a question is looked at again while the person answers it.</summary>
    static readonly TimeSpan AskingRecheck = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Whether the turn a send started is over: its wait ended, and not because the agent stopped to ask the
    /// person something (<c>blocked</c>, seen with Copilot asking to make a folder mid-handoff): that is
    /// answered in its terminal and the turn goes on.
    /// </summary>
    internal static bool TurnOver(bool ended, string? status) => ended && status != "blocked";

    public async Task<(bool Ended, string? Error)> SendAndWaitAsync(string address, string line, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        if (supervisor.Current is not { } core)
            return (false, NotConnected);
        var until = DateTimeOffset.UtcNow + limit;
        try
        {
            // No Force: a program asking something is never answered by what we type.
            var sent = await core.Terminals.SendAsync(address, line, new TerminalSendOptions { Wait = true, Timeout = Min(CheckIn, limit) }, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("{Method} {Terminal} waiting", HerdrMethods.TerminalSend, address); // never the text
            var wait = sent.Wait;
            // A check-in, or a message typed into it meanwhile: the turn goes on, so wait again (the same
            // caller's bare wait is for the turn this send started). Stopped to ask the person something
            // (a permission), it is not over either: they answer in its terminal and it goes on, so look
            // again now and then (a wait on an agent already asking returns at once).
            while (!TurnOver(wait?.Ended == true, wait?.Status) && DateTimeOffset.UtcNow < until)
            {
                if (wait is { Ended: true })
                    await Task.Delay(Min(AskingRecheck, until - DateTimeOffset.UtcNow), cancellationToken).ConfigureAwait(false);
                wait = await core.Terminals.WaitAsync(new TerminalWaitOptions { Terminal = address, Timeout = Min(CheckIn, until - DateTimeOffset.UtcNow) }, cancellationToken).ConfigureAwait(false);
            }
            logger.LogInformation("{Method} {Terminal} ended={Ended} reason={Reason}", HerdrMethods.TerminalWait, address, wait?.Ended, wait?.Reason);
            return (TurnOver(wait?.Ended == true, wait?.Status), null);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} {Terminal} failed: {Kind}", HerdrMethods.TerminalSend, address, (e as HerdrRpcException)?.Kind ?? "connection");
            return (false, Describe(e));
        }
    }

    public async Task<string?> WaitNotWorkingAsync(string address, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        if (supervisor.Current is not { } core)
            return null;
        try
        {
            var wait = await core.Terminals.WaitAsync(new TerminalWaitOptions { Terminal = address, Timeout = limit }, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("{Method} {Terminal} ended={Ended} reason={Reason}", HerdrMethods.TerminalWait, address, wait.Ended, wait.Reason);
            return wait is { Ended: true, Reason: WaitReasons.Status, Status: { Length: > 0 } word } ? word : null;
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} {Terminal} failed: {Kind}", HerdrMethods.TerminalWait, address, (e as HerdrRpcException)?.Kind ?? "connection");
            return null;
        }
    }

    public async Task<Terminal?> GetLiveAsync(string address)
    {
        if (supervisor.Current is not { } core)
            return null;
        try
        {
            return await core.Terminals.GetAsync(address).ConfigureAwait(false);
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} {Terminal} failed: {Kind}", HerdrMethods.TerminalGet, address, (e as HerdrRpcException)?.Kind ?? "connection");
            return null;
        }
    }

    public async Task<bool?> FileExistsAsync(string path, string? cwd, string? on)
    {
        if (supervisor.Current is not { } core)
            return null;
        try
        {
            // A line far past any file's end: the core answers how many lines it has, and none of them
            // (S4). A file that long would come back as one line, dropped unread.
            await core.Files.ReadAsync(path, offset: int.MaxValue, limit: 1, cwd: cwd, on: on).ConfigureAwait(false);
            return true;
        }
        catch (HerdrRpcException e) when (e.Kind is "invalid_params" or "not_found")
        {
            logger.LogInformation("{Method} answered {Kind}", HerdrMethods.FileRead, e.Kind); // never the path
            return e.Kind == "invalid_params";
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", HerdrMethods.FileRead, (e as HerdrRpcException)?.Kind ?? "connection");
            return null;
        }
    }

    public async Task<string?> WriteFileAsync(string path, string text, string? cwd)
    {
        if (supervisor.Current is not { } core)
            return NotConnected;
        try
        {
            await core.Files.WriteAsync(path, System.Text.Encoding.UTF8.GetBytes(text), cwd: cwd).ConfigureAwait(false);
            logger.LogInformation("{Method} wrote a task file", HerdrMethods.FileWrite); // never its path or text
            return null;
        }
        catch (HerdrException e)
        {
            logger.LogInformation("{Method} failed: {Kind}", HerdrMethods.FileWrite, (e as HerdrRpcException)?.Kind ?? "connection");
            return Describe(e);
        }
    }

    static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    async Task<string?> Call<T>(string method, string address, Func<HerdrConnection, Task<T>> call)
    {
        if (supervisor.Current is not { } core)
            return NotConnected;
        // Ending and removing are kept in the default log (warnings), so a terminal that went is always
        // traceable to Peguwire or not (RemovalWatch, owner 2026-12-11).
        var level = Destructive(method) ? LogLevel.Warning : LogLevel.Information;
        try
        {
            await call(core).ConfigureAwait(false);
            logger.Log(level, "{Method} {Terminal}", method, address); // never the parameters
            return null;
        }
        catch (HerdrException e)
        {
            logger.Log(level, "{Method} {Terminal} failed: {Kind}", method, address, (e as HerdrRpcException)?.Kind ?? "connection");
            return Describe(e);
        }
    }

    /// <summary>Whether <paramref name="method"/> ends a program or drops a record.</summary>
    internal static bool Destructive(string method) => method is HerdrMethods.TerminalKill or HerdrMethods.TerminalRm;

    static string Describe(HerdrException e) =>
        e is HerdrRpcException { Hint: { Length: > 0 } hint } rpc ? $"{rpc.RpcMessage} ({hint})" : e is HerdrRpcException r ? r.RpcMessage : e.Message;
}
