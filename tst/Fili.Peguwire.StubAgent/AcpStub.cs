using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Tools;

/// <summary>
/// A stand-in for <c>copilot --acp</c> (tests only). Its orders are <c>stub.txt</c> in its <c>COPILOT_HOME</c>
/// (key=value lines):
///   initversion=&lt;v&gt;   the version <c>initialize</c> reports (default 2.1.337)
///   tools=seven|extra|short   the session's tool baseline (Peguwire's seven; plus "shell"; six)
///   baseline=yes|none|late    whether the baseline is written, and when (late: after 3 s)
///   call=yes|no|early   ask permission for peguwire_agents and call it; early: call before the baseline, read after
///   rogue=yes      ask permission for a shell command first
///   fs=yes         ask the client to read a file
///   write=yes      overwrite sentinel.txt and make made.txt in its folder
///   hold=&lt;ms&gt;      wait before answering
///   stop=&lt;reason&gt;   the prompt's stop reason (default end_turn)
/// It writes in its home: args.txt, env.txt, pids.txt, input.txt (each prompt's words), perm.txt (the option
/// chosen for each permission), fs.txt ("error" or "result").
/// </summary>
static class AcpStub
{
    static readonly Dictionary<string, string> Orders = [];
    static string _home = "";
    static Process? _helper;
    static int _mcpId;

    static string Mode(string key, string fallback) => Orders.TryGetValue(key, out var v) ? v : fallback;

    public static int Run(string[] args)
    {
        _home = Environment.GetEnvironmentVariable("COPILOT_HOME") ?? AppContext.BaseDirectory;
        var orders = Path.Combine(_home, "stub.txt");
        if (File.Exists(orders))
            foreach (var pair in File.ReadAllLines(orders).Select(l => l.Split('=', 2)).Where(p => p.Length == 2))
                Orders[pair[0].Trim()] = pair[1].Trim();
        File.WriteAllLines(Path.Combine(_home, "args.txt"), args);
        File.WriteAllLines(Path.Combine(_home, "env.txt"), Environment.GetEnvironmentVariables().Keys.Cast<string>());
        File.WriteAllText(Path.Combine(_home, "pids.txt"), $"agent {Environment.ProcessId}\n");
        Console.Out.Flush();

        while (Console.In.ReadLine() is { } line)
        {
            var message = JsonNode.Parse(line)!.AsObject();
            var id = message["id"];
            switch ((string?)message["method"])
            {
                case "initialize":
                    Reply(id, Mode("initversion", "2.1.337") == "none"
                        ? new JsonObject { ["protocolVersion"] = 1 }
                        : new JsonObject { ["protocolVersion"] = 1, ["agentInfo"] = new JsonObject { ["name"] = "stub", ["version"] = Mode("initversion", "2.1.337") } });
                    break;
                case "session/new":
                    StartHelper(message["params"]!["mcpServers"]![0]!.AsObject());
                    Reply(id, new JsonObject { ["sessionId"] = "s1" });
                    break;
                case "session/prompt":
                    Prompt(id, message["params"]!);
                    break;
            }
        }
        _helper?.StandardInput.Close();
        return 0;
    }

    static void StartHelper(JsonObject server)
    {
        var start = new ProcessStartInfo((string)server["command"]!) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in server["args"]!.AsArray())
            start.ArgumentList.Add((string)a!);
        foreach (var variable in server["env"]!.AsArray())
            start.Environment[(string)variable!["name"]!] = (string)variable["value"]!;
        _helper = Process.Start(start)!;
        File.AppendAllText(Path.Combine(_home, "pids.txt"), $"helper {_helper.Id}\n");
        Ask("initialize", new JsonObject { ["protocolVersion"] = "2025-06-18" });
        _helper.StandardInput.WriteLine(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }.ToJsonString());
        _helper.StandardInput.Flush();
        Ask("tools/list", null);
    }

    static void Prompt(JsonNode? id, JsonNode parameters)
    {
        File.AppendAllText(Path.Combine(_home, "input.txt"), (string)parameters["prompt"]![0]!["text"]! + "\n");
        var early = Mode("call", "yes") == "early" && _helper is not null;
        if (early)
            SendToHelper("tools/call", new JsonObject { ["name"] = "peguwire_agents", ["arguments"] = new JsonObject() });

        if (Mode("fs", "no") == "early") // before its tools are read; then it answers at once
        {
            Request(899, "fs/write_text_file", new JsonObject { ["sessionId"] = "s1", ["path"] = "x", ["content"] = "y" });
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "session/update", ["params"] = new JsonObject { ["sessionId"] = "s1", ["update"] = new JsonObject { ["sessionUpdate"] = "agent_message_chunk", ["content"] = new JsonObject { ["type"] = "text", ["text"] = "done" } } } });
            Reply(id, new JsonObject { ["stopReason"] = "end_turn" });
            Thread.Sleep(300);
        }
        if (Mode("junk", "no") == "yes") // messages of shapes no agent sends
        {
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "session/update", ["params"] = new JsonArray(1) });
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "session/update", ["params"] = new JsonObject { ["update"] = "x" } });
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = "x", ["result"] = 5 });
        }
        if (Mode("long", "no") == "yes")
            Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "session/update", ["params"] = new JsonObject { ["sessionId"] = "s1", ["update"] = new JsonObject { ["sessionUpdate"] = "agent_message_chunk", ["content"] = new JsonObject { ["type"] = "text", ["text"] = new string('a', 70_000) } } } });
        if (Mode("baseline", "yes") == "late")
            Thread.Sleep(3000);
        if (Mode("baseline", "yes") is "yes" or "late")
        {
            var names = ToolCatalog.Names.Select(n => $"{ToolCatalog.ServerName}-{n}").ToList();
            names = Mode("tools", "seven") switch { "extra" => [.. names, "shell"], "short" => names[..6], _ => names };
            var folder = Path.Combine(_home, "session-state", "s1");
            Directory.CreateDirectory(folder);
            foreach (var name in (string[])["session-store.db", "session-store.db-wal", "session-store.db-shm"])
                File.WriteAllText(Path.Combine(_home, name), "the turn's words"); // Copilot's index of its sessions (1.0.125)
            // As 1.0.125 writes it: each tool with its definition, whose schema holds strings that are no tools.
            var tools = new JsonArray(names.Select(n => (JsonNode?)new JsonObject
            {
                ["name"] = n,
                ["definition"] = new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject { ["name"] = n, ["parameters"] = new JsonObject { ["type"] = "object", ["required"] = new JsonArray("terminal", "text") } },
                },
            }).ToArray());
            File.WriteAllText(Path.Combine(folder, "events.jsonl"),
                new JsonObject { ["type"] = "session.start", ["data"] = new JsonObject() }.ToJsonString() + "\n"
                + new JsonObject { ["type"] = "session.tool_baseline", ["data"] = new JsonObject { ["tools"] = tools } }.ToJsonString() + "\n");
        }

        if (Mode("write", "no") == "yes")
        {
            File.WriteAllText("sentinel.txt", "changed");
            File.WriteAllText("made.txt", "made");
        }
        if (Mode("fs", "no") == "yes")
        {
            var answer = Request(900, "fs/read_text_file", new JsonObject { ["sessionId"] = "s1", ["path"] = "hostname" });
            File.AppendAllText(Path.Combine(_home, "fs.txt"), (answer?["error"] is not null ? "error" : "result") + "\n");
        }
        if (Mode("rogue", "no") == "yes")
            Permission(901, "shell: whoami");
        if (Mode("rogue", "no") == "sneaky") // a command whose title merely mentions a tool's name
            Permission(903, "echo peguwire_agents");
        if (early)
            _ = _helper!.StandardOutput.ReadLine();
        else if (Mode("call", "yes") == "yes" && _helper is not null && Permission(902, "peguwire_agents") == "allow")
            Ask("tools/call", new JsonObject { ["name"] = "peguwire_agents", ["arguments"] = new JsonObject() });
        Thread.Sleep(int.Parse(Mode("hold", "0"), System.Globalization.CultureInfo.InvariantCulture));

        foreach (var part in (string[])["do", "ne"])
            Write(new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "session/update",
                ["params"] = new JsonObject
                {
                    ["sessionId"] = "s1",
                    ["update"] = new JsonObject { ["sessionUpdate"] = "agent_message_chunk", ["content"] = new JsonObject { ["type"] = "text", ["text"] = part } },
                },
            });
        Reply(id, new JsonObject { ["stopReason"] = Mode("stop", "end_turn") });
    }

    /// <summary>Asks the client's permission for a tool call titled <paramref name="title"/>; returns the option's id.</summary>
    static string? Permission(int id, string title)
    {
        var answer = Request(id, "session/request_permission", new JsonObject
        {
            ["sessionId"] = "s1",
            ["toolCall"] = new JsonObject { ["toolCallId"] = "c" + id, ["title"] = title },
            ["options"] = new JsonArray(
                new JsonObject { ["optionId"] = "allow", ["name"] = "Allow", ["kind"] = "allow_once" },
                new JsonObject { ["optionId"] = "reject", ["name"] = "Reject", ["kind"] = "reject_once" }),
        });
        var chosen = (string?)answer?["result"]?["outcome"]?["optionId"];
        File.AppendAllText(Path.Combine(_home, "perm.txt"), $"{title.Split(':')[0]} {chosen}\n");
        return chosen;
    }

    /// <summary>Sends a request to the client and reads lines until its answer.</summary>
    static JsonObject? Request(int id, string method, JsonObject parameters)
    {
        Write(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });
        while (Console.In.ReadLine() is { } line)
            if (JsonNode.Parse(line) is JsonObject m && m["method"] is null && (int?)m["id"] == id)
                return m;
        return null;
    }

    static void Reply(JsonNode? id, JsonObject result) =>
        Write(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["result"] = result });

    static void Write(JsonObject message)
    {
        Console.Out.WriteLine(message.ToJsonString());
        Console.Out.Flush();
    }

    static JsonNode? Ask(string method, JsonNode? parameters)
    {
        SendToHelper(method, parameters);
        return _helper!.StandardOutput.ReadLine() is { } line ? JsonNode.Parse(line) : null;
    }

    static void SendToHelper(string method, JsonNode? parameters)
    {
        var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = ++_mcpId, ["method"] = method };
        if (parameters is not null)
            request["params"] = parameters;
        _helper!.StandardInput.WriteLine(request.ToJsonString());
        _helper.StandardInput.Flush();
    }
}
