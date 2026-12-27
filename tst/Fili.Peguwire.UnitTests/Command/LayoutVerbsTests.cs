using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>The layout verbs agents run (design 21 §4), against a core in memory.</summary>
public sealed class LayoutVerbsTests
{
    internal sealed class MemoryCore : ILayoutCore
    {
        public List<Terminal> Terminals { get; } = [];
        public Dictionary<string, (JsonElement Value, ulong Version)> Documents { get; } = [];
        public List<(string Address, IReadOnlyDictionary<string, string> Labels)> Labelled { get; } = [];

        /// <summary>Writes refused as conflicts before one goes through; another viewer writes at each.</summary>
        public int Clashes { get; set; }
        public Func<string, JsonElement>? OtherWriter { get; set; }

        public Task<IReadOnlyList<Terminal>> TerminalsAsync(CancellationToken cancel) => Task.FromResult<IReadOnlyList<Terminal>>(Terminals);

        public Task LabelAsync(string address, IReadOnlyDictionary<string, string> labels, CancellationToken cancel)
        {
            Labelled.Add((address, labels));
            var i = Terminals.FindIndex(t => t.Address == address);
            var merged = new Dictionary<string, string>(Terminals[i].Labels);
            foreach (var (k, v) in labels)
                if (v.Length == 0) merged.Remove(k);
                else merged[k] = v;
            Terminals[i] = Terminals[i] with { Labels = merged };
            return Task.CompletedTask;
        }

        public Task<(JsonElement Value, ulong Version)> GetAsync(string name, CancellationToken cancel) =>
            Task.FromResult(Documents.TryGetValue(name, out var d) ? d : (JsonDocument.Parse("null").RootElement, 0UL));

        public Task<bool> TrySetAsync(string name, JsonElement value, ulong version, CancellationToken cancel)
        {
            var current = Documents.TryGetValue(name, out var d) ? d.Version : 0;
            if (Clashes > 0)
            {
                Clashes--;
                Documents[name] = (OtherWriter?.Invoke(name) ?? (Documents.TryGetValue(name, out var o) ? o.Value : JsonDocument.Parse("null").RootElement), current + 1);
                return Task.FromResult(false);
            }
            if (version != current)
                return Task.FromResult(false);
            Documents[name] = (value, current + 1);
            return Task.FromResult(true);
        }

        /// <summary>Linked machines' documents, by machine then name; a machine in <see cref="Unreachable"/> refuses.</summary>
        public Dictionary<(string Machine, string Name), (JsonElement Value, ulong Version)> On { get; } = [];
        public HashSet<string> Unreachable { get; } = [];

        public Task<(JsonElement Value, ulong Version)> GetOnAsync(string name, string machine, CancellationToken cancel) =>
            Unreachable.Contains(machine)
                ? throw new HerdrNet.HerdrRpcException("doc.get", -32000, "the machine is not connected", "unavailable", null)
                : Task.FromResult(On.TryGetValue((machine, name), out var d) ? d : (JsonDocument.Parse("null").RootElement, 0UL));

        public Task<bool> TrySetOnAsync(string name, JsonElement value, ulong version, string machine, CancellationToken cancel)
        {
            var current = On.TryGetValue((machine, name), out var d) ? d.Version : 0;
            if (version != current)
                return Task.FromResult(false);
            On[(machine, name)] = (value, current + 1);
            return Task.FromResult(true);
        }

        /// <summary>What each start was given, in order; a start is refused while <see cref="RunRefusal"/> is set.</summary>
        public List<TerminalRunOptions> Started { get; } = [];
        public string? RunRefusal { get; set; }
        public List<string> Removed { get; } = [];

        public Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options, CancellationToken cancel)
        {
            if (RunRefusal is { } why)
                return Task.FromResult<(string?, string?)>((null, why));
            Started.Add(options);
            var address = $"t{Terminals.Count + Removed.Count + 1}";
            Terminals.Add(new Terminal
            {
                Address = address, Name = options.Name, State = "live", Argv = options.Argv ?? [], Cwd = options.Cwd ?? "",
                Labels = options.Labels ?? new Dictionary<string, string>(),
            });
            return Task.FromResult<(string?, string?)>((address, null));
        }

        public Task<string?> RemoveAsync(string address, CancellationToken cancel)
        {
            Removed.Add(address);
            Terminals.RemoveAll(t => t.Address == address);
            return Task.FromResult<string?>(null);
        }

        /// <summary>What each watch heard from (document, terminal); a test announces a change with <see cref="Announce"/>, and <see cref="Drop"/> ends the connection.</summary>
        public List<(string Document, string? Terminal)> Watched { get; } = [];
        readonly System.Threading.Channels.Channel<bool> _changes = System.Threading.Channels.Channel.CreateUnbounded<bool>();
        public int Disposed { get; private set; }

        public void Announce() => _changes.Writer.TryWrite(true);
        public void Drop() => _changes.Writer.TryComplete();

        public Task<ILayoutChanges> WatchAsync(string document, string? terminal, CancellationToken cancel)
        {
            Watched.Add((document, terminal));
            return Task.FromResult<ILayoutChanges>(new MemoryChanges(this));
        }

        sealed class MemoryChanges(MemoryCore core) : ILayoutChanges
        {
            public async Task<bool> NextAsync(CancellationToken cancel) =>
                await core._changes.Reader.WaitToReadAsync(cancel) && core._changes.Reader.TryRead(out _);

            public ValueTask DisposeAsync()
            {
                core.Disposed++;
                return ValueTask.CompletedTask;
            }
        }

        public WorkspaceDocument Layout => WorkspaceDocument.Parse(GetAsync(WorkspaceDocument.Name, default).Result.Value);
        public AsksDocument Asks => AsksDocument.Parse(GetAsync(AsksDocument.Name, default).Result.Value);
    }

    readonly MemoryCore _core = new();
    readonly StringWriter _out = new(), _err = new();

    public LayoutVerbsTests()
    {
        _core.Terminals.Add(new Terminal { Address = "t1", Name = "lead", State = "live", Labels = new Dictionary<string, string> { ["herdr.seen"] = "4" } });
        _core.Terminals.Add(new Terminal { Address = "t2", Name = "helper", State = "live", Labels = new Dictionary<string, string> { ["herdr.seen"] = "2" } });
        _core.Terminals.Add(new Terminal { Address = "t3", Name = "helper2", State = "live" });
    }

    Task<int> Run(string? caller, params string[] args) =>
        new LayoutVerbs(_core, _out, _err, caller, json: true, () => 1234).RunAsync(args, default);

    async Task<string> NewWorkspace(string name)
    {
        Assert.Equal(LayoutVerbs.Done, await Run(null, "workspace", "new", name));
        return _out.ToString().Trim().Split('\n')[^1].Trim();
    }

    [Fact]
    public async Task Workspace_move_and_place_put_a_terminal_beside_the_caller_on_its_workspaces_screen()
    {
        var w = await NewWorkspace("Review");
        Assert.Equal("Review", _core.Layout.Find(w)!.Name);

        Assert.Equal(LayoutVerbs.Done, await Run(null, "move", "lead", "Review"));
        Assert.Equal(LayoutVerbs.Done, await Run(null, "move", "t2", w));
        Assert.Equal(w, _core.Terminals[0].Labels[WorkspaceDocument.WorkspaceLabel]);

        Assert.Equal(LayoutVerbs.Done, await Run(null, "place", "t1"));
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "place", "helper"));
        var tab = _core.Layout.Find(w)!.Tabs[0];
        Assert.Equal(2, tab.PaneCount);
        Assert.Equal("t1", LayoutPlanner.PaneAt(tab, 0));
        Assert.Equal("t2", LayoutPlanner.PaneAt(tab, 1));

        // --tab: into the caller's pane, as a tab, not a third pane.
        Assert.Equal(LayoutVerbs.Done, await Run(null, "move", "t3", w));
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "place", "t3", "--tab"));
        tab = _core.Layout.Find(w)!.Tabs[0];
        Assert.Equal(2, tab.PaneCount);
        Assert.Equal(["t1", "t3"], tab.StackAt(0));
    }

    [Fact]
    public async Task Moving_out_of_a_workspace_takes_it_off_that_workspaces_panes()
    {
        var w = await NewWorkspace("Review");
        await Run(null, "move", "t1", w);
        await Run(null, "place", "t1");
        Assert.Equal(0, _core.Layout.Find(w)!.Tabs[0].PaneHolding("t1"));

        Assert.Equal(LayoutVerbs.Done, await Run(null, "move", "t1", "none"));
        Assert.False(_core.Terminals[0].Labels.ContainsKey(WorkspaceDocument.WorkspaceLabel));
        Assert.Equal(-1, _core.Layout.Find(w)!.Tabs[0].PaneHolding("t1"));
    }

    [Fact]
    public async Task Workspace_remove_takes_only_an_empty_workspace_and_never_touches_a_terminal()
    {
        var w = await NewWorkspace("Review");
        var kept = await NewWorkspace("Other");
        await Run(null, "move", "t1", w);
        await Run(null, "place", "t1");

        // Still holding t1: refused, said why, nothing written.
        var version = _core.Documents[WorkspaceDocument.Name].Version;
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "workspace", "remove", "Review"));
        Assert.Contains("t1", _err.ToString());
        Assert.NotNull(_core.Layout.Find(w));
        Assert.Equal(version, _core.Documents[WorkspaceDocument.Name].Version);

        // Moved out, it goes (by name), and nothing but the layout changes: no label, no terminal.
        await Run(null, "move", "t1", "none");
        var labelled = _core.Labelled.Count;
        Assert.Equal(LayoutVerbs.Done, await Run(null, "workspace", "remove", "Review"));
        Assert.Null(_core.Layout.Find(w));
        Assert.NotNull(_core.Layout.Find(kept));
        Assert.Equal(labelled, _core.Labelled.Count);
        Assert.Equal(3, _core.Terminals.Count);

        // By id too; one no longer there is refused with its reason.
        Assert.Equal(LayoutVerbs.Done, await Run(null, "workspace", "remove", kept));
        Assert.Empty(_core.Layout.Workspaces);
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "workspace", "remove", kept));
        Assert.Contains("no workspace", _err.ToString());
        Assert.Equal(LayoutVerbs.Usage, await Run(null, "workspace", "remove"));
    }

    [Fact]
    public async Task A_finished_terminal_still_holds_its_workspace()
    {
        var w = await NewWorkspace("Done work");
        _core.Terminals[2] = _core.Terminals[2] with { State = "exited", Labels = new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = w } };

        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "workspace", "remove", w));
        Assert.Contains("t3", _err.ToString());
        Assert.NotNull(_core.Layout.Find(w));
    }

    [Fact]
    public async Task Flag_makes_it_unread_and_leaves_one_ask_per_terminal_the_newest()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "flag", "t2", "--note", "tests failed"));
        var (address, labels) = Assert.Single(_core.Labelled);
        Assert.Equal("t2", address);
        Assert.Equal("", labels["herdr.seen"]);
        Assert.Equal("tests failed", _core.Asks.Asks["t2"].Note);
        Assert.Equal(1234, _core.Asks.Asks["t2"].At);
        Assert.Equal("t1", _core.Asks.Asks["t2"].By);

        // Left out, it is the caller; a new flag replaces that terminal's last.
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "flag"));
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "flag", "t2", "--note", "now the build"));
        Assert.Equal(["t2"], _core.Asks.Asks.Keys.Order().ToArray());
        Assert.Equal("now the build", _core.Asks.Asks["t2"].Note);
        // Nothing but the layout's and the asks' own: no focus, no other label.
        Assert.All(_core.Labelled, l => Assert.Equal(["herdr.seen"], l.Labels.Keys.ToArray()));
    }

    [Fact]
    public async Task Link_and_unlink_only_leave_the_person_a_request_from_the_asking_terminal()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "link", " desk ", "--note", "to run its tests"));
        var ask = _core.Asks.Asks["t1"];
        Assert.Equal("desk", ask.Link);
        Assert.Null(ask.Unlink);
        Assert.Equal("t1", ask.By);
        Assert.Equal("to run its tests", ask.Note);
        Assert.Contains("Nothing is linked until they confirm", _out.ToString());
        // A request is not a look: no terminal is made unread, and nothing else is touched.
        Assert.Empty(_core.Labelled);

        // The asking terminal's newest request replaces its last, whichever kind.
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "unlink", "desk"));
        Assert.Equal(["t1"], _core.Asks.Asks.Keys.ToArray());
        Assert.Equal("desk", _core.Asks.Asks["t1"].Unlink);
        Assert.Null(_core.Asks.Asks["t1"].Link);
    }

    [Theory]
    [InlineData(null, LayoutVerbs.NotDone, "link", "desk")]           // outside a terminal: no one is asking
    [InlineData("t1", LayoutVerbs.Usage, "link")]                     // no computer
    [InlineData("t1", LayoutVerbs.Usage, "link", "desk", "laptop")]   // two
    [InlineData("t1", LayoutVerbs.Usage, "link", "desk\nlaptop")]     // not one line
    [InlineData("t1", LayoutVerbs.Usage, "link", "  ")]
    [InlineData("t1", LayoutVerbs.Usage, "unlink", "desk", "--force")]
    public async Task A_link_request_with_no_asker_or_no_plain_computer_is_refused(string? caller, int code, params string[] args)
    {
        Assert.Equal(code, await Run(caller, args));
        Assert.Empty(_core.Asks.Asks);
    }

    [Fact]
    public async Task Hand_only_leaves_the_person_the_command_word_for_word_from_the_asking_terminal()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "hand", "--note", "the release", "--", "  git push --tags origin main "));
        var ask = _core.Asks.Asks["t1"];
        Assert.Equal("git push --tags origin main", ask.Command);
        Assert.Equal(("t1", "the release"), (ask.By, ask.Note));
        Assert.Null(ask.Computer);
        Assert.Contains("Peguwire never runs it", _out.ToString());
        // Nothing runs, nothing is made unread or started.
        Assert.Empty(_core.Labelled);
        Assert.Empty(_core.Started);

        // The asking terminal's newest ask replaces its last, whichever kind.
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "link", "desk"));
        Assert.Null(_core.Asks.Asks["t1"].Command);
    }

    [Theory]
    [InlineData(null, LayoutVerbs.NotDone, "hand", "git push")]             // outside a terminal: no one is handing it
    [InlineData("t1", LayoutVerbs.Usage, "hand")]                          // no command
    [InlineData("t1", LayoutVerbs.Usage, "hand", "git", "push")]           // two arguments: quote it as one
    [InlineData("t1", LayoutVerbs.Usage, "hand", "git add .\ngit commit")]  // two lines would run as two
    [InlineData("t1", LayoutVerbs.Usage, "hand", "  ")]
    [InlineData("t1", LayoutVerbs.Usage, "hand", "--run", "git push")]
    public async Task A_handed_command_with_no_asker_or_not_one_line_is_refused(string? caller, int code, params string[] args)
    {
        Assert.Equal(code, await Run(caller, args));
        Assert.Empty(_core.Asks.Asks);
    }

    [Fact]
    public async Task A_command_too_long_is_refused_never_cut()
    {
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", "hand", new string('x', AsksDocument.MaxCommand + 1)));
        Assert.Empty(_core.Asks.Asks);
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "hand", new string('x', AsksDocument.MaxCommand)));
    }

    [Fact]
    public async Task An_edit_that_meets_another_viewers_write_is_made_again_on_theirs()
    {
        var w = await NewWorkspace("Review");
        // Another viewer adds a workspace at the moment the name is written.
        _core.Clashes = 1;
        _core.OtherWriter = name => _core.Layout.AddWorkspace("w-other", "Theirs", "t-other").ToJson();

        Assert.Equal(LayoutVerbs.Done, await Run(null, "name", "t1", "Lead agent"));
        Assert.Equal("Lead agent", _core.Layout.Names["t1"]);
        Assert.NotNull(_core.Layout.Find("w-other"));
        Assert.NotNull(_core.Layout.Find(w));

        // The same for an ask: another agent's lands first, and both stay.
        await Run(null, "flag", "t1");
        _core.Clashes = 1;
        _core.OtherWriter = name => _core.Asks.With("t3", new Ask { At = 9 }).ToJson();
        Assert.Equal(LayoutVerbs.Done, await Run(null, "flag", "t2"));
        Assert.Equal(["t1", "t2", "t3"], _core.Asks.Asks.Keys.Order().ToArray());
    }

    [Fact]
    public async Task A_layout_a_newer_Peguwire_wrote_is_never_written()
    {
        _core.Documents[WorkspaceDocument.Name] = (JsonDocument.Parse("""{"v":2,"workspaces":[]}""").RootElement, 7);
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "workspace", "new", "Review"));
        Assert.Equal(7UL, _core.Documents[WorkspaceDocument.Name].Version);
        Assert.Contains("newer Peguwire", _err.ToString());
    }

    [Fact]
    public async Task A_name_two_terminals_share_and_a_terminal_in_no_workspace_are_refused_never_guessed()
    {
        await Run(null, "name", "t1", "twin");
        await Run(null, "name", "t2", "twin");
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "flag", "twin"));
        Assert.Contains("t1, t2", _err.ToString());
        Assert.Empty(_core.Labelled);

        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "place", "t3"));
        Assert.Contains("in no workspace", _err.ToString());
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "flag"));
        Assert.Equal(LayoutVerbs.Usage, await Run(null, "kill", "t1"));
    }

    [Fact]
    public async Task Ls_lists_workspaces_their_panes_and_the_terminals_in_none()
    {
        var w = await NewWorkspace("Review");
        await Run(null, "move", "t1", w);
        await Run(null, "place", "t1");
        _out.GetStringBuilder().Clear();

        Assert.Equal(LayoutVerbs.Done, await Run("t1", "ls"));
        using var ls = JsonDocument.Parse(_out.ToString());
        var ws = ls.RootElement.GetProperty("workspaces")[0];
        Assert.Equal("Review", ws.GetProperty("name").GetString());
        Assert.Equal("t1", ws.GetProperty("terminals")[0].GetProperty("address").GetString());
        Assert.Equal("t1", ws.GetProperty("panes")[0].GetProperty("shows").GetString());
        Assert.Equal(["t2", "t3"], ls.RootElement.GetProperty("loose").EnumerateArray().Select(t => t.GetProperty("address").GetString()!).ToArray());
        Assert.Equal("t1", ls.RootElement.GetProperty("caller").GetString());
    }

    [Theory]
    [InlineData(true, "ls")]
    [InlineData(true, "--json", "ls")]
    [InlineData(true, "--session", "s", "--json", "flag")]
    [InlineData(true, "--json", "--session", "s", "move", "t1", "none")]
    [InlineData(false, "report", "claude")]
    [InlineData(false, "--session", "ls")]
    [InlineData(false, "--json")]
    public void A_layout_verb_is_found_after_the_options_in_front_of_it(bool layout, params string[] args) =>
        Assert.Equal(layout, Fili.Peguwire.Command.Program.IsLayout(args));

    [Theory]
    [InlineData("t9", "s", "s", "t9")]
    [InlineData("t9", null, null, "t9")]
    [InlineData("t9", "mine", "other", null)]
    [InlineData(null, "s", "s", null)]
    public void The_caller_counts_only_on_its_own_core(string? terminal, string? terminalSession, string? session, string? expected) =>
        Assert.Equal(expected, LayoutRun.Caller(terminal, terminalSession, session));

    [Fact]
    public void The_asks_keep_what_a_newer_build_wrote_and_a_note_is_one_short_line()
    {
        var stored = JsonDocument.Parse("""{"v":1,"asks":{"t1":{"at":5,"note":"a","colour":"red"}},"later":true}""").RootElement;
        var asks = AsksDocument.Parse(stored).With("t2", new Ask { At = 6, Note = new string('x', 500) });
        var json = asks.ToJson().GetRawText();
        Assert.Contains("\"later\":true", json);
        Assert.Contains("\"colour\":\"red\"", json);
        Assert.Equal(AsksDocument.MaxNote, asks.Asks["t2"].Note!.Length);
        Assert.False(AsksDocument.Parse(JsonDocument.Parse("""{"v":2}""").RootElement).Writable);
    }
}
