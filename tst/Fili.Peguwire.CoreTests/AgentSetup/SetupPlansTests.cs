using System.Text.Json;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Reporting set up in an agent's own settings by inserting text, and taken out byte for byte (docs/design/22 §L step 3).</summary>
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

    [Theory]
    [MemberData(nameof(ClaudeFiles))]
    public void Claude_gets_its_hooks_and_status_line_and_remove_gives_the_file_back(string what, string? before)
    {
        var change = SetupPlans.Plan(SetupAgent.Claude, before, Reporter).Change;

        Assert.True(change is not null, what);
        using var doc = JsonDocument.Parse(change.After.TrimStart('\uFEFF'), Lenient);
        foreach (var ev in SetupPlans.ClaudeEvents)
            Assert.Contains($"{Program} report claude {ev}", Commands(doc.RootElement, ev));
        Assert.Contains("report claude", doc.RootElement.GetProperty("statusLine").GetProperty("command").GetString());
        // Everything the person had is still there: every hook command, every other member.
        if (before is not null && JsonTextTree.Parse(before) is not null && before.Trim().Length > 0)
        {
            using var old = JsonDocument.Parse(before.TrimStart('\uFEFF'), Lenient);
            foreach (var p in old.RootElement.EnumerateObject().Where(p => p.Name is not ("hooks" or "statusLine")))
                Assert.Equal(p.Value.GetRawText(), doc.RootElement.GetProperty(p.Name).GetRawText());
            foreach (var ev in old.RootElement.TryGetProperty("hooks", out var h) ? h.EnumerateObject().Select(e => e.Name) : [])
                Assert.Superset(Commands(old.RootElement, ev).ToHashSet(), Commands(doc.RootElement, ev).ToHashSet());
        }
        Assert.Equal(before ?? "", SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(before, change.Before);
    }

    [Fact]
    public void The_persons_status_line_is_piped_the_same_input_and_prints_as_before()
    {
        var before = "{\"statusLine\": {\"type\": \"command\", \"command\": \"powershell -File \\\"x.ps1\\\" | head -1\"}}";

        var after = SetupPlans.Plan(SetupAgent.Claude, before, Reporter).Change!.After;

        using var doc = JsonDocument.Parse(after);
        Assert.Equal($"{Program} report claude --statusline-tee | {{ powershell -File \"x.ps1\" | head -1\n}} # peguwire",
            doc.RootElement.GetProperty("statusLine").GetProperty("command").GetString());
    }

    [Fact]
    public void Without_a_status_line_the_reporter_reads_it_and_prints_nothing()
    {
        using var doc = JsonDocument.Parse(SetupPlans.Plan(SetupAgent.Claude, "{}", Reporter).Change!.After);
        Assert.Equal($"{Program} report claude statusline", doc.RootElement.GetProperty("statusLine").GetProperty("command").GetString());
    }

    [Fact]
    public void Inserted_lines_follow_the_files_own_indentation_and_line_ends()
    {
        var before = "{\r\n\t\"model\": \"opus\"\r\n}\r\n";

        var after = SetupPlans.Plan(SetupAgent.Gemini, before, Reporter).Change!.After;

        Assert.StartsWith("{\r\n\t\"hooks\": {\r\n\t\t\"SessionStart\": [", after);
        Assert.DoesNotContain("\n", after.Replace("\r\n", ""));
        Assert.EndsWith("\r\n\t},\r\n\t\"model\": \"opus\"\r\n}\r\n", after);
    }

    [Theory]
    [MemberData(nameof(ClaudeFiles))]
    public void Gemini_gets_its_hooks_and_no_status_line(string what, string? before)
    {
        var change = SetupPlans.Plan(SetupAgent.Gemini, before, Reporter).Change;

        Assert.True(change is not null, what);
        using var doc = JsonDocument.Parse(change.After.TrimStart('\uFEFF'), Lenient);
        foreach (var ev in SetupPlans.GeminiEvents)
            Assert.Contains($"{Program} report gemini {ev}", Commands(doc.RootElement, ev));
        Assert.DoesNotContain("report gemini", change.After.Contains("statusLine") ? doc.RootElement.GetProperty("statusLine").GetRawText() : "");
        Assert.Equal(before ?? "", SetupPlans.Undo(change.After, change.Undo));
    }

    [Theory]
    [InlineData("{\"hooks\": []}")] // hooks as a list
    [InlineData("{\"hooks\": {\"Stop\": {\"command\": \"x\"}}}")] // an event as an object
    [InlineData("{\"hooks\": \"none\"}")]
    public void Hooks_in_another_shape_are_left_for_the_person(string before) =>
        Assert.Equal(SetupProblem.HooksInAnotherShape, SetupPlans.Plan(SetupAgent.Claude, before, Reporter).Problem);

    [Theory]
    [InlineData("{\"model\": }")]
    [InlineData("[1, 2]")]
    [InlineData("{\"a\": 1} trailing")]
    [InlineData("{\"a\": \"unterminated}")]
    public void A_file_that_is_not_a_json_object_is_not_touched(string before) =>
        Assert.Equal(SetupProblem.Unreadable, SetupPlans.Plan(SetupAgent.Claude, before, Reporter).Problem);

    [Theory]
    [InlineData(SetupAgent.Claude, "{}")]
    [InlineData(SetupAgent.Gemini, "{\"model\": \"pro\"}")]
    [InlineData(SetupAgent.Codex, "model = \"gpt-5\"\n")]
    public void Setting_up_twice_changes_nothing_the_second_time(SetupAgent agent, string before)
    {
        var once = SetupPlans.Plan(agent, before, Reporter).Change!.After;
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(agent, once, Reporter).Problem);
    }

    [Fact]
    public void Remove_refuses_once_what_was_added_has_been_changed()
    {
        var change = SetupPlans.Plan(SetupAgent.Claude, "{\n  \"model\": \"opus\"\n}\n", Reporter).Change!;
        var edited = change.After.Replace("report claude Stop", "report claude Stop --verbose");

        Assert.False(SetupPlans.StillThere(edited, change.Undo));
        Assert.Null(SetupPlans.Undo(edited, change.Undo));
        // Copied once more (an entry duplicated by hand): which one is ours is a guess, so neither goes.
        var piece = change.Undo.First(u => u.Find.Contains("report claude Stop", StringComparison.Ordinal)).Find;
        var twice = change.After.Replace(piece, piece + piece);
        Assert.False(SetupPlans.StillThere(twice, change.Undo));
        Assert.Null(SetupPlans.Undo(twice, change.Undo));
        // A change elsewhere is the person's and stays; ours still comes out.
        var elsewhere = change.After.Replace("\"opus\"", "\"sonnet\"");
        Assert.Equal("{\n  \"model\": \"sonnet\"\n}\n", SetupPlans.Undo(elsewhere, change.Undo));
    }

    // ---- Codex ----------------------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("model = \"gpt-5\"\n")]
    [InlineData("model = \"gpt-5\"")] // no final newline
    [InlineData("model = \"gpt-5\"\r\n\r\n[projects.\"/home/dev\"]\r\ntrust_level = \"trusted\"\r\n")]
    [InlineData("[[hooks.Stop]]\nhooks = [{ type = \"command\", command = \"say\" }]\n")] // the person's own hook tables
    // Codex's own trust records, as 0.172.0 writes them (seen on the test machine).
    [InlineData("[tui]\nx = 1\n\n[hooks.state]\n\n[hooks.state.\"/p/config.toml:stop:0:0\"]\ntrusted_hash = \"ab\"\n")]
    [InlineData("[hooks]\nstate = { }\n")]
    public void Codex_gets_hook_tables_at_the_end_and_remove_gives_the_file_back(string? before)
    {
        var change = SetupPlans.Plan(SetupAgent.Codex, before, Reporter).Change!;

        Assert.StartsWith(before ?? "", change.After);
        foreach (var ev in SetupPlans.CodexEvents)
            Assert.Contains($"[[hooks.{ev}]]\nhooks = [{{ type = \"command\", command = \"\\\"C:/Users/Zoë/AppData/Local/Peguwire/bin/peguwire.exe\\\" report codex {ev}\" }}]",
                change.After.Replace("\r\n", "\n"));
        if (before?.Contains("\r\n") == true)
            Assert.DoesNotContain("\n", change.After.Replace("\r\n", ""));
        // A blank line sets Peguwire's tables apart from the person's last line.
        if (!string.IsNullOrEmpty(before))
            Assert.Contains("\n\n# Peguwire", change.After.Replace("\r\n", "\n"));
        Assert.Equal(before ?? "", SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(before, change.Before);
    }

    [Theory]
    [InlineData("[hooks]\nStop = []\n")]
    [InlineData("hooks.Stop = []\n")]
    [InlineData("hooks = { }\n")]
    [InlineData("[hooks.Stop]\ncommand = \"x\"\n")]
    [InlineData("[ hooks . \"PreCompact\" ]\ncommand = \"x\"\n")]
    [InlineData("[hooks.Stop]\n")] // an empty table of that name clashes too
    [InlineData("[tui]\nx = 1\n[hooks]\nSessionStart = []\n")]
    public void Codex_hooks_written_otherwise_are_left_for_the_person(string before) =>
        Assert.Equal(SetupProblem.HooksInAnotherShape, SetupPlans.Plan(SetupAgent.Codex, before, Reporter).Problem);

    // ---- Files Peguwire writes whole ------------------------------------------------------------

    [Theory]
    [InlineData(SetupAgent.OpenCode)]
    [InlineData(SetupAgent.Copilot)]
    [InlineData(SetupAgent.Kilo)]
    public void An_own_file_is_written_whole_and_only_over_one_of_ours(SetupAgent agent)
    {
        var fresh = SetupPlans.Plan(agent, null, Reporter).Change!;
        Assert.True(fresh.OwnFile);
        Assert.True(SetupPlans.IsOurs(fresh.After));

        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(agent, fresh.After, Reporter).Problem);
        Assert.Equal(SetupProblem.NotOurs, SetupPlans.Plan(agent, "// the person's own\n", Reporter).Problem);
        // An older version of ours (another reporter place) is replaced.
        var older = SetupPlans.Plan(agent, null, "/old/peguwire").Change!.After;
        Assert.Equal(fresh.After, SetupPlans.Plan(agent, older, Reporter).Change!.After);
    }

    [Fact]
    public void An_antigravity_hook_of_peguwires_name_that_is_not_its_own_is_never_replaced() =>
        Assert.Equal(SetupProblem.HooksInAnotherShape,
            SetupPlans.Plan(SetupAgent.Antigravity, "{\"peguwire\": {\"Stop\": [{\"command\": \"mine\"}]}}", Reporter).Problem);

    [Fact]
    public void Junie_s_hooks_go_into_its_own_config_and_come_out_again()
    {
        const string before = "{\n  \"provider\": \"google\"\n}\n";
        var change = SetupPlans.Plan(SetupAgent.Junie, before, Reporter).Change!;
        Assert.False(change.OwnFile);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        Assert.Equal("google", doc.RootElement.GetProperty("provider").GetString());
        var hooks = doc.RootElement.GetProperty("hooks");
        Assert.Equal(SetupPlans.JunieEvents, hooks.EnumerateObject().Select(p => p.Name));
        foreach (var ev in hooks.EnumerateObject())
            Assert.EndsWith($"report junie {ev.Name}", ev.Value[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Junie, change.After, Reporter).Problem);
    }

    [Fact]
    public void Kiro_gets_a_hooks_file_of_its_own_in_its_v1_shape_marked_as_peguwires()
    {
        var change = SetupPlans.Plan(SetupAgent.Kiro, null, Reporter).Change!;
        Assert.True(change.OwnFile);
        using var doc = System.Text.Json.JsonDocument.Parse(change.After);
        Assert.Equal("v1", doc.RootElement.GetProperty("version").GetString());
        var hooks = doc.RootElement.GetProperty("hooks").EnumerateArray().ToList();
        Assert.Equal(SetupPlans.KiroEvents, hooks.Select(h => h.GetProperty("trigger").GetString()));
        foreach (var h in hooks)
        {
            Assert.Equal("command", h.GetProperty("action").GetProperty("type").GetString());
            Assert.EndsWith($"report kiro {h.GetProperty("trigger").GetString()}", h.GetProperty("action").GetProperty("command").GetString());
        }
        // Peguwire's own, so Remove may delete it; set up already, so not again.
        Assert.Contains(SetupPlans.OwnMark, change.After[..200]);
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Kiro, change.After, Reporter).Problem);
    }

    [Theory]
    [InlineData(SetupAgent.Kimi, "event = \"Stop\"")]
    [InlineData(SetupAgent.Vibe, "type = \"post_agent\"\nmatch = \"main\"")]
    public void Toml_hooks_are_tables_appended_and_taken_away_again(SetupAgent agent, string piece)
    {
        const string text = "default_model = \"x\"\n\n[providers.google]\ntype = \"google-genai\"\n";
        var change = SetupPlans.Plan(agent, text, Reporter).Change!;
        Assert.StartsWith(text, change.After);
        Assert.Contains(piece, change.After);
        Assert.Contains("[[hooks]]", change.After);
        Assert.Equal(text, SetupPlans.Undo(change.After, change.Undo));
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(agent, change.After, Reporter).Problem);
        // Hooks kept as a key: tables after it would break the file.
        Assert.Equal(SetupProblem.HooksInAnotherShape, SetupPlans.Plan(agent, "hooks = []\n", Reporter).Problem);
    }

    [Fact]
    public void Grok_and_cursor_get_hooks_files_of_their_own()
    {
        var grok = SetupPlans.Plan(SetupAgent.Grok, null, Reporter).Change!;
        Assert.True(grok.OwnFile);
        foreach (var ev in SetupPlans.HookAgentEvents)
            Assert.Contains($"report grok {ev}", grok.After);
        var cursor = SetupPlans.Plan(SetupAgent.Cursor, null, Reporter).Change!;
        Assert.Contains("\"version\": 1", cursor.After);
        foreach (var ev in SetupPlans.CursorEvents)
            Assert.Contains($"\"{ev}\": [{{\"command\": ", cursor.After);
        // Both are JSON.
        System.Text.Json.JsonDocument.Parse(grok.After).Dispose();
        System.Text.Json.JsonDocument.Parse(cursor.After).Dispose();
    }

    [Fact]
    public void Kilo_gets_the_opencode_plugin_reporting_under_its_own_name()
    {
        var plan = SetupPlans.Plan(SetupAgent.Kilo, null, Reporter);
        Assert.Contains("[\"report\", \"kilo\", type]", plan.Change!.After);
        Assert.DoesNotContain("\"opencode\"", plan.Change.After);
        Assert.Equal(SetupPlans.OpenCodePlugin(Reporter, "kilo"), plan.Change.After);
    }

    [Fact]
    public void Copilots_hooks_file_names_each_event_for_bash_and_powershell()
    {
        using var doc = JsonDocument.Parse(SetupPlans.CopilotHooks(Reporter));
        Assert.Equal(1, doc.RootElement.GetProperty("version").GetInt32());
        foreach (var ev in SetupPlans.CopilotEvents)
        {
            var hook = doc.RootElement.GetProperty("hooks").GetProperty(ev)[0];
            Assert.Equal($"{Program} report copilot {ev}", hook.GetProperty("bash").GetString());
            Assert.Equal($"& {Program} report copilot {ev}", hook.GetProperty("powershell").GetString());
        }
    }

    [Theory]
    [InlineData(@"C:\a b\peguwire.exe", "\"C:/a b/peguwire.exe\"")]
    [InlineData("/home/dev/.local/share/peguwire/bin/peguwire", "\"/home/dev/.local/share/peguwire/bin/peguwire\"")]
    public void The_reporter_is_named_quoted_with_forward_slashes(string path, string expected) =>
        Assert.Equal(expected, SetupPlans.Program(path));

    /// <summary>Every hook command configured for <paramref name="ev"/> in a Claude-shaped settings object.</summary>
    static IEnumerable<string> Commands(JsonElement root, string ev) =>
        root.TryGetProperty("hooks", out var hooks) && hooks.TryGetProperty(ev, out var list)
            ? list.EnumerateArray().SelectMany(g => g.TryGetProperty("hooks", out var hs) ? hs.EnumerateArray() : [])
                .Select(h => h.TryGetProperty("command", out var c) ? c.GetString() ?? "" : "")
            : [];
}
