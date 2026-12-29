using System.Text;
using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Command.Mcp;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary><c>peguwire_ask</c> (design 39 Â§3): the ask verb as a tool, options one per line, the question kept for C19.</summary>
public sealed class McpAskTests
{
    const long Now = 1_800_000_000_000;
    readonly MemoryLayoutCore _core = new();
    readonly MemoryAskedQuestions _asked = new();

    public McpAskTests() => _core.Terminals.Add(new Terminal { Address = "t1", State = "live" });

    async Task<(string Text, bool IsError)> Call(string arguments)
    {
        var server = new McpLayout(_ => Task.FromResult<(ILayoutCore, IAsyncDisposable)>((_core, new Nothing())), "t1", () => Now, _asked);
        var answer = await server.AnswerAsync(Encoding.UTF8.GetBytes(
            $$$"""{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"peguwire_ask","arguments":{{{arguments}}}}}"""), default);
        var result = JsonDocument.Parse(answer!).RootElement.GetProperty("result");
        return (result.GetProperty("content")[0].GetProperty("text").GetString()!, result.GetProperty("isError").GetBoolean());
    }

    sealed class Nothing : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_question_is_asked_with_its_options_one_per_line_and_kept_for_its_answer()
    {
        var outcome = await Call("""{"question":"--which cache?","options":"Memory\r\n\n --disk \n","own":true}""");

        Assert.False(outcome.IsError, outcome.Text);
        var ask = _core.Asks.Asks["t1"];
        Assert.Equal(("--which cache?", true), (ask.Question, ask.Own));
        Assert.Equal(["Memory", "--disk"], ask.Options!);
        Assert.Equal("--which cache?", _asked.Get("t1")!.Question);   // the server's store, kept across calls
    }

    [Fact]
    public async Task Without_own_none_is_asked_and_one_option_is_refused()
    {
        Assert.False((await Call("""{"question":"Which?","options":"A\nB"}""")).IsError);
        Assert.Null(_core.Asks.Asks["t1"].Own);

        var one = await Call("""{"question":"Which?","options":"A"}""");
        Assert.True(one.IsError);
        Assert.StartsWith("peguwire: a question is one line", one.Text);
    }

    [Fact]
    public async Task A_question_without_options_does_not_fit()
    {
        var outcome = await Call("""{"question":"Which?"}""");

        Assert.True(outcome.IsError);
        Assert.Equal("peguwire: the arguments do not fit this tool.", outcome.Text);
        Assert.Contains("peguwire_ask", McpLayout.ToolNames);
    }
}
