using System.Text;
using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Command.Mcp;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>The leases' MCP tools (design 39 §2): take, give and list run the verbs; a tool never waits.</summary>
public sealed class McpLeaseTests
{
    const long Now = 1_800_000_000_000;
    readonly MemoryLayoutCore _core = new();

    public McpLeaseTests()
    {
        _core.Terminals.Add(new Terminal { Address = "t1", State = "live" });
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

    LeasesDocument Leases => LeasesDocument.Parse(_core.Documents.TryGetValue(LeasesDocument.Name, out var d) ? d.Value : default);

    [Fact]
    public async Task A_lease_is_taken_refused_listed_and_given_back_through_tools()
    {
        var took = await Call("t1", "peguwire_lease_take", """{"lease":"stryker","ttl":"30m","min_free":"0.01"}""");
        Assert.False(took.IsError, took.Text);
        Assert.Equal($"{{\"lease\": \"stryker\", \"until\": {Now + 1_800_000}}}", took.Text);

        var tooLittle = await Call("t2", "peguwire_lease_take", """{"lease":"vm","ttl":"30m","min_free":"4096"}""");
        Assert.True(tooLittle.IsError);
        Assert.Contains("you asked for 4096", tooLittle.Text);

        var refused = await Call("t2", "peguwire_lease_take", """{"lease":"stryker","ttl":"30m"}""");
        Assert.True(refused.IsError);
        Assert.Contains("stryker is held by t1", refused.Text);
        Assert.Empty(Leases.Leases["stryker"].Queue);

        var listed = await Call("t2", "peguwire_lease", "{}");
        Assert.False(listed.IsError, listed.Text);
        Assert.Contains("\"holder\": \"t1\"", listed.Text);

        var given = await Call("t1", "peguwire_lease_give", """{"lease":"stryker"}""");
        Assert.False(given.IsError, given.Text);
        Assert.Null(Leases.HolderOf("stryker", Now));
    }

    [Theory]
    [InlineData("peguwire_lease_take", """{"lease":"stryker"}""")]
    [InlineData("peguwire_lease_take", """{"lease":"-x","ttl":"30m"}""")]
    [InlineData("peguwire_lease_take", """{"lease":"stryker","ttl":"--wait"}""")]
    [InlineData("peguwire_lease_take", """{"lease":"stryker","ttl":"30m","min_free":"-6"}""")]
    [InlineData("peguwire_lease_take", """{"lease":"stryker","ttl":"30m","wait":true}""")]
    [InlineData("peguwire_lease_give", """{}""")]
    public async Task Arguments_that_do_not_fit_are_refused_and_nothing_is_written(string tool, string arguments)
    {
        var outcome = await Call("t1", tool, arguments);

        Assert.True(outcome.IsError);
        Assert.Equal("peguwire: the arguments do not fit this tool.", outcome.Text);
        Assert.False(_core.Documents.ContainsKey(LeasesDocument.Name));
    }

    [Fact]
    public void Every_lease_tool_is_listed()
    {
        Assert.Contains("peguwire_lease_take", McpLayout.ToolNames);
        Assert.Contains("peguwire_lease_give", McpLayout.ToolNames);
        Assert.Contains("peguwire_lease", McpLayout.ToolNames);
    }
}
