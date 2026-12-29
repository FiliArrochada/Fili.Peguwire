using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>
/// Core document <c>peguwire.leases</c> (design 39 §2, D116, C18): one first-come queue per shared resource, a memory
/// floor, and a holder that ended still holding until its time is up.
/// </summary>
public sealed class LeasesDocumentTests
{
    const long Now = 1_800_000_000_000;
    const long Hour = 3_600_000;
    static readonly HashSet<string> All = ["t1", "t2", "t3", "t4"];

    static LeasesDocument Took(LeasesDocument d, string who, long now = Now, long ttl = Hour) =>
        d.Take("stryker", who, ttl, 0, 16, All, now, queue: false).Next!;

    static LeasesDocument Queued(LeasesDocument d, string who, double minFree = 0, double? free = 16, long now = Now) =>
        d.Take("stryker", who, Hour, minFree, free, All, now, queue: true).Next!;

    [Fact]
    public void A_free_lease_is_taken_until_its_time_and_its_holder_asking_again_renews_it()
    {
        var change = LeasesDocument.Empty.Take("stryker", "t1", Hour, 0, null, All, Now, queue: false);

        Assert.Equal(Now + Hour, change.Until);
        Assert.Equal(("t1", Now, Now + Hour), (change.Next!.Leases["stryker"].Holder, change.Next.Leases["stryker"].At, change.Next.Leases["stryker"].Until));
        Assert.Equal("t1", change.Next.HolderOf("stryker", Now + Hour - 1));
        Assert.Null(change.Next.HolderOf("stryker", Now + Hour));

        var renewed = change.Next.Take("stryker", "t1", 2 * Hour, 0, null, All, Now + 10, queue: false);
        Assert.Equal(Now + 10 + 2 * Hour, renewed.Until);
    }

    [Fact]
    public void A_held_lease_is_refused_naming_its_holder_and_a_holder_that_ended_still_holds_it_until_its_time()
    {
        var held = Took(LeasesDocument.Empty, "t1");

        var refused = held.Take("stryker", "t2", Hour, 0, 16, All, Now + 1, queue: false);
        Assert.Null(refused.Next);
        Assert.StartsWith("stryker is held by t1 until ", refused.Refused);

        // t1's terminal ended, but its run may go on (C18): the lease waits out its time.
        HashSet<string> withoutHolder = ["t2"];
        Assert.Null(held.Take("stryker", "t2", Hour, 0, 16, withoutHolder, Now + Hour - 1, queue: false).Until);
        Assert.Equal(Now + 2 * Hour, held.Take("stryker", "t2", Hour, 0, 16, withoutHolder, Now + Hour, queue: false).Until);
    }

    [Fact]
    public void Waiters_join_the_queue_once_in_the_order_they_came_and_the_first_takes_it_when_it_is_given_back()
    {
        var d = Queued(Queued(Queued(Took(LeasesDocument.Empty, "t1"), "t2"), "t3"), "t2");

        Assert.Equal(["t2", "t3"], d.Leases["stryker"].Queue.Select(e => e.Who));

        d = d.Give("stryker", "t1", Now).Next!;
        var third = d.Take("stryker", "t3", Hour, 0, 16, All, Now, queue: false);
        Assert.Null(third.Next);
        Assert.Equal("1 ahead of you for stryker: t2", third.Refused);

        var second = d.Take("stryker", "t2", Hour, 0, 16, All, Now, queue: true);
        Assert.Equal(Now + Hour, second.Until);
        Assert.Equal(["t3"], second.Next!.Leases["stryker"].Queue.Select(e => e.Who)); // off the queue once it holds it
    }

    [Fact]
    public void A_waiter_whose_memory_floor_is_not_met_does_not_hold_up_one_behind_it()
    {
        var d = Queued(LeasesDocument.Empty, "t2", minFree: 12, free: 4);
        Assert.Equal(["t2"], d.Leases["stryker"].Queue.Select(e => e.Who));

        Assert.Equal(Now + Hour, d.Take("stryker", "t3", Hour, 0, 4, All, Now, queue: true).Until);
        // With the memory there, t2 goes first again.
        Assert.Equal("1 ahead of you for stryker: t2", d.Take("stryker", "t3", Hour, 0, 12, All, Now, queue: true).Refused);
        Assert.Equal(Now + Hour, d.Take("stryker", "t2", Hour, 12, 12, All, Now, queue: true).Until);
    }

    [Fact]
    public void A_memory_floor_waits_for_the_memory_and_one_that_cannot_be_read_is_refused()
    {
        var short_ = LeasesDocument.Empty.Take("stryker", "t1", Hour, 6, 2.04, All, Now, queue: false);
        Assert.Equal("this computer has 2.0 GB free; you asked for 6", short_.Refused);

        Assert.Equal(Now + Hour, LeasesDocument.Empty.Take("stryker", "t1", Hour, 6, 6, All, Now, queue: false).Until);
        Assert.StartsWith("this computer's free memory cannot be read here",
            LeasesDocument.Empty.Take("stryker", "t1", Hour, 6, null, All, Now, queue: true).Refused);
        Assert.Equal(6, LeasesDocument.Empty.Take("stryker", "t1", Hour, 6, 2, All, Now, queue: true).Next!.Leases["stryker"].Queue[0].MinFree);
    }

    [Fact]
    public void A_waiter_whose_terminal_ended_is_dropped_from_the_queue()
    {
        var d = Queued(Queued(Took(LeasesDocument.Empty, "t1"), "t2"), "t3");
        d = d.Give("stryker", "t1", Now).Next!;

        var change = d.Take("stryker", "t3", Hour, 0, 16, new HashSet<string> { "t1", "t3" }, Now, queue: false);

        Assert.Equal(Now + Hour, change.Until);
        Assert.Empty(change.Next!.Leases["stryker"].Queue);
    }

    [Fact]
    public void Giving_back_is_refused_while_another_holds_it_and_takes_the_giver_off_every_queue()
    {
        var d = Took(LeasesDocument.Empty, "t1");
        d = Queued(d, "t2");
        d = d.Take("linux-vm", "t3", Hour, 0, 16, All, Now, queue: false).Next!;
        d = d.Take("linux-vm", "t2", Hour, 0, 16, All, Now, queue: true).Next!;

        var refused = d.Give("stryker", "t2", Now);
        Assert.Null(refused.Next);
        Assert.StartsWith("stryker is held by t1 until ", refused.Refused);
        Assert.EndsWith(", not by you", refused.Refused);

        var left = d.Give("nothing-held", "t2", Now).Next!;
        Assert.Empty(left.Leases["stryker"].Queue);
        Assert.Empty(left.Leases["linux-vm"].Queue);
        Assert.Equal(("t1", "t3"), (left.HolderOf("stryker", Now), left.HolderOf("linux-vm", Now)));

        var given = d.Give("stryker", "t1", Now).Next!;
        Assert.Null(given.HolderOf("stryker", Now));
        Assert.Equal(0, given.Leases["stryker"].Until);
        Assert.Equal(["t2"], given.Leases["stryker"].Queue.Select(e => e.Who));
        Assert.NotNull(d.Give("stryker", "t2", Now + Hour).Next); // its time was up: nobody holds it
    }

    [Theory]
    [InlineData("", 3_600_000, 0, "a lease's name is 1 to 40 letters")]
    [InlineData("two words", 3_600_000, 0, "a lease's name is 1 to 40 letters")]
    [InlineData("a12345678901234567890123456789012345678901", 3_600_000, 0, "a lease's name is 1 to 40 letters")]
    [InlineData("stryker", 59_999, 0, "--ttl is from 1 minute to 24 hours")]
    [InlineData("stryker", 86_400_001, 0, "--ttl is from 1 minute to 24 hours")]
    [InlineData("stryker", 3_600_000, -1, "--min-free is a number of GB from 0 to 4096")]
    [InlineData("stryker", 3_600_000, 4097, "--min-free is a number of GB from 0 to 4096")]
    public void What_is_refused_says_why(string name, long ttl, double minFree, string why)
    {
        var change = LeasesDocument.Empty.Take(name, "t1", ttl, minFree, 16, All, Now, queue: true);

        Assert.Null(change.Next);
        Assert.StartsWith(why, change.Refused);
    }

    [Fact]
    public void The_edges_of_what_is_taken_are_taken()
    {
        Assert.NotNull(LeasesDocument.Empty.Take("a1234567890123456789012345678901234567.-", "t1", 60_000, 4096, 4096, All, Now, queue: false).Until);
        Assert.NotNull(LeasesDocument.Empty.Take("x_y", "t1", 86_400_000, 0, null, All, Now, queue: false).Until);
    }

    [Fact]
    public void A_core_holds_at_most_32_leases_and_a_queue_at_most_20_waiters()
    {
        var d = Enumerable.Range(0, LeasesDocument.MaxLeases).Aggregate(LeasesDocument.Empty,
            (x, i) => x.Take($"r{i}", "t1", Hour, 0, 16, All, Now, queue: false).Next!);
        Assert.StartsWith("a core holds at most 32 leases", d.Take("one-more", "t1", Hour, 0, 16, All, Now, queue: false).Refused);
        Assert.NotNull(d.Take("r0", "t1", Hour, 0, 16, All, Now, queue: false).Until); // an existing one is still renewed

        var many = Enumerable.Range(0, 30).Select(i => $"w{i}").ToHashSet();
        var q = Took(LeasesDocument.Empty, "t1");
        q = Enumerable.Range(0, LeasesDocument.MaxQueue).Aggregate(q, (x, i) => x.Take("stryker", $"w{i}", Hour, 0, 16, many.Append("t1").ToHashSet(), Now, queue: true).Next!);
        var full = q.Take("stryker", "w25", Hour, 0, 16, many.Append("t1").ToHashSet(), Now, queue: true);
        Assert.Null(full.Next);
        Assert.EndsWith("and its queue holds at most 20", full.Refused);
    }

    [Fact]
    public void The_next_end_is_the_earliest_held_lease_running_out()
    {
        var d = Took(LeasesDocument.Empty, "t1", ttl: 2 * Hour).Take("vm", "t2", Hour, 0, 16, All, Now, queue: false).Next!;

        Assert.Equal(Now + Hour, d.NextEnd(Now));
        Assert.Equal(Now + 2 * Hour, d.NextEnd(Now + Hour));
        Assert.Null(d.NextEnd(Now + 2 * Hour));
        Assert.Null(LeasesDocument.Empty.NextEnd(Now));
    }

    [Fact]
    public void It_reads_leniently_keeps_what_a_newer_build_wrote_and_never_writes_one_it_cannot_read()
    {
        var read = LeasesDocument.Parse(JsonDocument.Parse("""
            {"v":1,"leases":{"stryker":{"holder":"t1","until":5,"queue":[{"who":"t2","at":1,"min_free":6,"x":1},{"at":2}],"why":"run"},
             "bad name":{"holder":"t9"},"vm":{}},"later":true}
            """).RootElement);

        Assert.Equal(["stryker", "vm"], read.Leases.Keys.Order());
        Assert.Equal(["t2"], read.Leases["stryker"].Queue.Select(e => e.Who));
        Assert.Empty(read.Leases["vm"].Queue);
        var written = read.ToJson().GetRawText();
        Assert.Contains("\"later\":true", written);
        Assert.Contains("\"why\":\"run\"", written);
        Assert.Contains("\"x\":1", written);

        Assert.False(LeasesDocument.Parse(JsonDocument.Parse("""{"v":2,"leases":{}}""").RootElement).Writable);
        Assert.False(LeasesDocument.Parse(JsonDocument.Parse("""{"v":1,"leases":[1]}""").RootElement).Writable);
        Assert.True(LeasesDocument.Parse(JsonDocument.Parse("null").RootElement).Writable);
        Assert.Empty(LeasesDocument.Parse(JsonDocument.Parse("[]").RootElement).Leases);
    }
}
