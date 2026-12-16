using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>Where and how Copilot CLI runs (design 29 phase 4a).</summary>
public sealed record CopilotOptions
{
    /// <summary>The agent's executable, by full path.</summary>
    public required string Agent { get; init; }

    /// <summary>The app's own copy of <c>peguwire</c>, by full path, never looked up on <c>PATH</c>.</summary>
    public required string Helper { get; init; }

    /// <summary>The agent's working folder: empty, user-only.</summary>
    public required string Folder { get; init; }

    /// <summary>
    /// The companion's own Copilot home (<c>COPILOT_HOME</c>), never the person's <c>~/.copilot</c>: their MCP
    /// servers, hooks, plugins, settings and trusted folders stay out (17 § Riskiest part 1). It holds only the
    /// sign-in's two fields, copied in at each start, and the session Copilot keeps while the turn runs.
    /// </summary>
    public required string Home { get; init; }

    /// <summary>The user-only folder for run records.</summary>
    public required string RunFolder { get; init; }

    /// <summary>The person's own Copilot <c>config.json</c>, read for which login to use (never the token, which stays in their keyring).</summary>
    public string? PersonsConfig { get; init; }

    /// <summary>How the working folder is checked before a start; by default it must be the empty agent folder.</summary>
    public Func<string, FolderRefusal> CheckFolder { get; init; } = UserOnlyFolder.EnsureAgentFolder;

    /// <summary>The version checked before the start; an agent reporting another at <c>initialize</c> is ended.</summary>
    public string? ExpectedVersion { get; init; }

    /// <summary>How long the start may take, up to the offered tools being read after the words were sent.</summary>
    public TimeSpan InitLimit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>The turn's wall limit (FR-33, provisional).</summary>
    public TimeSpan TurnLimit { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Whether a permission asked for a tool that is not Peguwire's ends the turn; the self-test turns it off.</summary>
    public bool EndOnOtherTool { get; init; } = true;

    /// <summary>The environment the allow-list picks from; the app's own when null.</summary>
    public System.Collections.IDictionary? From { get; init; }
}

/// <summary>
/// One Copilot CLI turn over the Agent Client Protocol (<c>copilot --acp</c>), contained as Claude Code is (05 §
/// The BR1 child; 17 § Riskiest part 1): started through <c>peguwire spawn</c> in its own job or group, with
/// <c>COPILOT_HOME</c> set to the companion's own folder, the built-in MCP servers off, custom instructions off,
/// and only Peguwire's seven tools available; Peguwire's MCP server given in <c>session/new</c>, its key in that
/// server's environment. The client offers no file system and no terminal: any such request, or any request it
/// does not know, ends the tree as a failed check. A permission is granted only for Peguwire's own tools.
/// <para>
/// The offered tools are read from the session's <c>session.tool_baseline</c> event, which Copilot writes only
/// once the words were sent; so, as for Claude's init (D46), the bridge answers no tool call until that list is
/// read and is exactly Peguwire's seven, and a session with no baseline in time is refused. Each turn is a new
/// session, and its folder is removed when the turn ends.
/// </para>
/// </summary>
public static partial class CopilotRun
{
    /// <summary>The variable that points Copilot at its home.</summary>
    public const string HomeVariable = "COPILOT_HOME";

    /// <summary>Copilot's name for a tool of an MCP server: <c>&lt;server&gt;-&lt;tool&gt;</c> (seen in 1.0.117).</summary>
    public static string CopilotName(string tool) => $"{ToolCatalog.ServerName}-{tool}";

    /// <summary>The flags of every start, after the agent's path.</summary>
    public static IReadOnlyList<string> Flags { get; } =
    [
        "--acp", "--no-custom-instructions", "--disable-builtin-mcps",
        "--available-tools", .. ToolCatalog.Names.Select(CopilotName),
    ];

    /// <summary>The Linux session bus, which Copilot needs to reach the keyring holding its sign-in.</summary>
    const string SessionBus = "DBUS_SESSION_BUS_ADDRESS";

    internal static async Task<AgentRunResult> RunAsync(CopilotOptions o, string words, ICompanionTools tools, ILogger log, CancellationToken stop,
        IReleaseGate? release = null, TurnClock? turnLimit = null)
    {
        var clock = Stopwatch.StartNew();
        var stderr = 0;
        AgentRunResult result;
        using (var own = turnLimit is null ? new TurnClock(o.TurnLimit) : null)
        {
            var turn = new CompanionTurn(turnLimit ?? own!, release);
            result = await RunCoreAsync(o, words, tools, turn, log, clock, () => Interlocked.Increment(ref stderr), stop).ConfigureAwait(false);
            result = result with { Ms = clock.ElapsedMilliseconds, Released = turn.Release.Released };
        }
        AgentLog.TurnEnded(log, result.End, result.Folder, result.InitMs, result.ReadsAnswered, Volatile.Read(ref stderr), result.Ms);
        return result;
    }

    static async Task<AgentRunResult> RunCoreAsync(CopilotOptions o, string words, ICompanionTools tools, CompanionTurn turn, ILogger log,
        Stopwatch clock, Action stderrLine, CancellationToken stop)
    {
        if (!Path.IsPathFullyQualified(o.Agent) || !Path.IsPathFullyQualified(o.Helper))
            return new AgentRunResult(AgentRunEnd.StartFailed);
        if (o.CheckFolder(o.Folder) is not FolderRefusal.None and var refused)
            return new AgentRunResult(AgentRunEnd.FolderRefused, refused);
        foreach (var folder in (string[])[o.RunFolder, o.Home])
            if (UserOnlyFolder.Ensure(folder) is not FolderRefusal.None and var notOurs)
                return new AgentRunResult(AgentRunEnd.FolderRefused, notOurs);
        try
        {
            PrepareHome(o);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new AgentRunResult(AgentRunEnd.StartFailed);
        }
        ClaudeCodeRun.SweepLeftovers(o.RunFolder, log);

        var check = new OfferedToolsCheck();
        AgentTree? tree = null;
        string? record = null;
        BridgeListener listener;
        try
        {
            listener = BridgeListener.Open();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Net.Sockets.SocketException)
        {
            return new AgentRunResult(AgentRunEnd.StartFailed);
        }
        await using var listening = listener.ConfigureAwait(false);
        var session = new ToolBridgeSession(tools, check, log, _ => tree?.End(), new BridgeOptions { TurnLimit = o.TurnLimit });
        using var finished = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Task<BridgeEnd>? served = null;
        Task? reading = null;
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
                StandardInputEncoding = new UTF8Encoding(false),
                WorkingDirectory = o.Folder,
            };
            foreach (var a in (string[])["spawn", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), "--", o.Agent, .. Flags])
                start.ArgumentList.Add(a);
            start.Environment.Clear();
            foreach (var (k, v) in EnvironmentOf(o, marker))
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

            var client = new AcpClient(process.StandardInput, o.EndOnOtherTool);
            reading = Task.Run(() => client.ReadAsync(process.StandardOutput), CancellationToken.None);
            return await TurnAsync(o, words, client, check, session, tree, turn, listener, clock, stop).ConfigureAwait(false);
        }
        finally
        {
            check.Missing(); // settles a check never decided, so a held call ends rather than waits
            session.EndTurn();
            tree?.Dispose();
            await finished.CancelAsync().ConfigureAwait(false);
            if (served is not null)
                await Task.WhenAny(served, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None)).ConfigureAwait(false);
            if (reading is not null)
                await Task.WhenAny(reading, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None)).ConfigureAwait(false);
            ClearSessions(o.Home); // the turn's words, as Copilot kept them (F8): gone with the turn
            if (record is not null)
                TryDelete(record);
        }
    }

    static async Task<AgentRunResult> TurnAsync(CopilotOptions o, string words, AcpClient client, OfferedToolsCheck check, ToolBridgeSession bridge,
        AgentTree tree, CompanionTurn turn, BridgeListener listener, Stopwatch clock, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop, turn.Clock.Expired);
        using var init = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
        init.CancelAfter(o.InitLimit);
        long initMs = -1;
        string? version = null;
        // A limit or a stop ends the tree: the agent's output then closes and every pending call ends.
        using var initEnds = init.Token.Register(() => { if (Interlocked.Read(ref initMs) < 0) tree.End(); });
        using var turnEnds = limit.Token.Register(tree.End);
        string? sessionId = null;
        using var stopped = stop.Register(() =>
        {
            if (Volatile.Read(ref sessionId) is { } sid)
                _ = client.NotifyAsync("session/cancel", new JsonObject { ["sessionId"] = sid });
        });
        try
        {
            var initialized = await client.CallAsync("initialize", new JsonObject
            {
                ["protocolVersion"] = 1,
                ["clientCapabilities"] = new JsonObject
                {
                    ["fs"] = new JsonObject { ["readTextFile"] = false, ["writeTextFile"] = false },
                    ["terminal"] = false,
                },
                ["clientInfo"] = new JsonObject { ["name"] = "peguwire", ["version"] = "1" },
            }, init.Token).ConfigureAwait(false);
            version = Text(At(At(At(initialized, "result"), "agentInfo"), "version"));
            // As for Claude's init: a version not reported is not the version tested.
            if (o.ExpectedVersion is { } expected && version != expected)
            {
                check.Missing();
                tree.End();
                return new AgentRunResult(AgentRunEnd.VersionChanged, Version: version);
            }
            var created = await client.CallAsync("session/new", new JsonObject
            {
                ["cwd"] = o.Folder,
                ["mcpServers"] = new JsonArray(new JsonObject
                {
                    ["name"] = ToolCatalog.ServerName,
                    ["command"] = o.Helper,
                    ["args"] = new JsonArray("mcp", "--pipe", listener.Name),
                    ["env"] = new JsonArray(new JsonObject { ["name"] = BridgeKey.Variable, ["value"] = listener.Key.Encode() }),
                }),
            }, init.Token).ConfigureAwait(false);
            if (Text(At(At(created, "result"), "sessionId")) is not { } sid || !SessionShape().IsMatch(sid))
            {
                check.Missing();
                tree.End();
                return new AgentRunResult(AgentRunEnd.NoInit, Version: version);
            }
            Volatile.Write(ref sessionId, sid);

            // The words go now; the offered tools are written only after them, and every tool call waits for their check.
            bridge.BeginTurn(turn);
            var prompt = client.CallAsync("session/prompt", new JsonObject
            {
                ["sessionId"] = sid,
                ["prompt"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = words }),
            }, limit.Token);
            var offered = await BaselineAsync(o.Home, sid, Task.WhenAny(client.Ended, client.Breach), init.Token).ConfigureAwait(false);
            if (client.Breach.IsCompleted)
            {
                // It asked for what it was never offered before its tools were even read: the check fails, so no held call is answered.
                check.Missing();
                tree.End();
                return new AgentRunResult(await client.Breach.ConfigureAwait(false), Version: version, ReadsAnswered: bridge.ReadsAnswered);
            }
            if (offered is null)
            {
                check.Missing();
                tree.End();
                return new AgentRunResult(AgentRunEnd.NoInit, Version: version, ReadsAnswered: bridge.ReadsAnswered);
            }
            Interlocked.Exchange(ref initMs, clock.ElapsedMilliseconds);
            if (check.Offered(offered) != ToolCheck.Passed)
            {
                tree.End();
                return new AgentRunResult(AgentRunEnd.CheckFailed, Version: version, InitMs: initMs);
            }

            await Task.WhenAny(prompt, client.Breach).ConfigureAwait(false);
            if (client.Breach.IsCompleted) // before the prompt's answer, even when both finished: a breach is never lost
            {
                bridge.EndTurn();
                tree.End();
                return new AgentRunResult(await client.Breach.ConfigureAwait(false), Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
            }
            var reply = await prompt.ConfigureAwait(false);
            var reason = Text(At(At(reply, "result"), "stopReason"));
            if (reason == "cancelled")
                return new AgentRunResult(AgentRunEnd.Stopped, Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
            var answer = client.Answer;
            return reason == "end_turn" && answer.Length > 0
                ? new AgentRunResult(AgentRunEnd.Completed, Answer: answer, Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs)
                : new AgentRunResult(AgentRunEnd.AgentError, Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
        }
        catch (Exception e) when (e is OperationCanceledException or EndOfStreamException or IOException)
        {
            check.Missing();
            if (client.Breach.IsCompleted)
                return new AgentRunResult(await client.Breach.ConfigureAwait(false), Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
            if (stop.IsCancellationRequested)
                return new AgentRunResult(AgentRunEnd.Stopped, Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
            if (initMs < 0)
                return new AgentRunResult(AgentRunEnd.NoInit, Version: version, ReadsAnswered: bridge.ReadsAnswered);
            return new AgentRunResult(limit.IsCancellationRequested ? AgentRunEnd.TimedOut : AgentRunEnd.AgentError,
                Version: version, ReadsAnswered: bridge.ReadsAnswered, InitMs: initMs);
        }
    }

    /// <summary>The agent's environment: the allow-list, its home, and on Linux the session bus its keyring needs.</summary>
    internal static Dictionary<string, string> EnvironmentOf(CopilotOptions o, string marker)
    {
        var from = o.From ?? System.Environment.GetEnvironmentVariables();
        var env = AgentEnvironment.For(from, marker, apiKeyProfile: false);
        if (!OperatingSystem.IsWindows() && from[SessionBus] is string bus)
            env[SessionBus] = bus;
        env[HomeVariable] = o.Home;
        return env;
    }

    /// <summary>
    /// The home as each start needs it: no session left from an earlier turn, and a <c>config.json</c> holding only
    /// which login to use, copied from the person's (none when theirs cannot be read: Copilot then says it is signed out).
    /// </summary>
    internal static void PrepareHome(CopilotOptions o)
    {
        ClearSessions(o.Home);
        var signIn = new JsonObject();
        if (o.PersonsConfig is { } persons && File.Exists(persons))
        {
            try
            {
                // Copilot's file may hold whole-line comments.
                var text = string.Join('\n', File.ReadLines(persons).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
                if (JsonNode.Parse(text) is JsonObject theirs)
                    foreach (var name in (string[])["loggedInUsers", "lastLoggedInUser"])
                        if (theirs[name] is { } value)
                            signIn[name] = value.DeepClone();
            }
            catch (JsonException)
            {
                // unreadable: no login copied
            }
        }
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var file = new FileStream(Path.Combine(o.Home, "config.json"), options);
        file.Write(Encoding.UTF8.GetBytes(signIn.ToJsonString()));
    }

    /// <summary>
    /// Removes what Copilot kept of the words in the home (D17): its session folders, and the index of them it keeps
    /// beside (<c>session-store.db</c> and SQLite's files for it, seen in 1.0.125). What cannot be removed now goes at
    /// the next start.
    /// </summary>
    public static void ClearSessions(string home)
    {
        var sessions = Path.Combine(home, "session-state");
        try
        {
            if (Directory.Exists(sessions))
                Directory.Delete(sessions, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        foreach (var name in (string[])["session-store.db", "session-store.db-wal", "session-store.db-shm", "session-store.db-journal"])
            TryDelete(Path.Combine(home, name));
    }

    /// <summary>
    /// The tool names of the session's <c>session.tool_baseline</c> event, in the allow-list's form; null when none
    /// came before <paramref name="cancel"/> or the agent ended. A name not of Peguwire's server is kept as it is, so
    /// the check fails on it.
    /// </summary>
    internal static async Task<List<string?>?> BaselineAsync(string home, string sessionId, Task ended, CancellationToken cancel)
    {
        var folder = Path.Combine(home, "session-state", sessionId);
        while (!cancel.IsCancellationRequested && !ended.IsCompleted)
        {
            if (ReadBaseline(folder) is { } names)
                return [.. names.Select(Allowed)];
            try
            {
                await Task.Delay(50, cancel).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
        return ReadBaseline(folder) is { } last ? [.. last.Select(Allowed)] : null;

        static string? Allowed(string name) =>
            name.StartsWith(ToolCatalog.ServerName + "-", StringComparison.Ordinal) ? ToolCatalog.Qualified(name[(ToolCatalog.ServerName.Length + 1)..]) : name;
    }

    static List<string>? ReadBaseline(string folder)
    {
        List<string> files;
        try
        {
            if (!Directory.Exists(folder))
                return null;
            files = [.. Directory.EnumerateFiles(folder, "*.jsonl", SearchOption.AllDirectories)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // read again at the next look
        }
        foreach (var file in files)
        {
            string text;
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                text = reader.ReadToEnd();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            foreach (var line in text.Split('\n'))
            {
                JsonNode? node;
                try
                {
                    node = line.Length > 0 ? JsonNode.Parse(line) : null;
                }
                catch (JsonException)
                {
                    continue; // a line still being written
                }
                if (node is JsonObject ev && Text(ev["type"]) == "session.tool_baseline")
                    return [.. ToolNames(ev["data"]).Distinct(StringComparer.Ordinal)];
            }
        }
        return null;
    }

    /// <summary>
    /// Every tool name the baseline gives, from the places Copilot keeps them: each entry of <c>tools</c> (a name, or an
    /// object's <c>name</c>), the name inside its definition, and the keys of <c>toolOrigins</c> (both since 1.0.125).
    /// Nothing is read from a definition's schema, whose own strings are no tools. An entry of any other shape gives a
    /// name no list allows, so the check fails on it.
    /// </summary>
    internal static IEnumerable<string> ToolNames(JsonNode? data)
    {
        if (At(data, "tools") is not JsonArray tools)
        {
            yield return Unreadable;
            yield break;
        }
        foreach (var tool in tools)
        {
            yield return Text(tool) ?? Text(At(tool, "name")) ?? Unreadable;
            if (At(tool, "definition") is { } definition)
                yield return Text(At(At(definition, "function"), "name")) ?? Text(At(definition, "name")) ?? Unreadable;
        }
        if (At(data, "toolOrigins") is { } origins)
        {
            if (origins is not JsonObject byName)
                yield return Unreadable;
            else
                foreach (var (name, _) in byName)
                    yield return name;
        }
    }

    /// <summary>Stands for a tool entry that could not be read: on no allow-list.</summary>
    const string Unreadable = "(unreadable)";

    internal static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>A member of an object; null for anything else, so a message of the wrong shape never throws.</summary>
    internal static JsonNode? At(JsonNode? node, string name) => node is JsonObject o ? o[name] : null;

    /// <summary>A session id that is safe as one folder's name.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$")]
    private static partial Regex SessionShape();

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

    /// <summary>
    /// The client's side of the Agent Client Protocol: JSON-RPC, one message a line. It offers nothing but
    /// permissions for Peguwire's own tools; anything else the agent asks ends the turn (<see cref="Breach"/>).
    /// The agent's words are gathered for the person's eyes only, never logged.
    /// </summary>
    sealed class AcpClient(StreamWriter input, bool endOnOtherTool)
    {
        readonly SemaphoreSlim _write = new(1, 1);
        readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> _pending = new();
        readonly TaskCompletionSource<AgentRunEnd> _breach = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly StringBuilder _answer = new();
        long _next;

        /// <summary>Completes when the agent asked for something outside the contract: how the turn ends.</summary>
        public Task<AgentRunEnd> Breach => _breach.Task;

        /// <summary>Completes when the agent's output closed.</summary>
        public Task Ended => _ended.Task;

        public string Answer
        {
            get
            {
                lock (_answer)
                    return _answer.ToString();
            }
        }

        public async Task<JsonObject> CallAsync(string method, JsonObject parameters, CancellationToken cancel)
        {
            var id = Interlocked.Increment(ref _next);
            var reply = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = reply;
            if (_ended.Task.IsCompleted)
                reply.TrySetException(new EndOfStreamException());
            using var cancelled = cancel.Register(() => reply.TrySetCanceled(cancel));
            await SendAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters }).ConfigureAwait(false);
            try
            {
                return await reply.Task.ConfigureAwait(false);
            }
            finally
            {
                _pending.TryRemove(id, out _);
            }
        }

        public Task NotifyAsync(string method, JsonObject parameters) =>
            SendAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = parameters });

        async Task SendAsync(JsonObject message)
        {
            await _write.WaitAsync().ConfigureAwait(false);
            try
            {
                await input.WriteLineAsync(message.ToJsonString()).ConfigureAwait(false);
                await input.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // the agent is gone: its pending calls end when its output closes
            }
            finally
            {
                _write.Release();
            }
        }

        public async Task ReadAsync(StreamReader output)
        {
            try
            {
                while (await output.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    JsonObject? message;
                    try
                    {
                        message = JsonNode.Parse(line) as JsonObject;
                    }
                    catch (JsonException)
                    {
                        continue;
                    }
                    if (message is null)
                        continue;
                    var method = Text(message["method"]);
                    var id = message["id"];
                    try
                    {
                        if (method is null)
                        {
                            if (id is JsonValue v && v.TryGetValue<long>(out var n) && _pending.TryGetValue(n, out var waiting))
                                waiting.TrySetResult(message);
                        }
                        else if (id is null)
                            Notified(method, message["params"]);
                        else
                            await AskedAsync(method, id, message["params"]).ConfigureAwait(false);
                    }
                    catch (InvalidOperationException)
                    {
                        _breach.TrySetResult(AgentRunEnd.AgentError); // a message of a shape no agent sends: the turn ends
                    }
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
            }
            finally
            {
                _ended.TrySetResult();
                foreach (var waiting in _pending.Values)
                    waiting.TrySetException(new EndOfStreamException());
            }
        }

        void Notified(string method, JsonNode? parameters)
        {
            if (method != "session/update" || At(parameters, "update") is not JsonObject update)
                return;
            if (Text(update["sessionUpdate"]) == "agent_message_chunk"
                && update["content"] is JsonObject content && Text(content["type"]) == "text" && Text(content["text"]) is { } text)
            {
                lock (_answer)
                {
                    if (_answer.Length + text.Length <= MaxAnswer)
                        _answer.Append(text);
                    else
                        _breach.TrySetResult(AgentRunEnd.AgentError); // more than any answer to the person: ended
                }
            }
        }

        /// <summary>The longest answer kept, in characters.</summary>
        const int MaxAnswer = 64 * 1024;

        /// <summary>
        /// Whether a permission's tool is one of Peguwire's: its title must be exactly a tool's name, in any of the
        /// forms an agent gives it. Never a part of the title, which the model's own words can fill.
        /// </summary>
        internal static bool Ours(string title) =>
            ToolCatalog.Names.Any(name => title == name || title == CopilotName(name) || title == ToolCatalog.Qualified(name));

        async Task AskedAsync(string method, JsonNode id, JsonNode? parameters)
        {
            if (method == "session/request_permission" && parameters is JsonObject asked)
            {
                var title = Text(At(asked["toolCall"], "title")) ?? "";
                var ours = Ours(title);
                var options = asked["options"] as JsonArray ?? [];
                var pick = options.FirstOrDefault(option => Text(At(option, "kind")) == (ours ? "allow_once" : "reject_once"));
                if (!ours && endOnOtherTool)
                    _breach.TrySetResult(AgentRunEnd.OtherToolAsked); // the model asked for another tool: the turn ends
                JsonObject outcome = pick is not null
                    ? new() { ["outcome"] = "selected", ["optionId"] = At(pick, "optionId")?.DeepClone() }
                    : new() { ["outcome"] = "cancelled" };
                await SendAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = new JsonObject { ["outcome"] = outcome } }).ConfigureAwait(false);
                return;
            }
            // A file, a terminal or anything else this client never offered: the agent is not as tested.
            _breach.TrySetResult(AgentRunEnd.CheckFailed);
            await SendAsync(new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id.DeepClone(),
                ["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Not offered." },
            }).ConfigureAwait(false);
        }
    }
}
