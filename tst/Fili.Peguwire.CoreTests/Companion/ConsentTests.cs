using System.Text.Json;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Consent inside a turn (design 29 phase 2; ADR-0030; FR-14, FR-15, FR-33; D28, D32).</summary>
public class ConsentTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    const string Canary = "CANARY-note-41d2";

    /// <summary>Fixture notes and history, as the store and the archive would give them.</summary>
    static FakeData Fixtures()
    {
        var data = new FakeData();
        data.Notes.Add(new NoteSnapshot($"shop-api deploys on fridays {Canary}", "typed", 3));
        data.Notes.Add(new NoteSnapshot("shop front: «port 8080» ✓", "conversation", 2));
        data.Notes.Add(new NoteSnapshot("token rotates monthly", "typed", 1));
        data.History.Add(new HistoryEntry { Agent = "claude", Session = "s-1", Project = "p-1", Start = 10, End = 20, Turns = 4 });
        data.History.Add(new HistoryEntry { Agent = "codex", Session = "s-2", Project = "p-2", Start = 30, End = 40, Turns = 2 });
        return data;
    }

    static async Task<JsonElement> Call(CompanionTools tools, ToolId tool, CompanionTurn turn, string? args = null)
    {
        var result = await tools.CallAsync(tool, args is null ? null : JsonDocument.Parse(args).RootElement, turn, Cancel);
        Assert.False(result.IsError);
        return JsonDocument.Parse(result.Text).RootElement.Clone();
    }

    static TurnConsent Consent(IConsentCard card, DataClasses allowed = DataClasses.Notes | DataClasses.History) =>
        new(card, "Anthropic (Claude Code)", allowed, freshAfter: true);

    // The turn's clock (FR-33): stops while the person is asked.

    [Fact]
    public void TheTurnsClockExpiresAtItsLimit()
    {
        var time = new ManualTime();
        using var clock = new TurnClock(TimeSpan.FromSeconds(60), time);
        time.Advance(TimeSpan.FromSeconds(59));
        Assert.False(clock.Expired.IsCancellationRequested);
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.Expired.IsCancellationRequested);
        Assert.Equal(TimeSpan.Zero, clock.Left);
    }

    [Fact]
    public void ACardAnsweredAfterFiftySecondsDoesNotEndTheTurn()
    {
        var time = new ManualTime();
        using var clock = new TurnClock(TimeSpan.FromSeconds(60), time);
        time.Advance(TimeSpan.FromSeconds(20));
        using (clock.Pause())
        {
            time.Advance(TimeSpan.FromSeconds(50)); // the person reads the card
            Assert.False(clock.Expired.IsCancellationRequested);
            Assert.Equal(TimeSpan.FromSeconds(40), clock.Left);
        }
        time.Advance(TimeSpan.FromSeconds(39));
        Assert.False(clock.Expired.IsCancellationRequested);
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.Expired.IsCancellationRequested);
    }

    [Fact]
    public void PausesNestAndTheClockRunsOnlyWhenTheLastEnds()
    {
        var time = new ManualTime();
        using var clock = new TurnClock(TimeSpan.FromSeconds(10), time);
        var first = clock.Pause();
        var second = clock.Pause();
        first.Dispose();
        first.Dispose(); // a second dispose does nothing
        time.Advance(TimeSpan.FromSeconds(30));
        Assert.True(clock.Paused);
        Assert.False(clock.Expired.IsCancellationRequested);
        second.Dispose();
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.True(clock.Expired.IsCancellationRequested);
    }

    // The card (FR-15): what it shows is what leaves, and nothing leaves without it.

    [Theory]
    [InlineData(ToolId.Notes, CardAnswer.Refuse)]
    [InlineData(ToolId.Notes, CardAnswer.Silent)]
    [InlineData(ToolId.History, CardAnswer.Refuse)]
    [InlineData(ToolId.History, CardAnswer.Silent)]
    public async Task ARefusedCallReturnsNothing(ToolId tool, CardAnswer answer)
    {
        var card = new FakeCard(answer);
        var tools = new CompanionTools(Fixtures(), new CapturingLogger());
        var turn = Turn.With(Consent(card));
        var result = await tools.CallAsync(tool, null, turn, Cancel);
        var body = JsonDocument.Parse(result.Text).RootElement;
        Assert.Single(card.Shown);
        Assert.False(body.GetProperty("shared").GetBoolean());
        Assert.False(body.TryGetProperty("items", out _));
        Assert.DoesNotContain(Canary, result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("s-1", result.Text, StringComparison.Ordinal);
        Assert.False(turn.Release.Released);
    }

    [Theory]
    [InlineData(ToolId.Notes, 3)]
    [InlineData(ToolId.History, 2)]
    [InlineData(ToolId.Notes, 30)] // more than a result holds: the card shows the capped items
    public async Task TheCardsItemsEqualTheResult(ToolId tool, int count)
    {
        var data = Fixtures();
        for (var i = data.Notes.Count; i < count; i++)
            data.Notes.Add(new NoteSnapshot($"note {i}", "typed", 100 + i));
        var card = new FakeCard(CardAnswer.Release);
        var turn = Turn.With(Consent(card));
        var body = await Call(new CompanionTools(data, new CapturingLogger()), tool, turn);
        var shown = Assert.Single(card.Shown);
        var returned = body.GetProperty("items").EnumerateArray().Select(i => i.GetRawText()).ToList();
        Assert.NotEmpty(returned);
        Assert.Equal(shown.Items, returned);
        Assert.Equal(tool == ToolId.Notes ? DataClasses.Notes : DataClasses.History, shown.Class);
        Assert.Equal("Anthropic (Claude Code)", shown.Destination);
        Assert.True(shown.FreshAfter);
        Assert.True(turn.Release.Released);
    }

    [Fact]
    public async Task AYesCoversOnlyTheItemsItShowedAndAThirdCardIsNotShown()
    {
        var card = new FakeCard(CardAnswer.Release);
        var tools = new CompanionTools(Fixtures(), new CapturingLogger());
        var turn = Turn.With(Consent(card));

        var shop = await Call(tools, ToolId.Notes, turn, """{"keywords":"shop-api"}""");
        Assert.Single(shop.GetProperty("items").EnumerateArray());
        await Call(tools, ToolId.Notes, turn, """{"keywords":"shop-api"}""");
        Assert.Single(card.Shown); // the same items: the yes is reused

        var token = await Call(tools, ToolId.Notes, turn, """{"keywords":"token"}""");
        Assert.Equal(2, card.Shown.Count); // new items: asked again
        Assert.Single(token.GetProperty("items").EnumerateArray());

        var all = await Call(tools, ToolId.Notes, turn, """{"keywords":"port"}""");
        Assert.Equal(2, card.Shown.Count); // no third card
        Assert.False(all.GetProperty("shared").GetBoolean());
    }

    [Fact]
    public async Task ANoHoldsForTheRestOfTheTurnForThatClassOnly()
    {
        var card = new FakeCard(CardAnswer.Refuse);
        var tools = new CompanionTools(Fixtures(), new CapturingLogger());
        var turn = Turn.With(Consent(card));
        await Call(tools, ToolId.Notes, turn, """{"keywords":"shop"}""");
        var again = await Call(tools, ToolId.Notes, turn, """{"keywords":"token"}""");
        Assert.Single(card.Shown);
        Assert.False(again.GetProperty("shared").GetBoolean());
        await Call(tools, ToolId.History, turn);
        Assert.Equal(2, card.Shown.Count); // history is asked on its own
    }

    [Fact]
    public async Task TheTurnsClockIsPausedWhileACardWaits()
    {
        var time = new ManualTime();
        using var clock = new TurnClock(TimeSpan.FromSeconds(60), time);
        var card = new FakeCard(fixedAnswer: null);
        var turn = Turn.With(Consent(card), clock);
        var call = new CompanionTools(Fixtures(), new CapturingLogger()).CallAsync(ToolId.Notes, null, turn, Cancel).AsTask();
        await card.ShownSignal.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.True(clock.Paused);
        time.Advance(TimeSpan.FromSeconds(70));
        Assert.False(clock.Expired.IsCancellationRequested);
        card.Answer(CardAnswer.Release);
        var result = await call.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.Contains(Canary, result.Text, StringComparison.Ordinal);
        Assert.False(clock.Paused);
    }

    [Fact]
    public async Task ACardUnansweredForItsTimeIsNotShared()
    {
        var card = new FakeCard(fixedAnswer: null);
        var turn = Turn.With(new TurnConsent(card, "Anthropic", DataClasses.Notes, freshAfter: true) { Limit = TimeSpan.FromMilliseconds(200) });
        var body = await Call(new CompanionTools(Fixtures(), new CapturingLogger()), ToolId.Notes, turn).WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.False(body.GetProperty("shared").GetBoolean());
        Assert.Equal(TimeSpan.FromSeconds(60), TurnConsent.CardLimit);
    }

    [Fact]
    public async Task AClassThePathDoesNotCarryIsNeverAsked()
    {
        var card = new FakeCard(CardAnswer.Release);
        var turn = Turn.With(Consent(card, allowed: DataClasses.Notes));
        var body = await Call(new CompanionTools(Fixtures(), new CapturingLogger()), ToolId.History, turn);
        Assert.Empty(card.Shown);
        Assert.False(body.GetProperty("shared").GetBoolean());
    }

    [Fact]
    public async Task AnEmptyResultNeedsNoCard()
    {
        var card = new FakeCard(CardAnswer.Refuse);
        var body = await Call(new CompanionTools(new FakeData(), new CapturingLogger()), ToolId.Notes, Turn.With(Consent(card)), """{"keywords":"nothing-matches"}""");
        Assert.Empty(card.Shown);
        Assert.Equal(0, body.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task NotesGivenBackUnmatchedStillAskFirst()
    {
        // Keywords matching nothing give the newest notes back unmatched: they are notes all the same.
        var card = new FakeCard(CardAnswer.Refuse);
        var body = await Call(new CompanionTools(Fixtures(), new CapturingLogger()), ToolId.Notes, Turn.With(Consent(card)), """{"keywords":"nothing-matches"}""");
        Assert.Single(card.Shown);
        Assert.False(body.GetProperty("shared").GetBoolean());
    }

    // The path (D28, FR-14): off until turned on, asked again when where it goes changes.

    [Fact]
    public async Task APathIsOffUntilTurnedOnAndAskedAgainWhenItsDestinationChanges()
    {
        var consent = new PathConsent();
        var path = new BrainPath("claude-code", "Anthropic (Claude Code)", LeavesDevice: true);
        var card = new FakeCard(CardAnswer.Release);
        Assert.Equal(PathState.Off, consent.Check(path).State);
        Assert.Same(ReleaseGates.NothingLeaves, consent.GateFor(path, card, freshAfter: true));

        consent.TurnOn(path, DataClasses.AppState | DataClasses.Notes);
        Assert.Equal((PathState.On, DataClasses.AppState | DataClasses.Notes), consent.Check(path));
        var gate = consent.GateFor(path, card, freshAfter: true);
        var body = await Call(new CompanionTools(Fixtures(), new CapturingLogger()), ToolId.Notes, Turn.With(gate));
        Assert.Single(card.Shown); // on: notes still need their card
        Assert.True(body.GetProperty("items").GetArrayLength() > 0);

        var moved = path with { Destination = "Anthropic (API, another account)" };
        Assert.Equal(PathState.DestinationChanged, consent.Check(moved).State);
        Assert.Same(ReleaseGates.NothingLeaves, consent.GateFor(moved, card, freshAfter: true));

        consent.LocalOnly = true;
        Assert.Equal(PathState.Off, consent.Check(path).State);
    }

    [Fact]
    public void APathThatStaysOnTheDeviceAsksNothing()
    {
        var consent = new PathConsent { LocalOnly = true };
        var local = new BrainPath("br5", "this device", LeavesDevice: false);
        Assert.Equal(PathState.On, consent.Check(local).State);
        Assert.Same(ReleaseGates.StaysOnDevice, consent.GateFor(local, new FakeCard(), freshAfter: false));
    }

    // D32: what was released is never sent again by resuming the agent's session.

    [Fact]
    public void EveryAgentTurnStartsANewSession()
    {
        var flags = ClaudeCodeRun.Flags("config.json");
        foreach (var resume in new[] { "--resume", "-r", "--continue", "-c", "--session-id", "--fork-session" })
            Assert.DoesNotContain(resume, flags);
    }
}
