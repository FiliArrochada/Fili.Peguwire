using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.Command.Layout;

/// <summary>
/// The layout verbs agents run (design 21 §4): <c>ls</c>, <c>workspace new</c>, <c>workspace remove</c>,
/// <c>move</c>, <c>place</c>, <c>name</c>, <c>flag</c>, the requests <c>link</c> and <c>unlink</c>, <c>again</c>
/// (LayoutVerbs.Again.cs), the messages <c>mail</c> and <c>inbox</c> (LayoutVerbs.Mail.cs) and the <c>board</c>
/// (LayoutVerbs.Board.cs). Each edits only what is Peguwire's: core document <c>peguwire</c> by the app's own pure
/// edits (re-applied on a version clash), label <c>peguwire.workspace</c>, label <c>herdr.seen</c> dropped, and core
/// documents <c>peguwire.asks</c>, <c>peguwire.mail</c> and <c>peguwire.board</c>. Never ends, types into or focuses a
/// terminal (ADR-0009, §6). What it removes: an empty workspace from the layout, and, for <c>again</c> only, the
/// ended record a terminal it started replaced (D88).
/// Exit codes: 0 done, 1 not done (said why on stderr), 2 usage.
/// Never logs or echoes a note.
/// </summary>
internal sealed partial class LayoutVerbs(ILayoutCore core, TextWriter output, TextWriter error, string? caller, bool json, Func<long> now,
    Func<string, IReadOnlyList<string>?>? findProgram = null, Func<double?>? freeMemoryGb = null, IAskedQuestions? askedQuestions = null)
{
    /// <summary>The questions this computer's terminals asked, to tell an answer from a forgery (C19).</summary>
    readonly IAskedQuestions asked = askedQuestions ?? new MemoryAskedQuestions();

    /// <summary>This computer's free memory in GB, null when it cannot be read (<see cref="FreeMemory"/>; tests give their own).</summary>
    readonly Func<double?> freeMemory = freeMemoryGb ?? FreeMemory.Gigabytes;

    internal const int Done = 0, NotDone = 1, Usage = 2;

    /// <summary>Writes after the first conflicting one.</summary>
    internal const int ConflictRetries = 4;

    internal const string SeenLabel = "herdr.seen";

    /// <summary>
    /// How <c>--json</c> output is written: indented, and readable, so an apostrophe, <c>&lt;</c>, <c>&amp;</c> or a
    /// letter outside ASCII is printed as itself rather than as <c>\u0027</c>. The relaxed encoder's "unsafe" is about
    /// pasting into HTML, which this output never is; control characters, a terminal's escape among them, stay escaped.
    /// </summary>
    internal static readonly JsonWriterOptions Printed = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The verbs this class takes, as the first argument.</summary>
    internal static readonly string[] Verbs = ["ls", "workspace", "move", "place", "name", "flag", "link", "unlink", "hand", "again", "mail", "inbox", "board", "lease", "ask"];

    public async Task<int> RunAsync(string[] args, CancellationToken cancel)
    {
        switch (args)
        {
            case ["ls"]:
                return await LsAsync(cancel).ConfigureAwait(false);
            case ["workspace", "new", var name] when !string.IsNullOrWhiteSpace(name):
                return await NewWorkspaceAsync(name.Trim(), cancel).ConfigureAwait(false);
            case ["workspace", "remove", var spec] when !string.IsNullOrWhiteSpace(spec):
                return await RemoveWorkspaceAsync(spec, cancel).ConfigureAwait(false);
            case ["move", var t, var to]:
                return await MoveAsync(t, to, cancel).ConfigureAwait(false);
            case ["name", var t, var name]:
                return await NameAsync(t, name, cancel).ConfigureAwait(false);
            case ["place", .. var rest] when Options(rest, ["--beside"], ["--tab"]) is { } o && o.Positional.Count <= 1:
                return await PlaceAsync(o.Positional.FirstOrDefault(), o.Values.GetValueOrDefault("--beside"), o.Flags.Contains("--tab"), cancel).ConfigureAwait(false);
            case ["flag", .. var rest] when Options(rest, ["--note"], []) is { } o && o.Positional.Count <= 1:
                return await FlagAsync(o.Positional.FirstOrDefault(), o.Values.GetValueOrDefault("--note"), cancel).ConfigureAwait(false);
            case ["again", .. var rest] when Options(rest, ["--workspace"], ["--restarted"]) is { } o && Choice(o) == 1:
                return await AgainAsync(o.Positional, o.Values.GetValueOrDefault("--workspace"), o.Flags.Contains("--restarted"), cancel).ConfigureAwait(false);
            case [var verb and ("link" or "unlink"), .. var rest] when Options(rest, ["--note"], []) is { Positional.Count: 1 } o:
                return await AskLinkAsync(o.Positional[0], verb == "link", o.Values.GetValueOrDefault("--note"), cancel).ConfigureAwait(false);
            case ["hand", .. var rest] when Options(rest, ["--note"], []) is { Positional.Count: 1 } o:
                return await HandAsync(o.Positional[0], o.Values.GetValueOrDefault("--note"), cancel).ConfigureAwait(false);
            case ["mail", .. var rest] when Options(rest, ["--kind", "--state"], []) is { Positional.Count: 2 } o:
                return await MailAsync(o.Positional[0], o.Positional[1], o.Values.GetValueOrDefault("--kind") ?? "report",
                    o.Values.GetValueOrDefault("--state"), cancel).ConfigureAwait(false);
            case ["inbox", .. var rest] when Options(rest, ["--role", "--timeout"], ["--wait"]) is { Positional.Count: 0 } o && o.Flags.Contains("--wait"):
                return await InboxWaitAsync(o.Values.GetValueOrDefault("--role"), o.Values.GetValueOrDefault("--timeout"), cancel).ConfigureAwait(false);
            case ["inbox", .. var rest] when Options(rest, [], ["--keep"]) is { Positional.Count: 0 } o:
                return await InboxAsync(o.Flags.Contains("--keep"), cancel).ConfigureAwait(false);
            case ["board", .. var rest]:
                return await BoardAsync(rest, cancel).ConfigureAwait(false);
            case ["lease", .. var rest]:
                return await LeaseAsync(rest, cancel).ConfigureAwait(false);
            case ["ask", .. var rest]:
                return await AskQuestionAsync(rest, cancel).ConfigureAwait(false);
            default:
                error.WriteLine("peguwire: unknown or incomplete command; see peguwire --skill.");
                return Usage;
        }
    }

    sealed record Parsed(List<string> Positional, Dictionary<string, string> Values, HashSet<string> Flags);

    /// <summary>Positional arguments, options that take a value, and flags; null on an unknown option or a missing value.</summary>
    static Parsed? Options(string[] args, string[] valued, string[] flags)
    {
        var parsed = new Parsed([], [], []);
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            // Everything after a bare "--" is positional: a message may start with dashes.
            if (a == "--")
            {
                parsed.Positional.AddRange(args.Skip(i + 1));
                break;
            }
            if (valued.Contains(a))
            {
                if (++i >= args.Length) return null;
                parsed.Values[a] = args[i];
            }
            else if (flags.Contains(a))
                parsed.Flags.Add(a);
            else if (a.StartsWith("--", StringComparison.Ordinal))
                return null;
            else
                parsed.Positional.Add(a);
        }
        return parsed;
    }

    // ── ls ──────────────────────────────────────────────────────────────────────────────────────

    async Task<int> LsAsync(CancellationToken cancel)
    {
        var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
        var document = WorkspaceDocument.Parse((await core.GetAsync(WorkspaceDocument.Name, cancel).ConfigureAwait(false)).Value);
        string? Member(Terminal t) => t.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) is { Length: > 0 } w ? w : null;

        if (json)
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, Printed))
            {
                w.WriteStartObject();
                w.WriteStartArray("workspaces");
                foreach (var ws in document.Workspaces)
                {
                    w.WriteStartObject();
                    w.WriteString("id", ws.Id);
                    w.WriteString("name", ws.Name);
                    w.WriteStartArray("terminals");
                    foreach (var t in terminals.Where(t => Member(t) == ws.Id))
                        WriteTerminal(w, t, document);
                    w.WriteEndArray();
                    w.WriteStartArray("panes");
                    if (ws.Tabs.FirstOrDefault() is { } tab)
                        foreach (var i in tab.Tree.Leaves())
                        {
                            w.WriteStartObject();
                            w.WriteNumber("pane", i);
                            if (LayoutPlanner.PaneAt(tab, i) is { } shown) w.WriteString("shows", shown);
                            else w.WriteNull("shows");
                            w.WriteStartArray("tabs");
                            foreach (var s in tab.StackAt(i)) w.WriteStringValue(s);
                            w.WriteEndArray();
                            w.WriteEndObject();
                        }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("loose");
                foreach (var t in terminals.Where(t => Member(t) is not { } id || document.Find(id) is null))
                    WriteTerminal(w, t, document);
                w.WriteEndArray();
                if (caller is not null) w.WriteString("caller", caller);
                w.WriteEndObject();
            }
            output.WriteLine(Encoding.UTF8.GetString(stream.ToArray()));
            return Done;
        }

        foreach (var ws in document.Workspaces)
        {
            output.WriteLine($"{ws.Name}  ({ws.Id})");
            var tab = ws.Tabs.FirstOrDefault();
            foreach (var t in terminals.Where(t => Member(t) == ws.Id))
            {
                var pane = tab?.PaneHolding(t.Address) is >= 0 and var p ? $"  pane {p}" + (LayoutPlanner.PaneAt(tab!, p) == t.Address ? "" : " (tab)") : "";
                output.WriteLine($"  {Line(t, document)}{pane}");
            }
        }
        var loose = terminals.Where(t => Member(t) is not { } id || document.Find(id) is null).ToList();
        if (loose.Count > 0)
        {
            output.WriteLine("No workspace");
            foreach (var t in loose)
                output.WriteLine($"  {Line(t, document)}");
        }
        return Done;
    }

    static string? DisplayName(Terminal t, WorkspaceDocument document) =>
        document.Names.GetValueOrDefault(t.Address) ?? t.Name;

    string Line(Terminal t, WorkspaceDocument document) =>
        $"{t.Address}{(DisplayName(t, document) is { } n ? $"  {n}" : "")}{(TerminalRoles.Of(t.Labels) is { } r ? $"  role {r}" : "")}  {t.State}{(t.Address == caller ? "  (you)" : "")}";

    static void WriteTerminal(Utf8JsonWriter w, Terminal t, WorkspaceDocument document)
    {
        w.WriteStartObject();
        w.WriteString("address", t.Address);
        if (DisplayName(t, document) is { } name) w.WriteString("name", name);
        if (TerminalRoles.Of(t.Labels) is { } role) w.WriteString("role", role);
        w.WriteString("state", t.State);
        w.WriteEndObject();
    }

    // ── workspace new, workspace remove, move, name ─────────────────────────────────────────────

    async Task<int> NewWorkspaceAsync(string name, CancellationToken cancel)
    {
        var id = WorkspaceDocument.NewId("w-");
        if (!await UpdateLayoutAsync(d => d.AddWorkspace(id, name, WorkspaceDocument.NewId("t-")), cancel).ConfigureAwait(false))
            return NotDone;
        output.WriteLine(id);
        return Done;
    }

    /// <summary>
    /// Takes an empty workspace out of the layout, by the app's own edit (<see cref="WorkspaceDocument.RemoveWorkspace"/>).
    /// Refused while any terminal belongs to it (label <c>peguwire.workspace</c>), a finished one included:
    /// the terminals are moved out first (<c>move &lt;t&gt; none</c>), so nothing is ended, removed or relabelled
    /// here. A workspace another viewer already removed is done.
    /// </summary>
    async Task<int> RemoveWorkspaceAsync(string spec, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        if (Workspace(document, spec) is not { } ws)
            return NotDone;
        var members = terminals.Where(t => t.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) == ws.Id).Select(t => t.Address).ToList();
        if (members.Count > 0)
        {
            error.WriteLine($"peguwire: {ws.Name} still holds {string.Join(", ", members)}; move each out first (peguwire move <t> none, or into another workspace). Only an empty workspace is removed.");
            return NotDone;
        }
        return await UpdateLayoutAsync(d => d.Find(ws.Id) is null ? d : d.RemoveWorkspace(ws.Id), cancel).ConfigureAwait(false)
            ? Done : NotDone;
    }

    async Task<int> MoveAsync(string spec, string to, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        if (Terminal(terminals, document, spec) is not { } t)
            return NotDone;
        string? target = null;
        if (to != "none")
        {
            if (Workspace(document, to) is not { } ws)
                return NotDone;
            target = ws.Id;
        }
        await core.LabelAsync(t.Address, new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = target ?? "" }, cancel).ConfigureAwait(false);
        // As the app: a workspace's split holds only its own terminals, so leaving one empties its pane there.
        return await UpdateLayoutAsync(d => d.Locate(t.Address).Where(l => l.Workspace.Id != target).ToList() is { Count: > 0 } left
            ? left.Aggregate(d, (doc, l) => doc.WithTab(l.Workspace.Id, l.Tab.Id, x => x.Without(t.Address)))
            : d, cancel).ConfigureAwait(false) ? Done : NotDone;
    }

    async Task<int> NameAsync(string spec, string name, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        if (Terminal(terminals, document, spec) is not { } t)
            return NotDone;
        return await UpdateLayoutAsync(d => d.WithName(t.Address, string.IsNullOrWhiteSpace(name) ? null : name.Trim()), cancel).ConfigureAwait(false)
            ? Done : NotDone;
    }

    // ── place ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Into its workspace's panes: beside <paramref name="besideSpec"/> (by default the caller) when that
    /// one is on screen there, split to its right, or as a tab in its pane (<paramref name="tab"/>, and
    /// always once the layout holds <see cref="LayoutPresets.MaxPanes"/>); otherwise where the app would
    /// open it (<see cref="LayoutPlanner.Place"/>). A terminal in no workspace is refused: move it first.
    /// </summary>
    async Task<int> PlaceAsync(string? spec, string? besideSpec, bool tab, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        if (Terminal(terminals, document, spec ?? caller) is not { } t)
            return NotDone;
        if (t.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) is not { Length: > 0 } membership || document.Find(membership) is null)
        {
            error.WriteLine($"peguwire: {t.Address} is in no workspace; move it into one first (peguwire move {t.Address} <workspace>).");
            return NotDone;
        }
        Terminal? beside = null;
        if (besideSpec is not null || (caller is not null && caller != t.Address))
        {
            beside = Terminal(terminals, document, besideSpec ?? caller, quiet: besideSpec is null);
            if (beside is null && besideSpec is not null)
                return NotDone;
        }
        if (beside?.Address == t.Address)
        {
            error.WriteLine("peguwire: a terminal cannot go beside itself.");
            return NotDone;
        }

        return await UpdateLayoutAsync(d =>
        {
            var ws = d.Find(membership);
            var shown = ws?.Tabs.FirstOrDefault();
            var at = beside is not null && shown is not null ? shown.PaneHolding(beside.Address) : -1;
            if (at < 0)
            {
                if (besideSpec is not null)
                {
                    error.WriteLine($"peguwire: {beside!.Address} is not on screen in {ws?.Name}; place it first, or leave out --beside.");
                    return null;
                }
                var placement = LayoutPlanner.Place(d, t.Address, membership, membership, 0);
                return placement.Change?.Invoke(d) ?? d;
            }
            var without = shown!.Without(t.Address);
            var next = tab || without.SplitPane(at, SplitSide.Right, t.Address) is not { } split
                ? without.AddToPane(at, t.Address)
                : split.Tab;
            return d.WithTab(membership, shown.Id, _ => next);
        }, cancel).ConfigureAwait(false) ? Done : NotDone;
    }

    // ── flag ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Asks the person to look (§5): unread again (label <c>herdr.seen</c> dropped) and an ask in
    /// <c>peguwire.asks</c>, replacing that terminal's last. Changes no screen and no focus.
    /// </summary>
    async Task<int> FlagAsync(string? spec, string? note, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        if (Terminal(terminals, document, spec ?? caller) is not { } t)
            return NotDone;
        await core.LabelAsync(t.Address, new Dictionary<string, string> { [SeenLabel] = "" }, cancel).ConfigureAwait(false);
        return await PutAskAsync(t.Address, new Ask { At = now(), By = caller, Note = note }, cancel).ConfigureAwait(false) ? Done : NotDone;
    }

    // ── link, unlink ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Asks the person to let this computer's terminals reach a computer they joined, or to stop (design 21
    /// §9.1, §10.3, §10.5: a terminal never links itself). Links nothing: it leaves a request in
    /// <c>peguwire.asks</c>, keyed by the asking terminal and replacing its last ask, which the Peguwire on
    /// this computer offers to link behind the same confirmation as *Get access*. Outside a terminal there is
    /// no one asking: the person links it in Peguwire.
    /// </summary>
    async Task<int> AskLinkAsync(string computer, bool link, string? note, CancellationToken cancel)
    {
        if (caller is null)
        {
            error.WriteLine("peguwire: link a computer in Peguwire (Get access, under the computer you joined); from a terminal, this only asks the person.");
            return NotDone;
        }
        computer = computer.Trim();
        if (computer.Length is 0 or > AsksDocument.MaxComputer || computer.Any(char.IsControl))
        {
            error.WriteLine($"peguwire: name the computer as Peguwire lists it (1 to {AsksDocument.MaxComputer} characters, one line).");
            return Usage;
        }
        var ask = link
            ? new Ask { At = now(), By = caller, Note = note, Link = computer }
            : new Ask { At = now(), By = caller, Note = note, Unlink = computer };
        if (!await PutAskAsync(caller, ask, cancel).ConfigureAwait(false))
            return NotDone;
        output.WriteLine(link
            ? $"Asked the person to let this computer's terminals reach {computer}. Nothing is linked until they confirm in Peguwire; then it is in hc machine ls. Wait; do not retry."
            : $"Asked the person to stop this computer's terminals reaching {computer}. It stays linked until they confirm in Peguwire.");
        return Done;
    }

    // ── hand ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Hands the person a command to run themselves (design 35 §4 item 4, D85): a commit script, a push. Runs nothing:
    /// it leaves the command in <c>peguwire.asks</c>, keyed by the asking terminal and replacing its last ask, and every
    /// viewer shows it word for word with a copy button. A command that is not one line is refused, never cut or joined.
    /// </summary>
    async Task<int> HandAsync(string command, string? note, CancellationToken cancel)
    {
        if (caller is null)
        {
            error.WriteLine("peguwire: hand a command from a Herdr Core terminal; outside one there is no one handing it.");
            return NotDone;
        }
        if (!AsksDocument.IsCommand(command))
        {
            error.WriteLine($"peguwire: give the command as one line, 1 to {AsksDocument.MaxCommand} characters, exactly as the person should run it.");
            return Usage;
        }
        if (!await PutAskAsync(caller, new Ask { At = now(), By = caller, Note = note, Command = command }, cancel).ConfigureAwait(false))
            return NotDone;
        output.WriteLine("Left the command in Peguwire for the person to copy and run; Peguwire never runs it. Tell them what it does, then wait; do not hand it again.");
        return Done;
    }

    /// <summary>Sets <paramref name="address"/>'s ask, replacing its last; re-read on a clash. A document a newer build wrote is never written.</summary>
    async Task<bool> PutAskAsync(string address, Ask ask, CancellationToken cancel)
    {
        for (var attempt = 0; attempt <= ConflictRetries; attempt++)
        {
            var (value, version) = await core.GetAsync(AsksDocument.Name, cancel).ConfigureAwait(false);
            var asks = AsksDocument.Parse(value);
            if (!asks.Writable)
            {
                error.WriteLine("peguwire: the asks were written by a newer Peguwire; not changed. Update Peguwire.");
                return false;
            }
            if (await core.TrySetAsync(AsksDocument.Name, asks.With(address, ask).ToJson(), version, cancel).ConfigureAwait(false))
                return true;
        }
        error.WriteLine("peguwire: the asks kept changing; try again.");
        return false;
    }

    // ── shared ──────────────────────────────────────────────────────────────────────────────────

    async Task<(IReadOnlyList<Terminal> Terminals, WorkspaceDocument Document)> ReadAsync(CancellationToken cancel)
    {
        var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
        var document = WorkspaceDocument.Parse((await core.GetAsync(WorkspaceDocument.Name, cancel).ConfigureAwait(false)).Value);
        return (terminals, document);
    }

    /// <summary>
    /// A terminal by address (<c>t7</c>), else by its name in Peguwire or the core's; a name two terminals
    /// share is refused, never guessed. Left out (null): there is no caller to stand for.
    /// </summary>
    Terminal? Terminal(IReadOnlyList<Terminal> terminals, WorkspaceDocument document, string? spec, bool quiet = false)
    {
        if (spec is null)
        {
            if (!quiet) error.WriteLine("peguwire: name a terminal; outside a Herdr Core terminal there is no caller to stand for.");
            return null;
        }
        if (terminals.FirstOrDefault(t => t.Address == spec) is { } exact)
            return exact;
        // A role the person gave (design 35, D86) names the live terminal holding it, ahead of names.
        if (TerminalRoles.Normalize(spec) is { Length: > 0 } role
            && TerminalRoles.Holder(terminals, role, t => t.Labels, t => t.IsLive, t => t.Address) is { } holder)
            return holder;
        var named = terminals.Where(t => DisplayName(t, document) == spec || t.Name == spec).ToList();
        if (named.Count == 1)
            return named[0];
        if (!quiet)
            error.WriteLine(named.Count == 0
                ? $"peguwire: no terminal {spec}; see peguwire ls."
                : $"peguwire: {named.Count} terminals are named {spec}; use an address ({string.Join(", ", named.Select(t => t.Address))}).");
        return null;
    }

    /// <summary>A workspace by id, else by name; a name two share is refused.</summary>
    Workspace? Workspace(WorkspaceDocument document, string spec)
    {
        if (document.Find(spec) is { } byId)
            return byId;
        var named = document.Workspaces.Where(w => w.Name == spec).ToList();
        if (named.Count == 1)
            return named[0];
        error.WriteLine(named.Count == 0
            ? $"peguwire: no workspace {spec}; see peguwire ls, or make one (peguwire workspace new <name>)."
            : $"peguwire: {named.Count} workspaces are named {spec}; use its id ({string.Join(", ", named.Select(w => w.Id))}).");
        return null;
    }

    /// <summary>
    /// Read, edit, write with the version read; on a clash, read and edit again (the edit is pure). A
    /// layout a newer Peguwire wrote is never written. The edit returns null to give up (it said why).
    /// </summary>
    async Task<bool> UpdateLayoutAsync(Func<WorkspaceDocument, WorkspaceDocument?> edit, CancellationToken cancel)
    {
        for (var attempt = 0; attempt <= ConflictRetries; attempt++)
        {
            var (value, version) = await core.GetAsync(WorkspaceDocument.Name, cancel).ConfigureAwait(false);
            var document = WorkspaceDocument.Parse(value);
            if (document.V > WorkspaceDocument.SupportedVersion)
            {
                error.WriteLine("peguwire: the layout was written by a newer Peguwire; not changed. Update Peguwire.");
                return false;
            }
            if (edit(document) is not { } next)
                return false;
            if (ReferenceEquals(next, document) || await core.TrySetAsync(WorkspaceDocument.Name, next.ToJson(), version, cancel).ConfigureAwait(false))
                return true;
        }
        error.WriteLine("peguwire: the layout kept changing; try again.");
        return false;
    }
}
