using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// What the app asks the core to do to a terminal, over a scripted core: each call's own method, a failure coming
/// back as the person's message (the core's words and its hint), ending and removing kept in the default log, and
/// never a typed line or a path in it.
/// </summary>
public sealed class CoreTerminalActionsTests : IAsyncDisposable
{
    readonly ScriptedCore _core = new();
    readonly ConnectionSupervisor _supervisor;
    readonly LevelLogger _log = new();
    readonly CoreTerminalActions _actions;

    public CoreTerminalActionsTests()
    {
        _supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = _core.Transport, FirstAttempts = 1, MirrorTerminals = false });
        _actions = new CoreTerminalActions(_supervisor, _log);
    }

    async Task ConnectAsync()
    {
        _supervisor.Start();
        await Eventually.WaitAsync(() => _supervisor.Current is not null);
    }

    void Answer(string method, ScriptedCore.Scripted answer) => _core.Answers[method] = _ => answer;

    static ScriptedCore.Scripted Ok(string json) => new(json);

    static string Wait(bool ended, string? status = null, string reason = "status") =>
        $$"""{"terminal":"t1","ended":{{(ended ? "true" : "false")}},"reason":"{{reason}}","turn":2{{(status is null ? "" : $",\"status\":\"{status}\"")}}}""";

    string[] Params(string method) { lock (_core.Requests) return _core.Requests.Where(r => r.Method == method).Select(r => r.Params).ToArray(); }

    [Fact]
    public async Task Without_a_core_nothing_is_asked_and_each_says_so_its_own_way()
    {
        Assert.Equal(Tr.Core_NotConnected, await _actions.LabelAsync("t1", TerminalLabels.Pinned(true)));
        Assert.Equal(Tr.Core_NotConnected, await _actions.EndAsync("t1"));
        Assert.Equal((null, Tr.Core_NotConnected), await _actions.RunAsync(new TerminalRunOptions()));
        Assert.Equal((false, Tr.Core_NotConnected), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromSeconds(1)));
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Assert.Null(await _actions.GetLiveAsync("t1"));
        Assert.Null(await _actions.FileExistsAsync("a.md", null, null));
        Assert.Equal(Tr.Core_NotConnected, await _actions.WriteFileAsync("a.md", "task", null));
    }

    [Fact]
    public async Task Each_action_is_its_own_method_and_only_ending_and_removing_are_warnings()
    {
        await ConnectAsync();
        foreach (var method in new[] { HerdrMethods.TerminalLabel, HerdrMethods.TerminalKeep, HerdrMethods.TerminalKill, HerdrMethods.TerminalSend })
            Answer(method, Ok(ScriptedCore.TerminalJson("t1")));
        Answer(HerdrMethods.TerminalRm, Ok("""{"removed":"t1"}"""));
        Answer(HerdrMethods.TerminalSend, Ok("""{"turn":1}"""));

        Assert.Null(await _actions.LabelAsync("t1", TerminalLabels.Pinned(true)));
        Assert.Null(await _actions.KeepAsync("t1", true));
        Assert.Null(await _actions.EndAsync("t1"));
        Assert.Null(await _actions.RemoveAsync("t1"));
        Assert.Null(await _actions.SendAsync("t1", "secret words"));

        Assert.Null(await _actions.KeepAsync("t1", false));
        Assert.Equal([true, false], Params(HerdrMethods.TerminalKeep).Select(p => p.Contains("\"keep\":true", StringComparison.Ordinal)));
        Assert.Contains("\"secret words\"", Assert.Single(Params(HerdrMethods.TerminalSend)), StringComparison.Ordinal);
        Assert.Equal(
            [(LogLevel.Information, "terminal.label"), (LogLevel.Information, "terminal.keep"), (LogLevel.Warning, "terminal.kill"),
             (LogLevel.Warning, "terminal.rm"), (LogLevel.Information, "terminal.send"), (LogLevel.Information, "terminal.keep")],
            _log.Entries.Select(e => (e.Level, e.Message.Split(' ')[0])));
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("secret", StringComparison.Ordinal)); // never what was typed
    }

    [Fact]
    public async Task A_refusal_is_the_cores_words_with_its_hint_and_a_failed_end_is_still_a_warning()
    {
        await ConnectAsync();
        Answer(HerdrMethods.TerminalKill, ScriptedCore.Scripted.Fails("not_found", "list terminals first"));
        Answer(HerdrMethods.TerminalLabel, ScriptedCore.Scripted.Fails("busy"));
        Answer(HerdrMethods.TerminalRun, ScriptedCore.Scripted.Fails("bad_cwd", "no such folder"));

        Assert.Equal("not_found (list terminals first)", await _actions.EndAsync("t1"));
        Assert.Equal("busy", await _actions.LabelAsync("t1", TerminalLabels.Pinned(false)));
        Assert.Equal((null, "bad_cwd (no such folder)"), await _actions.RunAsync(new TerminalRunOptions()));
        Assert.Equal(LogLevel.Warning, _log.Entries.First(e => e.Message.StartsWith("terminal.kill", StringComparison.Ordinal)).Level);
    }

    [Fact]
    public async Task A_run_gives_the_new_terminals_address()
    {
        await ConnectAsync();
        Answer(HerdrMethods.TerminalRun, Ok(ScriptedCore.TerminalJson("t42")));
        Assert.Equal(("t42", null), await _actions.RunAsync(new TerminalRunOptions()));
    }

    [Fact]
    public async Task A_sent_line_waits_without_force_and_its_turn_is_over_once_ended_not_on_a_question()
    {
        await ConnectAsync();
        var waits = new Queue<string>();
        _core.Answers[HerdrMethods.TerminalWait] = _ => Ok(waits.Count > 0 ? waits.Dequeue() : Wait(false, reason: "timeout"));

        // Over at once.
        Answer(HerdrMethods.TerminalSend, Ok($$"""{"turn":1,"wait":{{Wait(true, "idle")}}}"""));
        Assert.Equal((true, null), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromSeconds(5)));
        var sent = Assert.Single(Params(HerdrMethods.TerminalSend));
        Assert.Contains("\"wait\":true", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("force", sent, StringComparison.Ordinal);
        Assert.Contains("\"timeout\":5", sent, StringComparison.Ordinal); // the limit, under a minute's check-in
        Assert.Empty(Params(HerdrMethods.TerminalWait));

        // A check-in, then over.
        Answer(HerdrMethods.TerminalSend, Ok($$"""{"turn":1,"wait":{{Wait(false, reason: "timeout")}}}"""));
        waits.Enqueue(Wait(true, "done"));
        Assert.Equal((true, null), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromSeconds(5)));
        Assert.Contains("\"terminal\":\"t1\"", Assert.Single(Params(HerdrMethods.TerminalWait)), StringComparison.Ordinal);

        // Stopped to ask the person: not over; looked at again, then over.
        Answer(HerdrMethods.TerminalSend, Ok($$"""{"turn":1,"wait":{{Wait(true, "blocked")}}}"""));
        waits.Enqueue(Wait(true, "idle"));
        var asked = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal((true, null), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromSeconds(1)));
        Assert.True(asked.Elapsed >= TimeSpan.FromMilliseconds(500), "an agent asking is looked at again after a pause, not at once");

        // Still working when the limit comes: not over.
        Answer(HerdrMethods.TerminalSend, Ok($$"""{"turn":1,"wait":{{Wait(false, reason: "timeout")}}}"""));
        Assert.Equal((false, null), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromMilliseconds(200)).WaitAsync(TimeSpan.FromSeconds(10))); // a wait past its limit fails, never hangs

        // Refused: why.
        Answer(HerdrMethods.TerminalSend, ScriptedCore.Scripted.Fails("blocked", "it asks something"));
        Assert.Equal((false, "blocked (it asks something)"), await _actions.SendAndWaitAsync("t1", "go", TimeSpan.FromSeconds(1)));
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("go", StringComparison.Ordinal) && !e.Message.Contains("ago", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Waiting_for_a_word_other_than_working_gives_it_only_when_a_status_ended_the_wait()
    {
        await ConnectAsync();
        Answer(HerdrMethods.TerminalWait, Ok(Wait(true, "idle")));
        Assert.Equal("idle", await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Assert.Contains("\"timeout\":1", Assert.Single(Params(HerdrMethods.TerminalWait)), StringComparison.Ordinal);

        Answer(HerdrMethods.TerminalWait, Ok(Wait(true, "idle", reason: "exit")));
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Answer(HerdrMethods.TerminalWait, Ok(Wait(false, reason: "timeout")));
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Answer(HerdrMethods.TerminalWait, Ok(Wait(false, "idle"))); // a word, but the wait did not end on it
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Answer(HerdrMethods.TerminalWait, Ok($$"""{"terminal":"t1","ended":true,"reason":"status","turn":2,"status":""}"""));
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
        Answer(HerdrMethods.TerminalWait, ScriptedCore.Scripted.Fails("not_found"));
        Assert.Null(await _actions.WaitNotWorkingAsync("t1", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task A_terminal_is_read_live_from_the_core_and_gone_is_null()
    {
        await ConnectAsync();
        Answer(HerdrMethods.TerminalGet, Ok(ScriptedCore.TerminalJson("t7")));
        Assert.Equal("t7", (await _actions.GetLiveAsync("t7"))?.Address);
        Assert.Contains("\"terminal\":\"t7\"", Assert.Single(Params(HerdrMethods.TerminalGet)), StringComparison.Ordinal);
        Answer(HerdrMethods.TerminalGet, ScriptedCore.Scripted.Fails("not_found"));
        Assert.Null(await _actions.GetLiveAsync("t7"));
    }

    [Theory]
    [InlineData(null, true)]               // it read past the end: the file is there
    [InlineData("invalid_params", true)]   // a line past the end refused: there too
    [InlineData("not_found", false)]
    [InlineData("denied", null)]           // the core cannot say
    public async Task A_file_is_found_without_reading_any_of_it(string? refusal, bool? expected)
    {
        await ConnectAsync();
        Answer(HerdrMethods.FileRead, refusal is null ? Ok("""{"text":"","first":1,"last":0,"lines":3}""") : ScriptedCore.Scripted.Fails(refusal));

        Assert.Equal(expected, await _actions.FileExistsAsync(".peguwire/task.md", "/srv", "box"));
        var asked = Assert.Single(Params(HerdrMethods.FileRead));
        Assert.Contains($"\"offset\":{int.MaxValue}", asked, StringComparison.Ordinal);
        Assert.Contains("\"limit\":1", asked, StringComparison.Ordinal);
        Assert.Contains("\"on\":\"box\"", asked, StringComparison.Ordinal);
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("task.md", StringComparison.Ordinal)); // never the path
    }

    [Fact]
    public async Task A_task_file_is_written_as_text_and_a_refusal_says_why()
    {
        await ConnectAsync();
        Answer(HerdrMethods.FileWrite, Ok("""{"path":"/srv/.peguwire/task.md","bytes":4}"""));
        Assert.Null(await _actions.WriteFileAsync(".peguwire/task.md", "fix it", "/srv"));
        Assert.Contains("\"cwd\":\"/srv\"", Assert.Single(Params(HerdrMethods.FileWrite)), StringComparison.Ordinal);
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains("fix it", StringComparison.Ordinal) || e.Message.Contains("task.md", StringComparison.Ordinal));

        Answer(HerdrMethods.FileWrite, ScriptedCore.Scripted.Fails("denied", "read-only folder"));
        Assert.Equal("denied (read-only folder)", await _actions.WriteFileAsync(".peguwire/task.md", "fix it", "/srv"));
    }

    /// <summary>Every message logged, with its level.</summary>
    sealed class LevelLogger : ILogger<CoreTerminalActions>
    {
        readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<(LogLevel Level, string Message)> Entries { get { lock (_entries) return _entries.ToArray(); } }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_entries)
                _entries.Add((logLevel, formatter(state, exception)));
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync();
        await _core.DisposeAsync();
    }
}
