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

    [Fact]
    public void Each_agents_hooks_are_events_the_reporter_reads_and_a_turns_end_among_them()
    {
        Assert.Equal(Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events, SetupPlans.HookAgentEvents);
        Assert.True(TimeSpan.FromSeconds(SetupPlans.AntigravityTimeoutSeconds) > Fili.Peguwire.Command.Program.HookDeadline);
        Assert.True(TimeSpan.FromMilliseconds(SetupPlans.ReasonixTimeoutMs) > Fili.Peguwire.Command.Program.HookDeadline);
        Assert.All(SetupPlans.GooseEvents, e => Assert.Contains(e, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events));
        Assert.Contains(SetupPlans.GooseEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["goose"].TurnEnds.Contains(e));
        // Cline's two programs are the reporter's start and end of a turn.
        Assert.Contains("TaskComplete", Fili.Peguwire.Command.Reporting.Reporter.Adapters["cline"].TurnEnds);
        Assert.Contains(SetupPlans.HermesEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["hermes"].TurnEnds.Contains(e));
        Assert.All(SetupPlans.OpenHandsEvents, e => Assert.Contains(e, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events));
        Assert.Contains(SetupPlans.OpenHandsEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["openhands"].TurnEnds.Contains(e));
        Assert.All(SetupPlans.PiEvents, e => Assert.Contains(e.Reported, Fili.Peguwire.Command.Reporting.HookAgentAdapter.Events));
        // The turn's end is among them, or Pi would never be done.
        Assert.Contains(SetupPlans.PiEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["pi"].TurnEnds.Contains(e.Reported));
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
