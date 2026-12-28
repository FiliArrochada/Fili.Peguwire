using System.Text.Json;
using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.Command.Reporting;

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

    [Fact]
    public void Qwen_gets_a_hook_for_each_event_the_reporter_reads()
    {
        var after = SetupPlans.Plan(SetupAgent.Qwen, "{\n  \"model\": {\"name\": \"x\"}\n}\n", Reporter).Change!.After;
        foreach (var ev in SetupPlans.HookAgentEvents)
            Assert.Contains($"report qwen {ev}", after);
        Assert.Contains("\"model\": {\"name\": \"x\"}", after);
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
            Assert.EndsWith($"report goose {ev.Name}", ev.Value[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        }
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
            Assert.EndsWith($"report openhands {ev.Name}", ev.Value[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        }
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
        }
        // The turn's end is among them, or Pi would never be done.
        Assert.Equal(SetupProblem.AlreadySetUp, SetupPlans.Plan(SetupAgent.Pi, change.After, Reporter).Problem);
    }

    // ---- What the reporter reads ---------------------------------------------------------------

    [Fact]
    public void The_opencode_plugin_passes_exactly_the_events_the_reporter_reads()
    {
        Assert.Equal(OpenCodeAdapter.Events, SetupPlans.OpenCodeEvents);
        var plugin = SetupPlans.OpenCodePlugin(Reporter);
        Assert.Contains("const reporter = \"C:/Users/Zoë/AppData/Local/Peguwire/bin/peguwire.exe\"", plugin);
        Assert.Contains("[\"report\", \"opencode\", type]", plugin);
        Assert.Contains("if (events.has(event.type)) report(event.type, event)", plugin);
    }

    [Fact]
    public void Each_dialects_events_are_the_ones_the_reporter_reads()
    {
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Vibe), SetupPlans.VibeEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Cursor), SetupPlans.CursorEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Kiro), SetupPlans.KiroEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Junie), SetupPlans.JunieEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Hermes), SetupPlans.HermesEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Cline), SetupPlans.ClineEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Reasonix), SetupPlans.ReasonixEvents);
        Assert.Equal(HookAgentAdapter.EventsOf(HookDialect.Antigravity), SetupPlans.AntigravityEvents);
    }

    [Fact]
    public void Each_agents_hooks_are_events_the_reporter_reads_and_a_turns_end_among_them()
    {
        Assert.Equal(HookAgentAdapter.Events, SetupPlans.HookAgentEvents);
        Assert.True(TimeSpan.FromSeconds(SetupPlans.AntigravityTimeoutSeconds) > Fili.Peguwire.Command.Program.HookDeadline);
        Assert.True(TimeSpan.FromMilliseconds(SetupPlans.ReasonixTimeoutMs) > Fili.Peguwire.Command.Program.HookDeadline);
        Assert.All(SetupPlans.GooseEvents, e => Assert.Contains(e, HookAgentAdapter.Events));
        Assert.Contains(SetupPlans.GooseEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["goose"].TurnEnds.Contains(e));
        // Cline's two programs are the reporter's start and end of a turn.
        Assert.Contains("TaskComplete", Fili.Peguwire.Command.Reporting.Reporter.Adapters["cline"].TurnEnds);
        Assert.Contains(SetupPlans.HermesEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["hermes"].TurnEnds.Contains(e));
        Assert.All(SetupPlans.OpenHandsEvents, e => Assert.Contains(e, HookAgentAdapter.Events));
        Assert.Contains(SetupPlans.OpenHandsEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["openhands"].TurnEnds.Contains(e));
        Assert.All(SetupPlans.PiEvents, e => Assert.Contains(e.Reported, HookAgentAdapter.Events));
        // The turn's end is among them, or Pi would never be done.
        Assert.Contains(SetupPlans.PiEvents, e => Fili.Peguwire.Command.Reporting.Reporter.Adapters["pi"].TurnEnds.Contains(e.Reported));
    }

    [Fact]
    public void The_opencode_plugin_says_once_as_it_loads_that_opencode_is_up()
    {
        // No event of OpenCode's own says so (1.19), and Start fresh waits for "idle" before typing into a fresh one.
        Assert.Equal(OpenCodeAdapter.Started, SetupPlans.OpenCodeStarted);
        var plugin = SetupPlans.OpenCodePlugin(Reporter);
        var load = plugin[plugin.IndexOf("export const Peguwire = async () => {", StringComparison.Ordinal)..plugin.IndexOf("return {", StringComparison.Ordinal)];
        Assert.Contains("report(\"peguwire.start\", {})", load); // when loaded, not inside the event handler
    }


    public static TheoryData<string, string[]> SetUpEvents => new()
    {
        { "claude", SetupPlans.ClaudeEvents },
        { "codex", SetupPlans.CodexEvents },
        { "gemini", SetupPlans.GeminiEvents },
        { "copilot", SetupPlans.CopilotEvents },
        { "opencode", SetupPlans.OpenCodeEvents },
    };

    [Theory]
    [MemberData(nameof(SetUpEvents))]
    public void Set_up_reporting_delivers_a_turns_end_for_every_agent(string agent, string[] events) =>
        Assert.Contains(Fili.Peguwire.Command.Reporting.Reporter.Adapters[agent].TurnEnds, events.Contains);

    /// <summary>Every hook command configured for <paramref name="ev"/> in a Claude-shaped settings object.</summary>
    static IEnumerable<string> Commands(JsonElement root, string ev) =>
        root.TryGetProperty("hooks", out var hooks) && hooks.TryGetProperty(ev, out var list)
            ? list.EnumerateArray().SelectMany(g => g.TryGetProperty("hooks", out var hs) ? hs.EnumerateArray() : [])
                .Select(h => h.TryGetProperty("command", out var c) ? c.GetString() ?? "" : "")
            : [];
}
