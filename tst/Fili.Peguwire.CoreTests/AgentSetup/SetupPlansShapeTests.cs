using System.Text.Json;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>
/// The exact text setup inserts: in the file's own indentation and line ends, inline where the file writes a
/// list or object on one line, and every character of the reporter's path kept as it is.
/// </summary>
public class SetupPlansShapeTests
{
    const string Reporter = @"C:\Users\Zoë\AppData\Local\Peguwire\bin\peguwire.exe";

    /// <summary>The reporter as it stands inside a JSON string.</summary>
    const string Quoted = "\\\"C:/Users/Zoë/AppData/Local/Peguwire/bin/peguwire.exe\\\"";

    static string Entry(string agent, string ev) =>
        $"{{\"hooks\": [{{\"type\": \"command\", \"command\": \"{Quoted} report {agent} {ev}\"}}]}}";

    /// <summary>Gemini's <c>hooks</c> member as setup writes it, at <paramref name="indent"/>, one <paramref name="unit"/> further in.</summary>
    static string GeminiHooks(string indent, string unit, string eol = "\n") =>
        "\"hooks\": {" + eol
        + string.Join("," + eol, SetupPlans.GeminiEvents.Select(ev => $"{indent}{unit}\"{ev}\": [{Entry("gemini", ev)}]"))
        + eol + indent + "}";

    static SettingsChange Gemini(string? before) => SetupPlans.Plan(SetupAgent.Gemini, before, Reporter).Change!;

    [Fact]
    public void A_missing_file_gets_peguwires_members_alone_two_spaces_in()
    {
        var change = SetupPlans.Plan(SetupAgent.Claude, null, Reporter).Change!;

        var hooks = string.Join(",\n", SetupPlans.ClaudeEvents.Select(ev => $"    \"{ev}\": [{Entry("claude", ev)}]"));
        Assert.Equal("{\n  \"hooks\": {\n" + hooks + "\n  },\n"
            + $"  \"statusLine\": {{\"type\": \"command\", \"command\": \"{Quoted} report claude statusline\"}}\n}}\n", change.After);
        Assert.Equal("", SetupPlans.Undo(change.After, change.Undo));
    }

    [Theory]
    [InlineData("{\n    \"model\": \"pro\"\n}\n", "    ", "    ")]       // four spaces
    [InlineData("{\n\t\"model\": \"pro\"\n}\n", "\t", "\t")]             // tabs
    [InlineData("{\n\"model\": \"pro\"\n}\n", "", "  ")]                 // members flush with the brace: two spaces
    [InlineData("\t{\n  \"model\": \"pro\"\n}\n", "  ", "  ")]          // an indent that does not follow the brace's: two spaces
    public void A_new_hooks_member_follows_the_files_own_indentation(string before, string indent, string unit)
    {
        var change = Gemini(before);

        var at = before.IndexOf('{') + 1;
        Assert.Equal(before[..at] + "\n" + indent + GeminiHooks(indent, unit) + "," + before[at..], change.After);
        Assert.DoesNotContain('\r', change.After);
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));
    }

    [Fact]
    public void A_file_on_one_line_takes_its_new_members_on_that_line()
    {
        Assert.Equal("{ " + GeminiHooks("  ", "  ") + ",\"model\": \"pro\"}", Gemini("{\"model\": \"pro\"}").After);
    }

    [Fact]
    public void An_existing_hooks_object_gets_each_event_in_its_own_shape()
    {
        const string before = "{\n    \"hooks\": {\n        \"AfterAgent\": [\n            {\"hooks\": []}\n        ],\n"
            + "        \"AfterModel\": [{\"x\": 1}],\n        \"Notification\": []\n    },\n    \"model\": \"pro\"\n}\n";

        var change = Gemini(before);

        string E(string ev) => Entry("gemini", ev);
        Assert.Equal("{\n    \"hooks\": {\n"
            + $"        \"SessionStart\": [{E("SessionStart")}],\n        \"BeforeAgent\": [{E("BeforeAgent")}],\n        \"AfterTool\": [{E("AfterTool")}],\n"
            + $"        \"AfterAgent\": [\n            {E("AfterAgent")},\n            {{\"hooks\": []}}\n        ],\n"   // a list on several lines: a line of its own
            + $"        \"AfterModel\": [{E("AfterModel")}, {{\"x\": 1}}],\n"                                               // on one line: first on it
            + $"        \"Notification\": [{E("Notification")}]\n"                                                           // empty: alone
            + "    },\n    \"model\": \"pro\"\n}\n", change.After);
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));

        // Four separate pieces: one changed by hand, and none of them comes out.
        Assert.True(change.Undo.Count > 1);
        var edited = change.After.Replace($"[{E("Notification")}]", $"[{E("Notification").Replace("Notification\"", "Notification --verbose\"")}]");
        Assert.False(SetupPlans.StillThere(edited, change.Undo));
        Assert.Null(SetupPlans.Undo(edited, change.Undo));
    }

    [Theory]
    [InlineData("{\"hooks\": {}}", "{\"hooks\": {\n  @\n}}")]                                  // empty on one line: opened up
    [InlineData("{\n  \"hooks\": {\n  }\n}\n", "{\n  \"hooks\": {\n    @\n  }\n}\n")]          // empty on two: one level in
    [InlineData("{\n  \"hooks\": {\n        \"Stop\": []\n  }\n}\n", "{\n  \"hooks\": {\n        @,\n        \"Stop\": []\n  }\n}\n")] // as its members are
    public void Events_added_to_a_hooks_object_sit_where_its_members_do(string before, string expected)
    {
        var lines = expected.Split('@');
        var indent = lines[0][(lines[0].LastIndexOf('\n') + 1)..];
        var events = string.Join(",\n" + indent, SetupPlans.GeminiEvents.Select(ev => $"\"{ev}\": [{Entry("gemini", ev)}]"));

        var change = Gemini(before);

        Assert.Equal(lines[0] + events + lines[1], change.After);
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));
    }

    [Fact]
    public void Every_event_listed_already_still_gets_its_entry()
    {
        var before = "{\"hooks\": {" + string.Join(", ", SetupPlans.GeminiEvents.Select(ev => $"\"{ev}\": []")) + "}}";

        var change = Gemini(before);

        Assert.Equal("{\"hooks\": {" + string.Join(", ", SetupPlans.GeminiEvents.Select(ev => $"\"{ev}\": [{Entry("gemini", ev)}]")) + "}}", change.After);
        Assert.Equal(before, SetupPlans.Undo(change.After, change.Undo));
    }

    [Theory]
    [InlineData("/home/a\tb/peguwire")]
    [InlineData("/home/a\rb/peguwire")]
    [InlineData("/home/a\nb/peguwire")]
    [InlineData("/home/a\u0001b/peguwire")]
    [InlineData("/home/a\"b/peguwire")]
    public void Any_character_of_the_reporters_path_comes_back_as_it_was(string reporter)
    {
        var after = SetupPlans.Plan(SetupAgent.Claude, "{}", reporter).Change!.After;

        using var doc = JsonDocument.Parse(after);
        var command = doc.RootElement.GetProperty("hooks").GetProperty("Stop")[0].GetProperty("hooks")[0].GetProperty("command").GetString();
        Assert.Equal($"\"{reporter}\" report claude Stop", command);
    }

    [Fact]
    public void Antigravitys_hook_goes_into_a_new_file_and_into_one_with_windows_line_ends()
    {
        string Member(string indent, string eol) =>
            "\"peguwire\": {" + eol
            + string.Join("," + eol, SetupPlans.AntigravityEvents.Select(ev =>
                $"{indent}  \"{ev}\": [{{\"type\": \"command\", \"command\": \"{Quoted} report antigravity {ev}\", \"timeout\": {SetupPlans.AntigravityTimeoutSeconds}}}]"))
            + eol + indent + "}";

        var fresh = SetupPlans.Plan(SetupAgent.Antigravity, null, Reporter).Change!;
        Assert.Equal("{\n  " + Member("  ", "\n") + "\n}\n", fresh.After);
        Assert.Equal("", SetupPlans.Undo(fresh.After, fresh.Undo));

        const string own = "{\r\n  \"theme\": \"dark\"\r\n}\r\n";
        var change = SetupPlans.Plan(SetupAgent.Antigravity, own, Reporter).Change!;
        Assert.Equal("{\r\n  " + Member("  ", "\r\n") + ",\r\n  \"theme\": \"dark\"\r\n}\r\n", change.After);
    }

    // ---- Text appended at the end (TOML, YAML) --------------------------------------------------

    [Theory]
    [InlineData(SetupAgent.Codex, "a = 1")]
    [InlineData(SetupAgent.Kimi, "a = 1")]
    [InlineData(SetupAgent.Vibe, "a = 1")]
    [InlineData(SetupAgent.Hermes, "a: 1")]
    public void Appended_hooks_follow_a_blank_line_in_the_files_own_line_ends(SetupAgent agent, string line)
    {
        SettingsChange Plan(string? text) => SetupPlans.Plan(agent, text, Reporter).Change!;

        Assert.StartsWith("# Peguwire: ", Plan("").After);
        Assert.StartsWith("# Peguwire: ", Plan(null).After);
        Assert.StartsWith(line + "\n\n# Peguwire: ", Plan(line + "\n").After);
        Assert.StartsWith(line + "\n\n# Peguwire: ", Plan(line).After);
        Assert.DoesNotContain('\r', Plan(line + "\n").After);
        var crlf = Plan(line + "\r\n");
        Assert.StartsWith(line + "\r\n\r\n# Peguwire: ", crlf.After);
        Assert.DoesNotContain("\n", crlf.After.Replace("\r\n", ""));
        Assert.False(crlf.OwnFile); // the person's file: Remove takes out only what was added
        Assert.Equal(line + "\r\n", SetupPlans.Undo(crlf.After, crlf.Undo));
    }

    [Theory]
    [InlineData("[[profiles]]\nhooks = 1\n")]        // a key of an array of tables, not the root's
    [InlineData("[[hooks.Stop]]\n[tui]\nhooks = 1\n")] // a table after the person's own hook tables
    public void Codex_hooks_named_inside_other_tables_are_not_its_hooks(string before) =>
        Assert.NotNull(SetupPlans.Plan(SetupAgent.Codex, before, Reporter).Change);

    [Theory]
    [InlineData("[hooks.Stop\n")]   // a header left open still names the table
    [InlineData("[tui]\n[hooks]\nStop = 1\n")]
    public void Codex_hooks_tables_written_another_way_are_refused(string before) =>
        Assert.Equal(SetupProblem.HooksInAnotherShape, SetupPlans.Plan(SetupAgent.Codex, before, Reporter).Problem);

    // ---- Files Peguwire writes whole ------------------------------------------------------------

    [Fact]
    public void The_opencode_plugin_lists_its_events_as_a_javascript_array()
    {
        var plugin = SetupPlans.OpenCodePlugin(Reporter);

        var at = plugin.IndexOf("new Set(", StringComparison.Ordinal) + "new Set(".Length;
        using var list = JsonDocument.Parse(plugin[at..plugin.IndexOf(')', at)]);
        Assert.Equal(SetupPlans.OpenCodeEvents, list.RootElement.EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void The_pi_extension_maps_pis_own_event_names_to_the_reporters()
    {
        // Pi's names as its API gives them (seen live, 2026-12-12); a misspelt one is never fired.
        Assert.Contains("const events = { session_start: \"SessionStart\", agent_start: \"UserPromptSubmit\", agent_settled: \"Stop\", session_compact: \"PreCompact\" }\n",
            SetupPlans.PiExtension(Reporter));
    }

    [Fact]
    public void Kiros_mark_is_on_its_first_hook_alone()
    {
        using var doc = JsonDocument.Parse(SetupPlans.KiroHooks(Reporter));
        var hooks = doc.RootElement.GetProperty("hooks").EnumerateArray().ToList();

        Assert.Contains(SetupPlans.OwnMark, hooks[0].GetProperty("description").GetString());
        Assert.All(hooks.Skip(1), h => Assert.False(h.TryGetProperty("description", out _)));
        Assert.Equal(SetupPlans.KiroEvents.Select(ev => "peguwire-" + ev), hooks.Select(h => h.GetProperty("name").GetString()));
    }
}
