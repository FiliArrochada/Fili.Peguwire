using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Proposals and their confirmation (design 29 phase 2; ADR-0030; FR-4, FR-5, FR-6, FR-9, FR-22, FR-32; D7, D36).</summary>
public class ProposalTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    const long Now = 1_800_000_000_000;

    static StartPlan Start(string task = "fix the failing test") => new()
    {
        Computer = "core-a", Folder = "/work/shop", Agent = "claude", Task = task, CommandLine = $"claude \"{task}\"",
    };

    static AnswerPlan Answer(string text = "yes", string? kind = "question") => new()
    {
        Computer = "core-a", Address = "t1", Started = 1_700_000_000_000, Seq = 42, Agent = "claude", Kind = kind, Text = text,
    };

    // The gate (D36): only the button confirms in the MVP.

    public static TheoryData<string, ConfirmedBy> Conversational => new()
    {
        { "start", ConfirmedBy.Typed },
        { "start", ConfirmedBy.Spoken },
        { "short answer to a plain question", ConfirmedBy.Typed },
        { "short answer to a plain question", ConfirmedBy.Spoken },
        { "permission prompt", ConfirmedBy.Typed },
        { "permission prompt", ConfirmedBy.Spoken },
    };

    [Theory]
    [MemberData(nameof(Conversational))]
    public void EveryConversationalConfirmationIsRefusedAndTheButtonAskedFor(string plan, ConfirmedBy by)
    {
        var book = new ProposalBook();
        var gate = new ConsentGate(book);
        var p = book.Add(plan switch
        {
            "start" => Start(),
            "permission prompt" => Answer("1", kind: "permission"),
            _ => Answer("yes"),
        })!;
        Assert.Equal((Confirmation.ButtonNeeded, null), gate.Confirm(p.Id, p.Hash, by));
        Assert.Single(book.Pending); // the plan waits for the button
        var (confirmed, got) = gate.Confirm(p.Id, p.Hash, ConfirmedBy.Button);
        Assert.Equal(Confirmation.Confirmed, confirmed);
        Assert.Equal(p.Plan, got);
    }

    [Fact]
    public void OnlyTheButtonWithThePlansHashConfirmsAndOnlyOnce()
    {
        var book = new ProposalBook();
        var gate = new ConsentGate(book);
        var p = book.Add(Answer())!;
        Assert.Equal(Confirmation.Confirmed, gate.Confirm(p.Id, p.Hash, ConfirmedBy.Button).Item1);
        Assert.Equal(Confirmation.Unknown, gate.Confirm(p.Id, p.Hash, ConfirmedBy.Button).Item1); // used once

        var q = book.Add(Answer())!;
        Assert.Equal(Confirmation.Changed, gate.Confirm(q.Id, Answer("no").Hash(), ConfirmedBy.Button).Item1);
        Assert.Equal(Confirmation.Unknown, gate.Confirm(q.Id, q.Hash, ConfirmedBy.Button).Item1); // a changed plan is not trusted again
        Assert.Equal(Confirmation.Unknown, gate.Confirm("0123456789abcdef0123456789abcdef", q.Hash, ConfirmedBy.Button).Item1);
    }

    [Fact]
    public void APlanExpiresAfterTwoMinutes()
    {
        var time = new ManualTime();
        var book = new ProposalBook(time);
        var p = book.Add(Start())!;
        time.Advance(ProposalBook.Lifetime - TimeSpan.FromSeconds(1));
        var q = book.Add(Start())!;
        time.Advance(TimeSpan.FromSeconds(1));
        // Withdrawn when its time ran out (its dialog closed), so a late press finds no plan at all.
        Assert.Equal(Confirmation.Unknown, new ConsentGate(book).Confirm(p.Id, p.Hash, ConfirmedBy.Button).Item1);
        Assert.Equal(Confirmation.Confirmed, new ConsentGate(book).Confirm(q.Id, q.Hash, ConfirmedBy.Button).Item1);
    }

    [Fact]
    public void A_plan_whose_time_runs_out_is_withdrawn_then_so_its_dialog_closes()
    {
        var time = new ManualTime();
        var book = new ProposalBook(time);
        var seen = new List<IReadOnlyList<string>>();
        book.Withdrawn += ids => seen.Add(ids);
        var p = book.Add(Start())!;
        time.Advance(TimeSpan.FromSeconds(30));
        var q = book.Add(Start())!;
        time.Advance(ProposalBook.Lifetime - TimeSpan.FromSeconds(31));
        Assert.Empty(seen);
        time.Advance(TimeSpan.FromSeconds(1)); // p's time is up, nobody has used the book
        Assert.Equal([p.Id], Assert.Single(seen));
        time.Advance(TimeSpan.FromSeconds(30)); // and then q's
        Assert.Equal([[p.Id], [q.Id]], seen);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public void AtMostThreePlansWaitAndTheStopWithdrawsThemAll()
    {
        var book = new ProposalBook();
        IReadOnlyList<string>? withdrawn = null;
        book.Withdrawn += ids => withdrawn = ids;
        var added = Enumerable.Range(0, 3).Select(_ => book.Add(Start())).ToList();
        Assert.All(added, Assert.NotNull);
        Assert.Null(book.Add(Start()));
        Assert.Equal(3, book.WithdrawAll());
        Assert.Empty(book.Pending);
        Assert.Equal(added.Select(a => a!.Id).Order(), withdrawn!.Order());
        Assert.NotNull(book.Add(Start()));
    }

    [Fact]
    public void APlanIdIsOneHundredTwentyEightRandomBitsAndItsHashTheCanonicalFormsSha256()
    {
        var book = new ProposalBook();
        var a = book.Add(Answer())!;
        var b = book.Add(Answer())!;
        Assert.Matches("^[0-9a-f]{32}$", a.Id);
        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(a.Hash, b.Hash);
        // Frozen once published (format 1): these exact bytes, this exact hash.
        const string canonical = """{"v":1,"kind":"answer","computer":"core-a","address":"t1","started":1700000000000,"seq":42,"agent":"claude","text":"yes"}""";
        Assert.Equal(canonical, Encoding.UTF8.GetString(a.Plan.Canonical()));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))), a.Hash);
        Assert.Equal("""{"v":1,"kind":"start","computer":"core-a","folder":"/work/shop","agent":"claude","task":"x","command":"claude \u0022x\u0022"}""",
            Encoding.UTF8.GetString(Start("x").Canonical()));
    }

    // The picker (FR-5): code picks; the brain only suggests.

    static AgentRecord Record(string agent, double pct, long at = Now - 60_000, long? limitedAt = null, long resets = Now + 3_600_000, int minutes = 300) => new()
    {
        Agent = agent, At = at, RateLimitedAt = limitedAt, Limits = [new UsageLimit("five_hour", minutes, pct, resets)],
    };

    [Fact]
    public void ThePickerTakesTheAgentWithTheMostRoomThenTheProjectsLastThenThePreferred()
    {
        string[] setUp = ["claude", "codex", "gemini"];
        var records = new[] { Record("claude", 80), Record("codex", 20), Record("gemini", 20) };
        Assert.Equal("codex", AgentPicker.Pick(setUp, records, [], null, null, null, Now).Agent); // by name among equals
        Assert.Equal("gemini", AgentPicker.Pick(setUp, records, [], null, null, "gemini", Now).Agent);
        var history = new[] { new HistoryEntry { Agent = "gemini", Project = "p-1", End = 5 }, new HistoryEntry { Agent = "codex", Project = "p-2", End = 9 } };
        Assert.Equal("gemini", AgentPicker.Pick(setUp, records, history, "p-1", null, "codex", Now).Agent);
        Assert.Equal("claude", AgentPicker.Pick(setUp, records, history, "p-1", "claude", null, Now).Agent); // a suggestion that qualifies
    }

    [Fact]
    public void AnAgentStoppedOnALimitOrUnknownIsNotPickedAndNoneAvailableNamesTheEarliestReset()
    {
        string[] setUp = ["claude", "codex", "gemini", "opencode"];
        var records = new[]
        {
            Record("claude", 100, limitedAt: Now - 1000, resets: Now + 7_200_000),
            Record("codex", 100, limitedAt: Now - 1000, resets: Now + 3_600_000),
            Record("gemini", 10, at: Now - 301 * 60_000L), // older than its window
            // opencode never reported
        };
        var pick = AgentPicker.Pick(setUp, records, [], null, "gemini", null, Now);
        Assert.Null(pick.Agent); // the suggestion is unknown: not taken
        Assert.Equal(Now + 3_600_000, pick.EarliestReset);
        Assert.Equal(
            [AgentAvailability.Limited, AgentAvailability.Limited, AgentAvailability.Unknown, AgentAvailability.Unknown],
            pick.Choices.Select(c => c.Availability));

        // The reset passed: free again.
        Assert.Equal("codex", AgentPicker.Pick(setUp, records, [], null, null, null, Now + 3_600_000).Agent);
    }

    // The proposal tools: a plan in the book, nothing started or typed.

    static FakeData Data()
    {
        var data = new FakeData { Now = Now };
        data.Terminals.Add(new TerminalSnapshot
        {
            Computer = "core-a", Address = "t1", Number = 1, Started = 1_700_000_000_000, State = "blocked", Kind = "question",
            Agent = Record("claude", 30) with { Seq = 42, Project = "p-1" },
        });
        data.Terminals.Add(new TerminalSnapshot { Computer = "core-a", Address = "t2", Number = 2, Started = 5, State = "working", Agent = Record("codex", 60) });
        data.Folders["core-a/t1"] = "/work/shop";
        data.Folders["core-a#p-1"] = "/work/shop";
        return data;
    }

    static async Task<(JsonElement Body, bool IsError)> Propose(CompanionTools tools, ToolId tool, string args)
    {
        var result = await tools.CallAsync(tool, JsonDocument.Parse(args).RootElement, Turn.Local(), Cancel);
        return (JsonDocument.Parse(result.Text).RootElement.Clone(), result.IsError);
    }

    [Fact]
    public async Task AStartIsAPlanInTheBookWithTheFolderCodeResolvedAndTheAgentCodePicked()
    {
        var book = new ProposalBook();
        Proposal? shown = null;
        book.Added += p => shown = p;
        var (body, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeStart,
            """{"computer":"core-a","terminal":"t1","agent":"gemini","task":"add a test for the cart"}""");
        Assert.False(isError);
        var plan = Assert.IsType<StartPlan>(Assert.Single(book.Pending).Plan);
        Assert.Equal(shown!.Id, body.GetProperty("planId").GetString());
        Assert.Equal("/work/shop", plan.Folder);
        Assert.Equal("claude", plan.Agent); // gemini is not set up there: the suggestion is not taken; claude has more room than codex
        Assert.Equal("claude \"add a test for the cart\"", plan.CommandLine);
        Assert.Equal(CompanionTools.Waiting, body.GetProperty("status").GetString());
        Assert.DoesNotContain("/work", body.GetRawText(), StringComparison.Ordinal); // no path goes to a brain
    }

    [Theory]
    [InlineData("""{"computer":"core-a","terminal":"/work/shop","task":"x"}""")]        // a path for an id
    [InlineData("""{"computer":"core-a","terminal":"C:\\work","task":"x"}""")]
    [InlineData("""{"computer":"core-a","project":"..\\shop","task":"x"}""")]
    [InlineData("""{"computer":"core-a","task":"x","folder":"/work"}""")]              // a field it does not have
    [InlineData("""{"computer":"core-a","terminal":"t1","task":"a\u001b[201~b"}""")]    // the bracketed-paste end
    [InlineData("""{"computer":"core-a","terminal":"t1","task":"two\nlines"}""")]
    public async Task APathOrAnUnsafeTaskInAStartIsRefused(string args)
    {
        var book = new ProposalBook();
        var (body, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeStart, args);
        Assert.True(isError);
        Assert.True(body.TryGetProperty("problem", out _));
        Assert.Empty(book.Pending);
    }

    [Theory]
    [InlineData("""{"computer":"core-a","terminal":"t9","task":"x"}""", "not open")]              // resolves to no folder
    [InlineData("""{"computer":"core-b","project":"p-1","task":"x"}""", "not open")]              // another computer's project
    [InlineData("""{"computer":"core-a","task":"x"}""", "Name a terminal")]
    [InlineData("""{"computer":"core-a","terminal":"t1","task":"say \"hi\""}""", "shell")]     // the shell would read it
    [InlineData("""{"computer":"core-a","terminal":"t1","task":"cafe\u0301"}""", "normalised")] // the bytes must be the ones shown
    [InlineData("""{"computer":"core-a","terminal":"t1","task":"   "}""", "empty")]
    public async Task AStartCodeCannotResolveOrBuildIsRefused(string args, string why)
    {
        var book = new ProposalBook();
        var (body, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeStart, args);
        Assert.True(isError);
        Assert.Contains(why, body.GetProperty("refused").GetString(), StringComparison.Ordinal);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public async Task AStartWithNoAgentFreeIsRefusedNamingTheEarliestReset()
    {
        var data = Data();
        data.SetUp.Clear();
        data.SetUp.Add("codex");
        data.Terminals[1] = data.Terminals[1] with { Agent = Record("codex", 100, limitedAt: Now - 5, resets: Now + 90_000) };
        var (body, isError) = await Propose(new CompanionTools(data, new CapturingLogger(), new ProposalBook()), ToolId.ProposeStart,
            """{"computer":"core-a","terminal":"t1","task":"x"}""");
        Assert.True(isError);
        Assert.Equal(Now + 90_000, body.GetProperty("earliestReset").GetInt64());
    }

    [Fact]
    public async Task A_plan_proposed_as_the_stop_lands_is_withdrawn_so_none_outlives_the_stop()
    {
        var book = new ProposalBook();
        var tools = new CompanionTools(Data(), new CapturingLogger(), book);
        var args = JsonDocument.Parse("""{"terminal":"t1","text":"yes"}""").RootElement;
        var withdrawn = new List<string>();
        book.Withdrawn += withdrawn.AddRange;

        // The stop has cancelled the turn already: nothing is added.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await tools.CallAsync(ToolId.ProposeAnswer, args, Turn.Local(), new CancellationToken(true)));
        Assert.Empty(book.Pending);

        // The stop lands while the plan is being added (after its withdrawal ran): the tool withdraws it itself.
        using var stop = new CancellationTokenSource();
        book.Added += _ => stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await tools.CallAsync(ToolId.ProposeAnswer, args, Turn.Local(), stop.Token));
        Assert.Empty(book.Pending);
        Assert.Single(withdrawn); // its dialog, if one opened, closes
    }

    [Fact]
    public async Task AnAnswerIsBoundToTheAddressTheStartAndTheSequence()
    {
        var book = new ProposalBook();
        var (_, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeAnswer, """{"terminal":"t1","text":"yes, use port 8080"}""");
        Assert.False(isError);
        var plan = Assert.IsType<AnswerPlan>(Assert.Single(book.Pending).Plan);
        Assert.Equal(("core-a", "t1", 1_700_000_000_000L, 42L, "claude", "question", "yes, use port 8080"), (plan.Computer, plan.Address, plan.Started, plan.Seq, plan.Agent, plan.Kind, plan.Text));
    }

    [Theory]
    [InlineData("""{"terminal":"t2","text":"yes"}""", "does not need")]        // working
    [InlineData("""{"terminal":"t9","text":"yes"}""", "No open terminal has that id or name")]
    [InlineData("""{"terminal":"t1","computer":"core-b","text":"yes"}""", "No open terminal has that id or name")]
    public async Task AnAnswerToATerminalThatDoesNotNeedThePersonIsRefused(string args, string why)
    {
        var book = new ProposalBook();
        var (body, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeAnswer, args);
        Assert.True(isError);
        Assert.Contains(why, body.GetProperty("refused").GetString(), StringComparison.Ordinal);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public async Task AnAnswerFindsItsTerminalByTheNameThePersonSeesOnlyWhenOneHasIt()
    {
        // S1: every model asked to answer "api-server" passed that name, not its id, at least once.
        var data = Data();
        data.Terminals[0] = data.Terminals[0] with { LayoutName = "api-server" };
        var book = new ProposalBook();
        var tools = new CompanionTools(data, new CapturingLogger(), book);
        Assert.False((await Propose(tools, ToolId.ProposeAnswer, """{"terminal":"API-Server","text":"yes"}""")).IsError);
        Assert.Equal("t1", Assert.IsType<AnswerPlan>(Assert.Single(book.Pending).Plan).Address);

        data.Terminals.Add(data.Terminals[0] with { Address = "t7" }); // a second terminal with that name
        var (body, isError) = await Propose(new CompanionTools(data, new CapturingLogger(), new ProposalBook()), ToolId.ProposeAnswer, """{"terminal":"api-server","text":"yes"}""");
        Assert.True(isError);
        Assert.Contains("Several terminals have that name", body.GetProperty("refused").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAnswerToAnAddressSeveralComputersHaveMustNameTheComputer()
    {
        var data = Data();
        data.Terminals.Add(data.Terminals[0] with { Computer = "core-b" });
        var tools = new CompanionTools(data, new CapturingLogger(), new ProposalBook());
        var (body, isError) = await Propose(tools, ToolId.ProposeAnswer, """{"terminal":"t1","text":"yes"}""");
        Assert.True(isError);
        Assert.Contains("name the computer", body.GetProperty("refused").GetString(), StringComparison.Ordinal);
        Assert.False((await Propose(tools, ToolId.ProposeAnswer, """{"terminal":"t1","computer":"core-b","text":"yes"}""")).IsError);
    }

    [Theory]
    [InlineData("a\u001bb")]          // escape
    [InlineData("a\nb")]              // line break
    [InlineData("a\rb")]
    [InlineData("a\u200bb")]          // zero-width space
    [InlineData("a\U000E0041b")]      // tag character
    [InlineData("a\u202eb")]          // bidirectional override
    [InlineData("TEXT_501")]          // 501 characters
    public async Task AnAnswersTextPassesTheCharacterRule(string text)
    {
        var book = new ProposalBook();
        var args = new JsonObjectBuilder().With("terminal", "t1").With("text", text.Replace("TEXT_501", new string('y', 501))).Build();
        var (_, isError) = await Propose(new CompanionTools(Data(), new CapturingLogger(), book), ToolId.ProposeAnswer, args);
        Assert.True(isError);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public async Task AFourthPlanIsRefused()
    {
        var tools = new CompanionTools(Data(), new CapturingLogger(), new ProposalBook());
        for (var i = 0; i < ProposalBook.MaxPending; i++)
            Assert.False((await Propose(tools, ToolId.ProposeAnswer, """{"terminal":"t1","text":"yes"}""")).IsError);
        var (body, isError) = await Propose(tools, ToolId.ProposeAnswer, """{"terminal":"t1","text":"yes"}""");
        Assert.True(isError);
        Assert.Contains("already waiting", body.GetProperty("refused").GetString(), StringComparison.Ordinal);
    }

    // The check at confirmation (FR-6): a moved target or a forged record is refused.

    static LiveTarget Live(long started = 1_700_000_000_000, string? state = "blocked", long seq = 42, string agent = "claude", bool live = true) =>
        new(live, started, state, new AgentRecord { Agent = agent, Seq = seq });

    public static TheoryData<string, LiveTarget?, bool, bool, AnswerVerdict> Targets => new()
    {
        { "as planned, agent found", Live(), true, true, AnswerVerdict.Go },
        { "another computer", Live(), false, false, AnswerVerdict.GoUnconfirmed },
        { "gone", null, true, true, AnswerVerdict.Gone },
        { "agent exited and the terminal ended", Live(live: false), true, true, AnswerVerdict.Gone },
        { "address reused", Live(started: 1_700_000_000_001), true, true, AnswerVerdict.Moved },
        { "working again", Live(state: "working"), true, true, AnswerVerdict.NotWaiting },
        { "a later report", Live(seq: 43), true, true, AnswerVerdict.RecordChanged },
        { "another agent's record", Live(agent: "codex"), true, true, AnswerVerdict.RecordChanged },
        { "record forged, no agent process", Live(), true, false, AnswerVerdict.NoAgentProcess },
        { "record gone", Live() with { Record = null }, true, true, AnswerVerdict.RecordChanged },
    };

    [Theory]
    [MemberData(nameof(Targets))]
    public void AMovedTargetOrAForgedRecordIsRefused(string _, LiveTarget? live, bool here, bool process, AnswerVerdict expected) =>
        Assert.Equal(expected, AnswerCheck.Verify(Answer(), live, here, process));
}

/// <summary>Builds a JSON object from strings, so a test can put any character in a value.</summary>
sealed class JsonObjectBuilder
{
    readonly System.Text.Json.Nodes.JsonObject _o = [];

    public JsonObjectBuilder With(string name, string value)
    {
        _o[name] = value;
        return this;
    }

    public string Build() => _o.ToJsonString();
}
