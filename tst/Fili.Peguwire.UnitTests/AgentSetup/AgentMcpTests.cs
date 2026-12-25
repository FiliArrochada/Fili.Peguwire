using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Peguwire's MCP server added to Claude Code's own settings (D104): inserted only, removed byte for byte.</summary>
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
        Assert.Null(places.McpFile(SetupAgent.Codex)); // Claude Code first (D104)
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
}
