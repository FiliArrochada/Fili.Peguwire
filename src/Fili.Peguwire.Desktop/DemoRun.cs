using Fili.Peguwire.Agents;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// <c>--demo</c>: the app against a demo core of made-up terminals instead of the person's own, in debug
/// builds only (a released app has no demo). Before the window opens, <see cref="Fill"/> makes sure core
/// session <see cref="Session"/> holds two workspaces, an agent in every state, a plain shell and an
/// ended job; live terminals already there are left alone, and the layout is written only when it is
/// missing or names terminals that were started again. The agents are the system's shell printing what
/// <see cref="Agent"/> builds, in the gitignored <c>artifacts/demo/agents</c>; each reports context and
/// compactions as the <c>peguwire</c> reporter would (<see cref="Reported"/>), and the done and idle ones
/// answer what is typed into them, so <i>Start fresh with handoff</i> runs through; the long Claude session
/// reports only some seconds into each run, so its offer appears in view (<see cref="OfferFreshLater"/>). Settings live in the repo's gitignored <c>artifacts/demo/settings.json</c>,
/// so a theme or language tried there never touches the person's own. The same run is the Valley's demo:
/// <see cref="FillEast"/> adds East Farm, a second core on this computer, and the window shows both, in
/// the Pasture's cutaway, with the companion. The desktop's <i>Demo</i> launch profile passes <c>--demo</c>;
/// <c>HC_SESSION=peguwire-demo hc server stop</c> and <c>HC_SESSION=peguwire-demo-east hc server stop</c>
/// clear the cores.
/// </summary>
static class DemoRun
{
    /// <summary>The demo core's session: never the person's own (their default is unnamed).</summary>
    public const string Session = "peguwire-demo";
    /// <summary>East Farm's core, the demo's second computer.</summary>
    public const string EastSession = "peguwire-demo-east";
    public const string ValleyWest = "peguwire-valley-west";
    public const string ValleyEast = "peguwire-valley-east";

    const string AppWorkspace = "w-demo-app";
    const string OpsWorkspace = "w-demo-ops";

    /// <summary>True when <c>--demo</c> was passed to a debug build.</summary>
    public static bool Asked(string[] args) => IsDebug && args.Contains("--demo");

    /// <summary>
    /// True when <c>--valley-alpha</c> was passed to a debug build: the Valley is not in release builds
    /// (owner, 2026-12-11), so a release ignores the switch.
    /// </summary>
    public static bool ValleyAlphaAsked(string[] args) => IsDebug && args.Contains("--valley-alpha");

#if DEBUG
    const bool IsDebug = true;
#else
    const bool IsDebug = false;
#endif

    /// <summary>
    /// <c>artifacts/demo/settings.json</c> in the repo this build came from (the first folder above the
    /// app that holds <c>Fili.Peguwire.sln</c>); beside the app when there is none (a copied build).
    /// </summary>
    public static string SettingsFile()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
                return Path.Combine(dir.FullName, "artifacts", "demo", "settings.json");
        }

        return Path.Combine(AppContext.BaseDirectory, "demo", "settings.json");
    }

    // ---- Filling the core --------------------------------------------------------------------

    /// <summary>
    /// A demo terminal; <paramref name="Ends"/> for the job meant to show an ending, <paramref name="Report"/>
    /// what its made-up agent's hooks report (label <see cref="AgentRecord.Label"/>, docs/design/22), if anything.
    /// </summary>
    sealed record Planned(string Name, string? Workspace, string[] Argv, bool Ends = false, string? Report = null);

    /// <summary>
    /// Where the made-up agents work: the repo's gitignored <c>artifacts/demo/agents</c>, beside the demo's
    /// settings, so a handoff one writes (<i>Start fresh with handoff</i>) lands there and nowhere else.
    /// </summary>
    /// <summary>
    /// One Claude account's windows, the same in both its terminals (the line shows one per agent). Its 5h
    /// is at 62% after 2h50m, so at that pace it fills about 1h45m from now, before its reset in 2h10m:
    /// the status bar shows the pace forecast ("claude 5h 62% · full ≈ …"), which codex, past 80%, cannot.
    /// </summary>
    static readonly (int Minutes, double Percent, TimeSpan ResetsIn)[] ClaudeLimits =
        [(300, 62, new TimeSpan(2, 10, 0)), (10_080, 41, new TimeSpan(1, 8, 0, 0))];

    static string AgentsFolder() => Path.Combine(Path.GetDirectoryName(SettingsFile())!, "agents");

    /// <summary>
    /// East Farm for <c>--demo</c>: a second disposable core on this computer (<see cref="EastSession"/>),
    /// reached through <c>hc connect</c>, with a sheep waiting on a question, one on a permission and one
    /// idle. The demo settings name it, and start in the Pasture with the sidebar collapsed.
    /// </summary>
    public static void FillEast(string hc, SettingsStore settings, string target)
    {
        settings.Update(s => s with
        {
            Connections = [Farm(hc, "East Farm", EastSession)],
            Motion = s.Motion ?? false,
            CheckForUpdates = false,
            PastureAtStart = true,
            SidebarHidden = true,
        });
        FillFarm(hc, ValleyFolder(settings), EastSession,
            Sheep(target, "Greenhouse", "codex", "blocked", "question", Pasture.ValleyStudySample.Question),
            Sheep("ash", "Workshop", "gemini", "blocked", "permission", Pasture.ValleyStudySample.Permission),
            Sheep("alder", "Field", "claude", "idle", "", ""));
    }

    /// <summary>
    /// <c>--demo --valley-research</c>: the Valley study's four farms of <paramref name="studySize"/> sessions
    /// in all, each its own disposable core; the study settings start in the Pasture.
    /// </summary>
    public static void FillStudy(string hc, SettingsStore settings, string target, string west, string east, int studySize)
    {
        var north = west + "-north";
        var south = west + "-south";
        settings.Update(s => s with
        {
            Connections = [Farm(hc, "East Farm", east), Farm(hc, "North Farm", north), Farm(hc, "South Farm", south)],
            Motion = s.Motion ?? false,
            CheckForUpdates = false,
            PastureAtStart = true,
        });
        var folder = ValleyFolder(settings);
        const string garden = "Garden", orchard = "Orchard", api = "API";
        void StudyFarm(string session, params Planned[] opening)
        {
            var fillers = Enumerable.Range(opening.Length, studySize / 4 - opening.Length)
                .Select(i => Sheep($"watch-{i + 1:00}", i % 3 == 0 ? garden : i % 3 == 1 ? orchard : api,
                    i % 2 == 0 ? "codex" : "claude", i % 2 == 0 ? "idle" : "working", "", ""));
            FillFarm(hc, folder, session, [.. opening, .. fillers]);
        }
        StudyFarm(west, Sheep("clover", garden, "claude", "blocked", "question", "Should the list cache be shared between API versions?"),
            Sheep("fern", orchard, "gemini", "working", "40", "Reviewing migration tests"),
            Sheep("spruce", api, "codex", "blocked", "question", "May I remove the unused compatibility fixture?"));
        StudyFarm(east, Sheep(target, garden, "codex", "blocked", "question", Pasture.ValleyStudySample.Question),
            Sheep("ash", garden, "gemini", "blocked", "permission", Pasture.ValleyStudySample.Permission));
        StudyFarm(north, Sheep("ash", garden, "codex", "blocked", "question", "What is the expected pagination limit for older clients?"));
        StudyFarm(south, Sheep("hazel", api, "claude", "blocked", "permission", Pasture.ValleyStudySample.Permission));
    }

    /// <summary>A farm another core on this computer stands for, reached through <c>hc connect --session</c>.</summary>
    static ConnectionProfile Farm(string hc, string name, string session) =>
        new(name, $"\"{hc.Replace("\\", "\\\\").Replace("\"", "\\\"")}\" connect --session {session}");

    static string ValleyFolder(SettingsStore settings)
    {
        var folder = Path.Combine(settings.Folder!, "valley-agents");
        Directory.CreateDirectory(folder);
        return folder;
    }

    static Planned Sheep(string name, string? workspace, string agent, string state, string detail, string message) =>
        new(name, workspace, Agent(state, detail, message, agent), Report: Reported(agent, "demo", 6_000, 32_000, 0));

    /// <summary>Starts what <paramref name="plan"/> names and is not live in core <paramref name="session"/>, and writes one workspace per group.</summary>
    static void FillFarm(string hc, string folder, string session, params Planned[] plan)
    {
        Hc(hc, ["server", "start", "--json"], session, requireSuccess: true);
        var before = Terminals(hc, session);
        foreach (var t in plan.Where(t => !before.GetValueOrDefault(t.Name).Live))
        {
            List<string> args = ["run", "--bg", "--json", "--rm", "--name", t.Name, "--no-parent", "--cwd", folder,
                "--label", AgentRecord.Label + "=" + t.Report];
            Hc(hc, [.. args, "--", .. t.Argv], session, requireSuccess: true);
        }
        var version = (ulong?)Call(hc, "doc.get", new JsonObject { ["name"] = "peguwire" }, session)?["version"] ?? 0;
        var terminals = Terminals(hc, session);
        var first = terminals.GetValueOrDefault(plan[0].Name);
        if (!first.Live)
            throw new InvalidOperationException($"Could not start the disposable {session} fixture.");
        string WorkspaceKey(string name) => "w-valley-" + name.ToLowerInvariant();
        foreach (var t in plan.Where(t => t.Workspace is not null))
            Hc(hc, ["label", terminals[t.Name].Address, "peguwire.workspace=" + WorkspaceKey(t.Workspace!)], session, requireSuccess: true);
        var document = new JsonObject
        {
            ["v"] = 1,
            ["workspaces"] = new JsonArray([.. plan.Where(t => t.Workspace is not null).GroupBy(t => t.Workspace!).Select(group => new JsonObject
            {
                ["id"] = WorkspaceKey(group.Key), ["name"] = group.Key,
                ["tabs"] = new JsonArray(new JsonObject
                {
                    ["id"] = "t-" + WorkspaceKey(group.Key), ["preset"] = "single",
                    ["panes"] = new JsonArray(terminals[group.First().Name].Address),
                }),
            })]),
        };
        Call(hc, "doc.set", new JsonObject { ["name"] = "peguwire", ["value"] = document, ["version"] = version }, session);
    }

    /// <summary>
    /// A report as the <c>peguwire</c> reporter writes it (record v1: numbers and ids only), as the label's
    /// base64: the row's context bar, the pane header and <i>Agent details</i> show it, and it is what offers
    /// <i>Start fresh with handoff</i>.
    /// </summary>
    static string Reported(string agent, string model, long used, long size, int compactions, params (int Minutes, double Percent, TimeSpan ResetsIn)[] limits) =>
        Reported(agent, model, used, size, compactions, null, limits);

    static string Reported(string agent, string model, long used, long size, int compactions, PromptCache? cache, params (int Minutes, double Percent, TimeSpan ResetsIn)[] limits)
    {
        var now = DateTimeOffset.UtcNow;
        return new AgentRecord
        {
            Seq = 1,
            At = now.ToUnixTimeMilliseconds(),
            Agent = agent,
            Session = "demo-" + agent,
            Model = model,
            // A warm cache, as between turns: most of each request is read from it (the cue weighs that, 22d step 3).
            Ctx = new ContextUse(used, size, Math.Round(100.0 * used / size, 1)) { CacheRead = used * 9 / 10 },
            Turns = (int)(used / 4000),
            Compactions = compactions,
            Cache = cache,
            // Only Claude says what a turn cost; it grows with what each turn re-reads (171k: about US$0.09).
            TurnCost = agent == "claude" ? Math.Round(used * 5.3e-7, 4) : null,
            // Usage windows as the reporter writes them: the limits line's bars and Agent details show these.
            Limits = limits.Length > 0
                ? [.. limits.Select(l => new UsageLimit(l.Minutes % 1440 == 0 ? $"{l.Minutes / 1440}d" : $"{l.Minutes / 60}h",
                    l.Minutes, l.Percent, (now + l.ResetsIn).ToUnixTimeMilliseconds()))]
                : null,
        }.ToLabel();
    }

    /// <summary>
    /// Fills the demo core through <paramref name="hc"/>: what is missing is started, nothing is ended.
    /// Fails quietly (the window then says what it says about a missing or stopped core).
    /// </summary>
    public static void Fill(string hc)
    {
        try
        {
            Planned[] planned =
            [
                // Usage windows in every colour: claude's 7d green and 5h yellow, filling before its reset, codex's 5h in the warning band (80%+) and 7d red (95%+).
                new("claude-review", AppWorkspace, Agent("working", "40", "Reviewing the pricing page", "claude"), Report: Reported("claude", "opus", 84_000, 200_000, 0, ClaudeLimits)),
                new("codex-tests", AppWorkspace, Agent("blocked", "permission", "Wants to run npm test", "codex"),
                    Report: Reported("codex", "gpt-5", 61_000, 272_000, 0, (300, 86, TimeSpan.FromMinutes(40)), (10_080, 97, new TimeSpan(2, 3, 0, 0)))),
                // Between turns, so their menus offer Start fresh with handoff (and they answer it).
                new("build-watch", OpsWorkspace, Agent("done", "", "Build fixed", "claude"), Report: Reported("claude", "sonnet", 171_000, 200_000, 2, ClaudeLimits)),
                new("docs-agent", OpsWorkspace, Agent("idle", "", "", "gemini"), Report: Reported("gemini", "gemini-2.5-pro", 120_000, 1_000_000, 0)),
                new("old-build", OpsWorkspace, FailedJob(), Ends: true),
                new("shell", null, []),
            ];

            // Live ones count; a finished one only for the job meant to have ended (a stopped core keeps
            // its terminals as finished, and those are started again).
            var have = Terminals(hc);
            var started = false;
            var folder = AgentsFolder();
            Directory.CreateDirectory(folder);
            foreach (var t in planned.Where(t => have.GetValueOrDefault(t.Name) is not ({ } _, var live) || (!live && !t.Ends)))
            {
                started = true;
                List<string> args = ["run", "--bg", "--json", "--name", t.Name, "--no-parent", "--cwd", folder];
                if (t.Report is { } report)
                    args.AddRange(["--label", AgentRecord.Label + "=" + report]);
                // Gone when they end (a stopped core included), so a later run starts them fresh rather
                // than listing the old ones as ended; the job meant to show an ending stays.
                if (!t.Ends)
                    args.Add("--rm");
                if (t.Workspace is { } w)
                    args.AddRange(["--label", "peguwire.workspace=" + w]);
                if (t.Argv.Length > 0)
                    args.AddRange(["--", .. t.Argv]);
                Hc(hc, args);
            }

            WriteLayout(hc, replace: started);
            WriteHistory(hc);

            // The done agent shows done only while unread, and looking at it once marked it read for good
            // (the core keeps it between runs): each run marks it unread again, so the demo always has one.
            if (Terminals(hc).GetValueOrDefault("build-watch") is ({ } address, true))
            {
                Hc(hc, ["label", address, Fili.Peguwire.Terminals.TerminalDisplayRules.SeenLabel + "="]);
                OfferFreshLater(hc, address);
            }
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or JsonException or System.ComponentModel.Win32Exception)
        {
            Debug.WriteLine($"The demo core could not be filled: {e.Message}");
        }
    }

    /// <summary>How long after filling the long Claude session reports, so its fresh-start offer appears in view.</summary>
    static readonly TimeSpan OfferAfter = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The long Claude session (<paramref name="address"/>, <c>build-watch</c>) reports nothing at first, then,
    /// <see cref="OfferAfter"/> on, 171k of 200k after two compactions with its prompt cache gone cold: the
    /// fresh-start offer appears while the window is open (the homelab workspace shows it), so its line is
    /// seen running round it, and its tooltip and confirmation say the cache is cold. Every demo run.
    /// </summary>
    static void OfferFreshLater(string hc, string address)
    {
        Hc(hc, ["label", address, AgentRecord.Label + "="]);
        _ = Task.Run(async () =>
        {
            await Task.Delay(OfferAfter).ConfigureAwait(false);
            try
            {
                var now = DateTimeOffset.UtcNow;
                var cache = new PromptCache
                {
                    Warm = false,
                    Ttl = 5,
                    ExpiresAt = (now - TimeSpan.FromMinutes(12)).ToUnixTimeMilliseconds(),
                    Requests = 43,
                    Misses = 4,
                    HitRatio = 0.86,
                    Writes = 610_000,
                    Recache = 171_000,
                };
                Hc(hc, ["label", address, AgentRecord.Label + "=" + Reported("claude", "sonnet", 171_000, 200_000, 2, cache, ClaudeLimits)]);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Debug.WriteLine($"The demo's fresh-start offer could not be reported: {e.Message}");
            }
        });
    }

    /// <summary>Every terminal of the demo core by name, finished ones too; a live one wins over a finished one of that name.</summary>
    static Dictionary<string, (string Address, bool Live)> Terminals(string hc, string session = Session)
    {
        var found = new Dictionary<string, (string Address, bool Live)>();
        foreach (var t in JsonNode.Parse(Hc(hc, ["ls", "--all", "--json"], session))?["terminals"]?.AsArray() ?? [])
        {
            if (t?["name"] is null)
                continue;
            var (name, live) = ((string)t["name"]!, (string?)t["state"] == "live");
            if (live || !found.ContainsKey(name))
                found[name] = ((string)t["address"]!, live);
        }

        return found;
    }

    /// <summary>
    /// Two workspaces, written when the demo core has no layout yet, or when <paramref name="replace"/>
    /// (terminals were started again, so the stored layout names finished ones). Otherwise the layout
    /// stays as the person arranged it.
    /// </summary>
    static void WriteLayout(string hc, bool replace)
    {
        var version = (ulong?)Call(hc, "doc.get", new JsonObject { ["name"] = "peguwire" })?["version"] ?? 0;
        if (version != 0 && !replace)
            return;

        var at = Terminals(hc);
        JsonNode Layout(string id, string name, string preset, params string[] names) => new JsonObject
        {
            ["id"] = id,
            ["name"] = name,
            ["tabs"] = new JsonArray(new JsonObject
            {
                ["id"] = "t-" + id[2..],
                ["preset"] = preset,
                ["panes"] = new JsonArray([.. names.Select(n => (JsonNode?)(at.TryGetValue(n, out var t) ? t.Address : null))]),
            }),
        };
        var document = new JsonObject
        {
            ["v"] = 1,
            ["workspaces"] = new JsonArray(
                Layout(AppWorkspace, "pricing-page", "columns", "claude-review", "codex-tests"),
                Layout(OpsWorkspace, "homelab", "single", "build-watch")),
        };
        Call(hc, "doc.set", new JsonObject { ["name"] = "peguwire", ["value"] = document, ["version"] = version });
    }

    /// <summary>
    /// Past Claude sessions in core document <c>peguwire.history</c>, as the reporter writes them, when the
    /// demo core has none: their first requests' context (20.6k, the median) is what a fresh session here
    /// measures, so the long Claude session offers "↻ ≈ 20.6k" (design 22 D21, 22d step 3). Their first
    /// turns' context, about two and a half times as much, is kept too, as the reporter keeps it.
    /// </summary>
    static void WriteHistory(string hc)
    {
        const string name = HistoryDocument.Name;
        if ((ulong?)Call(hc, "doc.get", new JsonObject { ["name"] = name })?["version"] is not (null or 0))
            return;
        var day = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeMilliseconds();
        long[] firsts = [48_200, 52_400, 51_500, 55_100, 50_300];
        long[] bases = [19_800, 21_400, 20_600, 22_900, 20_100];
        var history = new HistoryDocument
        {
            Entries = [.. firsts.Select((first, i) => new HistoryEntry
            {
                Origin = "startup",
                BaseCtx = bases[i],
                Agent = "claude",
                Session = $"demo-past-{i + 1}",
                Model = "opus",
                Start = day + i * 3_600_000L,
                End = day + i * 3_600_000L + 2_400_000L,
                Turns = 20 + i * 7,
                FirstCtx = first,
                LastCtx = 120_000 + i * 9_000,
            })],
        };
        Call(hc, "doc.set", new JsonObject { ["name"] = name, ["value"] = JsonSerializer.SerializeToNode(history, AgentJson.Default.HistoryDocument), ["version"] = 0 });
    }

    /// <summary>
    /// One call over <c>hc connect</c>, the handshake first; its result. Each reply is read before the
    /// next line goes, and input closes only at the end: hc ends the connection when its input does.
    /// </summary>
    static JsonNode? Call(string hc, string method, JsonObject parameters, string session = Session)
    {
        using var process = Process.Start(Start(hc, ["connect"], session, input: true)) ?? throw new InvalidOperationException("hc did not start");
        try
        {
            JsonNode? Ask(int id, string request)
            {
                process.StandardInput.WriteLine(request);
                process.StandardInput.Flush();
                while (process.StandardOutput.ReadLine() is { } line)
                {
                    if (JsonNode.Parse(line) is { } reply && (int?)reply["id"] == id)
                        return reply["error"] is { } error ? throw new InvalidOperationException($"{method}: {error["message"]}") : reply["result"];
                }

                throw new InvalidOperationException($"{method}: no answer");
            }

            Ask(0, """{"jsonrpc":"2.0","id":0,"method":"hello","params":{"generation":1}}""");
            return Ask(1, new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = method, ["params"] = parameters }.ToJsonString());
        }
        finally
        {
            process.StandardInput.Close();
            if (!process.WaitForExit(5_000))
                process.Kill();
        }
    }

    /// <summary>hc against the demo session only.</summary>
    static ProcessStartInfo Start(string hc, IEnumerable<string> args, string session, bool input = false)
    {
        var start = new ProcessStartInfo(hc)
        {
            WorkingDirectory = Common.ChildFolder.Path,
            RedirectStandardOutput = true,
            RedirectStandardInput = input,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args)
            start.ArgumentList.Add(a);
        start.Environment["HC_SESSION"] = session;
        return start;
    }

    /// <summary>Runs hc against the demo session only; its output.</summary>
    static string Hc(string hc, IEnumerable<string> args, string session = Session, bool requireSuccess = false)
    {
        using var process = Process.Start(Start(hc, args, session)) ?? throw new InvalidOperationException("hc did not start");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15_000))
        {
            process.Kill();
            throw new InvalidOperationException("hc did not answer");
        }

        if (requireSuccess && process.ExitCode != 0)
            throw new InvalidOperationException($"hc {args.First()} on {session}: {(error.Result + output.Result).Trim()}");
        return output.Result;
    }

    // ---- A made-up agent ---------------------------------------------------------------------

    /// <summary>
    /// A made-up agent: prints a few lines of plausible work, reports its state the way a real agent does
    /// (OSC 7501; the app shows only what is reported, ADR-0007) under the name <paramref name="app"/>,
    /// then stays alive so the terminal does. <paramref name="detail"/> is the progress (working) or the
    /// kind (blocked); a done agent reports working first, so its turn ends unread. It is the system's own
    /// shell (PowerShell on Windows, sh elsewhere) printing text built here, passed as base64 so nothing
    /// needs quoting: running the app's own files would lock the build output for as long as the agents
    /// live, and on Windows the app, a window program, gets no console to print to.
    /// </summary>
    static string[] Agent(string state, string detail, string message, string app)
    {
        string Report(string s, string extra, string msg) =>
            $"\e]7501;state={s}{extra}:app={app}{(msg.Length > 0 ? ":msg=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(msg)) : "")}\a";

        var work = "\e[1m> Make the pricing page easier to scan.\e[0m\r\n\r\n"
            + "\e[36mRead  src/pages/pricing.astro\e[0m\r\n\e[36mEdit  src/components/PlanCard.astro\e[0m\r\n"
            + "\e[32m  + Clear plan names and shorter descriptions\e[0m\r\n";
        (string Text, int PauseMs)[] steps = state switch
        {
            "working" => [(work + Report("working", detail.Length > 0 ? ":progress=" + detail : "", message), 0)],
            "blocked" => [(work + (detail == "question" ? $"\r\n\e[33m{message}\e[0m\r\n"
                    : message == Pasture.ValleyStudySample.Permission
                        ? $"\r\n\e[33mDevelopment sample; no command will be executed.\r\nAllow running \"{Pasture.ValleyStudySample.Command}\"? (y/n)\e[0m\r\n"
                        : "\r\n\e[33mAllow running \"npm test\"? (y/n)\e[0m\r\n")
                + Report("blocked", detail.Length > 0 ? ":kind=" + detail : "", message), 0)],
            "done" => [(work + Report("working", "", ""), 800), ("\e[32m  Done: 3 files changed, tests pass.\e[0m\r\n" + Report("done", "", message), 0)],
            _ => [(work + Report("idle", "", message), 0)],
        };
        // Between turns it answers what is typed, as an agent would: each line is a turn (working, then
        // done), and one naming a handoff file not there yet gets it written (a line naming one that is,
        // the fresh agent's request to read it, is only noted), so Start fresh with handoff runs through.
        var listen = state is "done" or "idle" || state == "blocked" && (detail == "question" || message == Pasture.ValleyStudySample.Permission)
            ? new Listening(Report("working", "", ""), Report("done", "", ""),
                message == Pasture.ValleyStudySample.Permission ? "\e[32m  Demo response recorded. No command was executed.\e[0m\r\n"
                    : "\e[32m  Noted, carrying on.\e[0m\r\n",
                "# Handoff (demo)\n\nWritten by one of Peguwire's made-up demo agents. A real agent writes what a fresh session\nneeds: the task, what is done, the decisions and why, what is open, and the next steps.\n")
            : null;
        return Shell(steps, exitCode: null, listen);
    }

    /// <summary>
    /// What a made-up agent does with each line typed into it: reports <paramref name="Working"/>, writes the
    /// handoff file the line names (<c>.peguwire/handoff-….md</c>) with <paramref name="Handoff"/> or prints
    /// <paramref name="Reply"/>, then reports <paramref name="Done"/>.
    /// </summary>
    sealed record Listening(string Working, string Done, string Reply, string Handoff);

    /// <summary>A job that prints its failure and exits with 2: the ended terminal of the demo.</summary>
    static string[] FailedJob() => Shell([("npm run build\r\n\e[31mBuild FAILED: 2 errors.\e[0m\r\n", 0)], exitCode: 2);

    /// <summary>
    /// The system's shell printing each step's text, pausing after it; then exiting, or staying alive
    /// (answering typed lines as <paramref name="listen"/> says, when given).
    /// </summary>
    static string[] Shell((string Text, int PauseMs)[] steps, int? exitCode, Listening? listen = null)
    {
        static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        const string HandoffPattern = @"\.peguwire/handoff-[0-9-]+\.md";
        if (OperatingSystem.IsWindows())
        {
            static string Say(string text) => $"[Console]::Out.Write([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{B64(text)}'))); [Console]::Out.Flush()";
            var stay = listen is { } l
                ? "; while ($true) { $line = [Console]::In.ReadLine(); if ($null -eq $line) { Start-Sleep -Seconds 3600; continue }; "
                  + Say(l.Working) + "; Start-Sleep -Milliseconds 1500; "
                  + $"if (($line -match '{HandoffPattern}') -and -not (Test-Path $Matches[0])) {{ $f = $Matches[0]; New-Item -ItemType Directory -Force -Path .peguwire | Out-Null; "
                  + $"[IO.File]::WriteAllText((Join-Path (Get-Location) $f), [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{B64(l.Handoff)}'))); "
                  + "[Console]::Out.Write([char]27 + '[32m  Wrote ' + $f + [char]27 + \"[0m`r`n\") } else { " + Say(l.Reply) + " }; "
                  + Say(l.Done) + " }"
                : "; while ($true) { Start-Sleep -Seconds 3600 }";
            var script = string.Join("; ", steps.Select(s => Say(s.Text) + (s.PauseMs > 0 ? $"; Start-Sleep -Milliseconds {s.PauseMs}" : "")))
                + (exitCode is { } code ? $"; exit {code}" : stay);
            return ["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", script];
        }

        static string Print(string text) => $"printf %s {B64(text)} | base64 -d";
        var wait = listen is { } m
            ? "; while :; do if IFS= read -r line; then " + Print(m.Working) + "; sleep 1.5; "
              + $"f=$(printf %s \"$line\" | grep -oE '{HandoffPattern}'); "
              + $"if [ -n \"$f\" ] && [ ! -e \"$f\" ]; then mkdir -p .peguwire; {Print(m.Handoff)} > \"$f\"; printf '\\033[32m  Wrote %s\\033[0m\\r\\n' \"$f\"; else {Print(m.Reply)}; fi; "
              + Print(m.Done) + "; else sleep 3600; fi; done"
            : "; while :; do sleep 3600; done";
        var sh = string.Join("; ", steps.Select(s => Print(s.Text) + (s.PauseMs > 0 ? $"; sleep {s.PauseMs / 1000.0:0.0#}" : "")))
            + (exitCode is { } c ? $"; exit {c}" : wait);
        return ["sh", "-c", sh];
    }
}
