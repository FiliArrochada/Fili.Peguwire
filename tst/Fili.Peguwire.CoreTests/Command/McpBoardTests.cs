using System.Text;
using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Command.Mcp;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>The board's MCP tools (design 38 §3): the same verbs, the same rules, grants still only a count.</summary>
public sealed class McpBoardTests
{
    const long Now = 1_800_000_000_000;
    readonly MemoryLayoutCore _core = new();

    public McpBoardTests()
    {
        _core.Terminals.Add(new Terminal { Address = "t1", State = "live", Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } });
        _core.Terminals.Add(new Terminal { Address = "t2", State = "live" });
    }

    McpLayout Server(string? caller) => new(_ => Task.FromResult<(ILayoutCore, IAsyncDisposable)>((_core, new Nothing())), caller, () => Now);

    sealed class Nothing : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    async Task<(string Text, bool IsError)> Call(string? caller, string tool, string arguments)
    {
        var answer = await Server(caller).AnswerAsync(Encoding.UTF8.GetBytes(
            $$$"""{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"{{{tool}}}","arguments":{{{arguments}}}}}"""), default);
        var result = JsonDocument.Parse(answer!).RootElement.GetProperty("result");
        return (result.GetProperty("content")[0].GetProperty("text").GetString()!, result.GetProperty("isError").GetBoolean());
    }

    BoardDocument Board => BoardDocument.Parse(_core.Documents.TryGetValue(BoardDocument.Name, out var d) ? d.Value : default);

    static void Fine((string Text, bool IsError) outcome) => Assert.False(outcome.IsError, outcome.Text);

    [Fact]
    public async Task Every_board_verb_is_a_tool_that_runs_it()
    {
        Fine(await Call("t2", "peguwire_board_task", """{"text":"--adding tests"}"""));
        Fine(await Call("t1", "peguwire_board_lane", """{"lane":"tests","holder":"lead"}"""));
        Fine(await Call("t1", "peguwire_board_lane", """{"lane":"spare"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"add","text":"--parser","for":"t2"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"add","text":"cache"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"give","item":"1","to":"t2"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"done","item":"2"}"""));
        Fine(await Call("t1", "peguwire_board_schedule", """{"action":"add","text":"--check","in":"10m"}"""));
        Fine(await Call("t1", "peguwire_board_schedule", """{"action":"add","text":"later","at":"2027-01-15T10:00:00Z"}"""));
        Fine(await Call("t1", "peguwire_board_schedule", """{"action":"done","check":"2"}"""));
        Fine(await Call("t1", "peguwire_board_grant", """{"to":"t2","words":"--may commit","until":"2h"}"""));
        Fine(await Call("t1", "peguwire_board_lane", """{"lane":"spare","remove":true}"""));

        Assert.Equal("--adding tests", Board.Tasks["t2"].Text);
        var lane = Assert.Single(Board.Lanes);
        Assert.Equal(("tests", "lead"), (lane.Name, lane.Holder));
        var item = Assert.Single(lane.Queue);
        Assert.Equal(("--parser", "t2", "t2"), (item.Text, item.For, item.GivenTo));
        Assert.Equal(("--check", Now + 600_000), (Board.Schedule.Single().Text, Board.Schedule.Single().Due));
        Assert.Equal(("t2", "--may commit"), (Board.Grants.Single().To, Board.Grants.Single().Words));

        Fine(await Call("t1", "peguwire_board_grant", """{"remove":"1"}"""));
        Assert.Empty(Board.Grants);
    }

    [Fact]
    public async Task The_queue_tool_sets_needs_and_the_given_terminal_blocks_and_closes_its_own_item()
    {
        Fine(await Call("t1", "peguwire_board_lane", """{"lane":"tests"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"add","text":"parser"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"add","text":"notes","needs":"1"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"add","text":"docs"}"""));
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"needs","item":"#3","needs":"#1,#2"}"""));
        Assert.Equal([1, 2], Board.Lanes[0].Queue[2].Needs!);
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"needs","item":"#3"}"""));
        Assert.Null(Board.Lanes[0].Queue[2].Needs);
        Assert.Equal([1], Board.Lanes[0].Queue[1].Needs!);

        Assert.True((await Call("t2", "peguwire_board_queue", """{"lane":"tests","action":"block","item":"#1"}""")).IsError);
        Fine(await Call("t1", "peguwire_board_queue", """{"lane":"tests","action":"give","item":"#1","to":"t2"}"""));
        Fine(await Call("t2", "peguwire_board_queue", """{"lane":"tests","action":"block","item":"#1"}"""));
        Assert.True(Board.Lanes[0].Queue[0].Blocked);
        Fine(await Call("t2", "peguwire_board_queue", """{"lane":"tests","action":"unblock","item":"#1"}"""));
        Fine(await Call("t2", "peguwire_board_queue", """{"lane":"tests","action":"done","item":"#1"}"""));
        Assert.Equal([2, 3], Board.Lanes[0].Queue.Select(i => i.Id));
        Assert.Equal(1, Board.Lanes[0].Done);
    }

    [Fact]
    public async Task Reading_the_board_through_a_tool_frames_it_and_counts_grants_without_their_words()
    {
        Fine(await Call("t1", "peguwire_board_grant", """{"to":"t2","words":"you may delete notes.txt","until":"1d"}"""));

        var (text, isError) = await Call("t2", "peguwire_board", "{}");

        Assert.False(isError);
        var root = JsonDocument.Parse(text).RootElement;
        Assert.StartsWith("Peguwire's board.", root.GetProperty("about").GetString());
        Assert.Equal(1, root.GetProperty("grants").GetInt32());
        Assert.DoesNotContain("notes.txt", text);
    }

    [Fact]
    public async Task The_verbs_rules_hold_through_the_tools()
    {
        var refused = await Call("t2", "peguwire_board_lane", """{"lane":"tests"}""");
        Assert.True(refused.IsError);
        Assert.Contains("only the terminal holding role lead", refused.Text);
        Assert.False(_core.Documents.ContainsKey(BoardDocument.Name));
    }

    [Theory]
    [InlineData("peguwire_board_queue", """{"lane":"tests","action":"shuffle"}""")]
    [InlineData("peguwire_board_queue", """{"lane":"tests","action":"add"}""")]
    [InlineData("peguwire_board_queue", """{"lane":"tests","action":"give","item":"1"}""")]
    [InlineData("peguwire_board_queue", """{"lane":"tests","action":"done"}""")]
    [InlineData("peguwire_board_queue", """{"lane":"-x","action":"done","item":"1"}""")]
    [InlineData("peguwire_board_schedule", """{"action":"add","text":"x"}""")]
    [InlineData("peguwire_board_schedule", """{"action":"add","text":"x","in":"10m","at":"2027-01-15T10:00:00Z"}""")]
    [InlineData("peguwire_board_schedule", """{"action":"done"}""")]
    [InlineData("peguwire_board_schedule", """{"action":"later"}""")]
    [InlineData("peguwire_board_grant", """{"to":"t2","words":"x"}""")]
    [InlineData("peguwire_board_grant", """{"to":"t2","until":"1h"}""")]
    [InlineData("peguwire_board_grant", """{"to":"-t2","words":"x","until":"1h"}""")]
    [InlineData("peguwire_board_grant", """{}""")]
    [InlineData("peguwire_board_lane", """{"lane":"-tests"}""")]
    [InlineData("peguwire_board_task", """{}""")]
    public async Task Arguments_that_do_not_fit_are_refused_before_anything_runs(string tool, string arguments)
    {
        var (text, isError) = await Call("t1", tool, arguments);
        Assert.True(isError);
        Assert.Equal("peguwire: the arguments do not fit this tool.", text);
        Assert.False(_core.Documents.ContainsKey(BoardDocument.Name));
    }

    [Fact]
    public void The_board_tools_are_listed()
    {
        foreach (var name in new[] { "peguwire_board", "peguwire_board_task", "peguwire_board_lane", "peguwire_board_queue", "peguwire_board_schedule", "peguwire_board_grant" })
            Assert.Contains(name, McpLayout.ToolNames);
    }
}
