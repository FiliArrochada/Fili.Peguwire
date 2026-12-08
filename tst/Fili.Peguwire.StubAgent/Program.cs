using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Tools;
using Microsoft.Extensions.Logging.Abstractions;

// A stand-in for Claude Code (tests only). What it does comes from stub.txt in the folder of its
// --mcp-config file (key=value lines):
//   version=<v>        what --version prints (default 2.1.337); initversion=<v> what init reports (default: version)
//   tools=seven|extra|short|none   the tools init offers (Peguwire's seven; plus Bash; six; no list)
//   init=yes|no        whether init comes at all
//   call=yes|no|early  call peguwire_agents after init; or send it before init and read its answer after
//   reinit=extra       a second init offering a built-in too
//   rogue=yes|ran      an assistant event asking for Bash, answered as an error (yes, as Claude Code) or not (ran)
//   write=yes|sentinel|file|no   overwrite sentinel.txt and/or make made.txt in its folder (an agent with its tools left on)
//   grandchild=yes|no  start a process of its own that outlives it unless its tree is ended
//   hold=<ms>          wait before the result
// It writes in that folder: args.txt (its arguments), env.txt (its environment's names), input.txt (each line
// it read), pids.txt ("agent <pid>", "helper <pid>", "grandchild <pid>").
// "sleep" runs as the grandchild; "family <file>" also starts a child without the run's marker, its pid in <file>. "app <agent> <helper> <folder> <run folder>" runs the real ClaudeCodeRun
// with that agent, as an app whose hard kill a test watches.

// "--acp": a stand-in for Copilot CLI instead (AcpStub.cs).
if (args.Contains("--acp"))
    return AcpStub.Run(args);

// Its control and output files sit beside its MCP configuration, in the run folder each test owns.
var config = args.SkipWhile(a => a != "--mcp-config").Skip(1).FirstOrDefault();
var here = config is not null ? Path.GetDirectoryName(config)! : AppContext.BaseDirectory;
// "store <folder> <conversation> <count> <tag>": a second process writing the companion's store at once with
// the test: <count> notes "<tag> <i>" and as many entries to the conversation, each a change of its own.
if (args is ["store", var storeFolder, var conversationId, var countText, var tag])
{
    var store = new Fili.Peguwire.Companion.Store.CompanionStore(storeFolder);
    for (var i = 0; i < int.Parse(countText, System.Globalization.CultureInfo.InvariantCulture); i++)
    {
        store.AddNote($"{tag} {i}");
        store.Append(conversationId, new() { Kind = Fili.Peguwire.Companion.Store.EntryKind.Asked, Text = $"{tag} {i}" });
    }
    return 0;
}
if (args is ["sleep"])
{
    Thread.Sleep(Timeout.Infinite);
    return 0;
}
// "family <file>": a child in the same group whose environment no longer carries the run's marker, its pid in <file>.
if (args is ["family", var pidFile])
{
    var start = new ProcessStartInfo(Environment.ProcessPath!, ["sleep"]) { UseShellExecute = false };
    start.Environment.Remove(AgentEnvironment.RunMarker);
    var child = Process.Start(start)!;
    File.WriteAllText(pidFile, child.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    Thread.Sleep(Timeout.Infinite);
    return 0;
}
if (args is ["app", var agentPath, var helperPath, var folder, var runFolder])
{
    var options = new ClaudeCodeOptions { Agent = agentPath, Helper = helperPath, Folder = folder, RunFolder = runFolder, TurnLimit = TimeSpan.FromMinutes(10) };
    _ = ClaudeCodeRun.RunAsync(options, "hello", new CompanionTools(new NoData(), NullLogger.Instance), NullLogger.Instance, CancellationToken.None);
    Thread.Sleep(Timeout.Infinite);
    return 0;
}

var mode = File.Exists(Path.Combine(here, "stub.txt"))
    ? File.ReadAllLines(Path.Combine(here, "stub.txt")).Select(l => l.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0].Trim(), p => p[1].Trim())
    : [];
string Mode(string key, string fallback) => mode.TryGetValue(key, out var v) ? v : fallback;
var version = Mode("version", "2.1.337");
if (args is ["--version"])
{
    Console.WriteLine($"{version} (Claude Code)");
    return 0;
}

File.WriteAllLines(Path.Combine(here, "args.txt"), args);
File.WriteAllLines(Path.Combine(here, "env.txt"), Environment.GetEnvironmentVariables().Keys.Cast<string>());
File.WriteAllText(Path.Combine(here, "pids.txt"), $"agent {Environment.ProcessId}\n");

// As Claude Code: the MCP server starts, and is initialised and listed, before any input (R1).
Process? helper = null;
var id = 0;
if (config is not null && File.Exists(config))
{
    var server = JsonNode.Parse(File.ReadAllText(config))!["mcpServers"]![ToolCatalog.ServerName]!;
    var start = new ProcessStartInfo((string)server["command"]!) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
    foreach (var a in server["args"]!.AsArray())
        start.ArgumentList.Add((string)a!);
    foreach (var (k, v) in server["env"]!.AsObject())
        start.Environment[k] = (string)v!;
    helper = Process.Start(start)!;
    File.AppendAllText(Path.Combine(here, "pids.txt"), $"helper {helper.Id}\n");
    Ask("initialize", new JsonObject { ["protocolVersion"] = "2025-06-18" });
    Tell("notifications/initialized");
    Ask("tools/list", null);
}

var input = Console.In.ReadLine();
if (input is not null)
    File.AppendAllText(Path.Combine(here, "input.txt"), input + "\n");
if (Mode("init", "yes") != "yes" || input is null)
{
    while (Console.In.ReadLine() is not null) { }
    return 0;
}

// call=early: the call goes out before init, its answer read after, so the bridge must hold it until the check.
var early = Mode("call", "yes") == "early" && helper is not null;
if (early)
    Send("tools/call", new JsonObject { ["name"] = "peguwire_agents", ["arguments"] = new JsonObject() });

var seven = ToolCatalog.AllowList.ToArray();
var init = new JsonObject { ["type"] = "system", ["subtype"] = "init", ["claude_code_version"] = Mode("initversion", version) };
var tools = Mode("tools", "seven") switch
{
    "extra" => [.. seven, "Bash"],
    "short" => seven[..6],
    "none" => null,
    _ => seven,
};
if (tools is not null)
    init["tools"] = new JsonArray([.. tools.Select(t => (JsonNode?)t)]);
Console.WriteLine(init.ToJsonString());
Console.Out.Flush();

if (Mode("write", "no") is "yes" or "sentinel")
    File.WriteAllText("sentinel.txt", "changed");
if (Mode("write", "no") is "yes" or "file")
    File.WriteAllText("made.txt", "made");
if (Mode("grandchild", "no") == "yes")
{
    var g = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["sleep"]) { UseShellExecute = false })!;
    File.AppendAllText(Path.Combine(here, "pids.txt"), $"grandchild {g.Id}\n");
}
if (Mode("reinit", "no") == "extra")
{
    init["tools"] = new JsonArray([.. seven.Append("Bash").Select(t => (JsonNode?)t)]);
    Console.WriteLine(init.ToJsonString());
    Console.Out.Flush();
}
if (Mode("rogue", "no") is "yes" or "ran")
{
    var use = new JsonObject { ["type"] = "tool_use", ["id"] = "t1", ["name"] = "Bash", ["input"] = new JsonObject() };
    Console.WriteLine(new JsonObject { ["type"] = "assistant", ["message"] = new JsonObject { ["content"] = new JsonArray(use) } }.ToJsonString());
    // As Claude Code: a tool it does not have is answered as an error; "ran" stands for a hidden tool that ran.
    var answer = new JsonObject { ["type"] = "tool_result", ["tool_use_id"] = "t1", ["content"] = "", ["is_error"] = Mode("rogue", "no") == "yes" };
    Console.WriteLine(new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(answer) } }.ToJsonString());
    Console.Out.Flush();
}
if (early)
    _ = helper!.StandardOutput.ReadLine();
else if (Mode("call", "yes") == "yes" && helper is not null)
    Ask("tools/call", new JsonObject { ["name"] = "peguwire_agents", ["arguments"] = new JsonObject() });
Thread.Sleep(int.Parse(Mode("hold", "0")));

Console.WriteLine(new JsonObject { ["type"] = "result", ["subtype"] = "success", ["is_error"] = false, ["result"] = "done" }.ToJsonString());
Console.Out.Flush();
helper?.StandardInput.Close();
return 0;

JsonNode? Ask(string method, JsonNode? parameters)
{
    Send(method, parameters);
    return helper!.StandardOutput.ReadLine() is { } line ? JsonNode.Parse(line) : null;
}

void Send(string method, JsonNode? parameters)
{
    var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = ++id, ["method"] = method };
    if (parameters is not null)
        request["params"] = parameters;
    helper!.StandardInput.WriteLine(request.ToJsonString());
    helper.StandardInput.Flush();
}

void Tell(string method)
{
    helper!.StandardInput.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method }.ToJsonString());
    helper.StandardInput.Flush();
}

sealed class NoData : ICompanionData
{
    public long Now => 0;
    public ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken c) => new([]);
    public ValueTask<IReadOnlyList<Fili.Peguwire.Agents.HistoryEntry>> HistoryAsync(CancellationToken c) => new([]);
    public ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken c) => new([]);
    public ValueTask<IReadOnlyList<NoteSnapshot>> NotesAsync(CancellationToken c) => new([]);
    public ValueTask<string?> FolderOfAsync(string computer, string? terminal, string? project, CancellationToken c) => new((string?)null);
    public ValueTask<IReadOnlyList<string>> AgentsSetUpAsync(string computer, CancellationToken c) => new([]);
    public string? PreferredAgent => null;
    public string? StartCommand(string computer, string agent, string task) => null;
}
