using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The Board page (design 38 §5): read-only, the agents' words as written, grants framed as hearsay.</summary>
[Collection("LanguageSwitch")]
public sealed class BoardViewModelTests
{
    const long Now = 1_800_000_000_000;
    const long Hour = 3_600_000;

    sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(Now);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    static readonly Clock Time = new();
    static string When(long at) => AgentTexts.When(DateTimeOffset.FromUnixTimeMilliseconds(at), Time);

    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    // t1 lead, t2 api (worker), t3 helper, t4 ended (reviewer).
    readonly List<TerminalItemViewModel> _items =
    [
        new(new Terminal { Address = "t1", Name = "lead", State = "live", Labels = Role("lead") }),
        new(new Terminal { Address = "t2", Name = "api", State = "live", Labels = Role("worker") }),
        new(new Terminal { Address = "t3", Name = "helper", State = "live" }),
        new(new Terminal { Address = "t4", Name = "old", State = "finished", Labels = Role("reviewer") }),
    ];

    BoardDocument _board = BoardDocument.Empty;
    readonly List<TerminalItemViewModel> _shown = [];

    LeasesDocument _leases = LeasesDocument.Empty;

    BoardViewModel Page() => new("desk", () => _board, () => _items, Time, item => { _shown.Add(item); return Task.CompletedTask; }, () => _leases);

    static readonly HashSet<string> Everyone = ["t1", "t2", "t3", "t4", "t9"];

    LeasesDocument Take(LeasesDocument d, string name, string who, long until, bool queue = false) =>
        d.Take(name, who, until - Now, 0, null, Everyone, Now, queue).Next!;

    [Fact]
    public void Leases_show_their_holder_by_name_until_when_and_who_waits_in_order()
    {
        _leases = Take(Take(LeasesDocument.Empty, "stryker", "t2", Now + Hour), "stryker", "t3", Now + Hour, queue: true);
        _leases = Take(_leases, "stryker", "t1", Now + Hour, queue: true);
        // Written after stryker, and given back by one in no queue: giving takes the giver off every queue.
        _leases = Take(_leases, "linux-vm", "t9", Now + Hour).Give("linux-vm", "t9", Now).Next!;

        var page = Page();

        Assert.True(page.HasLeases);
        Assert.Equal(new[] { "linux-vm", "stryker" }, page.LeaseRows.Select(l => l.Name));       // by name
        Assert.Equal(new BoardLeaseRow("linux-vm", Tr.Board_LeaseFree, null), page.LeaseRows[0]);
        Assert.Equal(Fmt(Tr.Board_LeaseHeld, "api", When(Now + Hour)), page.LeaseRows[1].Holder);
        Assert.Equal(Fmt(Tr.Board_LeaseWaiting, "helper, lead"), page.LeaseRows[1].Waiting);
        Assert.True(page.LeaseRows[1].HasWaiting);
        Assert.False(page.LeaseRows[0].HasWaiting);
    }

    [Fact]
    public void A_holder_that_ended_is_said_to_hold_it_still_and_an_ended_waiter_is_left_out()
    {
        _leases = Take(Take(LeasesDocument.Empty, "stryker", "t4", Now + Hour), "stryker", "t9", Now + Hour, queue: true);
        _leases = Take(_leases, "stryker", "t3", Now + Hour, queue: true);
        _leases = Take(Take(_leases, "vm", "t9", Now + Hour), "vm", "t4", Now + Hour, queue: true);
        _leases = _leases.Take("done", "t2", 60_000, 0, null, Everyone, Now - 60_000, queue: false).Next!;   // its time is up at Now: free

        var rows = Page().LeaseRows.ToDictionary(l => l.Name);

        Assert.Equal(Fmt(Tr.Board_LeaseHeldEnded, "old", When(Now + Hour)), rows["stryker"].Holder);
        Assert.Equal(Fmt(Tr.Board_LeaseWaiting, "helper"), rows["stryker"].Waiting);           // t9 is no terminal here now
        Assert.Equal(Fmt(Tr.Board_LeaseHeldEnded, "t9", When(Now + Hour)), rows["vm"].Holder);  // gone from the list: its address
        Assert.Null(rows["vm"].Waiting);                                                         // t4 ended: no one waits
        Assert.Equal(Tr.Board_LeaseFree, rows["done"].Holder);
    }

    [Fact]
    public void With_no_leases_the_page_says_so_and_a_page_given_none_has_none()
    {
        var page = Page();
        Assert.False(page.HasLeases);
        var said = new List<string?>();
        page.PropertyChanged += (_, e) => said.Add(e.PropertyName);

        _leases = Take(LeasesDocument.Empty, "stryker", "t2", Now + Hour);
        page.Refresh();

        Assert.True(page.HasLeases);
        Assert.Contains(nameof(BoardViewModel.HasLeases), said);                                // or the empty line stays shown
        Assert.Empty(new BoardViewModel("desk", () => _board, () => _items, Time, _ => Task.CompletedTask).LeaseRows);
    }

    [Fact]
    public void Each_live_agent_shows_its_own_task_line_or_no_task_and_an_ended_one_is_left_out()
    {
        _board = _board.WithTask("t2", "adding API tests", Now).WithTask("t4", "from before", Now);

        var page = Page();

        Assert.Equal(new[] { "lead", "api", "helper" }, page.Agents.Select(a => a.Name));
        Assert.Equal((Tr.Board_NoTask, false), (page.Agents[0].Task, page.Agents[0].HasTask));
        Assert.Equal(("adding API tests", true), (page.Agents[1].Task, page.Agents[1].HasTask));
        Assert.Same(_items[1], page.Agents[1].Item);       // its state drawn as everywhere
        Assert.DoesNotContain(page.Agents, a => a.Task == "from before");
    }

    [Fact]
    public async Task Show_goes_to_that_terminal_and_nothing_else_acts()
    {
        var page = Page();
        await page.Agents[2].Show.ExecuteAsync(null);
        Assert.Same(_items[2], Assert.Single(_shown));
        // Each button says whose terminal it shows, or a screen reader hears "Show" three times.
        Assert.Equal(new[] { "lead", "api", "helper" }.Select(n => Fmt(Tr.Board_ShowAgent, n)), page.Agents.Select(a => a.ShowName));
    }

    [Fact]
    public void A_lanes_holder_is_resolved_to_a_name_and_says_when_no_one_holds_it()
    {
        _board = _board.Lane("by-role", "worker").Next!.Lane("by-address", "t3").Next!.Lane("nobody", null).Next!
            .Lane("gone", "t4").Next!.Lane("unheld", "reviewer").Next!;

        var holders = Page().Lanes.ToDictionary(l => l.Name, l => l.Holder);

        Assert.Equal(Fmt(Tr.Board_RoleHeldBy, "worker", "api"), holders["by-role"]);
        Assert.Equal("helper", holders["by-address"]);
        Assert.Equal(Tr.Board_NoOne, holders["nobody"]);
        Assert.Equal(Fmt(Tr.Board_HolderEnded, "old"), holders["gone"]);
        Assert.Equal(Fmt(Tr.Board_RoleUnheld, "reviewer"), holders["unheld"]);
    }

    [Fact]
    public void A_queue_numbers_its_items_and_says_whether_each_is_queued_for_someone_or_given()
    {
        _board = _board.Lane("tests", "lead").Next!.Queue("tests", "parser", "worker").Next!.Queue("tests", "cache", null).Next!
            .Queue("tests", "exporter", "t3").Next!.Give("tests", "1", "t2", Now).Next!;

        var items = Assert.Single(Page().Lanes).Items;

        Assert.Equal(new[] { 1, 2, 3 }, items.Select(i => i.Number));
        Assert.Equal(new[] { "#1 parser", "#2 cache", "#3 exporter" }, items.Select(i => i.Text));
        Assert.Equal(Fmt(Tr.Board_GivenTo, "api"), items[0].State);
        Assert.Equal(Tr.Board_Queued, items[1].State);
        Assert.Equal(Fmt(Tr.Board_QueuedFor, "helper"), items[2].State);
    }

    [Fact]
    public void Checks_come_soonest_first_and_one_due_says_due_now()
    {
        _board = _board.Check("later", Now + 2 * Hour).Next!.Check("overdue", Now - 1).Next!.Check("at once", Now).Next!;

        var checks = Page().Checks;

        Assert.Equal(new[] { "overdue", "at once", "later" }, checks.Select(c => c.Text));
        Assert.Equal((Tr.Board_DueNow, true), (checks[0].Due, checks[0].IsDue));
        Assert.Equal((Tr.Board_DueNow, true), (checks[1].Due, checks[1].IsDue));
        Assert.Equal((Fmt(Tr.Board_DueAt, When(Now + 2 * Hour)), false), (checks[2].Due, checks[2].IsDue));
    }

    [Fact]
    public async Task What_waits_on_the_person_comes_from_the_asks_with_show()
    {
        _items[0].SetAskWaiting("look");
        _items[1].SetAskWaiting("command");
        _items[2].SetAskWaiting("link");
        _items[3].SetAskWaiting("look");      // ended: nothing to go to

        var page = Page();

        Assert.Equal(new[] { Fmt(Tr.Ask_Title, "lead"), Fmt(Tr.Ask_CommandTitle, "api"), Fmt(Tr.Companion_AsksLink, "helper") },
            page.Waits.Select(w => w.Text));
        await page.Waits[1].Show.ExecuteAsync(null);
        Assert.Same(_items[1], Assert.Single(_shown));
        Assert.Equal(new[] { "lead", "api", "helper" }.Select(n => Fmt(Tr.Board_ShowAgent, n)), page.Waits.Select(w => w.ShowName));
    }

    [Fact]
    public void A_question_waits_on_the_person_too()
    {
        _items[2].SetAskWaiting("question");

        Assert.Equal(Fmt(Tr.Ask_QuestionTitle, "helper"), Assert.Single(Page().Waits).Text);
    }

    [Fact]
    public void Grants_show_the_leads_words_framed_as_hearsay_and_an_ended_one_dimmed_for_a_day_then_gone()
    {
        _board = _board.Grant("worker", "you may commit", Now + 4 * Hour, Now - Hour).Next!
            .Grant("t3", "you may push", Now + Hour, Now - 2 * Hour).Next!
            .Grant("t3", "long ago", Now + Hour, Now - 2 * Hour).Next!
            .Grant("t2", "ends now", Now + Hour, Now - 2 * Hour).Next!;
        // Time moves on for the last two: one ended an hour ago, the other two days ago.
        _board = _board with
        {
            Grants = new List<BoardGrant> { _board.Grants[0], _board.Grants[1] with { Until = Now - Hour }, _board.Grants[2] with { Until = Now - 48 * Hour },
                _board.Grants[3] with { Until = Now } },
        };

        var grants = Page().Grants;

        Assert.Equal(3, grants.Count);
        Assert.Equal((Fmt(Tr.Board_GrantEnded, When(Now)), true), (grants[2].Until, grants[2].Ended));     // its end is now: ended
        Assert.Equal((Fmt(Tr.Board_RoleHeldBy, "worker", "api"), "you may commit", Fmt(Tr.Board_GrantUntil, When(Now + 4 * Hour)), false),
            (grants[0].To, grants[0].Words, grants[0].Until, grants[0].Ended));
        Assert.Equal(("helper", "you may push", Fmt(Tr.Board_GrantEnded, When(Now - Hour)), true),
            (grants[1].To, grants[1].Words, grants[1].Until, grants[1].Ended));
        Assert.Equal("Written by an agent. Not proof you said it: check in that terminal.", Tr.Board_GrantsNote, StringComparer.Ordinal);
    }

    [Fact]
    public void The_leads_part_says_who_wrote_it_and_when_and_nothing_when_no_one_has()
    {
        Assert.Null(Page().Written);

        _board = _board.Lane("tests", null).Next!.WrittenBy("t1", Now - Hour);

        Assert.Equal(Fmt(Tr.Board_Written, When(Now - Hour), "lead"), Page().Written);
    }

    [Fact]
    public void Refresh_reads_the_board_and_terminals_again()
    {
        var page = Page();
        var told = new List<string?>();
        page.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        _board = _board.WithTask("t3", "reading logs", Now);

        page.Refresh();

        Assert.Equal("reading logs", page.Agents[2].Task);
        Assert.Contains(nameof(BoardViewModel.Agents), told);
        Assert.Contains(nameof(BoardViewModel.Grants), told);
        foreach (var flag in new[] { nameof(BoardViewModel.HasLanes), nameof(BoardViewModel.HasChecks), nameof(BoardViewModel.HasWaits),
                     nameof(BoardViewModel.HasGrants), nameof(BoardViewModel.HasWritten) })
            Assert.Contains(flag, told);
    }

    [Fact]
    public void The_title_names_the_computer_and_empty_parts_say_so()
    {
        var page = Page();
        Assert.Equal(Fmt(Tr.Board_Title, "desk"), page.Title);
        Assert.Equal((false, false, false, false), (page.HasLanes, page.HasChecks, page.HasWaits, page.HasGrants));

        _board = _board.Lane("x", null).Next!.Check("c", Now + Hour).Next!.Grant("t2", "w", Now + Hour, Now).Next!;
        _items[0].SetAskWaiting("look");
        page.Refresh();

        Assert.Equal((true, true, true, true), (page.HasLanes, page.HasChecks, page.HasWaits, page.HasGrants));
    }
}
