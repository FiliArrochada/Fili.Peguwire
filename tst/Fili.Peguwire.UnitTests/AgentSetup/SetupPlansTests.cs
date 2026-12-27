using System.Text.Json;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Reporting set up in an agent's own settings by inserting text, and taken out byte for byte (docs/design/22 §L step 3).</summary>
// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the command (its reporter reads the events), which the core tests do not reference.
public class SetupPlansTests
{
    const string Reporter = @"C:\Users\Zoë\AppData\Local\Peguwire\bin\peguwire.exe";
    const string Program = "\"C:/Users/Zoë/AppData/Local/Peguwire/bin/peguwire.exe\"";

    static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Settings files as people have them: each must take the change and give it back exactly.</summary>
    public static TheoryData<string, string?> ClaudeFiles => new()
    {
        { "missing", null },
        { "blank", "  \n" },
        { "empty object", "{}" },
        { "empty object on two lines", "{\n}\n" },
        { "BOM and CRLF", "\uFEFF{\r\n  \"model\": \"opus\",\r\n  \"theme\": \"dark\"\r\n}\r\n" },
        { "no final newline", "{\n    \"model\": \"opus\"\n}" },
        { "tabs and Unicode", "{\n\t\"name\": \"Zoë ✓\",\n\t\"permissions\": {\"allow\": [\"Bash(ls:*)\"]}\n}\n" },
        { "minified with hooks", "{\"model\":\"opus\",\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"say done\"}]}]}}" },
        { "hooks with empty arrays", "{\n  \"hooks\": {\n    \"PreCompact\": [],\n    \"Notification\": [\n      {\"matcher\": \"\", \"hooks\": [{\"type\": \"command\", \"command\": \"notify\"}]}\n    ]\n  }\n}\n" },
        { "empty hooks object", "{\n  \"hooks\": {}\n}\n" },
        { "comments and trailing commas", "{\n  // mine\n  \"model\": \"opus\", /* keep */\n  \"env\": {\"A\": \"1\",},\n}\n" },
        { "own status line", "{\n  \"statusLine\": {\n    \"type\": \"command\",\n    \"command\": \"bash ~/.claude/statusline.sh\"\n  }\n}\n" },
        { "status line with quotes", "{\"statusLine\": {\"type\": \"command\", \"command\": \"powershell -NoProfile -File \\\"H:\\\\x\\\\line.ps1\\\"\"}}" },
    };

    // ---- Codex ----------------------------------------------------------------------------------

    // ---- Files Peguwire writes whole ------------------------------------------------------------

    [Fact]
    public void The_opencode_plugin_passes_exactly_the_events_the_reporter_reads()
    {
        Assert.Equal(Fili.Peguwire.Command.Reporting.OpenCodeAdapter.Events, SetupPlans.OpenCodeEvents);
        var plugin = SetupPlans.OpenCodePlugin(Reporter);
        Assert.Contains("const reporter = \"C:/Users/Zoë/AppData/Local/Peguwire/bin/peguwire.exe\"", plugin);
        Assert.Contains("[\"report\", \"opencode\", type]", plugin);
        Assert.Contains("if (events.has(event.type)) report(event.type, event)", plugin);
    }

    [Fact]
    public void Qwen_gets_a_hook_for_each_event_the_reporter_reads()
    {
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events, SetupPlans.HookAgentEvents);
        var after = SetupPlans.Plan(SetupAgent.Qwen, "{\n  \"model\": {\"name\": \"x\"}\n}\n", Reporter).Change!.After;
        foreach (var ev in SetupPlans.HookAgentEvents)
            Assert.Contains($"report qwen {ev}", after);
        Assert.Contains("\"model\": {\"name\": \"x\"}", after);
    }

    [Fact]
    public void Each_dialects_events_are_the_ones_the_reporter_reads()
    {
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Vibe), SetupPlans.VibeEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Cursor), SetupPlans.CursorEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Kiro), SetupPlans.KiroEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Junie), SetupPlans.JunieEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Hermes), SetupPlans.HermesEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Cline), SetupPlans.ClineEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Reasonix), SetupPlans.ReasonixEvents);
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.EventsOf(Fili.Peguwire.Command.Reporting.HookDialect.Antigravity), SetupPlans.AntigravityEvents);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{\r\n  \"lint\": {\r\n    \"PostToolUse\": [{\"matcher\": \"*\", \"hooks\": [{\"command\": \"./lint.sh\"}]}]\r\n  }\r\n}\r\n")]
    public void Antigravity_gets_a_named_hook_of_its_own_beside_the_persons(string? own)
    {
        var change = SetupPlans.Plan(SetupAgent.Antigravity, own, Reporter).Change!;
        Assert.False(change.OwnFile);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        var ours = doc.RootElement.GetProperty(SetupPlans.AntigravityHookName);
        Assert.Equal(SetupPlans.AntigravityEvents, ours.EnumerateObject().Select(p => p.Name));
        foreach (var ev in ours.EnumerateObject())
        {
            var handler = Assert.Single(ev.Value.EnumerateArray());
            Assert.EndsWith($" report antigravity {ev.Name}", handler.GetProperty("command").GetString());
            Assert.Equal(SetupPlans.AntigravityTimeoutSeconds, handler.GetProperty("timeout").GetInt32());
        }
        Assert.True(TimeSpan.FromSeconds(SetupPlans.AntigravityTimeoutSeconds) > Fili.Peguwire.Command.Program.HookDeadline);
        if (own is not null)
            Assert.Equal("./lint.sh", doc.RootElement.GetProperty("lint").GetProperty("PostToolUse")[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        Assert.Equal(own ?? "", SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Antigravity, change.After, Reporter).Problem);
    }

    [Fact]
    public void Reasonix_gets_a_command_per_event_that_it_waits_for_longer_than_the_reporter_runs()
    {
        // The person's own hook and setting stay; Peguwire's go in beside them, each with its timeout.
        const string own = "{\n  \"hooks\": {\n    \"Stop\": [{\"command\": \"notify-send done\"}]\n  },\n  \"theme\": \"dark\"\n}\n";
        var change = SetupPlans.Plan(SetupAgent.Reasonix, own, Reporter).Change!;
        Assert.False(change.OwnFile);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        var hooks = doc.RootElement.GetProperty("hooks");
        Assert.Equal("dark", doc.RootElement.GetProperty("theme").GetString());
        Assert.Contains(hooks.GetProperty("Stop").EnumerateArray(), e => e.GetProperty("command").GetString() == "notify-send done");
        foreach (var ev in SetupPlans.ReasonixEvents)
        {
            var ours = hooks.GetProperty(ev).EnumerateArray().Single(e => e.GetProperty("command").GetString()!.EndsWith($" report reasonix {ev}", StringComparison.Ordinal));
            Assert.Equal(SetupPlans.ReasonixTimeoutMs, ours.GetProperty("timeout").GetInt32());
        }
        Assert.True(TimeSpan.FromMilliseconds(SetupPlans.ReasonixTimeoutMs) > Fili.Peguwire.Command.Program.HookDeadline);
        Assert.Equal(own, SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Reasonix, change.After, Reporter).Problem);
    }

    [Fact]
    public void Goose_gets_hooks_of_its_own_in_a_plugin_whose_manifest_says_it_is_peguwires()
    {
        var change = SetupPlans.Plan(SetupAgent.Goose, null, Reporter).Change!;
        Assert.True(change.OwnFile);
        Assert.Contains(SetupPlans.OwnMark, change.After[..200]);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        var hooks = doc.RootElement.GetProperty("hooks");
        Assert.Equal(SetupPlans.GooseEvents, hooks.EnumerateObject().Select(p => p.Name));
        foreach (var ev in hooks.EnumerateObject())
        {
            Assert.Contains(ev.Name, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events);
            Assert.EndsWith($"report goose {ev.Name}", ev.Value[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        }
        Assert.Contains(SetupPlans.GooseEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["goose"].TurnEnds.Contains(e));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Goose, change.After, Reporter).Problem);

        var manifest = SetupPlans.Companion(SetupAgent.Goose, Reporter)!;
        using var m = System.Text.Json.JsonDocument.Parse(manifest);
        Assert.Equal("peguwire", m.RootElement.GetProperty("name").GetString());
        Assert.True(SetupPlans.IsOurs(manifest));
        Assert.Null(SetupPlans.Companion(SetupAgent.Grok, Reporter));
    }

    [Fact]
    public void Cline_gets_a_program_of_peguwires_own_for_each_end_of_a_turn()
    {
        const string reporter = "/home/o'neil/.local/share/peguwire/bin/peguwire";
        var change = SetupPlans.Plan(SetupAgent.Cline, null, reporter).Change!;
        Assert.True(change.OwnFile);
        Assert.StartsWith("#!/bin/sh\n", change.After);
        Assert.True(SetupPlans.IsOurs(change.After));
        // sh reads the reporter as one word, quote and all.
        Assert.EndsWith("\nexec '/home/o'\\''neil/.local/share/peguwire/bin/peguwire' report cline TaskComplete\n", change.After);
        var start = SetupPlans.Companion(SetupAgent.Cline, reporter)!;
        Assert.True(SetupPlans.IsOurs(start));
        Assert.EndsWith(" report cline TaskStart\n", start);
        // The two it writes are the reporter's start and end of a turn.
        var cline = Fili.Peguwire.Command.Reporting.Reporter.Adapters["cline"];
        Assert.Contains("TaskComplete", cline.TurnEnds);
        Assert.True(SetupPlans.Executable(SetupAgent.Cline));
        Assert.False(SetupPlans.Executable(SetupAgent.Goose));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Cline, change.After, reporter).Problem);
        // A hook program of the person's own is never written over.
        Assert.Equal(SetupProblem.NotOurs, SetupPlans.Plan(SetupAgent.Cline, "#!/bin/sh\nnotify-send done\n", reporter).Problem);
    }

    [Fact]
    public void Hermes_gets_a_hooks_map_appended_to_its_config_and_taken_away_again()
    {
        const string before = "model:\n  default: \"x\"\nterminal:\n  hooks_dir: none\n";
        var change = SetupPlans.Plan(SetupAgent.Hermes, before, "/home/o'neil/.local/share/peguwire/bin/peguwire").Change!;
        Assert.False(change.OwnFile);
        Assert.StartsWith(before, change.After);
        foreach (var ev in SetupPlans.HermesEvents)
            Assert.Contains($"\n  {ev}:\n    - command: '\"/home/o''neil/.local/share/peguwire/bin/peguwire\" report hermes {ev}'\n", change.After);
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Hermes, change.After, "/home/o'neil/.local/share/peguwire/bin/peguwire").Problem);
        // A hooks map of the person's own: a second one would be a duplicate key.
        Assert.Equal(SetupProblem.HooksInAnotherShape, SetupPlans.Plan(SetupAgent.Hermes, before + "hooks:\n  on_session_start: []\n", Reporter).Problem);
        Assert.Contains(SetupPlans.HermesEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["hermes"].TurnEnds.Contains(e));
    }

    [Fact]
    public void OpenHands_gets_only_events_its_hooks_file_allows()
    {
        var change = SetupPlans.Plan(SetupAgent.OpenHands, null, Reporter).Change!;
        Assert.False(change.OwnFile);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        // It forbids any other top-level member and any event name of its own list's.
        Assert.Equal(["hooks"], doc.RootElement.EnumerateObject().Select(p => p.Name));
        var hooks = doc.RootElement.GetProperty("hooks");
        Assert.Equal(SetupPlans.OpenHandsEvents, hooks.EnumerateObject().Select(p => p.Name));
        Assert.All(SetupPlans.OpenHandsEvents, e => Assert.Contains(e, new[] { "PreToolUse", "PostToolUse", "UserPromptSubmit", "SessionStart", "SessionEnd", "Stop" }));
        foreach (var ev in hooks.EnumerateObject())
        {
            Assert.Contains(ev.Name, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events);
            Assert.EndsWith($"report openhands {ev.Name}", ev.Value[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        }
        Assert.Contains(SetupPlans.OpenHandsEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["openhands"].TurnEnds.Contains(e));
        Assert.Equal("", SetupPlans.Undo(change.After, change.Undo));
    }

    [Fact]
    public void Pi_gets_an_extension_of_its_own_passing_events_the_reporter_reads()
    {
        var change = SetupPlans.Plan(SetupAgent.Pi, null, Reporter).Change!;
        Assert.True(change.OwnFile);
        Assert.StartsWith("// " + SetupPlans.OwnMark, change.After);
        Assert.Contains("[\"report\", \"pi\", type]", change.After);
        foreach (var (pi, reported) in SetupPlans.PiEvents)
        {
            Assert.Contains($"{pi}: \"{reported}\"", change.After);
            Assert.Contains(reported, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events);
        }
        // The turn's end is among them, or Pi would never be done.
        Assert.Contains(SetupPlans.PiEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["pi"].TurnEnds.Contains(e.Reported));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Pi, change.After, Reporter).Problem);
    }

    [Fact]
    public void The_opencode_plugin_says_once_as_it_loads_that_opencode_is_up()
    {
        // No event of OpenCode's own says so (1.19), and Start fresh waits for "idle" before typing into a fresh one.
        Assert.Equal(Fili.Peguwire.Command.Reporting.OpenCodeAdapter.Started, SetupPlans.OpenCodeStarted);
        var plugin = SetupPlans.OpenCodePlugin(Reporter);
        var load = plugin[plugin.IndexOf("export const Peguwire = async () => {", StringComparison.Ordinal)..plugin.IndexOf("return {", StringComparison.Ordinal)];
        Assert.Contains("report(\"peguwire.start\", {})", load); // when loaded, not inside the event handler
    }

    /// <summary>Every hook command configured for <paramref name="ev"/> in a Claude-shaped settings object.</summary>
    static IEnumerable<string> Commands(JsonElement root, string ev) =>
        root.TryGetProperty("hooks", out var hooks) && hooks.TryGetProperty(ev, out var list)
            ? list.EnumerateArray().SelectMany(g => g.TryGetProperty("hooks", out var hs) ? hs.EnumerateArray() : [])
                .Select(h => h.TryGetProperty("command", out var c) ? c.GetString() ?? "" : "")
            : [];
}
