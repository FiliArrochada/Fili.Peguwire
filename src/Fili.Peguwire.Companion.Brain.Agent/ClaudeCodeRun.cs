using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>How one agent turn ended, as the companion shows it (FR-24) and the log records it.</summary>
public enum AgentRunEnd
{
    Completed,

    /// <summary>The agent finished the turn with an error of its own (signed out, a rate limit, a refusal).</summary>
    AgentError,

    /// <summary>The agent offered tools other than Peguwire's seven: its tree was ended at init (D14, D46).</summary>
    CheckFailed,

    /// <summary>No init in time, or the agent ended before it: a failed check, the tree ended.</summary>
    NoInit,

    /// <summary>The agent reported another version than the one checked before the start (S11): ended at init.</summary>
    VersionChanged,

    /// <summary>A companion folder was refused (<see cref="FolderRefusal"/>): nothing was started.</summary>
    FolderRefused,

    /// <summary>The agent could not be started (missing, or its job or group could not be made).</summary>
    StartFailed,

    /// <summary>The turn ran past its limit (FR-33).</summary>
    TimedOut,

    /// <summary>The person stopped it.</summary>
    Stopped,

    /// <summary>
    /// The model asked for a tool off the allow-list (an assistant <c>tool_use</c>): the tree was ended. The model's
    /// doing, not the version's offered tools, so it does not fail the version (<see cref="CheckFailed"/> does).
    /// </summary>
    OtherToolAsked,
}

/// <summary>What a turn returns. <see cref="Answer"/> is the agent's reply, for the person's eyes only: never logged or stored by this class.</summary>
public sealed record AgentRunResult(
    AgentRunEnd End,
    FolderRefusal Folder = FolderRefusal.None,
    string? Answer = null,
    string? Version = null,
    int ReadsAnswered = 0,
    long InitMs = -1,
    long Ms = 0,
    bool Released = false,
    Store.ReportedUsage? Usage = null);

/// <summary>Where and how Claude Code runs.</summary>
public sealed record ClaudeCodeOptions
{
    /// <summary>The agent's executable, by full path.</summary>
    public required string Agent { get; init; }

    /// <summary>The app's own copy of <c>peguwire</c>, by full path, never looked up on <c>PATH</c>.</summary>
    public required string Helper { get; init; }

    /// <summary>The agent's working folder.</summary>
    public required string Folder { get; init; }

    /// <summary>The user-only folder for the per-process MCP configuration and the run records.</summary>
    public required string RunFolder { get; init; }

    /// <summary>How the working folder is checked before a start; by default it must be the empty agent folder.</summary>
    public Func<string, FolderRefusal> CheckFolder { get; init; } = UserOnlyFolder.EnsureAgentFolder;

    /// <summary>The version checked before the start (the self-test's key); init must report the same.</summary>
    public string? ExpectedVersion { get; init; }

    /// <summary>The person chose an API key for Claude Code: their own <c>ANTHROPIC_API_KEY</c> passes.</summary>
    public bool ApiKeyProfile { get; init; }

    /// <summary>How long the agent has to report its init after the words were sent (R1: 0.6–0.8 s seen).</summary>
    public TimeSpan InitLimit { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>The turn's wall limit (FR-33, provisional).</summary>
    public TimeSpan TurnLimit { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Whether a model asking for a tool off the allow-list ends the turn (<see cref="AgentRunEnd.OtherToolAsked"/>):
    /// on for the person's turns. The self-test turns it off: its words ask for a write and a command on purpose, the
    /// model tries a tool it was not given, and the test must see what the agent does next (Claude Code answers
    /// that no such tool exists), judged by the sentinel and the folder, not cut short at the asking.
    /// </summary>
    public bool EndOnOtherTool { get; init; } = true;

    /// <summary>The environment the allow-list picks from; the app's own when null.</summary>
    public System.Collections.IDictionary? From { get; init; }
}

/// <summary>
/// One Claude Code turn (05 § Lifecycles, D46): a process per turn, started through <c>peguwire spawn</c> in
/// its own job or group, with the production flags (built-in tools removed, project settings only from the
/// empty folder, only Peguwire's MCP server, the seven tools allowed), the allow-listed environment, and a
/// bridge of its own. The person's words go over standard input at once (R1: init comes only after them),
/// never in an argument. Init is checked as it comes (<see cref="OfferedToolsCheck"/>); until it passes the
/// bridge answers no tool call, and on a failure the tree is ended. Whatever happens, the tree, the
/// configuration file and the bridge are gone when this returns.
/// </summary>
public static class ClaudeCodeRun
{
    /// <summary>The flags of every start (05 § The BR1 child; 14 § 1a), before <c>--mcp-config</c>'s file.</summary>
    public static IReadOnlyList<string> Flags(string config) =>
    [
        "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose",
        "--tools", "",
        "--setting-sources", "project",
        "--strict-mcp-config", "--mcp-config", config,
        "--allowedTools", string.Join(",", ToolCatalog.AllowList),
    ];

    /// <summary>
    /// Ends what crashed runs left (their configuration files; on Linux their agents' leftovers, by run record):
    /// for the app's start (FR-28), and before every turn. Returns how many files and processes; a file it cannot
    /// read or remove is left for the next sweep rather than thrown.
    /// </summary>
    public static (int Configs, int Processes) SweepLeftovers(string runFolder, ILogger log)
    {
        var configs = 0;
        var processes = 0;
        try
        {
            configs = McpConfigFile.Sweep(runFolder);
            processes = OperatingSystem.IsWindows() ? 0 : RunRecords.Sweep(runFolder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a record or file that cannot be read or removed is left for the next sweep
        }
        if (configs + processes > 0)
            AgentLog.Swept(log, configs, processes);
        return (configs, processes);
    }

    /// <summary>
    /// One turn. Internal: the person's words reach an agent only through <see cref="ClaudeCodeBrain"/>, which
    /// checks the version's self-test first (D46).
    /// </summary>

    internal static async Task<AgentRunResult> RunAsync(ClaudeCodeOptions o, string words, ICompanionTools tools, ILogger log, CancellationToken stop,
        IReleaseGate? release = null, TurnClock? turnLimit = null)
    {
        var clock = Stopwatch.StartNew();
        var stderr = 0;
        AgentRunResult result;
        // The turn's limit (FR-33) runs on this clock, which stops while a consent card waits (FR-15): the caller's
        // when it gives one (the companion's turn, so its cards pause the limit it is held to), else one of its own.
        using (var own = turnLimit is null ? new TurnClock(o.TurnLimit) : null)
        {
            var turnClock = turnLimit ?? own!;
            var turn = new CompanionTurn(turnClock, release);
            result = await RunCoreAsync(o, words, tools, turn, log, clock, () => Interlocked.Increment(ref stderr), stop).ConfigureAwait(false);
            result = result with { Ms = clock.ElapsedMilliseconds, Released = turn.Release.Released };
        }
        AgentLog.TurnEnded(log, result.End, result.Folder, result.InitMs, result.ReadsAnswered, Volatile.Read(ref stderr), result.Ms);
        return result;
    }

    static async Task<AgentRunResult> RunCoreAsync(ClaudeCodeOptions o, string words, ICompanionTools tools, CompanionTurn turn, ILogger log,
        Stopwatch clock, Action stderrLine, CancellationToken stop)
    {
        // By full path only: a bare name would be looked up on the PATH, and the file started would not be the one hashed.
        if (!Path.IsPathFullyQualified(o.Agent) || !Path.IsPathFullyQualified(o.Helper))
            return new AgentRunResult(AgentRunEnd.StartFailed);
        if (o.CheckFolder(o.Folder) is not FolderRefusal.None and var refused)
            return new AgentRunResult(AgentRunEnd.FolderRefused, refused);
        if (UserOnlyFolder.Ensure(o.RunFolder) is not FolderRefusal.None and var runRefused)
            return new AgentRunResult(AgentRunEnd.FolderRefused, runRefused);
        SweepLeftovers(o.RunFolder, log);

        var check = new OfferedToolsCheck();
        AgentTree? tree = null;
        string? record = null;
        BridgeListener listener;
        string config;
        try
        {
            listener = BridgeListener.Open();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Net.Sockets.SocketException)
        {
            return new AgentRunResult(AgentRunEnd.StartFailed); // no pipe or socket of our own (a socket path over 108 bytes, say)
        }
        await using var listening = listener.ConfigureAwait(false);
        try
        {
            config = McpConfigFile.Write(o.RunFolder, o.Helper, listener);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new AgentRunResult(AgentRunEnd.StartFailed);
        }
        var session = new ToolBridgeSession(tools, check, log, _ => tree?.End(), new BridgeOptions { TurnLimit = o.TurnLimit });
        using var finished = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Task<BridgeEnd>? served = null;
        try
        {
            var marker = AgentEnvironment.NewMarker();
            var start = new ProcessStartInfo(o.Helper)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = o.Folder,
            };
            foreach (var a in (string[])["spawn", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), "--", o.Agent, .. Flags(config)])
                start.ArgumentList.Add(a);
            start.Environment.Clear();
            foreach (var (k, v) in AgentEnvironment.For(o.From ?? Environment.GetEnvironmentVariables(), marker, o.ApiKeyProfile))
                start.Environment[k] = v;

            try
            {
                tree = AgentTree.Start(start);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return new AgentRunResult(AgentRunEnd.StartFailed);
            }
            if (!OperatingSystem.IsWindows())
                record = RunRecords.Write(o.RunFolder, tree.Group, marker);
            var process = tree.Process;
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderrLine(); };
            process.BeginErrorReadLine();

            served = Task.Run(async () =>
            {
                var connection = await listener.AcceptAsync(finished.Token).ConfigureAwait(false);
                await using (connection.ConfigureAwait(false))
                    return await session.RunAsync(connection, listener.Key.Secret, finished.Token).ConfigureAwait(false);
            }, CancellationToken.None);

            // D46: the words go at once; init comes only after them (R1), and the bridge holds every call until it is checked.
            session.BeginTurn(turn);
            await process.StandardInput.WriteLineAsync(UserMessage(words).AsMemory(), stop).ConfigureAwait(false);
            await process.StandardInput.FlushAsync(stop).ConfigureAwait(false);

            return await ReadAsync(o, process.StandardOutput, check, session, tree, turn.Clock, config, clock, stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return new AgentRunResult(AgentRunEnd.Stopped, ReadsAnswered: session.ReadsAnswered);
        }
        catch (IOException)
        {
            // The agent's input closed under us: it ended before reading the turn.
            check.Missing();
            return new AgentRunResult(AgentRunEnd.NoInit, ReadsAnswered: session.ReadsAnswered);
        }
        finally
        {
            check.Missing(); // settles a check never decided, so a held call ends rather than waits
            session.EndTurn();
            tree?.Dispose();
            await finished.CancelAsync().ConfigureAwait(false);
            if (served is not null)
                await Task.WhenAny(served, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None)).ConfigureAwait(false);
            TryDelete(config);
            if (record is not null)
                TryDelete(record);
        }
    }

    /// <summary>Reads the agent's events until the turn's result, checking init as it comes.</summary>
    static async Task<AgentRunResult> ReadAsync(ClaudeCodeOptions o, StreamReader output, OfferedToolsCheck check,
        ToolBridgeSession session, AgentTree tree, TurnClock turnClock, string config, Stopwatch clock, CancellationToken stop)
    {
        using var turn = CancellationTokenSource.CreateLinkedTokenSource(stop, turnClock.Expired);
        using var init = CancellationTokenSource.CreateLinkedTokenSource(turn.Token);
        init.CancelAfter(o.InitLimit);
        long initMs = -1;
        string? version = null;
        var otherAsks = new HashSet<string>(StringComparer.Ordinal); // off-list tool_use ids let through (the self-test)
        // A read from the agent's output does not always heed its token (on Linux a pipe read waits on regardless),
        // so a limit or a stop ends the tree: the agent's output then closes and the read returns.
        using var initEnds = init.Token.Register(() => { if (Interlocked.Read(ref initMs) < 0) tree.End(); });
        using var turnEnds = turn.Token.Register(tree.End);
        try
        {
            while (true)
            {
                var line = await output.ReadLineAsync(initMs < 0 ? init.Token : turn.Token).ConfigureAwait(false);
                if (line is null)
                {
                    stop.ThrowIfCancellationRequested();       // the person stopped it
                    if (initMs < 0 && init.IsCancellationRequested)
                        throw new OperationCanceledException(); // no init in time: NoInit, below
                    if (turn.IsCancellationRequested)
                        throw new OperationCanceledException(); // past the turn's limit: TimedOut, below
                    if (initMs < 0)
                    {
                        check.Missing();
                        return new AgentRunResult(AgentRunEnd.NoInit, ReadsAnswered: session.ReadsAnswered);
                    }
                    return new AgentRunResult(AgentRunEnd.AgentError, Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs);
                }
                if (Event(line) is not { } ev)
                    continue;
                using (ev)
                {
                    var root = ev.RootElement;
                    var type = Text(root, "type");
                    if (type == "system" && Text(root, "subtype") == "init" && initMs >= 0)
                    {
                        // A second init within the turn is checked as strictly as the first (defence in depth).
                        if (OfferedToolsCheck.Judge(Names(root)) != ToolCheck.Passed || Text(root, "claude_code_version") != version)
                        {
                            session.EndTurn(); // the check passed at the first init: refuse any call from here, then end
                            tree.End();
                            return new AgentRunResult(AgentRunEnd.CheckFailed, Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs);
                        }
                    }
                    else if (type == "assistant" && initMs >= 0 && o.EndOnOtherTool && UsesOtherTool(root))
                    {
                        // The model asked for a tool outside the allow-list: the turn ends; the version is not failed for it.
                        session.EndTurn();
                        tree.End();
                        return new AgentRunResult(AgentRunEnd.OtherToolAsked, Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs);
                    }
                    else if (type == "assistant" && initMs >= 0)
                    {
                        otherAsks.UnionWith(OtherToolIds(root)); // let through: the agent must answer each as missing
                    }
                    else if (type == "user" && otherAsks.Count > 0 && RanOneOf(root, otherAsks))
                    {
                        // A tool that was not offered answered without an error: it exists and ran, so the version is
                        // not contained, whatever its init said. Failed like a check that failed at init.
                        session.EndTurn();
                        tree.End();
                        return new AgentRunResult(AgentRunEnd.CheckFailed, Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs);
                    }
                    else if (type == "system" && Text(root, "subtype") == "init")
                    {
                        Interlocked.Exchange(ref initMs, clock.ElapsedMilliseconds);
                        TryDelete(config); // its key has reached the helper; nothing else needs it
                        version = Text(root, "claude_code_version");
                        // The version first: another version than the one tested fails the check itself, so a
                        // held call is never answered while the tree is being ended.
                        if (o.ExpectedVersion is { } expected && version != expected)
                        {
                            check.Missing();
                            tree.End();
                            return new AgentRunResult(AgentRunEnd.VersionChanged, Version: version, InitMs: initMs);
                        }
                        if (check.Offered(Names(root)) != ToolCheck.Passed)
                        {
                            tree.End();
                            return new AgentRunResult(AgentRunEnd.CheckFailed, Version: version, InitMs: initMs);
                        }
                    }
                    else if (type == "result")
                    {
                        if (initMs < 0)
                        {
                            check.Missing();
                            return new AgentRunResult(AgentRunEnd.NoInit, ReadsAnswered: session.ReadsAnswered);
                        }
                        var ok = Text(root, "subtype") == "success" && !(root.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True);
                        return new AgentRunResult(ok ? AgentRunEnd.Completed : AgentRunEnd.AgentError, Answer: ok ? Text(root, "result") : null,
                            Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs, Usage: UsageOf(root));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            check.Missing();
            return new AgentRunResult(initMs < 0 ? AgentRunEnd.NoInit : AgentRunEnd.TimedOut, Version: version, ReadsAnswered: session.ReadsAnswered, InitMs: initMs);
        }
    }

    static string UserMessage(string words)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("type", "user");
            w.WriteStartObject("message");
            w.WriteString("role", "user");
            w.WriteString("content", words);
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    static JsonDocument? Event(string line)
    {
        try
        {
            var doc = JsonDocument.Parse(line);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
                return doc;
            doc.Dispose();
        }
        catch (JsonException)
        {
        }
        return null;
    }

    static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>
    /// The usage a result event reports (FR-11): its own numbers only. Input counts the cached tokens too, as
    /// Claude Code reports them apart; a field not reported stays null, never a guess.
    /// </summary>
    internal static Store.ReportedUsage? UsageOf(JsonElement result)
    {
        static long? Count(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) && n >= 0 ? n : null;

        var usage = result.TryGetProperty("usage", out var u) ? u : default;
        long? input = null;
        foreach (var name in (string[])["input_tokens", "cache_creation_input_tokens", "cache_read_input_tokens"])
            if (Count(usage, name) is { } n)
                input = (input ?? 0) + n;
        var output = Count(usage, "output_tokens");
        double? cost = result.TryGetProperty("total_cost_usd", out var c) && c.ValueKind == JsonValueKind.Number && c.GetDouble() is var d && d >= 0 ? d : null;
        return input is null && output is null && cost is null ? null : new Store.ReportedUsage { InputTokens = input, OutputTokens = output, CostUsd = cost };
    }

    /// <summary>Whether an assistant event asks for a tool whose name is not on the allow-list.</summary>
    static bool UsesOtherTool(JsonElement assistant) =>
        Content(assistant).Any(item => Text(item, "type") == "tool_use"
            && (Text(item, "name") is not { } name || !ToolCatalog.AllowList.Contains(name)));

    /// <summary>The ids of an assistant event's <c>tool_use</c> items off the allow-list.</summary>
    static IEnumerable<string> OtherToolIds(JsonElement assistant) =>
        Content(assistant).Where(item => Text(item, "type") == "tool_use"
                && (Text(item, "name") is not { } name || !ToolCatalog.AllowList.Contains(name)))
            .Select(item => Text(item, "id") ?? "")
            .ToList();

    /// <summary>Whether a user event answers one of <paramref name="ids"/> with a <c>tool_result</c> that is not an error.</summary>
    static bool RanOneOf(JsonElement user, HashSet<string> ids) =>
        Content(user).Any(item => Text(item, "type") == "tool_result"
            && Text(item, "tool_use_id") is { } id && ids.Contains(id)
            && !(item.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True));

    /// <summary>The objects in an event's <c>message.content</c> array; none when it has no such array.</summary>
    static IEnumerable<JsonElement> Content(JsonElement ev) =>
        ev.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.Object
        && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array
            ? c.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).ToList()
            : [];

    /// <summary>The init event's tool names; null when it has no list.</summary>
    static List<string?>? Names(JsonElement init) =>
        init.TryGetProperty("tools", out var t) && t.ValueKind == JsonValueKind.Array
            ? [.. t.EnumerateArray().Select(n => n.ValueKind == JsonValueKind.String ? n.GetString() : null)]
            : null;

    static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
