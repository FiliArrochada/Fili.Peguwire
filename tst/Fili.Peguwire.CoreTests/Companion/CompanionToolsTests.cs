using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.UnitTests.Companion.Harness;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Peguwire's companion tools (design 29 phase 1; FR-22, 23, 30, 31, 34; NFR-6, 11).</summary>
public class CompanionToolsTests
{
    static readonly string[] Frozen =
    [
        "peguwire_agents", "peguwire_history", "peguwire_advice", "peguwire_usage_limits", "peguwire_notes",
        "peguwire_propose_start", "peguwire_propose_answer",
    ];

    static async Task<(JsonElement Body, bool IsError)> Call(CompanionTools tools, ToolId tool, string? args = null, CompanionTurn? turn = null)
    {
        JsonElement? given = args is null ? null : JsonDocument.Parse(args).RootElement;
        var result = await tools.CallAsync(tool, given, turn ?? Turn.Local(), TestContext.Current.CancellationToken);
        return (JsonDocument.Parse(result.Text).RootElement, result.IsError);
    }

    [Fact]
    public void TheOfferedSetTheAllowListAndTheCheckAreOneListOfSeven()
    {
        Assert.Equal(Frozen, ToolCatalog.Names);
        Assert.Equal(Frozen, ToolCatalog.All.Select(t => t.Name));
        Assert.Equal(Enum.GetValues<ToolId>(), ToolCatalog.All.Select(t => t.Id));
        Assert.Equal(Frozen.Select(n => "mcp__peguwire__" + n), ToolCatalog.AllowList);
        Assert.Equal(Frozen, new CompanionTools(new FakeData(), new CapturingLogger()).List.Select(t => t.Name));
    }

    [Fact]
    public void NoToolEndsRemovesStopsWritesEditsOrDeletes()
    {
        var verb = new Regex(@"\b(end|ends|ending|remove|removes|stop|stops|kill|kills|restart|write|writes|edit|edits|delete|deletes)\b", RegexOptions.IgnoreCase);
        foreach (var t in ToolCatalog.All)
        {
            var words = new List<string> { t.Name.Replace('_', ' '), t.Description };
            using var schema = JsonDocument.Parse(t.InputSchema);
            Assert.Equal("object", schema.RootElement.GetProperty("type").GetString());
            words.AddRange(schema.RootElement.GetProperty("properties").EnumerateObject().Select(p => p.Name));
            foreach (var w in words)
                Assert.False(verb.IsMatch(w), $"{t.Name}: {w}");
        }
    }

    [Theory]
    [InlineData(ToolId.ProposeStart, """{"computer":"core-a","task":"x"}""")]
    [InlineData(ToolId.ProposeAnswer, """{"terminal":"t1","text":"yes"}""")]
    [InlineData(ToolId.ProposeAnswer, null)]
    public async Task ProposalsRefuseWithTheSameTextAndReadNothing(ToolId tool, string? args)
    {
        var data = new FakeData();
        var tools = new CompanionTools(data, new CapturingLogger());
        var first = await tools.CallAsync(tool, args is null ? null : JsonDocument.Parse(args).RootElement, Turn.Local(), TestContext.Current.CancellationToken);
        var second = await tools.CallAsync(tool, null, Turn.Local(), TestContext.Current.CancellationToken);
        Assert.True(first.IsError);
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(CompanionTools.ProposalRefusal, JsonDocument.Parse(first.Text).RootElement.GetProperty("refused").GetString());
        Assert.Equal(0, data.Reads); // no plan stored, no core call: the data is never touched
    }

    [Theory]
    [InlineData(ToolId.Agents, """{"x":1}""")]                      // unknown field
    [InlineData(ToolId.Notes, """{"keywords":"KEYWORD_201"}""")]     // 201 characters
    [InlineData(ToolId.Notes, """{"keywords":"a\u001b[201~b"}""")]   // escape: the bracketed-paste end
    [InlineData(ToolId.History, """{"agent":"a b"}""")]              // not an id
    [InlineData(ToolId.History, """{"limit":21}""")]                 // over the cap
    [InlineData(ToolId.History, """{"limit":"5"}""")]                // wrong type
    [InlineData(ToolId.UsageLimits, """[1]""")]                      // not an object
    public async Task ArgumentsOutsideTheSchemaAreRefusedBeforeAnythingIsRead(ToolId tool, string args)
    {
        var data = new FakeData();
        var (body, isError) = await Call(new CompanionTools(data, new CapturingLogger()), tool, args.Replace("KEYWORD_201", new string('k', 201)));
        Assert.True(isError);
        Assert.True(body.TryGetProperty("problem", out _));
        Assert.Equal(0, data.Reads);
    }

    [Fact]
    public async Task ArgumentsWithinTheSchemaAreAnswered()
    {
        var data = new FakeData();
        var (_, isError) = await Call(new CompanionTools(data, new CapturingLogger()), ToolId.Notes, $$"""{"keywords":"{{new string('k', 200)}}"}""");
        Assert.False(isError);
        Assert.Equal(1, data.Reads);
    }

    [Fact]
    public async Task ResultsHoldAtMostTwentyItems()
    {
        var data = new FakeData();
        for (var i = 1; i <= 30; i++)
            data.Terminals.Add(FakeData.Agent(i));
        var (body, _) = await Call(new CompanionTools(data, new CapturingLogger()), ToolId.Agents);
        Assert.Equal(CompanionTools.MaxItems, body.GetProperty("items").GetArrayLength());
        Assert.True(body.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task ResultsHoldAtMostSixteenKibibytes()
    {
        var data = new FakeData();
        for (var i = 0; i < 10; i++)
            data.Notes.Add(new NoteSnapshot(new string('n', 3000), "typed", i));
        var result = await new CompanionTools(data, new CapturingLogger()).CallAsync(ToolId.Notes, null, Turn.Local(), TestContext.Current.CancellationToken);
        Assert.True(Encoding.UTF8.GetByteCount(result.Text) <= CompanionTools.MaxBytes);
        var body = JsonDocument.Parse(result.Text).RootElement;
        Assert.InRange(body.GetProperty("items").GetArrayLength(), 1, 9);
        Assert.True(body.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task ATerminalsCoreNameIsInNoResult()
    {
        const string canary = "CANARY-core-name-7f3a";
        var data = new FakeData();
        data.Terminals.Add(FakeData.Agent(3, core: canary));
        data.Terminals.Add(FakeData.Agent(4, core: canary, layout: "\u001b[201~", sheep: null));
        data.Advice.Add(new AdviceSnapshot("start-fresh", "t3", 5));
        var tools = new CompanionTools(data, new CapturingLogger());
        foreach (var tool in Enum.GetValues<ToolId>())
        {
            var result = await tools.CallAsync(tool, null, Turn.Local(), TestContext.Current.CancellationToken);
            Assert.DoesNotContain(canary, result.Text, StringComparison.Ordinal);
        }
        var (body, _) = await Call(tools, ToolId.Agents);
        Assert.Equal(["terminal 3", "terminal 4"], body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
    }

    [Theory]
    [InlineData("Build", null, "Build")]
    [InlineData(null, "Dolly", "Dolly")]
    [InlineData("bad‮name", "Dolly", "Dolly")]       // bidirectional override
    [InlineData("zero​width", null, "terminal 7")]    // zero-width space
    [InlineData("two\nlines", null, "terminal 7")]
    [InlineData("tag\U000E0041", null, "terminal 7")]      // tag character
    [InlineData("private", null, "terminal 7")]      // private use
    [InlineData("Café", null, "Café")]          // normalised (NFC)
    [InlineData("bonjour !", null, "bonjour !")] // French no-break space is ordinary
    public void ANameIsThePersonsAndPassesTheCharacterRule(string? layout, string? sheep, string expected) =>
        Assert.Equal(expected, SafeText.NameOf(FakeData.Agent(7, layout, sheep, core: "core")));

    [Fact]
    public void ANameIsCappedAtSixtyFourCharacters()
    {
        Assert.Equal(new string('a', 64), SafeText.NameOf(FakeData.Agent(1, new string('a', 100))));
        // Never inside a text element: a flag is 4 UTF-16 units, so after "a" 15 whole flags fit (61 units), not 15 and a part.
        var flags = "a" + string.Concat(Enumerable.Repeat("\U0001F1F5\U0001F1F9", 40));
        Assert.Equal("a" + string.Concat(Enumerable.Repeat("\U0001F1F5\U0001F1F9", 15)), SafeText.NameOf(FakeData.Agent(1, flags)));
    }

    [Fact]
    public async Task EveryResultIsMarkedUntrusted()
    {
        var data = new FakeData();
        data.Terminals.Add(FakeData.Agent(1));
        var tools = new CompanionTools(data, new CapturingLogger());
        foreach (var tool in Enum.GetValues<ToolId>())
            foreach (var args in new[] { null, """{"zz":1}""" })
            {
                var (body, _) = await Call(tools, tool, args);
                Assert.True(body.GetProperty("untrusted").GetBoolean(), tool.ToString());
                Assert.Equal(CompanionTools.About, body.GetProperty("about").GetString());
            }
    }

    [Fact]
    public async Task HistoryAndNotesThatMayNotLeaveSayNotShared()
    {
        var data = new FakeData();
        data.History.Add(new HistoryEntry { Agent = "claude", Session = "s1", Start = 1, End = 2, Turns = 1 });
        data.Notes.Add(new NoteSnapshot("a note", "typed", 1));
        var tools = new CompanionTools(data, new CapturingLogger());
        foreach (var tool in new[] { ToolId.History, ToolId.Notes })
        {
            var (body, isError) = await Call(tools, tool, turn: Turn.NothingLeaves());
            Assert.False(isError);
            Assert.False(body.GetProperty("shared").GetBoolean());
            Assert.False(body.TryGetProperty("items", out _));
        }
    }

    [Fact]
    public async Task AnAgentIsFoundByItsNameInAnyCase()
    {
        // S1: a model asked for "Claude" where the reports say "claude", and was told there was no history.
        var data = new FakeData();
        data.History.Add(new HistoryEntry { Agent = "claude", Session = "s1", Start = 1, End = 2, Turns = 12 });
        data.Terminals.Add(FakeData.Agent(1));
        var tools = new CompanionTools(data, new CapturingLogger());
        Assert.Single((await Call(tools, ToolId.History, """{"agent":"Claude"}""")).Body.GetProperty("items").EnumerateArray());
        Assert.Single((await Call(tools, ToolId.UsageLimits, """{"agent":"CLAUDE"}""")).Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task AgentsAndUsageLimitsReadTheReports()
    {
        var data = new FakeData { Now = 1_800_000_060_000 };
        data.Terminals.Add(FakeData.Agent(1) with { WaitingSince = 1_800_000_000_000, State = "blocked", Kind = "question" });
        data.Terminals.Add(FakeData.Agent(2));
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t9", Number = 9 }); // a shell: no agent
        var tools = new CompanionTools(data, new CapturingLogger());
        var (agents, _) = await Call(tools, ToolId.Agents);
        var first = agents.GetProperty("items")[0];
        Assert.Equal(2, agents.GetProperty("items").GetArrayLength());
        Assert.Equal(60, first.GetProperty("waitingSeconds").GetInt64());
        Assert.Equal("question", first.GetProperty("kind").GetString());
        Assert.Equal(2, first.GetProperty("sameFails").GetInt32());
        var (limits, _) = await Call(tools, ToolId.UsageLimits, """{"agent":"claude"}""");
        var only = Assert.Single(limits.GetProperty("items").EnumerateArray());
        Assert.Equal(42.5, only.GetProperty("windows")[0].GetProperty("percentUsed").GetDouble());
    }

    /// <summary>
    /// "What is waiting on me?" (design 35 §4 item 5, D84): counts and kinds on each terminal, never a message's, a note's
    /// or a command's words; a terminal with no reporting agent is listed only when something waits on the person.
    /// </summary>
    [Fact]
    public async Task AgentsSayWhatWaitsOnThePersonByCountAndKindOnly()
    {
        var data = new FakeData();
        data.Terminals.Add(FakeData.Agent(1) with { MailWaiting = 3, Asking = "command" });
        data.Terminals.Add(FakeData.Agent(2) with { Asking = "HOSTILE" });  // an agent, asking nothing known
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t8", Number = 8, Asking = "look" });   // no agent reports here
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t9", Number = 9 });                     // a shell, nothing waiting
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t7", Number = 7, Asking = "HOSTILE" });  // not a known kind
        var tools = new CompanionTools(data, new CapturingLogger());
        var (agents, _) = await Call(tools, ToolId.Agents);
        var items = agents.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["t1", "t2", "t8"], items.Select(i => i.GetProperty("terminal").GetString()));
        Assert.Equal(3, items[0].GetProperty("mailWaiting").GetInt32());
        Assert.Equal("command", items[0].GetProperty("asksPerson").GetString());
        Assert.False(items[1].TryGetProperty("mailWaiting", out _));
        Assert.False(items[1].TryGetProperty("asksPerson", out _));
        Assert.Equal("look", items[2].GetProperty("asksPerson").GetString());
        Assert.False(items[2].TryGetProperty("agent", out _));
        Assert.Equal(0, items[2].GetProperty("windows").GetArrayLength());
        Assert.DoesNotContain("HOSTILE", agents.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>A question an agent put to the person (design 39 Â§3) is a kind of its own, still never its words.</summary>
    [Fact]
    public async Task AgentsSayAQuestionWaitsOnThePersonByKindOnly()
    {
        var data = new FakeData();
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t4", Number = 4, Asking = "question" });
        var (agents, _) = await Call(new CompanionTools(data, new CapturingLogger()), ToolId.Agents);
        Assert.Equal("question", Assert.Single(agents.GetProperty("items").EnumerateArray()).GetProperty("asksPerson").GetString());
    }

    /// <summary>
    /// "What is the lead working through?" (design 38 §3, D84): the board's lanes, queued items and checks due, on the
    /// lead's terminal, as counts only; the lead is listed for them even when no agent reports there.
    /// </summary>
    [Fact]
    public async Task TheLeadsTerminalCarriesItsBoardAsCountsOnly()
    {
        var data = new FakeData();
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t3", Number = 3, Board = new BoardCounts(2, 5, 1) });  // the lead, no reporter
        data.Terminals.Add(FakeData.Agent(1));
        data.Terminals.Add(FakeData.Agent(2) with { Board = new BoardCounts(0, 0, 0) });   // an empty board says nothing
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-b", Address = "t5", Number = 5, Board = new BoardCounts(0, 1, 0) });  // one item, no lane yet
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-c", Address = "t6", Number = 6, Board = new BoardCounts(0, 0, 1) });  // a check alone
        var tools = new CompanionTools(data, new CapturingLogger());

        var (agents, _) = await Call(tools, ToolId.Agents);

        var items = agents.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["t3", "t1", "t2", "t5", "t6"], items.Select(i => i.GetProperty("terminal").GetString()));
        Assert.Equal(1, items[3].GetProperty("board").GetProperty("queued").GetInt32());
        Assert.Equal(1, items[4].GetProperty("board").GetProperty("checksDue").GetInt32());
        var board = items[0].GetProperty("board");
        Assert.Equal((2, 5, 1), (board.GetProperty("lanes").GetInt32(), board.GetProperty("queued").GetInt32(), board.GetProperty("checksDue").GetInt32()));
        Assert.Equal(3, board.EnumerateObject().Count());
        Assert.False(items[1].TryGetProperty("board", out _));
        Assert.False(items[2].TryGetProperty("board", out _));
    }

    [Fact]
    public async Task AProgramsOrAgentsOwnWordsReachNoResult()
    {
        // Ids that are not id-shaped, and a state and a kind that are id-shaped but not known words.
        const string word = "HOSTILE";
        var notId = word + " \u001b[201~ " + new string('x', 300);
        var data = new FakeData();
        data.Terminals.Add(FakeData.Agent(1) with
        {
            Computer = notId, Address = notId, State = word + "state", Kind = word + "kind",
            Agent = new AgentRecord { Agent = notId, At = 5, Limits = [new UsageLimit("five_hour", 300, 1, 2)] },
        });
        data.Terminals.Add(FakeData.Agent(2) with { State = "blocked", Kind = notId });
        data.History.Add(new HistoryEntry { Agent = notId, Session = notId, Project = notId, Start = 1, End = 2, Turns = 3 });
        data.Advice.Add(new AdviceSnapshot(notId, notId, 5));
        data.Notes.Add(new NoteSnapshot("a note", notId, 6));
        var tools = new CompanionTools(data, new CapturingLogger());
        foreach (var tool in Enum.GetValues<ToolId>())
        {
            var result = await tools.CallAsync(tool, null, Turn.Local(), TestContext.Current.CancellationToken);
            Assert.DoesNotContain(word, result.Text, StringComparison.Ordinal);
        }
        // What was well formed is still there: the second terminal's state, and every item.
        var (agents, _) = await Call(tools, ToolId.Agents);
        Assert.Equal(JsonValueKind.Null, agents.GetProperty("items")[0].GetProperty("state").ValueKind);
        Assert.Equal("blocked", agents.GetProperty("items")[1].GetProperty("state").GetString());
        Assert.False(agents.GetProperty("items")[1].TryGetProperty("kind", out _));
        Assert.Single((await Call(tools, ToolId.History)).Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task NotesAreFoundWithoutAccentsAndUnmatchedOnesComeBackMarked()
    {
        var data = new FakeData();
        data.Notes.Add(new NoteSnapshot("o lançamento é sexta", "typed", 2));
        data.Notes.Add(new NoteSnapshot("the release is on Friday", "typed", 1));
        var tools = new CompanionTools(data, new CapturingLogger());

        var (body, _) = await Call(tools, ToolId.Notes, """{"keywords":"LANCAMENTO"}""");
        var item = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal("o lançamento é sexta", item.GetProperty("text").GetString());
        Assert.False(item.TryGetProperty("matched", out _));

        // S1: a keyword in another language than the note's ("lanzamiento") found nothing at all.
        (body, _) = await Call(tools, ToolId.Notes, """{"keywords":"lanzamiento"}""");
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.All(items, i => Assert.False(i.GetProperty("matched").GetBoolean()));
    }

    [Fact]
    public async Task OneOversizedItemHidesNoLaterOne()
    {
        var data = new FakeData();
        data.Notes.Add(new NoteSnapshot("newest", "typed", 3));
        data.Notes.Add(new NoteSnapshot(new string('n', CompanionTools.MaxBytes), "typed", 2)); // cannot fit alone
        data.Notes.Add(new NoteSnapshot("oldest", "typed", 1));
        var (body, _) = await Call(new CompanionTools(data, new CapturingLogger()), ToolId.Notes);
        Assert.Equal(["newest", "oldest"], body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("text").GetString()));
        Assert.True(body.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task LogsCarryNoWordFromABrainOrThePerson()
    {
        const string canary = "CANARYlogword";
        var log = new CapturingLogger();
        var data = new FakeData();
        data.Notes.Add(new NoteSnapshot($"a note {canary}", "typed", 1));
        data.Terminals.Add(FakeData.Agent(1, layout: canary));
        var tools = new CompanionTools(data, log);
        await Call(tools, ToolId.Notes, $$"""{"keywords":"{{canary}}"}""");
        await Call(tools, ToolId.Agents);
        await Call(tools, ToolId.ProposeAnswer, $$"""{"terminal":"t1","text":"{{canary}}"}""");
        Assert.Equal(3, log.Lines.Count);
        Assert.DoesNotContain(log.Lines, l => l.Contains(canary, StringComparison.OrdinalIgnoreCase));
    }
}
