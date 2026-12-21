using System.Text;
using Fili.Peguwire.Command;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

public class ReporterTests
{
    readonly FakeFiles _files = new();
    readonly FakeStore _store = new();
    readonly FakeLabels _labels = new();
    readonly FakeStatus _status = new();

    Reporter Reporter => new(_files, _store, _labels, _status);

    /// <summary>Records whether it was closed, and what it held then.</summary>
    sealed class Closing : MemoryStream
    {
        public byte[]? AtClose;
        protected override void Dispose(bool disposing)
        {
            AtClose ??= ToArray();
            base.Dispose(disposing);
        }
    }

    [Fact]
    public void The_status_line_tee_passes_its_input_on_byte_for_byte_and_closes_it_before_reporting()
    {
        byte[] input = [.. "{\"model\":{\"id\":\"opus\"}}"u8, 0xFF, 0x00, (byte)'\r', (byte)'\n'];
        var output = new Closing();
        byte[]? reported = null;
        bool closedFirst = false;

        Fili.Peguwire.Command.Program.Tee(new MemoryStream(input), output, bytes =>
        {
            closedFirst = output.AtClose is not null;
            reported = bytes;
        });

        Assert.Equal(input, output.AtClose);
        Assert.True(closedFirst, "the person's status line must get its end of input before the report runs");
        Assert.Equal(input, reported);
    }

    [Fact]
    public void A_failing_report_never_reaches_the_status_line()
    {
        var output = new Closing();
        Fili.Peguwire.Command.Program.Tee(new MemoryStream("{}"u8.ToArray()), output, _ => throw new InvalidOperationException());
        Assert.Equal("{}"u8.ToArray(), output.AtClose);
    }

    const string Line = """{"session_id":"s-1","model":{"id":"m"},"context_window":{"used_percentage":6,"context_window_size":200000}}""";

    [Fact]
    public void The_record_goes_on_the_callers_terminal_as_base64_JSON()
    {
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line, now: 42));

        var (terminal, key, _) = Assert.Single(_labels.Set);
        Assert.Equal("t7", terminal);
        Assert.Equal("peguwire.agent", key);
        Assert.Equal("""{"v":1,"seq":1,"at":42,"agent":"claude","session":"s-1","model":"m","ctx":{"size":200000,"pct":6},"turns":0,"began":42,"compactions":0}""", _labels.LastJson);
    }

    [Fact]
    public void A_call_that_changes_nothing_sets_nothing()
    {
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line, now: 1));
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line, now: 2));
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line.Replace("\"used_percentage\":6", "\"used_percentage\":7"), now: 3));

        Assert.Equal(2, _labels.Set.Count);
        Assert.Contains("\"seq\":2,\"at\":3", _labels.LastJson);
    }

    [Fact]
    public void Another_session_on_the_same_terminal_starts_afresh()
    {
        Reporter.Report(new ClaudeAdapter(), Call.Of("PreCompact", """{"session_id":"s-1"}"""));
        Reporter.Report(new ClaudeAdapter(), Call.Of("PreCompact", """{"session_id":"s-1"}"""));
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", """{"session_id":"s-2","context_window":{"used_percentage":1}}"""));

        Assert.Contains("\"compactions\":0", _labels.LastJson);
        Assert.Contains("\"session\":\"s-2\"", _labels.LastJson);
        Assert.Contains("\"seq\":3,", _labels.LastJson); // the terminal's sequence goes on, so a viewer still orders its values
    }

    [Fact]
    public void Outside_a_Herdr_terminal_nothing_happens()
    {
        _files.Vars.Remove("HC_TERMINAL_ID");
        Reporter.Report(new GeminiAdapter(), Call.Of("BeforeAgent", """{"session_id":"g-1"}"""));
        Assert.Empty(_labels.Set);
        Assert.Empty(_status.Written);
    }

    [Fact]
    public void A_hook_without_a_terminal_reports_on_the_one_its_nearest_ancestor_writes_to()
    {
        // As Cursor ran it (seen live, 2026-12-12): hook 30 under bash 20 (a session of its own, no terminal)
        // under cursor-agent 10, whose terminal is /dev/pts/7, under the core's holder 5 (none).
        const int pts7 = 136 << 8 | 7;
        var procs = new Dictionary<int, (int Parent, int Tty)> { [30] = (20, 0), [20] = (10, 0), [10] = (5, pts7), [5] = (1, 0), [1] = (0, 0) };
        (int, int)? Stat(int p) => procs.TryGetValue(p, out var s) ? s : null;

        Assert.Equal("/dev/pts/7", TerminalStatus.AncestorTerminal(30, Stat));
        // Run by the agent itself, its parent's terminal; the nearer one where two have one.
        procs = new() { [30] = (10, 0), [10] = (5, pts7), [5] = (1, 136 << 8 | 2) };
        Assert.Equal("/dev/pts/7", TerminalStatus.AncestorTerminal(30, Stat));
        // Only a few processes up: never a terminal far above (the one a whole desktop session started in).
        procs = new() { [30] = (29, 0), [29] = (28, 0), [28] = (27, 0), [27] = (26, 0), [26] = (10, 0), [10] = (1, pts7) };
        Assert.Null(TerminalStatus.AncestorTerminal(30, Stat));
        // Nor init's.
        procs = new() { [30] = (1, 0), [1] = (0, pts7) };
        Assert.Null(TerminalStatus.AncestorTerminal(30, Stat));
        // A terminal that is no pty (a console, /dev/tty1: major 4) is none of an agent's.
        procs = new() { [30] = (10, 0), [10] = (5, 4 << 8 | 1) };
        Assert.Null(TerminalStatus.AncestorTerminal(30, Stat));
        // Minor numbers past 255 (/dev/pts/300 is major 137, minor 44).
        Assert.Equal("/dev/pts/300", TerminalStatus.Pts(137 << 8 | 44));
    }

    [Fact]
    public void A_claude_hook_that_grok_runs_labels_nothing_but_grok_s_own_does()
    {
        // Grok runs ~/.claude/settings.json's hooks too, and says so in each hook's environment.
        _files.Vars["GROK_HOOK_EVENT"] = "Stop";
        Reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"s-1"}"""));
        Assert.Empty(_labels.Set);

        Reporter.Report(Reporter.Adapters["grok"], Call.Of("Stop", """{"session_id":"01a26669-d6a5-7070-bd83-facd9ebfc1ee"}"""));
        Assert.Contains("\"agent\":\"grok\"", _labels.LastJson);
    }

    [Fact]
    public void A_claude_hook_that_reasonix_runs_labels_nothing_but_reasonix_s_own_does()
    {
        // Reasonix runs ~/.claude/settings.json's hooks too; every hook it runs has REASONIX_AGENT_CHILD.
        _files.Vars["REASONIX_AGENT_CHILD"] = "1";
        Reporter.Report(new ClaudeAdapter(), Call.Of("Stop", """{"session_id":"20261212-150158.198893509-gemini-3.5-flash-lite"}"""));
        Assert.Empty(_labels.Set);

        Reporter.Report(Reporter.Adapters["reasonix"], Call.Of("Stop", """{"sessionId":"20261212-150158.198893509-gemini-3.5-flash-lite","turn":1}"""));
        Assert.Contains("\"agent\":\"reasonix\"", _labels.LastJson);
    }

    [Fact]
    public void A_label_that_failed_is_tried_again_next_call()
    {
        _labels.Succeeds = false;
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line));
        _labels.Succeeds = true;
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline", Line));

        Assert.Equal(2, _labels.Set.Count);
    }

    [Fact]
    public void An_agent_without_state_of_its_own_gets_it_reported()
    {
        Reporter.Report(new GeminiAdapter(), Call.Of("Notification", """{"session_id":"g-1","notification_type":"ToolPermission"}"""));
        Assert.Equal(["blocked/permission/gemini"], _status.Written);
    }

    [Fact]
    public void Nothing_the_agent_wrote_reaches_the_label()
    {
        const string words = "do not leak these words";
        Reporter.Report(new ClaudeAdapter(), Call.Of("statusline",
            $$$"""{"session_id":"s-1","prompt":"{{{words}}}","cwd":"/{{{words}}}","output_style":{"name":"{{{words}}}"},"context_window":{"used_percentage":3}}"""));
        Reporter.Report(new OpenCodeAdapter(), Call.Of("session.updated",
            """{"properties":{"info":{"id":"o-1","title":"WORDS","tokens":{"input":1}}}}""".Replace("WORDS", words)));

        Assert.All(_labels.Set, l => Assert.DoesNotContain("leak", Encoding.UTF8.GetString(Convert.FromBase64String(l.Value))));
    }

    [Theory]
    [InlineData("01a26669-d6a5-7070-bd83-facd9ebfc1ee", true)]
    [InlineData("claude-opus-5-5", true)]
    [InlineData("-rf", false)] // typed into --resume, it would be an option
    [InlineData("ses_x\n", false)]
    [InlineData("two words", false)]
    public void An_id_is_its_own_characters_and_never_starts_as_an_option(string value, bool kept) =>
        Assert.Equal(kept ? value : null, Reporter.Id(value));
}

public class ReadCallTests
{
    [Fact]
    public void A_JSON_argument_wins_over_stdin_and_names_the_event()
    {
        var input = Fili.Peguwire.Command.Program.ReadCall(["""{"type":"agent-turn-complete","thread-id":"c-1"}"""], () => throw new InvalidOperationException("stdin read"));
        Assert.Equal("agent-turn-complete", input!.Event);
    }

    [Fact]
    public void A_named_event_wins_over_the_JSONs_own()
    {
        Assert.Equal("agentStop", Fili.Peguwire.Command.Program.ReadCall(["agentStop"], () => """{"hook_event_name":"Other"}""")!.Event);
        Assert.Equal("Stop", Fili.Peguwire.Command.Program.ReadCall([], () => """{"hook_event_name":"Stop"}""")!.Event);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    public void Input_that_is_not_a_JSON_object_is_no_call(string stdin)
    {
        Assert.Null(Fili.Peguwire.Command.Program.ReadCall([], () => stdin));
    }
}

public class FileTailTests : IDisposable
{
    readonly TempFolder _temp = new("peguwire-tail-");

    string _file => Path.Combine(_temp.Path, "tail.jsonl");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Finds_the_last_marked_line_behind_a_long_tail()
    {
        var filler = new string('x', 100_000);
        File.WriteAllText(_file, "{\"n\":1,\"token_count\":1}\n{\"n\":2,\"token_count\":1}\r\n" + string.Join("\n", Enumerable.Repeat($"{{\"f\":\"{filler}\"}}", 5)) + "\n");

        Assert.Equal("{\"n\":2,\"token_count\":1}", FileTail.LastLine(_file, "token_count"));
    }

    [Fact]
    public void A_missing_file_or_marker_is_null()
    {
        File.WriteAllText(_file, "{\"a\":1}\n");
        Assert.Null(FileTail.LastLine(_file, "token_count"));
        Assert.Null(FileTail.LastLine(_file + ".none", "token_count"));
    }
}

public class RecordStoreTests : IDisposable
{
    readonly TempFolder _temp = new("peguwire-store-");

    /// <summary>The store's folder, not made yet: the store makes it.</summary>
    string _folder => Path.Combine(_temp.Path, "records");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Keeps_the_last_record_per_key()
    {
        var store = new RecordStore(_folder);
        store.Update("scratch-t7", _ => new Kept(new AgentRecord { Agent = "codex", Seq = 3, Compactions = 2 }));
        store.Update("scratch-t8", _ => new Kept(new AgentRecord { Agent = "gemini" }));

        AgentRecord? seen = null;
        store.Update("scratch-t7", r => { seen = r?.Record; return null; });

        Assert.Equal(3, seen!.Seq);
        Assert.Equal(2, seen.Compactions);
    }
}
