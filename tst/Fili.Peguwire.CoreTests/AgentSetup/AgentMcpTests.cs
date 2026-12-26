using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Peguwire's MCP server added to an agent's own settings (D104, D106): inserted only, removed byte for byte.</summary>
public sealed class AgentMcpTests
{
    sealed class Reporter : IReporterBinaries
    {
        public byte[]? For(string rid) => "reporter"u8.ToArray();
        public Version? Version { get; } = new(0, 11, 0);
    }

    readonly FakeComputer _computer = new();

    AgentSetupService Service() => new(_computer, new Reporter());

    const string File = "/home/dev/.claude.json";

    /// <summary>The file as Claude Code writes it: <c>JSON.stringify(…, null, 2)</c>, which these options match.</summary>
    static string Stringify(JsonNode node) => node.ToJsonString(new JsonSerializerOptions
    {
        WriteIndented = true, IndentSize = 2, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    static JsonObject ClaudeFile(JsonObject? servers = null)
    {
        var o = new JsonObject
        {
            ["firstStartTime"] = "2026-11-28T22:43:20.102Z",
            ["numStartups"] = 3,
            ["projects"] = new JsonObject { ["/home/dev/src"] = new JsonObject { ["allowedTools"] = new JsonArray(), ["mcpServers"] = new JsonObject() } },
        };
        if (servers is not null)
            o["mcpServers"] = servers;
        return o;
    }

    void Write(string text) => _computer.Files[File] = Encoding.UTF8.GetBytes(text);

    /// <summary>Claude Code starting: the file read, changed and written whole again.</summary>
    void ClaudeRewrites(Action<JsonObject> change)
    {
        var o = JsonNode.Parse(_computer.Text(File)!)!.AsObject();
        change(o);
        Write(Stringify(o));
    }

    async Task<ComputerPlaces> Places() => (await Service().PlacesAsync())!;

    [Fact]
    public async Task Added_first_as_claude_writes_it_kept_through_its_rewrites_and_removed_byte_for_byte()
    {
        var places = await Places();
        var service = Service();
        Write(Stringify(ClaudeFile()));
        Assert.Equal(File, places.McpFile(SetupAgent.Claude));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Claude));

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
        await service.AddMcpAsync(places, change!);

        var added = _computer.Text(File)!;
        Assert.StartsWith("{\n  \"mcpServers\": {\n    \"peguwire\": {\n      \"type\": \"stdio\",\n      \"command\": \"" + places.Reporter + "\",", added);
        // Exactly as Claude Code would write it: its own rewrite changes nothing.
        Assert.Equal(Stringify(JsonNode.Parse(added)!), added);
        var server = JsonNode.Parse(added)!["mcpServers"]!["peguwire"]!;
        Assert.Equal(places.Reporter, (string?)server["command"]);
        Assert.Equal("mcp", (string?)server["args"]![0]);
        Assert.NotNull(_computer.Text(places.Reporter)); // the program it runs is there
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Claude));

        // Claude Code starts, counts and adds keys after ours: still there as written.
        ClaudeRewrites(o => { o["numStartups"] = 4; o["pluginUsage"] = new JsonObject { ["x"] = 1 }; });
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Claude));

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Claude));
        var expected = ClaudeFile();
        expected["numStartups"] = 4;
        expected["pluginUsage"] = new JsonObject { ["x"] = 1 };
        Assert.Equal(Stringify(expected), _computer.Text(File));
        Assert.Null(_computer.Text(places.McpRecord(SetupAgent.Claude)));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Claude));
    }

    [Fact]
    public async Task Into_the_persons_own_server_list_first_with_theirs_kept()
    {
        var places = await Places();
        var service = Service();
        var theirs = Stringify(ClaudeFile(new JsonObject { ["github"] = new JsonObject { ["type"] = "http", ["url"] = "https://example.invalid/mcp" } }));
        Write(theirs);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
        await service.AddMcpAsync(places, change!);

        var servers = JsonNode.Parse(_computer.Text(File)!)!["mcpServers"]!.AsObject();
        Assert.Equal(["peguwire", "github"], servers.Select(s => s.Key));
        Assert.Equal(Stringify(JsonNode.Parse(_computer.Text(File)!)!), _computer.Text(File));
        // The project's own (empty) list is not where it goes.
        Assert.Empty(JsonNode.Parse(_computer.Text(File)!)!["projects"]!["/home/dev/src"]!["mcpServers"]!.AsObject());

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Claude));
        Assert.Equal(theirs, _computer.Text(File));
    }

    [Fact]
    public async Task Servers_claude_adds_into_the_list_peguwire_made_stay_when_ours_is_removed()
    {
        var places = await Places();
        var service = Service();
        foreach (var oursLast in new[] { false, true })
        {
            Write(Stringify(ClaudeFile()));
            var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
            await service.AddMcpAsync(places, change!);

            // claude mcp add github: into the list Peguwire made, after ours (or, rewritten in another order, before).
            ClaudeRewrites(o =>
            {
                var servers = o["mcpServers"]!.AsObject();
                var ours = servers["peguwire"]!.DeepClone();
                if (oursLast)
                    servers.Remove("peguwire");
                servers["github"] = new JsonObject { ["type"] = "http", ["url"] = "https://example.invalid/mcp" };
                if (oursLast)
                    servers["peguwire"] = ours;
            });
            Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Claude));

            Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Claude));
            // The list keeps its place, first, with Claude's server in it.
            var expected = new JsonObject { ["mcpServers"] = new JsonObject { ["github"] = new JsonObject { ["type"] = "http", ["url"] = "https://example.invalid/mcp" } } };
            foreach (var (key, value) in ClaudeFile())
                expected[key] = value!.DeepClone();
            Assert.Equal(Stringify(expected), _computer.Text(File));
            Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Claude));
        }

        // Ours edited by the person as well as a server added beside it: changed, and left as it is.
        Write(Stringify(ClaudeFile()));
        var (again, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
        await service.AddMcpAsync(places, again!);
        ClaudeRewrites(o =>
        {
            o["mcpServers"]!["peguwire"]!["env"] = new JsonObject { ["DEBUG"] = "1" };
            o["mcpServers"]!.AsObject()["github"] = new JsonObject { ["type"] = "http" };
        });
        var edited = _computer.Text(File);
        Assert.Equal(McpState.Changed, await service.McpStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.Changed, await service.RemoveMcpAsync(places, SetupAgent.Claude));
        Assert.Equal(edited, _computer.Text(File));
    }

    [Fact]
    public async Task A_server_of_that_name_the_person_added_is_theirs_and_left_alone()
    {
        var places = await Places();
        var service = Service();
        Write(Stringify(ClaudeFile(new JsonObject { ["peguwire"] = new JsonObject { ["type"] = "stdio", ["command"] = "/opt/other/peguwire", ["args"] = new JsonArray("mcp") } })));

        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Claude)).Problem);

        // The same program, added by hand (claude mcp add): theirs too, and nothing to add.
        Write(Stringify(ClaudeFile(new JsonObject { ["peguwire"] = new JsonObject { ["type"] = "stdio", ["command"] = places.Reporter, ["args"] = new JsonArray("mcp"), ["env"] = new JsonObject() } })));
        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Claude)).Problem);
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Claude)); // no record: nothing of ours to take
        Assert.Contains("\"peguwire\"", _computer.Text(File));
    }

    [Fact]
    public async Task Before_claude_ever_started_there_is_no_file_and_nothing_is_offered()
    {
        var places = await Places();
        var service = Service();

        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.Claude)).Problem);
    }

    const string ReasonixFile = "/home/dev/.reasonix/config.toml";

    /// <summary>What <c>reasonix mcp add</c> appends for a server: a blank line, then the entry, its keys aligned.</summary>
    static string ReasonixEntry(string name, string command) =>
        $"\n[[plugins]]\nname    = \"{name}\"\ncommand = \"{command}\"\nargs    = [\"mcp\"]\n";

    [Fact]
    public async Task Reasonix_gets_a_plugins_entry_as_reasonix_mcp_add_appends_one_and_its_own_after_it_stay()
    {
        var places = await Places();
        var service = Service();
        Assert.Equal(ReasonixFile, places.McpFile(SetupAgent.Reasonix));
        // No file: Reasonix writes its whole commented template when it makes one, so Peguwire leaves that to it.
        _computer.Dirs.Add("/home/dev/.reasonix");
        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.Reasonix));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.Reasonix)).Problem);

        // The template ends with a blank line; reasonix mcp add still puts one more before its entry.
        const string own = "# Reasonix configuration.\nconfig_version = 12\n\n[ui]\ntheme = \"auto\"\n\n# External MCP servers.\n\n";
        _computer.Files[ReasonixFile] = Encoding.UTF8.GetBytes(own);
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Reasonix);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(own + ReasonixEntry("peguwire", places.Reporter), _computer.Text(ReasonixFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Reasonix));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Reasonix)).Problem);

        // reasonix mcp add appends its own after ours: Remove takes out just ours.
        _computer.Files[ReasonixFile] = Encoding.UTF8.GetBytes(_computer.Text(ReasonixFile) + ReasonixEntry("zeta", "/bin/true"));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Reasonix));
        Assert.Equal(own + ReasonixEntry("zeta", "/bin/true"), _computer.Text(ReasonixFile));

        // A peguwire entry of its own added while ours was shown: ours is taken out again, theirs kept.
        _computer.Files[ReasonixFile] = Encoding.UTF8.GetBytes(own);
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Reasonix);
        var meanwhile = "[[plugins]]\nname    = \"peguwire\"\ncommand = \"/opt/x\"\nargs    = []\n" + own;
        _computer.Files[ReasonixFile] = Encoding.UTF8.GetBytes(meanwhile); // the insertion's anchor is still there
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddMcpAsync(places, change!));
        Assert.Equal(meanwhile, _computer.Text(ReasonixFile));

        foreach (var (text, problem) in new[]
        {
            (own + ReasonixEntry("peguwire", "/opt/other/peguwire"), SetupProblem.NotOurs),
            (own + "[plugins.peguwire]\ncommand = \"x\"\n", SetupProblem.HooksInAnotherShape),
            ("plugins = []\n", SetupProblem.HooksInAnotherShape),
        })
        {
            _computer.Files[ReasonixFile] = Encoding.UTF8.GetBytes(text);
            Assert.Equal(problem, (await service.PlanMcpAsync(places, SetupAgent.Reasonix)).Problem);
        }
    }

    const string AntigravityFile = "/home/dev/.gemini/config/mcp_config.json";

    /// <summary>A server as <c>agy mcp add</c> writes it: Go's map order.</summary>
    static JsonObject AntigravityServer(string command, string arg = "mcp") =>
        new() { ["args"] = new JsonArray(arg), ["command"] = command, ["disabled"] = false };

    [Fact]
    public async Task Antigravity_fills_its_empty_file_as_agy_writes_it_and_empties_it_again()
    {
        var places = await Places();
        var service = Service();
        Assert.Equal(AntigravityFile, places.McpFile(SetupAgent.Antigravity));
        _computer.Dirs.Add("/home/dev/.gemini/antigravity-cli");
        _computer.Dirs.Add("/home/dev/.gemini/config");
        _computer.Files[AntigravityFile] = []; // as an install leaves it
        var ours = Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = AntigravityServer(places.Reporter) } }) + "\n";

        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Antigravity));
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Antigravity);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(ours, _computer.Text(AntigravityFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Antigravity));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Antigravity));
        Assert.Equal("", _computer.Text(AntigravityFile)); // there and empty, as it was

        // agy mcp add rewrites the file whole, servers in name order: Remove takes out just ours.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Antigravity);
        await service.AddMcpAsync(places, change!);
        var theirs = new JsonObject { ["aaa"] = AntigravityServer("/bin/true", "x") };
        _computer.Files[AntigravityFile] = Encoding.UTF8.GetBytes(Stringify(new JsonObject { ["mcpServers"] = new JsonObject
            { ["aaa"] = AntigravityServer("/bin/true", "x"), ["peguwire"] = AntigravityServer(places.Reporter) } }) + "\n");
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Antigravity));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Antigravity));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = theirs }) + "\n", _computer.Text(AntigravityFile));
    }

    [Fact]
    public async Task Antigravity_gets_its_server_into_the_list_agy_left_and_its_file_made_where_missing()
    {
        var places = await Places();
        var service = Service();
        _computer.Dirs.Add("/home/dev/.gemini/antigravity-cli");
        var ours = Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = AntigravityServer(places.Reporter) } }) + "\n";

        // What agy leaves when its last server is removed: ours goes in as agy would write it.
        const string left = "{\n  \"mcpServers\": {}\n}\n";
        _computer.Dirs.Add("/home/dev/.gemini/config");
        _computer.Files[AntigravityFile] = Encoding.UTF8.GetBytes(left);
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Antigravity);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(ours, _computer.Text(AntigravityFile));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Antigravity));
        Assert.Equal(left, _computer.Text(AntigravityFile));

        // No file and no config folder: both made, both taken out again.
        _computer.Files.Remove(AntigravityFile);
        _computer.Dirs.Remove("/home/dev/.gemini/config");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Antigravity);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(ours, _computer.Text(AntigravityFile));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Antigravity));
        Assert.Null(_computer.Text(AntigravityFile));
        Assert.Contains("rmdir '/home/dev/.gemini/config' 2>/dev/null; true", _computer.Shell);
    }

    [Fact]
    public async Task A_server_changed_since_it_was_added_is_not_removed()
    {
        var places = await Places();
        var service = Service();
        Write(Stringify(ClaudeFile()));
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
        await service.AddMcpAsync(places, change!);

        ClaudeRewrites(o => o["mcpServers"]!["peguwire"]!["env"] = new JsonObject { ["DEBUG"] = "1" });
        var edited = _computer.Text(File);

        Assert.Equal(McpState.Changed, await service.McpStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.Changed, await service.RemoveMcpAsync(places, SetupAgent.Claude));
        Assert.Equal(edited, _computer.Text(File));
    }

    [Fact]
    public async Task Claude_writing_while_the_change_is_shown_is_kept_unless_it_made_a_server_list_of_its_own()
    {
        var places = await Places();
        var service = Service();
        Write(Stringify(ClaudeFile()));
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);

        // A start of Claude Code while the dialog is open: kept, and ours added beside it.
        ClaudeRewrites(o => o["numStartups"] = 9);
        await service.AddMcpAsync(places, change!);
        var after = JsonNode.Parse(_computer.Text(File)!)!;
        Assert.Equal(9, (int)after["numStartups"]!);
        Assert.NotNull(after["mcpServers"]!["peguwire"]);
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Claude));

        // claude mcp add while it is open: its list goes last, ours would be a second list at the top. Refused, file as it was.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Claude);
        ClaudeRewrites(o => o["mcpServers"] = new JsonObject { ["github"] = new JsonObject { ["type"] = "http" } });
        var theirs = _computer.Text(File);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddMcpAsync(places, change!));
        Assert.Equal(theirs, _computer.Text(File));
        Assert.Null(_computer.Text(places.McpRecord(SetupAgent.Claude)));
    }

    // Gemini CLI: mcpServers in ~/.gemini/settings.json, as gemini mcp add writes it (0.73.0, 2026-12-25).

    const string GeminiFile = "/home/dev/.gemini/settings.json";

    /// <summary>Gemini's own file as seen: 2-space JSON, no last line end, and Peguwire's hooks set up beside it.</summary>
    static JsonObject GeminiOwn() => new()
    {
        ["security"] = new JsonObject { ["auth"] = new JsonObject { ["selectedType"] = "gemini-api-key" } },
        ["hooks"] = new JsonObject { ["AfterAgent"] = new JsonArray(new JsonObject { ["matcher"] = "*" }) },
    };

    void WriteGemini(string text) => _computer.Files[GeminiFile] = Encoding.UTF8.GetBytes(text);

    /// <summary>Gemini changing a setting: the file read, changed and written whole again (no last line end).</summary>
    void GeminiRewrites(Action<JsonObject> change)
    {
        var o = JsonNode.Parse(_computer.Text(GeminiFile)!, documentOptions: new() { CommentHandling = JsonCommentHandling.Skip })!.AsObject();
        change(o);
        WriteGemini(Stringify(o));
    }

    [Fact]
    public async Task Gemini_gets_the_server_as_gemini_mcp_add_writes_it_kept_through_its_rewrites_and_removed_byte_for_byte()
    {
        var places = await Places();
        var service = Service();
        WriteGemini(Stringify(GeminiOwn()));
        Assert.Equal(GeminiFile, places.McpFile(SetupAgent.Gemini));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Gemini));

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Gemini);
        await service.AddMcpAsync(places, change!);
        var added = _computer.Text(GeminiFile)!;
        Assert.StartsWith("{\n  \"mcpServers\": {\n    \"peguwire\": {\n      \"command\": \"" + places.Reporter + "\",\n      \"args\": [\n        \"mcp\"\n      ]\n    }\n  },\n  \"security\"", added);
        Assert.Equal(Stringify(JsonNode.Parse(added)!), added); // as Gemini would write it: its rewrite changes nothing
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Gemini));

        // gemini mcp add puts another server after ours, and a theme is chosen: ours still there as written.
        GeminiRewrites(o =>
        {
            o["mcpServers"]!.AsObject()["probe"] = new JsonObject { ["command"] = "/bin/true", ["args"] = new JsonArray("x") };
            o["ui"] = new JsonObject { ["theme"] = "Default" };
        });
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Gemini));

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Gemini));
        // Gemini's own server stays in the list Peguwire made; the list keeps its place, first.
        var expected = new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = new JsonObject { ["command"] = "/bin/true", ["args"] = new JsonArray("x") } } };
        foreach (var (key, value) in GeminiOwn())
            expected[key] = value!.DeepClone();
        expected["ui"] = new JsonObject { ["theme"] = "Default" };
        var removed = _computer.Text(GeminiFile)!;
        Assert.Equal(Stringify(expected), removed);
        Assert.Contains("\"hooks\"", removed); // the hooks beside it untouched
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Gemini));
    }

    [Fact]
    public async Task Qwen_gets_it_as_gemini_does_in_its_own_settings_beside_its_hooks()
    {
        var places = await Places();
        var service = Service();
        const string qwen = "/home/dev/.qwen/settings.json";
        Assert.Equal(qwen, places.McpFile(SetupAgent.Qwen));
        var own = Stringify(GeminiOwn());
        _computer.Files[qwen] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Qwen);
        await service.AddMcpAsync(places, change!);
        var added = _computer.Text(qwen)!;
        Assert.StartsWith("{\n  \"mcpServers\": {\n    \"peguwire\": {\n      \"command\": \"" + places.Reporter + "\",\n      \"args\": [", added);
        Assert.Equal(Stringify(JsonNode.Parse(added)!), added);
        Assert.Null(_computer.Text(GeminiFile)); // never Gemini's file
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Qwen));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Qwen));
        Assert.Equal(own, _computer.Text(qwen));
    }

    [Fact]
    public async Task Gemini_comments_are_kept_and_a_server_of_that_name_is_left_alone()
    {
        var places = await Places();
        var service = Service();
        var commented = "{\n  // mine\n  \"security\": {\n    \"auth\": {\n      \"selectedType\": \"gemini-api-key\"\n    }\n  }\n}";
        WriteGemini(commented);
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Gemini);
        await service.AddMcpAsync(places, change!);
        Assert.Contains("// mine", _computer.Text(GeminiFile));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Gemini));
        Assert.Equal(commented, _computer.Text(GeminiFile));

        var other = GeminiOwn();
        other["mcpServers"] = new JsonObject { ["peguwire"] = new JsonObject { ["command"] = "/opt/other/peguwire", ["args"] = new JsonArray("mcp") } };
        WriteGemini(Stringify(other));
        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.Gemini));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Gemini)).Problem);

        _computer.Files.Remove(GeminiFile);
        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.Gemini));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.Gemini)).Problem);
    }

    // OpenCode: mcp in ~/.config/opencode/opencode.jsonc (or opencode.json), edited in place by opencode mcp add (1.19.6, 2026-12-25).

    const string OpenCodeFile = "/home/dev/.config/opencode/opencode.jsonc";

    const string OpenCodeOwn = "{\n  // mine\n  \"$schema\": \"https://opencode.ai/config.json\"\n}";

    void WriteOpenCode(string text, string path = OpenCodeFile) => _computer.Files[path] = Encoding.UTF8.GetBytes(text);

    /// <summary>A local server as <c>opencode mcp add</c> writes one, at the list's member indent.</summary>
    static string OpenCodeServer(string name, string command) =>
        $"\"{name}\": {{\n      \"type\": \"local\",\n      \"command\": [\n        \"{command}\",\n        \"mcp\"\n      ]\n    }}";

    [Fact]
    public async Task OpenCode_gets_the_server_as_opencode_mcp_add_writes_it_and_keeps_the_servers_it_adds_beside_it()
    {
        var places = await Places();
        var service = Service();
        WriteOpenCode(OpenCodeOwn);
        Assert.Equal(OpenCodeFile, places.McpFile(SetupAgent.OpenCode));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.OpenCode));

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.OpenCode);
        await service.AddMcpAsync(places, change!);
        var ours = "  \"mcp\": {\n    " + OpenCodeServer("peguwire", places.Reporter) + "\n  },";
        Assert.Equal("{\n" + ours + "\n  // mine\n  \"$schema\": \"https://opencode.ai/config.json\"\n}", _computer.Text(OpenCodeFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.OpenCode));

        // Remove right away: the file as it was, comment and all.
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.OpenCode));
        Assert.Equal(OpenCodeOwn, _computer.Text(OpenCodeFile));

        // opencode mcp add appends its own server to the list Peguwire made: Remove then takes out just ours.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.OpenCode);
        await service.AddMcpAsync(places, change!);
        var probe = OpenCodeServer("probe", "/bin/true");
        WriteOpenCode(_computer.Text(OpenCodeFile)!.Replace("\n    }\n  },", "\n    },\n    " + probe + "\n  },"));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.OpenCode));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.OpenCode));
        Assert.Equal("{\n  \"mcp\": {\n    " + probe + "\n  },\n  // mine\n  \"$schema\": \"https://opencode.ai/config.json\"\n}", _computer.Text(OpenCodeFile));
    }

    [Fact]
    public async Task Kilo_gets_it_as_opencode_does_in_its_own_kilo_jsonc_or_kilo_json()
    {
        var places = await Places();
        var service = Service();
        const string jsonc = "/home/dev/.config/kilo/kilo.jsonc", json = "/home/dev/.config/kilo/kilo.json";
        const string own = "{\n  \"$schema\": \"https://app.kilo.ai/config.json\"\n}";
        Assert.Equal(jsonc, places.McpFile(SetupAgent.Kilo));

        foreach (var path in new[] { jsonc, json })
        {
            _computer.Files.Remove(jsonc);
            WriteOpenCode(own, path);
            var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Kilo);
            Assert.Equal(path, change!.Path);
            await service.AddMcpAsync(places, change);
            Assert.Equal("{\n  \"mcp\": {\n    " + OpenCodeServer("peguwire", places.Reporter) + "\n  },\n  \"$schema\": \"https://app.kilo.ai/config.json\"\n}",
                _computer.Text(path));
            Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Kilo));
            Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Kilo));
            Assert.Equal(own, _computer.Text(path));
        }
        Assert.Null(_computer.Text("/home/dev/.config/opencode/opencode.jsonc")); // never OpenCode's file
    }

    [Fact]
    public async Task OpenCode_reads_opencode_json_where_that_is_its_file_and_leaves_a_server_of_that_name_alone()
    {
        var places = await Places();
        var service = Service();
        const string json = "/home/dev/.config/opencode/opencode.json";

        // Neither file: OpenCode never started.
        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.OpenCode));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.OpenCode)).Problem);

        // Only opencode.json: that is where it goes, and where Remove takes it from.
        WriteOpenCode("{\n  \"theme\": \"opencode\"\n}\n", json);
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.OpenCode);
        Assert.Equal(json, change!.Path);
        await service.AddMcpAsync(places, change);
        Assert.Contains("\"peguwire\"", _computer.Text(json));
        Assert.Null(_computer.Text(OpenCodeFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.OpenCode));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.OpenCode));
        Assert.Equal("{\n  \"theme\": \"opencode\"\n}\n", _computer.Text(json));

        // A peguwire server running something else is theirs; one running this program, added by hand, is too.
        WriteOpenCode("{\n  \"mcp\": {\n    " + OpenCodeServer("peguwire", "/opt/other/peguwire") + "\n  }\n}");
        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.OpenCode));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.OpenCode)).Problem);
        WriteOpenCode("{\n  \"mcp\": {\n    " + OpenCodeServer("peguwire", places.Reporter) + "\n  }\n}");
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.OpenCode)).Problem);
    }

    // Copilot CLI: mcpServers in ~/.copilot/mcp-config.json, which copilot mcp add makes and rewrites whole (1.0.125, 2026-12-26).

    const string CopilotFile = "/home/dev/.copilot-x/mcp-config.json"; // the fake computer's $COPILOT_HOME

    /// <summary>A local server as <c>copilot mcp add</c> writes one: tools, type, command, args.</summary>
    static JsonObject CopilotServer(string command) => new()
    {
        ["tools"] = new JsonArray("*"), ["type"] = "local", ["command"] = command, ["args"] = new JsonArray("mcp"),
    };

    /// <summary>Copilot adding a server: the file read and written whole again, with a last line end.</summary>
    void CopilotRewrites(Action<JsonObject> change)
    {
        var o = JsonNode.Parse(_computer.Text(CopilotFile)!)!.AsObject();
        change(o);
        _computer.Files[CopilotFile] = Encoding.UTF8.GetBytes(Stringify(o) + "\n");
    }

    [Fact]
    public async Task Copilot_has_no_file_until_a_first_server_so_peguwire_makes_it_as_copilot_would_and_deletes_it_again()
    {
        var places = await Places();
        var service = Service();
        Assert.Equal(CopilotFile, places.McpFile(SetupAgent.Copilot));

        // No Copilot folder: Copilot is not there.
        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.Copilot));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.Copilot)).Problem);

        _computer.Dirs.Add("/home/dev/.copilot-x"); // Copilot is there: its folder
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Copilot));
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Copilot);
        Assert.Null(change!.Change.Before);
        await service.AddMcpAsync(places, change);
        var made = _computer.Text(CopilotFile)!;
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = CopilotServer(places.Reporter) } }) + "\n", made);
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Copilot));

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Copilot));
        Assert.Null(_computer.Text(CopilotFile)); // not there before, not there after
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Copilot));

        // Copilot adds a server of its own to the file Peguwire made: Remove takes out just ours, and the file stays.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Copilot);
        await service.AddMcpAsync(places, change!);
        CopilotRewrites(o => o["mcpServers"]!.AsObject()["probe"] = CopilotServer("/bin/true"));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Copilot));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Copilot));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = CopilotServer("/bin/true") } }) + "\n", _computer.Text(CopilotFile));
    }

    [Fact]
    public async Task Into_copilots_own_file_kept_through_its_rewrites_and_removed_byte_for_byte()
    {
        var places = await Places();
        var service = Service();
        var theirs = Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = CopilotServer("/bin/true") } }) + "\n";
        _computer.Files[CopilotFile] = Encoding.UTF8.GetBytes(theirs);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Copilot);
        await service.AddMcpAsync(places, change!);
        var added = _computer.Text(CopilotFile)!;
        Assert.Equal(Stringify(JsonNode.Parse(added)!) + "\n", added); // as Copilot writes it: its rewrite changes nothing
        CopilotRewrites(o => o["other"] = 1);
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Copilot));

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Copilot));
        var expected = JsonNode.Parse(theirs)!.AsObject();
        expected["other"] = 1;
        Assert.Equal(Stringify(expected) + "\n", _computer.Text(CopilotFile));

        // A peguwire server that is not this program: theirs.
        _computer.Files[CopilotFile] = Encoding.UTF8.GetBytes(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = CopilotServer("/opt/other/peguwire") } }) + "\n");
        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.Copilot));
    }

    [Fact]
    public async Task Droid_gets_a_file_made_as_droid_makes_it_kept_through_its_rewrite_and_deleted_again()
    {
        var places = await Places();
        var service = Service();
        const string droid = "/home/dev/.factory/mcp.json";
        Assert.Equal(droid, places.McpFile(SetupAgent.Droid));
        _computer.Dirs.Add("/home/dev/.factory");
        static JsonObject Server(string command) => new()
        {
            ["type"] = "stdio", ["command"] = command, ["args"] = new JsonArray("mcp"), ["disabled"] = false,
        };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Droid);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }), _computer.Text(droid));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Droid));
        Assert.Null(_computer.Text(droid));

        // droid mcp add: the file written whole again, its server after ours. Remove takes out just ours.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Droid);
        await service.AddMcpAsync(places, change!);
        var o = JsonNode.Parse(_computer.Text(droid)!)!.AsObject();
        o["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        _computer.Files[droid] = Encoding.UTF8.GetBytes(Stringify(o));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Droid));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Droid));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = Server("/bin/true") } }), _computer.Text(droid));
    }

    [Fact]
    public async Task Cursor_gets_its_documented_file_or_a_server_first_in_the_one_it_has()
    {
        var places = await Places();
        var service = Service();
        const string cursor = "/home/dev/.cursor/mcp.json";
        Assert.Equal(cursor, places.McpFile(SetupAgent.Cursor));
        _computer.Dirs.Add("/home/dev/.cursor");
        static JsonObject Server(string command) => new() { ["command"] = command, ["args"] = new JsonArray("mcp") };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Cursor);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }) + "\n", _computer.Text(cursor));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Cursor));
        Assert.Null(_computer.Text(cursor));

        // A file of the person's own, comments and all: ours goes in first and comes out byte for byte.
        const string own = "{\n    // mine\n    \"mcpServers\": {\"probe\": {\"command\": \"/bin/true\"}}\n}";
        _computer.Files[cursor] = Encoding.UTF8.GetBytes(own);
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Cursor);
        await service.AddMcpAsync(places, change!);
        var added = _computer.Text(cursor)!;
        Assert.Contains("// mine", added);
        Assert.True(added.IndexOf("\"peguwire\"", StringComparison.Ordinal) < added.IndexOf("\"probe\"", StringComparison.Ordinal));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Cursor));
        Assert.Equal(own, _computer.Text(cursor));
    }

    [Fact]
    public async Task Pi_gets_its_server_first_written_as_its_own_rewrite_in_the_files_indent_writes_it()
    {
        var places = await Places();
        var service = Service();
        const string pi = "/home/dev/.pi/agent/mcp.json";
        Assert.Equal(pi, places.McpFile(SetupAgent.Pi));
        static JsonObject Server(string command) => new() { ["command"] = command, ["args"] = new JsonArray("mcp") };
        var four = new JsonSerializerOptions { WriteIndented = true, IndentSize = 4, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var own = new JsonObject { ["mcpServers"] = new JsonObject { ["radius"] = new JsonObject { ["url"] = "https://example.invalid/mcp" } }, ["other"] = 1 };
        var ownText = own.ToJsonString(four).Replace("\r\n", "\n") + "\n";
        _computer.Files[pi] = Encoding.UTF8.GetBytes(ownText);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Pi);
        await service.AddMcpAsync(places, change!);
        var added = _computer.Text(pi)!;
        Assert.Equal(JsonNode.Parse(added)!.ToJsonString(four).Replace("\r\n", "\n") + "\n", added); // as pi's rewrite would write it
        Assert.True(added.IndexOf("\"peguwire\"", StringComparison.Ordinal) < added.IndexOf("\"radius\"", StringComparison.Ordinal));
        Assert.True(JsonNode.DeepEquals(Server(places.Reporter), JsonNode.Parse(added)!["mcpServers"]!["peguwire"]));

        // pi mcp add: rewritten in the file's indent with its server last. Remove takes out just ours.
        var o = JsonNode.Parse(added)!.AsObject();
        o["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        _computer.Files[pi] = Encoding.UTF8.GetBytes(o.ToJsonString(four).Replace("\r\n", "\n") + "\n");
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Pi));
        own["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        Assert.Equal(own.ToJsonString(four).Replace("\r\n", "\n") + "\n", _computer.Text(pi));
    }

    [Fact]
    public async Task OpenHands_gets_a_file_as_its_own_dump_writes_it_kept_through_its_rewrite()
    {
        var places = await Places();
        var service = Service();
        const string openHands = "/home/dev/.openhands/mcp.json";
        Assert.Equal(openHands, places.McpFile(SetupAgent.OpenHands));
        _computer.Dirs.Add("/home/dev/.openhands");
        static JsonObject Server(string command) => new()
        {
            ["command"] = command, ["args"] = new JsonArray("mcp"), ["env"] = new JsonObject(), ["transport"] = "stdio",
            ["type"] = null, ["cwd"] = null, ["timeout"] = null, ["keep_alive"] = null, ["description"] = null,
            ["icon"] = null, ["authentication"] = null, ["enabled"] = true,
        };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.OpenHands);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }), _computer.Text(openHands));

        var o = JsonNode.Parse(_computer.Text(openHands)!)!.AsObject();
        o["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        _computer.Files[openHands] = Encoding.UTF8.GetBytes(Stringify(o));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.OpenHands));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.OpenHands));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = Server("/bin/true") } }), _computer.Text(openHands));
    }

    [Fact]
    public async Task Junie_gets_its_documented_file_in_a_folder_made_for_it_and_both_taken_out_again()
    {
        var places = await Places();
        var service = Service();
        const string junie = "/home/dev/.junie/mcp/mcp.json";
        Assert.Equal(junie, places.McpFile(SetupAgent.Junie));
        _computer.Dirs.Add("/home/dev/.junie");
        static JsonObject Server(string command) => new() { ["command"] = command, ["args"] = new JsonArray("mcp") };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Junie);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }) + "\n", _computer.Text(junie));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Junie));
        Assert.Null(_computer.Text(junie));
        Assert.Contains("rmdir '/home/dev/.junie/mcp' 2>/dev/null; true", _computer.Shell);
        Assert.DoesNotContain(_computer.Shell, s => s.Contains("rmdir '/home/dev/.junie'", StringComparison.Ordinal));

        // The folder was there already: Remove deletes the file and leaves the folder.
        _computer.Shell.Clear();
        _computer.Dirs.Add("/home/dev/.junie/mcp");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Junie);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Junie));
        Assert.Null(_computer.Text(junie));
        Assert.DoesNotContain(_computer.Shell, s => s.StartsWith("rmdir", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Kimi_gets_its_documented_file_or_its_server_first_in_the_one_it_has()
    {
        var places = await Places();
        var service = Service();
        const string kimi = "/home/dev/.kimi-code/mcp.json";
        Assert.Equal(kimi, places.McpFile(SetupAgent.Kimi));
        const string own = "{\n  \"mcpServers\": {\n    \"filesystem\": {\n      \"command\": \"npx\"\n    }\n  }\n}\n";
        _computer.Files[kimi] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Kimi);
        await service.AddMcpAsync(places, change!);
        var added = JsonNode.Parse(_computer.Text(kimi)!)!["mcpServers"]!.AsObject();
        Assert.Equal(["peguwire", "filesystem"], added.Select(p => p.Key).ToArray());
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["command"] = places.Reporter, ["args"] = new JsonArray("mcp") }, added["peguwire"]));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Kimi));
        Assert.Equal(own, _computer.Text(kimi));
    }

    static string HermesEntry(string name, string command, string arg) =>
        $"  {name}:\n    command: {command}\n    args:\n      - {arg}\n    enabled: true\n";

    const string HermesFile = "/home/dev/.hermes/config.yaml";

    [Fact]
    public async Task Hermes_gets_only_its_entrys_lines_comments_and_order_kept_and_removed_byte_for_byte()
    {
        var places = await Places();
        var service = Service();
        Assert.Equal(HermesFile, places.McpFile(SetupAgent.Hermes));
        const string own = "# Hermes\nmodel:\n  default: x  # mine\n\nterminal:\n  backend: local\n";
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(own + "mcp_servers:\n" + HermesEntry("peguwire", places.Reporter, "mcp"), _computer.Text(HermesFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Hermes));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Hermes)).Problem);
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Hermes));
        Assert.Equal(own, _computer.Text(HermesFile));

        // A file without a last line end.
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes("model: x");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        Assert.Equal("model: x\nmcp_servers:\n" + HermesEntry("peguwire", places.Reporter, "mcp"), change!.Change.After);
    }

    [Fact]
    public async Task Hermes_rewriting_its_file_keeps_ours_and_remove_takes_only_our_lines_and_the_key_when_alone()
    {
        var places = await Places();
        var service = Service();
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes("# Hermes\nmodel: x\n");
        var probe = HermesEntry("probe", "/bin/true", "x");

        // hermes mcp add: written whole, comments dropped, its server after ours. The key stays for it.
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        await service.AddMcpAsync(places, change!);
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes("model: x\nmcp_servers:\n" + HermesEntry("peguwire", places.Reporter, "mcp") + probe);
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Hermes));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Hermes));
        Assert.Equal("model: x\nmcp_servers:\n" + probe, _computer.Text(HermesFile));

        // Rewritten with ours alone (and a key after it): the key Peguwire added goes too.
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes("# Hermes\nmodel: x\n");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        await service.AddMcpAsync(places, change!);
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes("model: x\nmcp_servers:\n" + HermesEntry("peguwire", places.Reporter, "mcp") + "toolsets:\n- web\n");
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Hermes));
        Assert.Equal("model: x\ntoolsets:\n- web\n", _computer.Text(HermesFile));

        // Ours no longer there as written: left alone.
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        await service.AddMcpAsync(places, change!);
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes(_computer.Text(HermesFile)!.Replace("enabled: true", "enabled: false"));
        Assert.Equal(SetupProblem.Changed, await service.RemoveMcpAsync(places, SetupAgent.Hermes));
    }

    [Fact]
    public async Task Hermes_servers_already_there_get_ours_first_and_other_shapes_are_left_alone()
    {
        var places = await Places();
        var service = Service();
        var probe = HermesEntry("probe", "/bin/true", "x");
        var own = "model: x\nmcp_servers:\n  # theirs\n" + probe + "toolsets:\n- web\n";
        _computer.Files[HermesFile] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Hermes);
        await service.AddMcpAsync(places, change!);
        Assert.Equal("model: x\nmcp_servers:\n" + HermesEntry("peguwire", places.Reporter, "mcp") + "  # theirs\n" + probe + "toolsets:\n- web\n", _computer.Text(HermesFile));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Hermes));
        Assert.Equal(own, _computer.Text(HermesFile));

        foreach (var (text, problem) in new[]
        {
            ("mcp_servers: {}\n", SetupProblem.HooksInAnotherShape),
            ("mcp_servers:\n    probe:\n      command: /bin/true\n", SetupProblem.HooksInAnotherShape),
            ("mcp_servers:\n  probe: {}\nmcp_servers:\n  x: {}\n", SetupProblem.HooksInAnotherShape),
            ("mcp_servers:\n" + HermesEntry("peguwire", "/opt/other/peguwire", "mcp"), SetupProblem.NotOurs),
        })
        {
            _computer.Files[HermesFile] = Encoding.UTF8.GetBytes(text);
            Assert.Equal(problem, (await service.PlanMcpAsync(places, SetupAgent.Hermes)).Problem);
        }
    }

    [Fact]
    public async Task Goose_gets_its_extension_first_as_goose_configure_writes_one_kept_through_its_rewrite()
    {
        var places = await Places();
        var service = Service();
        const string goose = "/home/dev/.config/goose/config.yaml";
        Assert.Equal(goose, places.McpFile(SetupAgent.Goose));
        static string Entry(string name, string command) =>
            $"  {name}:\n    enabled: true\n    type: stdio\n    name: {name}\n    description: Peguwire layout tools\n    cmd: {command}\n"
            + "    args:\n    - mcp\n    envs: {}\n    env_keys: []\n    timeout: 300\n    cwd: null\n    bundled: null\n";
        const string developer = "  developer:\n    enabled: true\n    type: builtin\n    bundled: true\n";
        const string own = "extensions:\n" + developer + "providers:\n  google:\n    enabled: true\n";
        _computer.Files[goose] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Goose);
        await service.AddMcpAsync(places, change!);
        Assert.Equal("extensions:\n" + Entry("peguwire", places.Reporter) + developer + "providers:\n  google:\n    enabled: true\n", _computer.Text(goose));

        // goose configure adds one at the end of the map: Remove takes out just ours, the key stays.
        _computer.Files[goose] = Encoding.UTF8.GetBytes("extensions:\n" + Entry("peguwire", places.Reporter) + developer + Entry("probe", "/bin/true") + "providers:\n  google:\n    enabled: true\n");
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Goose));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Goose));
        Assert.Equal("extensions:\n" + developer + Entry("probe", "/bin/true") + "providers:\n  google:\n    enabled: true\n", _computer.Text(goose));
    }

    [Fact]
    public async Task Kiro_gets_a_file_made_as_kiro_makes_it_and_deleted_again()
    {
        var places = await Places();
        var service = Service();
        const string kiro = "/home/dev/.kiro/settings/mcp.json";
        Assert.Equal(kiro, places.McpFile(SetupAgent.Kiro));
        _computer.Dirs.Add("/home/dev/.kiro");
        static JsonObject Server(string command) => new()
        {
            ["command"] = command, ["args"] = new JsonArray("mcp"), ["env"] = new JsonObject(),
        };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Kiro);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }), _computer.Text(kiro));

        // kiro-cli mcp add: written whole again, its server after ours. Remove takes out just ours.
        var o = JsonNode.Parse(_computer.Text(kiro)!)!.AsObject();
        o["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        _computer.Files[kiro] = Encoding.UTF8.GetBytes(Stringify(o));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Kiro));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Kiro));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = Server("/bin/true") } }), _computer.Text(kiro));

        // Alone again: Remove deletes the file Peguwire made.
        _computer.Files.Remove(kiro);
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Kiro);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Kiro));
        Assert.Null(_computer.Text(kiro));
    }

    [Fact]
    public async Task Cline_gets_its_server_under_transport_in_a_file_made_as_cline_makes_it()
    {
        var places = await Places();
        var service = Service();
        const string cline = "/home/dev/.cline/data/settings/cline_mcp_settings.json";
        Assert.Equal(cline, places.McpFile(SetupAgent.Cline));
        _computer.Dirs.Add("/home/dev/.cline");
        static JsonObject Server(string command) => new()
        {
            ["transport"] = new JsonObject { ["type"] = "stdio", ["command"] = command, ["args"] = new JsonArray("mcp") },
        };

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Cline);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server(places.Reporter) } }) + "\n", _computer.Text(cline));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Cline)).Problem); // ours, found under transport

        // cline mcp add: written whole again, its server after ours. Remove takes out just ours.
        var o = JsonNode.Parse(_computer.Text(cline)!)!.AsObject();
        o["mcpServers"]!.AsObject()["probe"] = Server("/bin/true");
        _computer.Files[cline] = Encoding.UTF8.GetBytes(Stringify(o) + "\n");
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Cline));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Cline));
        Assert.Equal(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = Server("/bin/true") } }) + "\n", _computer.Text(cline));

        // Another program under that name: theirs.
        _computer.Files[cline] = Encoding.UTF8.GetBytes(Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["peguwire"] = Server("/opt/other/peguwire") } }) + "\n");
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Cline)).Problem);
    }

    [Fact]
    public async Task A_copilot_file_made_while_peguwires_was_shown_is_left_as_it_is()
    {
        var places = await Places();
        var service = Service();
        _computer.Dirs.Add("/home/dev/.copilot-x"); // Copilot is there: its folder
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Copilot);

        var theirs = Stringify(new JsonObject { ["mcpServers"] = new JsonObject { ["probe"] = CopilotServer("/bin/true") } }) + "\n";
        _computer.Files[CopilotFile] = Encoding.UTF8.GetBytes(theirs);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddMcpAsync(places, change!));
        Assert.Equal(theirs, _computer.Text(CopilotFile));
        Assert.Null(_computer.Text(places.McpRecord(SetupAgent.Copilot)));
    }

    // Codex: [mcp_servers.peguwire] appended to config.toml, as codex mcp add writes it (0.172.0, 2026-12-25).

    const string CodexFile = "/home/dev/.codex/config.toml";

    const string CodexOwn = "[tui]\nscreen_reader_detection_done = true\n\n[projects.\"/home/dev/src\"]\ntrust_level = \"trusted\"\n";

    void WriteCodex(string text) => _computer.Files[CodexFile] = Encoding.UTF8.GetBytes(text);

    /// <summary>What <c>codex mcp add</c> appends for a server.</summary>
    static string CodexServer(string name, string command, string args) => $"\n[mcp_servers.{name}]\ncommand = \"{command}\"\nargs = [{args}]\n";

    [Fact]
    public async Task Codex_gets_the_table_codex_mcp_add_would_write_kept_through_its_own_writes_and_removed_byte_for_byte()
    {
        var places = await Places();
        var service = Service();
        WriteCodex(CodexOwn);
        Assert.Equal(CodexFile, places.McpFile(SetupAgent.Codex));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Codex));

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Codex);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(CodexOwn + CodexServer("peguwire", places.Reporter, "\"mcp\""), _computer.Text(CodexFile));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Codex));

        // Codex adds a server and trusts a folder after ours: still there as written.
        WriteCodex(_computer.Text(CodexFile) + CodexServer("probe", "/bin/true", "\"x\"") + "\n[projects.\"/tmp/w\"]\ntrust_level = \"trusted\"\n");
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Codex));

        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Codex));
        Assert.Equal(CodexOwn + CodexServer("probe", "/bin/true", "\"x\"") + "\n[projects.\"/tmp/w\"]\ntrust_level = \"trusted\"\n", _computer.Text(CodexFile));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Codex));

        // A file without a last line end, and an empty one.
        WriteCodex("model = \"o4\"");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Codex);
        Assert.Equal("model = \"o4\"\n" + CodexServer("peguwire", places.Reporter, "\"mcp\""), change!.Change.After);
        WriteCodex("");
        (change, _) = await service.PlanMcpAsync(places, SetupAgent.Codex);
        Assert.Equal(CodexServer("peguwire", places.Reporter, "\"mcp\"")[1..], change!.Change.After);
    }

    [Fact]
    public async Task Grok_gets_codexs_table_enabled_kept_through_its_rewrite_and_removed()
    {
        var places = await Places();
        var service = Service();
        const string grok = "/home/dev/.grok/config.toml";
        Assert.Equal(grok, places.McpFile(SetupAgent.Grok));
        static string Server(string name, string command, string args) => $"\n[mcp_servers.{name}]\ncommand = \"{command}\"\nargs = [{args}]\nenabled = true\n";
        const string own = "[cli]\nmodel = \"grok-4\"\n";
        _computer.Files[grok] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Grok);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(own + Server("peguwire", places.Reporter, "\"mcp\""), _computer.Text(grok));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Grok)).Problem);

        // grok mcp add: written whole again, its server after ours. Remove takes out just ours.
        _computer.Files[grok] = Encoding.UTF8.GetBytes(_computer.Text(grok) + Server("probe", "/bin/true", "\"x\""));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Grok));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Grok));
        Assert.Equal(own + Server("probe", "/bin/true", "\"x\""), _computer.Text(grok));

        // Ours turned off by hand is not ours any more.
        _computer.Files[grok] = Encoding.UTF8.GetBytes(own + Server("peguwire", places.Reporter, "\"mcp\"").Replace("true", "false"));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Grok)).Problem);
    }

    static string VibeServer(string name, string command, string args) =>
        $"\n[[mcp_servers]]\nname = \"{name}\"\ntransport = \"stdio\"\ncommand = \"{command}\"\nargs = [\n{args}]\n";

    [Fact]
    public async Task Vibe_gets_an_entry_as_vibe_mcp_add_appends_one_and_its_own_after_it_stay()
    {
        var places = await Places();
        var service = Service();
        const string vibe = "/home/dev/.vibe/config.toml";
        Assert.Equal(vibe, places.McpFile(SetupAgent.Vibe));
        const string own = "active_model = \"devstral\"\n";
        _computer.Files[vibe] = Encoding.UTF8.GetBytes(own);

        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Vibe);
        await service.AddMcpAsync(places, change!);
        Assert.Equal(own + VibeServer("peguwire", places.Reporter, "    \"mcp\",\n"), _computer.Text(vibe));
        Assert.Equal(McpState.Added, await service.McpStateAsync(places, SetupAgent.Vibe));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Vibe)).Problem);

        // vibe mcp add appends its own after ours: Remove takes out just ours.
        _computer.Files[vibe] = Encoding.UTF8.GetBytes(_computer.Text(vibe) + VibeServer("probe", "/bin/true", "    \"x\",\n"));
        Assert.Equal(SetupProblem.None, await service.RemoveMcpAsync(places, SetupAgent.Vibe));
        Assert.Equal(own + VibeServer("probe", "/bin/true", "    \"x\",\n"), _computer.Text(vibe));
        Assert.Equal(McpState.NotAdded, await service.McpStateAsync(places, SetupAgent.Vibe));

        // An entry of that name running something else, and mcp_servers written another way, are left alone.
        _computer.Files[vibe] = Encoding.UTF8.GetBytes(own + VibeServer("peguwire", "/opt/other/peguwire", "    \"mcp\",\n"));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Vibe)).Problem);
        _computer.Files[vibe] = Encoding.UTF8.GetBytes(own + "\n[mcp_servers.probe]\ncommand = \"/bin/true\"\n");
        Assert.Equal(SetupProblem.HooksInAnotherShape, (await service.PlanMcpAsync(places, SetupAgent.Vibe)).Problem);
        _computer.Files[vibe] = Encoding.UTF8.GetBytes("mcp_servers = []\n");
        Assert.Equal(SetupProblem.HooksInAnotherShape, (await service.PlanMcpAsync(places, SetupAgent.Vibe)).Problem);
    }

    [Fact]
    public async Task A_codex_server_of_that_name_or_one_written_another_way_is_left_alone()
    {
        var places = await Places();
        var service = Service();

        WriteCodex(CodexOwn + CodexServer("peguwire", "/opt/other/peguwire", "\"mcp\""));
        Assert.Equal(McpState.Theirs, await service.McpStateAsync(places, SetupAgent.Codex));
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);

        WriteCodex(CodexOwn + CodexServer("peguwire", places.Reporter, "\"mcp\""));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);

        // Ours, but with more in it (an env table): not as Peguwire writes it, so not ours.
        WriteCodex(CodexOwn + CodexServer("peguwire", places.Reporter, "\"mcp\"") + "\n[mcp_servers.peguwire.env]\nDEBUG = \"1\"\n");
        Assert.Equal(SetupProblem.NotOurs, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);

        foreach (var other in new[]
        {
            "mcp_servers = { github = { command = \"gh\" } }\n",                     // an inline list: a table beside it is invalid
            "mcp_servers.peguwire.command = \"/opt/x\"\n",                          // the server as dotted keys
            "[mcp_servers]\npeguwire = { command = \"/opt/x\", args = [\"mcp\"] }\n", // as an inline table
            "[[mcp_servers]]\nname = \"github\"\n",                                  // an array of tables: a table beside it is invalid
        })
        {
            WriteCodex(other + "\n" + CodexOwn);
            Assert.Equal(SetupProblem.HooksInAnotherShape, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);
        }

        // Another server, and one whose name only starts like ours: fine.
        WriteCodex(CodexOwn + CodexServer("peguwire2", "/bin/true", "") + CodexServer("github", "gh", "\"mcp\""));
        Assert.Equal(SetupProblem.None, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);

        _computer.Files.Remove(CodexFile);
        Assert.Equal(McpState.NotFound, await service.McpStateAsync(places, SetupAgent.Codex));
        Assert.Equal(SetupProblem.Unreadable, (await service.PlanMcpAsync(places, SetupAgent.Codex)).Problem);
    }

    [Fact]
    public async Task A_peguwire_server_codex_added_while_the_change_was_shown_makes_the_add_fail_and_leaves_the_file_as_it_was()
    {
        var places = await Places();
        var service = Service();
        WriteCodex(CodexOwn);
        var (change, _) = await service.PlanMcpAsync(places, SetupAgent.Codex);

        WriteCodex(CodexOwn + CodexServer("peguwire", "/opt/other/peguwire", "\"mcp\""));
        var theirs = _computer.Text(CodexFile);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddMcpAsync(places, change!));
        Assert.Equal(theirs, _computer.Text(CodexFile));
        Assert.Null(_computer.Text(places.McpRecord(SetupAgent.Codex)));
    }
}
