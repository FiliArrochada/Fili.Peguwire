using Fili.Peguwire.Terminals;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

public class TerminalDisplayRulesTests
{
    internal static Terminal T(string address = "t7", string? status = null, long turn = 0, string? seen = null, bool reported = false,
        string state = TerminalStates.Live, bool pinned = false) => new()
    {
        Address = address,
        State = state,
        Status = status is null ? null : new TerminalStatus { State = status },
        Reported = reported || status is not null,
        Turn = turn,
        Labels = new Dictionary<string, string>
        {
            [TerminalDisplayRules.SeenLabel] = seen ?? "",
            [TerminalDisplayRules.PinnedLabel] = pinned ? "1" : "",
        }.Where(l => l.Value.Length > 0).ToDictionary(),
    };

    [Theory]
    [InlineData("blocked", 0, null, TerminalDisplayState.NeedsYou)]
    [InlineData("error", 3, "3", TerminalDisplayState.NeedsYou)]
    [InlineData("working", 5, null, TerminalDisplayState.Working)]
    [InlineData("done", 4, "3", TerminalDisplayState.Done)]
    [InlineData("idle", 4, "4", TerminalDisplayState.Idle)]
    [InlineData("idle", 0, null, TerminalDisplayState.Idle)]
    public void Status_and_turn_against_seen_give_the_chip(string status, long turn, string? seen, TerminalDisplayState expected) =>
        Assert.Equal(expected, TerminalDisplayRules.State(T(status: status, turn: turn, seen: seen)));

    [Fact]
    public void A_program_that_never_reported_has_no_status_not_idle() =>
        Assert.Equal(TerminalDisplayState.NoStatus, TerminalDisplayRules.State(T()));

    [Fact]
    public void A_cleared_status_after_reporting_is_idle() =>
        Assert.Equal(TerminalDisplayState.Idle, TerminalDisplayRules.State(T(reported: true)));

    [Fact]
    public void Finished_wins_over_anything_reported() =>
        Assert.Equal(TerminalDisplayState.Ended, TerminalDisplayRules.State(T(status: "blocked", state: TerminalStates.Finished)));

    [Theory]
    [InlineData(2, null, true)]
    [InlineData(2, "2", false)]
    [InlineData(2, "1", true)]
    [InlineData(0, null, false)]
    [InlineData(2, "not-a-number", true)]
    public void Unread_is_a_turn_after_the_last_seen(long turn, string? seen, bool unread) =>
        Assert.Equal(unread, TerminalDisplayRules.IsUnread(T(turn: turn, seen: seen)));

    [Theory]
    [InlineData("t7", 7)]
    [InlineData("rohan/t12", 12)]
    [InlineData("weird", long.MaxValue)]
    public void Addresses_order_by_their_number(string address, long number) =>
        Assert.Equal(number, TerminalDisplayRules.Number(address));
}
