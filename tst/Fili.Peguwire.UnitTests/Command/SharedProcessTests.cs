using Fili.Peguwire.Agents;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>
/// Hermes' gateway and Cline's hub run every client's hooks in one process, with the environment of the
/// terminal that started it: the terminal is the one running the agent, never the inherited one.
/// </summary>
public sealed class SharedProcessTests
{
    const string Hermes = "local-0b1c2d3e4f5a6b7c8d9e0f1a2b3c4d5e6f7a8b9c0d1e2f3a4b5c6d7e8f9a0b1c";

    [Fact]
    public void A_hermes_turn_labels_the_terminal_running_hermes_and_leaves_its_state_to_hermes()
    {
        var (store, labels, status) = (new FakeStore(), new FakeLabels(), new FakeStatus());
        var finder = new FakeFinder(new ClientTerminal("t9", 4242));
        var reporter = new Reporter(new FakeFiles { ProjectId = "p-of-the-gateway" }, store, labels, status, finder: finder);

        reporter.Report(Reporter.Adapters["hermes"], Call.Of("pre_llm_call", $$$"""{"session_id":"{{{Hermes}}}","extra":{}}""", now: 10));
        reporter.Report(Reporter.Adapters["hermes"], Call.Of("on_session_end", $$$"""{"session_id":"{{{Hermes}}}","extra":{"completed":true}}""", now: 20));

        Assert.All(labels.Set, l => Assert.Equal("t9", l.Terminal));
        Assert.NotEmpty(labels.Set);
        var r = store.Records["scratch-t9"];
        Assert.Equal((Hermes, 1, (string?)null), (r.Session, r.Turns, r.Project));
        Assert.False(store.Records.ContainsKey("scratch-t7"));
        Assert.Empty(status.Written);
        Assert.Equal(["hermes@", "hermes@"], finder.Asked);
    }

    [Fact]
    public void A_cline_turn_is_told_to_the_terminal_running_cline_in_its_folder()
    {
        var (store, labels, status) = (new FakeStore(), new FakeLabels(), new FakeStatus());
        var finder = new FakeFinder(new ClientTerminal("t9", 4242));

        new Reporter(new FakeFiles(), store, labels, status, finder: finder).Report(Reporter.Adapters["cline"], Call.Of("TaskStart",
            """{"sessionContext":{"rootSessionId":"1797083029470_4eeqf"},"workspaceInfo":{"rootPath":"/home/dev/capa"}}"""));

        Assert.Equal("t9", Assert.Single(labels.Set).Terminal);
        Assert.Equal("1797083029470_4eeqf", store.Records["scratch-t9"].Session);
        Assert.Equal(["4242:working//cline"], status.Written);
        Assert.Equal(["cline@/home/dev/capa"], finder.Asked);
    }

    [Fact]
    public void A_shared_call_whose_terminal_is_not_found_reports_nothing()
    {
        var (store, labels, status) = (new FakeStore(), new FakeLabels(), new FakeStatus());

        new Reporter(new FakeFiles(), store, labels, status, finder: new FakeFinder(null)).Report(Reporter.Adapters["cline"],
            Call.Of("TaskStart", """{"sessionContext":{"rootSessionId":"1797083029470_4eeqf"}}"""));

        Assert.Empty(store.Records);
        Assert.Empty(labels.Set);
        Assert.Empty(status.Written);
    }

    [Fact]
    public void An_agent_in_its_own_terminal_is_never_looked_up()
    {
        var finder = new FakeFinder(new ClientTerminal("t9", 4242));
        var labels = new FakeLabels();

        new Reporter(new FakeFiles(), new FakeStore(), labels, new FakeStatus(), finder: finder)
            .Report(new HookAgentAdapter("qwen"), Call.Of("UserPromptSubmit", """{"session_id":"s"}"""));

        Assert.Equal("t7", Assert.Single(labels.Set).Terminal);
        Assert.Empty(finder.Asked);
    }

    static readonly Dictionary<string, Foreground> Terminals = new()
    {
        ["ta"] = new(101, ["node", "/home/dev/.local/node/bin/cline"], "/home/dev/capa"),
        ["tb"] = new(102, ["node", "/home/dev/.local/node/bin/cline"], "/home/dev/capb/"),
        ["tc"] = new(103, ["bash"], "/home/dev/capa"),
        ["th"] = new(104, ["/home/dev/.hermes/hermes-agent/venv/bin/python", "/home/dev/.local/bin/hermes"], "/home/dev"),
    };

    static ClientTerminal? Pick(string agent, string? folder, params string[] live) =>
        ClientTerminals.Pick(agent, folder, live, a => Terminals.GetValueOrDefault(a));

    [Fact]
    public void The_one_terminal_running_the_agent_in_the_clients_folder_is_chosen()
    {
        Assert.Equal(new ClientTerminal("ta", 101), Pick("cline", "/home/dev/capa", "ta", "tb", "tc"));
        Assert.Equal(new ClientTerminal("tb", 102), Pick("cline", "/home/dev/capb", "ta", "tb", "tc"));
        Assert.Equal(new ClientTerminal("th", 104), Pick("hermes", null, "ta", "tb", "tc", "th"));
    }

    [Fact]
    public void Two_terminals_that_could_be_it_or_none_choose_nothing()
    {
        Assert.Null(Pick("cline", null, "ta", "tb"));
        Assert.Null(Pick("cline", "/home/dev/elsewhere", "ta", "tb", "tc"));
        Assert.Null(Pick("hermes", null, "ta", "tc"));
        Assert.Null(Pick("cline", "/home/dev/capa", "gone"));
    }

    [Fact]
    public void Past_the_most_terminals_looked_at_nothing_is_chosen()
    {
        var live = Enumerable.Range(0, ClientTerminals.MaxLooked).Select(i => $"x{i}").Append("ta").ToList();

        Assert.Null(ClientTerminals.Pick("cline", "/home/dev/capa", live, a => Terminals.GetValueOrDefault(a)));
        Assert.NotNull(ClientTerminals.Pick("cline", "/home/dev/capa", live.Skip(1).ToList(), a => Terminals.GetValueOrDefault(a)));
    }
}
