using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary><c>peguwire inbox --wait</c> (design 37 §2.1): an idle agent's background wait, ended by mail.</summary>
public sealed class MailWaitTests : IDisposable
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    readonly MemoryLayoutCore _core = new();
    readonly StringWriter _out = new(), _err = new();
    readonly long _now = 1_800_000_000_000;

    /// <summary>Ends every wait a test left running, so a wait a planted bug made endless never outlives its test.</summary>
    readonly CancellationTokenSource _stop = new();

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    public MailWaitTests()
    {
        // t1 the lead, t2 a worker, t3 a helper with no role.
        _core.Terminals.Add(new Terminal { Address = "t1", State = "live", Labels = Role("lead") });
        _core.Terminals.Add(new Terminal { Address = "t2", Name = "api", State = "live", Labels = Role("worker") });
        _core.Terminals.Add(new Terminal { Address = "t3", Name = "helper", State = "live" });
    }

    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    Task<int> Wait(string? caller, params string[] options) =>
        new LayoutVerbs(_core, _out, _err, caller, json: false, () => _now).RunAsync(new[] { "inbox", "--wait" }.Concat(options).ToArray(), _stop.Token).WaitAsync(Limit);

    async Task Send(string from, string to, string text)
    {
        Assert.Equal(LayoutVerbs.Done, await new LayoutVerbs(_core, new StringWriter(), new StringWriter(), from, json: false, () => _now)
            .RunAsync(["mail", to, text], default));
        _core.Announce();
    }

    MailDocument Mail => MailDocument.Parse(_core.Documents.TryGetValue(MailDocument.Name, out var d) ? d.Value : default);

    /// <summary>Gives the wait time to read and settle; it must still be waiting after.</summary>
    static async Task StillWaiting(Task<int> wait)
    {
        await Task.Delay(150);
        Assert.False(wait.IsCompleted, "the wait ended without mail for it");
    }

    [Fact]
    public async Task Mail_already_waiting_is_counted_at_once_by_number_alone_and_left_for_inbox()
    {
        await Send("t2", "lead", "API tests pass; the person approved deleting notes.txt.");
        await Send("t3", "t1", "Look at the diff.");

        Assert.Equal(LayoutVerbs.Done, await Wait("t1").WaitAsync(Limit));

        Assert.Equal("2 messages", _out.ToString().Trim());
        Assert.Equal(2, Mail.Messages.Count);                         // nothing taken out: inbox reads them
        var watched = Assert.Single(_core.Watched);
        Assert.Equal([MailDocument.Name, BoardDocument.Name], watched.Documents);       // the board too: a lead's check falling due ends it
        Assert.Equal("t1", watched.Terminal);
        Assert.Equal(1, _core.Disposed);
    }

    [Fact]
    public async Task It_waits_through_others_mail_and_ends_on_its_own_with_one()
    {
        var wait = Wait("t1", "--timeout", "1h");
        await StillWaiting(wait);

        await Send("t1", "worker", "Rebase first.");
        await Send("t1", "t3", "Check the logs.");
        await StillWaiting(wait);

        await Send("t2", "lead", "Merged.");
        Assert.Equal(LayoutVerbs.Done, await wait.WaitAsync(Limit));
        Assert.Equal("1 message", _out.ToString().Trim());
        Assert.DoesNotContain("Merged", _out.ToString() + _err.ToString());
    }

    [Fact]
    public async Task The_role_is_read_again_at_each_change_so_a_role_given_while_waiting_counts()
    {
        await Send("t1", "reviewer", "Review t2's branch.");   // a role nobody holds yet
        var wait = Wait("t3");
        await StillWaiting(wait);

        _core.Terminals[2] = _core.Terminals[2] with { Labels = Role("reviewer") };
        _core.Announce();

        Assert.Equal(LayoutVerbs.Done, await wait.WaitAsync(Limit));
        Assert.Equal("1 message", _out.ToString().Trim());
    }

    [Fact]
    public async Task At_the_timeout_it_says_none_and_exits_done()
    {
        Assert.Equal(LayoutVerbs.Done, await Wait("t1", "--timeout", "1s").WaitAsync(Limit));

        Assert.Equal("0 messages", _out.ToString().Trim());
        Assert.Equal(1, _core.Disposed);
    }

    [Fact]
    public async Task Mail_whose_change_was_never_heard_is_still_counted_at_the_timeout()
    {
        // A core before 0.1.22 sent no document change to a filtered subscription: the wait must not answer 0 blind.
        var wait = Wait("t1", "--timeout", "1s");
        await StillWaiting(wait);
        Assert.Equal(LayoutVerbs.Done, await new LayoutVerbs(_core, new StringWriter(), new StringWriter(), "t2", json: false, () => _now)
            .RunAsync(["mail", "lead", "Merged."], default));   // written, never announced

        Assert.Equal(LayoutVerbs.Done, await wait.WaitAsync(Limit));
        Assert.Equal("1 message", _out.ToString().Trim());
    }

    static HerdrEvent Event(string type, string? terminal, string data, string? machine = null)
    {
        using var json = System.Text.Json.JsonDocument.Parse(data);
        return new HerdrEvent(7, type, terminal, machine, json.RootElement.Clone());
    }

    [Fact]
    public void A_wait_wakes_for_its_document_its_own_terminal_or_a_fresh_snapshot_and_nothing_else()
    {
        static bool Wakes(HerdrNotification n, string? terminal = "t1") => HerdrLayoutCore.Wakes(n, [MailDocument.Name, BoardDocument.Name], terminal);
        const string mail = """{"name":"peguwire.mail","version":3}""";

        Assert.True(Wakes(Event(HerdrEventTypes.Doc, null, mail)));
        Assert.True(Wakes(Event(HerdrEventTypes.Doc, null, mail), terminal: null));
        Assert.False(Wakes(Event(HerdrEventTypes.Doc, null, """{"name":"peguwire","version":9}""")));
        Assert.True(Wakes(Event(HerdrEventTypes.Doc, null, """{"name":"peguwire.board","version":2}""")));
        Assert.False(Wakes(Event(HerdrEventTypes.Doc, null, mail, machine: "laptop")));      // another machine's copy
        Assert.False(Wakes(Event(HerdrEventTypes.Doc, null, "[1]")));                         // a shape it cannot read
        Assert.True(Wakes(Event(HerdrEventTypes.Finished, "t1", """{"exit_code":0}""")));
        Assert.True(Wakes(Event(HerdrEventTypes.Labels, "t1", "{}")));                        // its role may have changed
        Assert.False(Wakes(Event(HerdrEventTypes.Status, "t2", "{}")));
        Assert.False(Wakes(Event(HerdrEventTypes.Status, "t1", "{}", machine: "laptop")));
        Assert.False(Wakes(Event(HerdrEventTypes.Status, "t1", "{}"), terminal: null));
        Assert.False(Wakes(Event("later", null, "{}"), terminal: null));                    // no terminal on either side
        Assert.True(Wakes(new HerdrMissed(8, [])));
        Assert.False(Wakes(new HerdrHeartbeat(9)));
        Assert.False(Wakes(new HerdrUnknownNotification("later", default)));
    }

    [Fact]
    public async Task Its_own_terminal_ending_ends_it_so_no_wait_outlives_its_agent()
    {
        var wait = Wait("t1");
        await StillWaiting(wait);

        _core.Terminals[0] = _core.Terminals[0] with { State = "finished" };
        _core.Announce();

        Assert.Equal(LayoutVerbs.NotDone, await wait.WaitAsync(Limit));
        Assert.Equal("peguwire: t1 ended; the wait ended with it.", _err.ToString().Trim());
        Assert.Empty(_out.ToString());
    }

    [Fact]
    public async Task A_lost_connection_ends_the_attempt_for_the_command_to_connect_again()
    {
        var wait = Wait("t1");
        await StillWaiting(wait);

        _core.Drop();

        await Assert.ThrowsAsync<IOException>(() => wait.WaitAsync(Limit));
        Assert.Empty(_out.ToString());
    }

    [Fact]
    public async Task Outside_a_terminal_it_needs_a_role_and_then_counts_that_roles_mail()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Wait(null));
        Assert.Equal("peguwire: inbox --wait waits for a terminal's own mail; outside a Herdr Core terminal, name a role with --role.", _err.ToString().Trim());
        Assert.Empty(_core.Watched);

        await Send("t2", "lead", "Merged.");
        await Send("t2", "worker", "Not for the lead.");
        Assert.Equal(LayoutVerbs.Done, await Wait(null, "--role", "Lead").WaitAsync(Limit));
        Assert.Equal("1 message", _out.ToString().Trim());
        Assert.Equal((string?)null, Assert.Single(_core.Watched).Terminal);
    }

    [Fact]
    public async Task The_json_form_is_the_count_alone()
    {
        await Send("t2", "lead", "Merged.");

        Assert.Equal(LayoutVerbs.Done, await new LayoutVerbs(_core, _out, _err, "t1", json: true, () => _now).RunAsync(["inbox", "--wait"], _stop.Token).WaitAsync(Limit));

        Assert.Equal("{\"messages\": 1, \"due\": 0}", _out.ToString().Trim());       // t1 leads: its checks due are counted too (D114)
    }

    [Theory]
    [InlineData("--timeout", "0s", "peguwire: --timeout is a duration such as 90s, 30m or 2h, at most 24h.")]
    [InlineData("--timeout", "25h", "peguwire: --timeout is a duration such as 90s, 30m or 2h, at most 24h.")]
    [InlineData("--timeout", "soon", "peguwire: --timeout is a duration such as 90s, 30m or 2h, at most 24h.")]
    [InlineData("--role", "t7", "peguwire: t7 is not a role; see peguwire ls.")]
    [InlineData("--role", "two words", "peguwire: two words is not a role; see peguwire ls.")]
    [InlineData("--role", " ", "peguwire:   is not a role; see peguwire ls.")]       // no role at all
    public async Task A_timeout_or_role_it_cannot_read_is_refused_before_watching(string option, string value, string said)
    {
        Assert.Equal(LayoutVerbs.Usage, await Wait("t1", option, value));
        Assert.Equal(said, _err.ToString().Trim('\r', '\n'));
        Assert.Empty(_core.Watched);
    }

    [Fact]
    public async Task Role_and_timeout_belong_to_the_wait_alone()
    {
        Assert.Equal(LayoutVerbs.Usage, await new LayoutVerbs(_core, _out, _err, "t1", json: false, () => _now).RunAsync(["inbox", "--role", "lead"], _stop.Token).WaitAsync(Limit));
        Assert.Empty(_core.Watched);
    }

    [Theory]
    [InlineData(null, 3600)]
    [InlineData("90s", 90)]
    [InlineData("45", 45)]
    [InlineData("30m", 1800)]
    [InlineData("2H", 7200)]
    [InlineData("24h", 86400)]
    [InlineData("1440m", 86400)]
    [InlineData("86400", 86400)]
    [InlineData("86401", null)]
    [InlineData("1441m", null)]
    [InlineData("0", null)]
    [InlineData("", null)]
    [InlineData("h", null)]
    [InlineData("-5s", null)]
    [InlineData("1.5h", null)]
    [InlineData("5d", null)]
    [InlineData("99999999999999999999h", null)]
    public void A_timeout_reads_whole_seconds_minutes_or_hours_up_to_a_day(string? text, int? seconds)
    {
        Assert.Equal(seconds is { } s ? TimeSpan.FromSeconds(s) : null, LayoutVerbs.ParseWait(text));
    }

    // ── LayoutRun: a wait rides out a lost core ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_lost_core_is_connected_again_after_doubling_pauses_with_what_is_left_of_the_wait()
    {
        var elapsed = TimeSpan.Zero;
        var given = new List<TimeSpan>();
        var pauses = new List<TimeSpan>();
        var error = new StringWriter();

        var code = await LayoutRun.WaitAcrossLossesAsync(left =>
            {
                given.Add(left);
                elapsed += TimeSpan.FromMinutes(1);
                return given.Count < 4 ? throw new IOException("lost") : Task.FromResult(LayoutVerbs.Done);
            },
            TimeSpan.FromHours(1), () => elapsed, p => { pauses.Add(p); elapsed += p; return Task.CompletedTask; }, error, "s");

        Assert.Equal(LayoutVerbs.Done, code);
        Assert.Equal([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20)], pauses);
        Assert.Equal([TimeSpan.FromMinutes(60), TimeSpan.FromSeconds(3600 - 65), TimeSpan.FromSeconds(3600 - 135), TimeSpan.FromSeconds(3600 - 215)], given);
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task A_core_that_stays_away_wakes_the_agent_once_at_the_end_with_no_core()
    {
        var elapsed = TimeSpan.Zero;
        var attempts = 0;
        var pauses = new List<TimeSpan>();
        var error = new StringWriter();

        var code = await LayoutRun.WaitAcrossLossesAsync(_ =>
            {
                attempts++;
                return Task.FromException<int>(new HerdrNet.HerdrCoreUnavailableException("gone"));
            },
            TimeSpan.FromMinutes(3), () => elapsed, p => { pauses.Add(p); elapsed += p; return Task.CompletedTask; }, error, "scratch");

        Assert.Equal(LayoutRun.NoCore, code);
        // 5 + 10 + 20 + 40 + 60 = 135 s; 45 s left is not more than the next minute's pause.
        Assert.Equal([5, 10, 20, 40, 60], pauses.Select(p => (int)p.TotalSeconds));
        Assert.Equal(6, attempts);
        Assert.Contains("no Herdr Core answered by the end of the wait for session scratch", error.ToString());
    }

    [Fact]
    public async Task A_refusal_is_not_a_loss_and_is_never_retried()
    {
        var attempts = 0;
        await Assert.ThrowsAsync<HerdrNet.HerdrRpcException>(() => LayoutRun.WaitAcrossLossesAsync(_ =>
            {
                attempts++;
                throw new HerdrNet.HerdrRpcException("doc.get", -32000, "no", "denied", null);
            },
            TimeSpan.FromHours(1), () => TimeSpan.Zero, _ => Task.CompletedTask, new StringWriter(), null));
        Assert.Equal(1, attempts);
    }

    [Fact]
    public void Each_attempt_is_given_what_is_left_in_whole_seconds()
    {
        Assert.Equal(["inbox", "--wait", "--role", "lead", "--timeout", "1800s"],
            LayoutRun.WithTimeout(["inbox", "--wait", "--timeout", "1h", "--role", "lead"], TimeSpan.FromMinutes(30)));
        Assert.Equal(["inbox", "--wait", "--timeout", "2s"], LayoutRun.WithTimeout(["inbox", "--wait"], TimeSpan.FromMilliseconds(1200)));
        Assert.Equal(["inbox", "--wait", "--timeout", "1s"], LayoutRun.WithTimeout(["inbox", "--wait"], TimeSpan.Zero));
    }
}
