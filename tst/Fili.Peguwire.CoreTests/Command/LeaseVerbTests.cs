using System.Diagnostics;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>
/// <c>peguwire lease</c> (design 39 §2, D116, C18): take, refuse naming why, wait in turn on the core's events, give
/// back, list; never an empty write that would wake every waiter.
/// </summary>
public sealed class LeaseVerbTests : IDisposable
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    const long Start = 1_800_000_000_000;

    readonly MemoryLayoutCore _core = new();
    readonly StringWriter _out = new(), _err = new();
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly CancellationTokenSource _stop = new();
    double? _free = 16;

    long Now() => Start + _clock.ElapsedMilliseconds;

    public LeaseVerbTests()
    {
        foreach (var t in new[] { "t1", "t2", "t3" })
            _core.Terminals.Add(new Terminal { Address = t, State = "live" });
        _core.Documents[WorkspaceDocument.Name] = (WorkspaceDocument.Empty.WithName("t1", "runner").ToJson(), 1);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    LayoutVerbs Verbs(string? caller, bool json = false, StringWriter? output = null, StringWriter? error = null) =>
        new(_core, output ?? _out, error ?? _err, caller, json, Now, freeMemoryGb: () => _free)
        {
            MemoryRecheckEvery = TimeSpan.FromMilliseconds(100),
            AheadRecheckEvery = TimeSpan.FromMilliseconds(150),
        };

    Task<int> Run(string? caller, params string[] args) => Verbs(caller).RunAsync(new[] { "lease" }.Concat(args).ToArray(), _stop.Token).WaitAsync(Limit);

    LeasesDocument Leases => LeasesDocument.Parse(_core.Documents.TryGetValue(LeasesDocument.Name, out var d) ? d.Value : default);

    ulong Version => _core.Documents.TryGetValue(LeasesDocument.Name, out var d) ? d.Version : 0;

    void End(string address) =>
        _core.Terminals[_core.Terminals.FindIndex(t => t.Address == address)] = _core.Terminals.Single(t => t.Address == address) with { State = "finished" };

    [Fact]
    public async Task A_lease_is_taken_listed_by_name_and_given_back()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "take", "stryker", "--ttl", "30m"));
        Assert.StartsWith("Lease stryker is yours until ", _out.ToString());
        Assert.Contains("Give it back as soon as you are done: peguwire lease give stryker", _out.ToString());
        Assert.Equal(("t1", Leases.Leases["stryker"].At + 30 * 60_000), (Leases.HolderOf("stryker", Now()), Leases.Leases["stryker"].Until));

        _out.GetStringBuilder().Clear();
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "ls"));
        Assert.StartsWith("stryker: held by t1 runner until ", _out.ToString());
        Assert.EndsWith("; queue: empty", _out.ToString().TrimEnd());

        _out.GetStringBuilder().Clear();
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "give", "stryker"));
        Assert.Equal("You hold no lease on stryker now, and wait in no queue.", _out.ToString().Trim());
        Assert.Null(Leases.HolderOf("stryker", Now()));

        _out.GetStringBuilder().Clear();
        Assert.Equal(LayoutVerbs.Done, await Run("t1"));
        Assert.Equal("stryker: free; queue: empty", _out.ToString().Trim());
    }

    [Fact]
    public async Task Json_says_the_lease_and_its_end_and_lists_holders_and_queues()
    {
        var json = new StringWriter();
        Assert.Equal(LayoutVerbs.Done, await Verbs("t1", json: true, json).RunAsync(["lease", "take", "stryker", "--ttl", "1h"], default));
        Assert.Equal($"{{\"lease\": \"stryker\", \"until\": {Leases.Leases["stryker"].Until}}}", json.ToString().Trim());

        await Run("t2", "take", "stryker", "--ttl", "1h", "--wait", "--timeout", "1s").ContinueWith(_ => { });
        Assert.Empty(Leases.Leases["stryker"].Queue); // the timed-out wait left the queue

        json = new StringWriter();
        End("t1");
        Assert.Equal(LayoutVerbs.Done, await Verbs("t2", json: true, json).RunAsync(["lease", "ls"], default));
        Assert.Contains("\"lease\": \"stryker\"", json.ToString());
        Assert.Contains("\"holder\": \"t1\"", json.ToString());
        Assert.Contains("\"holder_live\": false", json.ToString());
        Assert.Contains("\"queue\": []", json.ToString());
    }

    [Fact]
    public async Task A_held_lease_is_refused_with_its_holder_and_a_holder_that_ended_is_said_to_hold_it_still()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");

        Assert.Equal(LayoutVerbs.NotDone, await Run("t2", "take", "stryker", "--ttl", "1h"));
        Assert.StartsWith("peguwire: stryker is held by t1 until ", _err.ToString());
        Assert.Contains("Do not use it anyway: wait your turn with --wait.", _err.ToString());
        Assert.Empty(Leases.Leases["stryker"].Queue); // refusing does not queue

        End("t1");
        _out.GetStringBuilder().Clear();
        await Run("t2", "ls");
        Assert.Contains("by t1, which ended: its run may still go on; queue: empty", _out.ToString());
    }

    [Fact]
    public async Task Outside_a_terminal_there_is_no_one_to_hold_a_lease()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "take", "stryker", "--ttl", "1h"));
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "give", "stryker"));
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "take", "stryker", "--ttl", "1h", "--wait"));
        Assert.Contains("a lease belongs to a terminal", _err.ToString());
        Assert.Equal(0UL, Version);
    }

    [Theory]
    [InlineData("take", "stryker")]
    [InlineData("take", "stryker", "--ttl", "30")]
    [InlineData("take", "stryker", "--ttl", "25h")]
    [InlineData("take", "stryker", "--ttl", "30m", "--min-free", "six")]
    [InlineData("take", "stryker", "--ttl", "30m", "--min-free", "-1")]
    [InlineData("take", "stryker", "--ttl", "30m", "--min-free", "4097")]
    [InlineData("take", "two words", "--ttl", "1h")]
    [InlineData("take", "two words", "--ttl", "1h", "--wait")]
    [InlineData("take", "stryker", "--ttl", "30m", "--wait", "--timeout", "2d")]
    [InlineData("take", "stryker", "--ttl", "30m", "--colour")]
    [InlineData("give")]
    [InlineData("hold", "stryker")]
    public async Task What_does_not_read_is_a_usage_error_and_writes_nothing(params string[] args)
    {
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", args));
        Assert.StartsWith("peguwire: ", _err.ToString());
        Assert.DoesNotContain("wait your turn", _err.ToString());
        Assert.Equal(0UL, Version);
    }

    [Fact]
    public async Task A_bad_name_says_what_a_name_is_and_never_says_to_wait()
    {
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", "take", "two words", "--ttl", "1h"));
        Assert.Equal("peguwire: a lease's name is 1 to 40 letters, digits, '.', '-' or '_'.", _err.ToString().TrimEnd());
    }

    [Fact]
    public async Task A_refused_edit_says_why_and_a_newer_build_s_leases_are_never_written()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");
        _err.GetStringBuilder().Clear();
        Assert.Equal(LayoutVerbs.NotDone, await Run("t2", "give", "stryker"));
        Assert.StartsWith("peguwire: stryker is held by t1 until ", _err.ToString());

        _core.Documents[LeasesDocument.Name] = (System.Text.Json.JsonDocument.Parse("""{"v":2,"leases":{}}""").RootElement, 9);
        _err.GetStringBuilder().Clear();
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "take", "stryker", "--ttl", "1h"));
        Assert.Contains("written by a newer Peguwire", _err.ToString());
        Assert.Equal(9UL, Version);
    }

    [Fact]
    public async Task A_clash_is_read_and_applied_again_and_one_that_never_stops_is_said()
    {
        _core.Clashes = 2;
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "take", "stryker", "--ttl", "1h"));
        Assert.Equal("t1", Leases.HolderOf("stryker", Now()));

        _core.Clashes = LayoutVerbs.ConflictRetries + 1;
        Assert.Equal(LayoutVerbs.NotDone, await Run("t2", "take", "vm", "--ttl", "1h"));
        Assert.Contains("the leases kept changing; try again.", _err.ToString());
    }

    [Fact]
    public async Task A_waiter_queues_once_and_takes_the_lease_when_its_holder_gives_it_back()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");

        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Eventually.WaitAsync(() => Leases.Leases["stryker"].Queue.Count == 1);
        var queued = Version;
        _core.Announce();      // unrelated changes wake it, and it writes nothing for them
        _core.Announce();
        await Task.Delay(200);
        Assert.False(wait.IsCompleted);
        Assert.Equal(queued, Version);
        Assert.Equal([LeasesDocument.Name], Assert.Single(_core.Watched).Documents);

        await Run("t1", "give", "stryker");
        _core.Announce();

        Assert.Equal(LayoutVerbs.Done, await wait);
        Assert.Equal("t2", Leases.HolderOf("stryker", Now()));
        Assert.Empty(Leases.Leases["stryker"].Queue);
        Assert.Contains("Lease stryker is yours until ", _out.ToString());
    }

    [Fact]
    public async Task A_waiter_takes_the_lease_when_its_time_runs_out_with_nothing_announced()
    {
        var at = Now();
        _core.Documents[LeasesDocument.Name] = (new LeasesDocument
        {
            Leases = new Dictionary<string, Lease> { ["stryker"] = new() { Holder = "t1", At = at, Until = at + 400 } },
        }.ToJson(), 1);

        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Task.Delay(150);
        Assert.False(wait.IsCompleted);

        Assert.Equal(LayoutVerbs.Done, await wait);
        Assert.True(Now() >= at + 400);
        Assert.Equal("t2", Leases.HolderOf("stryker", Now()));
    }

    [Fact]
    public async Task A_waiter_with_a_memory_floor_takes_the_lease_once_the_memory_is_free()
    {
        _free = 2;
        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--min-free", "6", "--wait");
        await Eventually.WaitAsync(() => _core.Documents.ContainsKey(LeasesDocument.Name) && Leases.Leases["stryker"].Queue.Count == 1);
        await Task.Delay(250);
        Assert.False(wait.IsCompleted);

        _free = 8;

        Assert.Equal(LayoutVerbs.Done, await wait);
        Assert.Equal("t2", Leases.HolderOf("stryker", Now()));
    }

    [Fact]
    public async Task A_waiter_ahead_that_ended_is_passed_by_the_next_look_with_nothing_announced()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");
        _core.Documents[LeasesDocument.Name] = (Leases.Take("stryker", "t3", 3_600_000, 0, 16, new HashSet<string> { "t1", "t3" }, Now(), queue: true).Next!.ToJson(), Version + 1);
        await Run("t1", "give", "stryker");

        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Task.Delay(100);
        Assert.False(wait.IsCompleted); // t3 is first in line
        End("t3");

        Assert.Equal(LayoutVerbs.Done, await wait);
        Assert.Equal("t2", Leases.HolderOf("stryker", Now()));
    }

    [Fact]
    public async Task The_wait_ends_with_its_own_terminal()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");
        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Eventually.WaitAsync(() => Leases.Leases["stryker"].Queue.Count == 1);

        End("t2");
        _core.Announce();

        Assert.Equal(LayoutVerbs.NotDone, await wait);
        Assert.Contains("t2 ended; the wait ended with it.", _err.ToString());
    }

    [Fact]
    public async Task A_wait_that_times_out_leaves_the_queue_and_says_so()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");

        Assert.Equal(LayoutVerbs.NotDone, await Run("t2", "take", "stryker", "--ttl", "1h", "--wait", "--timeout", "1s"));

        Assert.Contains("stryker did not come free within", _err.ToString());
        Assert.Contains("you are off its queue", _err.ToString());
        Assert.Empty(Leases.Leases["stryker"].Queue);
    }

    [Fact]
    public async Task A_wait_refused_outright_says_why()
    {
        _free = null;

        Assert.Equal(LayoutVerbs.NotDone, await Run("t2", "take", "stryker", "--ttl", "1h", "--min-free", "4", "--wait"));

        Assert.StartsWith("peguwire: this computer's free memory cannot be read here", _err.ToString());
    }

    [Fact]
    public async Task Its_own_cancellation_ends_the_wait_as_cancelled()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");
        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Eventually.WaitAsync(() => Leases.Leases["stryker"].Queue.Count == 1);

        _stop.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
    }

    [Fact]
    public async Task A_lost_connection_during_the_wait_is_an_io_error_for_the_run_to_connect_again()
    {
        await Run("t1", "take", "stryker", "--ttl", "1h");
        var wait = Run("t2", "take", "stryker", "--ttl", "1h", "--wait");
        await Eventually.WaitAsync(() => Leases.Leases["stryker"].Queue.Count == 1);

        _core.Drop();

        await Assert.ThrowsAsync<IOException>(() => wait);
    }

    [Fact]
    public void Free_memory_is_read_from_meminfo_s_available_line_only()
    {
        Assert.Equal(8.0, FreeMemory.FromMeminfo("MemTotal:       16777216 kB\nMemFree:  1048576 kB\nMemAvailable:    8388608 kB\n"));
        Assert.Null(FreeMemory.FromMeminfo("MemTotal: 16777216 kB\nMemFree: 1048576 kB\n"));
        Assert.Null(FreeMemory.FromMeminfo("MemAvailable: lots kB\n"));
        Assert.Null(FreeMemory.FromMeminfo("MemAvailable: 8388608 MB\n"));
        Assert.Null(FreeMemory.FromMeminfo("MemAvailable: -8 kB\n"));
    }

    [Fact]
    public void Free_memory_is_read_on_this_computer()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Assert.Skip("free memory is read only on Windows and Linux (design 39 §2)");
        Assert.InRange(FreeMemory.Gigabytes() ?? -1, 0.01, 4096);
    }
}
