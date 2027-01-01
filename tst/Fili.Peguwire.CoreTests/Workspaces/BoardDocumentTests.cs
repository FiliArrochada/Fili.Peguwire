using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>Core document <c>peguwire.board</c> (design 38): its pure edits, its caps and how it is read.</summary>
public sealed class BoardDocumentTests
{
    const long Now = 1_800_000_000_000;
    static readonly long Day = (long)TimeSpan.FromDays(1).TotalMilliseconds;

    static BoardDocument Ok(BoardChange change)
    {
        Assert.Null(change.Refused);
        return Assert.IsType<BoardDocument>(change.Next);
    }

    static string No(BoardChange change)
    {
        Assert.Null(change.Next);
        return Assert.IsType<string>(change.Refused);
    }

    [Fact]
    public void A_task_line_is_one_line_cut_to_its_cap_and_a_blank_one_takes_it_away()
    {
        var board = BoardDocument.Empty.WithTask("t7", "  parser tests\nthen the cache\t ", Now);
        Assert.Equal("parser tests then the cache", board.Tasks["t7"].Text);
        Assert.Equal(Now, board.Tasks["t7"].At);

        board = board.WithTask("t8", new string('x', BoardDocument.MaxText + 9), Now);
        Assert.Equal(BoardDocument.MaxText, board.Tasks["t8"].Text.Length);

        board = board.WithTask("t7", "  ", Now + 1);
        Assert.False(board.Tasks.ContainsKey("t7"));
        Assert.True(board.Tasks.ContainsKey("t8"));
    }

    [Fact]
    public void Pruning_drops_lines_of_terminals_gone_and_grants_ended_more_than_a_day_ago()
    {
        var board = BoardDocument.Empty.WithTask("t1", "a", Now).WithTask("t2", "b", Now);
        board = Ok(board.Grant("t1", "may commit", Now + Day, Now));
        board = Ok(board.Grant("t2", "may push", Now + 2 * Day, Now));

        var pruned = board.Pruned(new HashSet<string> { "t2" }, Now + 2 * Day);
        Assert.Equal(["t2"], pruned.Tasks.Keys);
        Assert.Equal(["may commit", "may push"], pruned.Grants.Select(g => g.Words));   // ended exactly a day ago: still kept

        pruned = board.Pruned(new HashSet<string> { "t2" }, Now + 2 * Day + 1);
        Assert.Equal(["may push"], pruned.Grants.Select(g => g.Words));
    }

    [Fact]
    public void A_lane_is_made_once_its_holder_changed_or_cleared_and_it_can_be_taken_away()
    {
        var board = Ok(BoardDocument.Empty.Lane(" tests ", "w1"));
        board = Ok(board.Lane("docs", null));
        Assert.Equal(["tests", "docs"], board.Lanes.Select(l => l.Name));
        Assert.Equal("w1", board.Lanes[0].Holder);
        Assert.Null(board.Lanes[1].Holder);

        board = Ok(board.Lane("tests", null));                 // no holder given: kept
        Assert.Equal("w1", board.Lanes[0].Holder);
        board = Ok(board.Lane("tests", "lead"));
        Assert.Equal("lead", board.Lanes[0].Holder);
        board = Ok(board.Lane("tests", ""));
        Assert.Null(board.Lanes[0].Holder);
        Assert.Equal(2, board.Lanes.Count);

        board = Ok(board.WithoutLane("tests"));
        Assert.Equal(["docs"], board.Lanes.Select(l => l.Name));
        Assert.Contains("no lane tests", No(board.WithoutLane("tests")));
    }

    [Fact]
    public void Lane_names_and_holders_are_checked_and_lanes_are_capped()
    {
        Assert.Contains("lane's name", No(BoardDocument.Empty.Lane("", null)));
        Assert.Contains("lane's name", No(BoardDocument.Empty.Lane(new string('a', BoardDocument.MaxName + 1), null)));
        Assert.Contains("lane's name", No(BoardDocument.Empty.Lane("two\nlines", null)));
        Assert.Contains("holder", No(BoardDocument.Empty.Lane("tests", new string('h', BoardDocument.MaxName + 1))));
        Ok(BoardDocument.Empty.Lane(new string('a', BoardDocument.MaxName), new string('h', BoardDocument.MaxName)));

        var full = BoardDocument.Empty;
        for (var i = 0; i < BoardDocument.MaxLanes; i++)
            full = Ok(full.Lane($"l{i}", null));
        Assert.Contains($"at most {BoardDocument.MaxLanes} lanes", No(full.Lane("one more", null)));
        Ok(full.Lane("l0", "w1"));                              // an existing lane still changes
    }

    [Fact]
    public void A_queue_item_is_queued_then_given_and_stays_until_done()
    {
        var board = Ok(BoardDocument.Empty.Lane("tests", "lead"));
        board = Ok(board.Queue("tests", "parser", "w1"));
        board = Ok(board.Queue("tests", "cache", null));
        board = Ok(board.Queue("tests", "exporter", null));

        board = Ok(board.Give("tests", "1", "w1", Now));
        var queue = board.Lanes[0].Queue;
        Assert.Equal(("parser", "w1", "w1", Now), (queue[0].Text, queue[0].For, queue[0].GivenTo, queue[0].GivenAt));
        Assert.Null(queue[1].GivenTo);
        Assert.Equal(0, queue[1].GivenAt);
        Assert.Equal(3, queue.Count);                            // given is not done: it stays on the board

        board = Ok(board.Done("tests", "2"));
        Assert.Equal(["parser", "exporter"], board.Lanes[0].Queue.Select(i => i.Text));
        board = Ok(board.Done("tests", "1"));
        Assert.Equal(["exporter"], board.Lanes[0].Queue.Select(i => i.Text));
    }

    [Fact]
    public void Queue_edits_refuse_a_missing_lane_or_item_empty_words_and_a_full_queue()
    {
        var board = Ok(Ok(BoardDocument.Empty.Lane("tests", null)).Queue("tests", "one", null));
        Assert.Contains("no lane docs", No(board.Queue("docs", "x", null)));
        Assert.Contains("no lane docs", No(board.Give("docs", "1", "w1", Now)));
        Assert.Contains("no lane docs", No(board.Done("docs", "1")));
        Assert.Contains("say what", No(board.Queue("tests", " \n ", null)));
        Assert.Contains("--for", No(board.Queue("tests", "x", new string('f', BoardDocument.MaxName + 1))));
        Assert.Contains("--to", No(board.Give("tests", "1", "", Now)));
        Assert.Contains("no item 2", No(board.Give("tests", "2", "w1", Now)));
        Assert.Contains("no item 0", No(board.Give("tests", "0", "w1", Now)));
        Assert.Contains("no item 2", No(board.Done("tests", "2")));
        Assert.Contains("no item 0", No(board.Done("tests", "0")));

        var full = Ok(BoardDocument.Empty.Lane("tests", null));
        for (var i = 0; i < BoardDocument.MaxQueue; i++)
            full = Ok(full.Queue("tests", $"i{i}", null));
        Assert.Contains($"at most {BoardDocument.MaxQueue} items", No(full.Queue("tests", "one more", null)));
    }

    [Fact]
    public void Checks_are_added_counted_when_due_and_taken_off_by_number()
    {
        var board = Ok(BoardDocument.Empty.Check("look at the Main run", Now + 60_000));
        board = Ok(board.Check("check w1", Now));
        board = Ok(board.Check("check w2", Now + 30_000));

        Assert.Equal(1, board.Due(Now));
        Assert.Equal(Now + 30_000, board.NextDue(Now));
        Assert.Equal(2, board.Due(Now + 30_000));
        Assert.Equal(Now + 60_000, board.NextDue(Now + 30_000));
        Assert.Null(board.NextDue(Now + 60_000));

        board = Ok(board.CheckDone(2));
        Assert.Equal(["look at the Main run", "check w2"], board.Schedule.Select(c => c.Text));
        Assert.Contains("no check 3", No(board.CheckDone(3)));
        Assert.Contains("no check 0", No(board.CheckDone(0)));
        Assert.Contains("say what", No(board.Check("", Now)));

        var full = BoardDocument.Empty;
        for (var i = 0; i < BoardDocument.MaxChecks; i++)
            full = Ok(full.Check($"c{i}", Now));
        Assert.Contains($"at most {BoardDocument.MaxChecks} checks", No(full.Check("one more", Now)));
    }

    [Fact]
    public void A_grant_needs_someone_words_and_an_end_after_now_within_fourteen_days()
    {
        var longest = (long)BoardDocument.LongestGrant.TotalMilliseconds;
        var board = Ok(BoardDocument.Empty.Grant(" w1 ", " you may commit\nuntil noon ", Now + longest, Now));
        var grant = Assert.Single(board.Grants);
        Assert.Equal(("w1", "you may commit until noon", Now + longest, Now), (grant.To, grant.Words, grant.Until, grant.At));

        Assert.Contains("--until", No(BoardDocument.Empty.Grant("w1", "x", Now, Now)));
        Assert.Contains("--until", No(BoardDocument.Empty.Grant("w1", "x", Now + longest + 1, Now)));
        Ok(BoardDocument.Empty.Grant("w1", "x", Now + 1, Now));
        Assert.Contains("person's words", No(BoardDocument.Empty.Grant("w1", " ", Now + 1, Now)));
        Assert.Contains("role or a terminal", No(BoardDocument.Empty.Grant("", "x", Now + 1, Now)));

        board = Ok(board.Grant("w2", "may push", Now + 1, Now));
        board = Ok(board.Grant("w3", "may tag", Now + 1, Now));
        board = Ok(board.WithoutGrant(2));
        Assert.Equal(["w1", "w3"], board.Grants.Select(g => g.To));
        board = Ok(board.WithoutGrant(1));
        Assert.Equal(["w3"], board.Grants.Select(g => g.To));
        Assert.Contains("no grant 2", No(board.WithoutGrant(2)));
        Assert.Contains("no grant 0", No(board.WithoutGrant(0)));

        var full = BoardDocument.Empty;
        for (var i = 0; i < BoardDocument.MaxGrants; i++)
            full = Ok(full.Grant("w1", $"g{i}", Now + 1, Now));
        Assert.Contains($"at most {BoardDocument.MaxGrants} grants", No(full.Grant("w1", "one more", Now + 1, Now)));
    }

    [Fact]
    public void It_round_trips_keeps_a_newer_builds_fields_and_drops_what_lacks_its_words()
    {
        var value = JsonDocument.Parse("""
            {"v":1,"later":true,"by":"t3","at":5,
             "tasks":{"t7":{"text":"parser","at":4,"mood":"ok"},"t8":{"at":4}},
             "lanes":[{"name":"tests","holder":"lead","queue":[{"text":"cache","given_to":"w2","given_at":9,"prio":1},{"for":"w1"}],"color":"red"},{"holder":"x"}],
             "schedule":[{"text":"check","due":7},{"due":8}],
             "grants":[{"to":"t7","words":"may commit","until":10,"at":5},{"to":"t8"}]}
            """).RootElement;

        var board = BoardDocument.Parse(value);

        Assert.Equal(["t7"], board.Tasks.Keys);
        var lane = Assert.Single(board.Lanes);
        var item = Assert.Single(lane.Queue);
        Assert.Equal(("cache", "w2", 9L), (item.Text, item.GivenTo, item.GivenAt));
        Assert.Single(board.Schedule);
        Assert.Single(board.Grants);
        Assert.Equal(("t3", 5L), (board.By, board.At));

        var again = BoardDocument.Parse(board.ToJson());
        var raw = again.ToJson().GetRawText();
        foreach (var field in new[] { "\"later\"", "\"mood\"", "\"prio\"", "\"color\"", "\"given_to\":\"w2\"" })
            Assert.Contains(field, raw);
        var queued = Ok(Ok(BoardDocument.Empty.Lane("tests", null)).Queue("tests", "cache", null)).ToJson().GetRawText();
        Assert.DoesNotContain("given_at", queued);              // a queued item says nothing of a hand-out
        Assert.DoesNotContain("given_to", queued);
    }

    [Fact]
    public void A_task_line_rewritten_keeps_a_newer_builds_fields_on_it()
    {
        var board = BoardDocument.Parse(JsonDocument.Parse("""{"v":1,"tasks":{"t7":{"text":"a","at":1,"mood":"ok"}}}""").RootElement);
        Assert.Contains("\"mood\"", board.WithTask("t7", "b", Now).ToJson().GetRawText());
    }

    [Fact]
    public void Never_written_is_empty_unreadable_or_newer_is_never_written_and_the_lead_stamp_is_set()
    {
        Assert.Same(BoardDocument.Empty, BoardDocument.Parse(JsonDocument.Parse("null").RootElement));
        Assert.True(BoardDocument.Empty.Writable);
        Assert.False(BoardDocument.Parse(JsonDocument.Parse("""{"v":2}""").RootElement).Writable);
        Assert.False(BoardDocument.Parse(JsonDocument.Parse("""{"v":1,"lanes":7}""").RootElement).Writable);

        var stamped = BoardDocument.Empty.WrittenBy("t3", Now);
        Assert.Equal(("t3", Now), (stamped.By, stamped.At));
    }

    [Fact]
    public void Items_an_older_build_queued_get_ids_in_order_on_the_next_write_and_an_id_is_never_given_twice()
    {
        var older = BoardDocument.Parse(JsonDocument.Parse("""
            {"v":1,"lanes":[{"name":"a","queue":[{"text":"one"},{"text":"two"}]},{"name":"b","queue":[{"text":"three"}]}]}
            """).RootElement);
        Assert.All(older.Lanes.SelectMany(l => l.Queue), i => Assert.Equal(0, i.Id));

        var numbered = older.Pruned(new HashSet<string>(), Now);
        Assert.Equal([1, 2, 3], numbered.Lanes.SelectMany(l => l.Queue).Select(i => i.Id));
        Assert.Equal(4, numbered.NextItem);

        var board = Ok(numbered.Done("b", "#3"));
        board = Ok(board.Queue("b", "four", null));
        Assert.Equal(4, board.Lanes[1].Queue.Single().Id);
        Assert.Equal(5, BoardDocument.Parse(board.ToJson()).NextItem);          // kept across a read
        Assert.Equal(1, board.Lanes[1].Done);
    }

    [Fact]
    public void An_item_is_ready_given_or_blocked_by_its_mark_or_by_a_need_still_on_the_board()
    {
        var board = Ok(Ok(BoardDocument.Empty.Lane("tests", null)).Queue("tests", "parser", null));    // #1
        board = Ok(board.Queue("tests", "notes", null, [1]));                                              // #2 needs #1
        board = Ok(board.Queue("tests", "docs", null));                                                    // #3
        var (parser, notes, docs) = (board.Lanes[0].Queue[0], board.Lanes[0].Queue[1], board.Lanes[0].Queue[2]);
        Assert.Equal(BoardItemState.Ready, board.StateOf(parser));
        Assert.Equal(BoardItemState.Blocked, board.StateOf(notes));
        Assert.Equal([1], board.WaitsOn(notes));

        board = Ok(board.Give("tests", "#1", "t2", Now));
        Assert.Equal(BoardItemState.Given, board.StateOf(board.Lanes[0].Queue[0]));
        board = Ok(board.Block("tests", "#1", true));
        Assert.Equal(BoardItemState.Blocked, board.StateOf(board.Lanes[0].Queue[0]));
        Assert.Empty(board.WaitsOn(board.Lanes[0].Queue[0]));
        board = Ok(board.Block("tests", "#1", false));
        Assert.Equal(BoardItemState.Given, board.StateOf(board.Lanes[0].Queue[0]));

        board = Ok(board.Done("tests", "#1"));
        notes = board.Lanes[0].Queue[0];
        Assert.Equal((2, BoardItemState.Ready), (notes.Id, board.StateOf(notes)));   // its need is done
        Assert.Empty(board.WaitsOn(notes));
        Assert.Equal(BoardItemState.Ready, board.StateOf(docs));

        Assert.Contains("no item #1", No(board.SetNeeds("tests", "#3", [1])));
        Assert.Contains("itself", No(board.SetNeeds("tests", "#3", [3])));
        Assert.Contains("lane tests has no item #9", No(board.Block("tests", "#9", true)));
        Assert.Contains("no lane docs", No(board.SetNeeds("docs", "1", [])));
        Assert.Null(Ok(Ok(board.SetNeeds("tests", "#3", [2])).SetNeeds("tests", "#3", [])).Lanes[0].Queue[1].Needs);
    }
}
