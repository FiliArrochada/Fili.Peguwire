using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// Core document <c>peguwire</c> (ADR-0006): workspaces, their tabs and each tab's panes. Every level
/// keeps the fields it does not know in <c>Extra</c>, so a write never drops what a newer Peguwire
/// stored. Records are immutable; edits return a new document.
/// </summary>
public sealed record WorkspaceDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire";

    /// <summary>The layout version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The terminal label that puts a terminal in a workspace: <c>peguwire.workspace=&lt;id&gt;</c>.</summary>
    public const string WorkspaceLabel = "peguwire.workspace";

    /// <summary>An empty document, as when the core has never stored one.</summary>
    public static readonly WorkspaceDocument Empty = new();

    /// <summary>Layout version.</summary>
    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>Workspaces in sidebar order.</summary>
    public IReadOnlyList<Workspace> Workspaces { get; init; } = [];

    /// <summary>Display names set in Peguwire, by terminal address (the core cannot rename, schema 0.1.18).</summary>
    public IReadOnlyDictionary<string, string> Names { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// What an agent ran in each terminal, by address: the command in the foreground when it last
    /// reported (OSC 7501), so <i>Start again</i> runs it again once the terminal has ended. The core
    /// records only the program it started, usually the shell the agent was typed into. Null while none
    /// is known, so a layout without one is stored as before.
    /// </summary>
    public IReadOnlyDictionary<string, TerminalProgram>? Programs { get; init; }

    /// <summary>Records what runs in <paramref name="address"/>; null forgets it.</summary>
    public WorkspaceDocument WithProgram(string address, TerminalProgram? program)
    {
        var programs = (Programs ?? new Dictionary<string, TerminalProgram>()).Where(p => p.Key != address).ToDictionary();
        if (program is not null)
            programs[address] = program;
        return this with { Programs = programs.Count > 0 ? programs : null };
    }

    /// <summary>
    /// How each terminal looks, by address, where it differs from the rest: its own colours (over its
    /// workspace's) and font size (over the one in Settings). Null while none is set, so a layout without
    /// one is stored as before.
    /// </summary>
    public IReadOnlyDictionary<string, TerminalLook>? Looks { get; init; }

    /// <summary>Sets how <paramref name="address"/> looks; a look that sets nothing is dropped.</summary>
    public WorkspaceDocument WithLook(string address, Func<TerminalLook, TerminalLook> change)
    {
        var looks = (Looks ?? new Dictionary<string, TerminalLook>()).Where(l => l.Key != address).ToDictionary();
        var look = change(Looks?.GetValueOrDefault(address) ?? new TerminalLook());
        if (!look.IsEmpty)
            looks[address] = look;
        return this with { Looks = looks.Count > 0 ? looks : null };
    }

    /// <summary>Fields this build does not know, kept as they were.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>The workspace with <paramref name="id"/>, if any.</summary>
    public Workspace? Find(string? id) => id is null ? null : Workspaces.FirstOrDefault(w => w.Id == id);

    /// <summary>
    /// Every place <paramref name="address"/> is in a layout: workspace, its layout and pane index, on
    /// screen there or in one of its hidden tabs (ADR-0020). A workspace is one layout, its first stored
    /// tab; tabs after it (written by builds that had a tab strip) show nothing and are kept only so the
    /// document reads back as it was.
    /// </summary>
    public IEnumerable<(Workspace Workspace, WorkspaceTab Tab, int Pane)> Locate(string address)
    {
        foreach (var w in Workspaces)
            foreach (var t in w.Tabs.Take(1))
                if (t.PaneHolding(address) is var i and >= 0)
                    yield return (w, t, i);
    }

    /// <summary>Adds a workspace with one empty single-pane tab.</summary>
    public WorkspaceDocument AddWorkspace(string id, string name, string tabId) =>
        this with { Workspaces = [.. Workspaces, new Workspace { Id = id, Name = name, Tabs = [WorkspaceTab.Create(tabId)] }] };

    /// <summary>Removes a workspace and its tabs. Its terminals keep their label and show as unassigned.</summary>
    public WorkspaceDocument RemoveWorkspace(string id) => this with { Workspaces = [.. Workspaces.Where(w => w.Id != id)] };

    /// <summary>Takes <paramref name="address"/> out of every pane and tab and drops its display name (its record was removed).</summary>
    public WorkspaceDocument ForgetTerminal(string address) => (this with
    {
        Workspaces = [.. Workspaces.Select(w => w with { Tabs = [.. w.Tabs.Select(t => t.Without(address))] })],
        Names = Names.Where(n => n.Key != address).ToDictionary(),
    }).WithProgram(address, null).WithLook(address, _ => new TerminalLook());

    /// <summary>
    /// Forgets every terminal of this document's own core that <paramref name="exists"/> says is gone: its
    /// panes empty and its name drops, as <see cref="ForgetTerminal"/>. Another computer's terminals
    /// (<c>@core:address</c>) are left alone. The same instance when nothing is gone, so no write follows.
    /// The core gives a removed terminal's address to the next one it starts: a pane left naming it would
    /// show that new terminal, and opening it there would make it join the workspace.
    /// </summary>
    public WorkspaceDocument ForgetGone(Func<string, bool> exists)
    {
        var gone = Workspaces.SelectMany(w => w.Tabs).SelectMany(t => t.Panes.Concat(t.Stacks?.SelectMany(s => s ?? []) ?? []))
            .Concat(Names.Keys)
            .Concat(Programs?.Keys ?? [])
            .Concat(Looks?.Keys ?? [])
            .OfType<string>()
            .Where(p => PaneRef.Parse(p).Core is null && !exists(p))
            .Distinct()
            .ToList();
        return gone.Aggregate(this, (d, address) => d.ForgetTerminal(address));
    }

    /// <summary>
    /// Puts <paramref name="replacement"/> wherever <paramref name="address"/> is, on screen or in a tab, and
    /// gives it the same display name: a finished terminal started again takes its place. The old one keeps
    /// its name too, as it stays listed, ended, until the person removes it.
    /// </summary>
    public WorkspaceDocument Replacing(string address, string replacement)
    {
        var names = Names;
        if (Names.TryGetValue(address, out var name))
        {
            var copy = Names.ToDictionary();
            copy[replacement] = name;
            names = copy;
        }

        var moved = this with
        {
            Workspaces = [.. Workspaces.Select(w => w with { Tabs = [.. w.Tabs.Select(t => t.Replacing(address, replacement))] })],
            Names = names,
        };
        // What ran in it runs in the new one: started again later, it is still known. It looks as it did.
        if (Looks?.GetValueOrDefault(address) is { } look)
            moved = moved.WithLook(replacement, _ => look);
        return Programs?.GetValueOrDefault(address) is { } program ? moved.WithProgram(replacement, program) : moved;
    }

    /// <summary>Names <paramref name="address"/> in Peguwire; null or blank drops the name (the core's shows again).</summary>
    public WorkspaceDocument WithName(string address, string? name)
    {
        var names = Names.Where(n => n.Key != address).ToDictionary();
        if (name?.Trim() is { Length: > 0 } trimmed)
            names[address] = trimmed;
        return this with { Names = names };
    }

    /// <summary>Changes the workspace <paramref name="id"/>; unchanged when it is gone.</summary>
    public WorkspaceDocument WithWorkspace(string id, Func<Workspace, Workspace> change) =>
        this with { Workspaces = [.. Workspaces.Select(w => w.Id == id ? change(w) : w)] };

    /// <summary>Changes one tab; unchanged when it is gone.</summary>
    public WorkspaceDocument WithTab(string workspace, string tab, Func<WorkspaceTab, WorkspaceTab> change) =>
        WithWorkspace(workspace, w => w with { Tabs = [.. w.Tabs.Select(t => t.Id == tab ? change(t) : t)] });

    /// <summary>A short random id for a workspace or tab.</summary>
    public static string NewId(string prefix) => prefix + Guid.NewGuid().ToString("N")[..8];

    /// <summary>Reads the core's value; <see cref="Empty"/> for null (never written, or deleted).</summary>
    /// <exception cref="JsonException">The value is not a layout document.</exception>
    public static WorkspaceDocument Parse(JsonElement value) =>
        value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            ? Empty
            : value.Deserialize(WorkspaceJsonContext.Default.WorkspaceDocument) is { } document ? document.Filled() : Empty;

    // The source generator builds these records through their init setters and passes null for a
    // field the JSON leaves out, over the initializer's default: a document another client (or an
    // older build) wrote without "names", "tabs" or "panes" would otherwise crash the first reader.
    // Null elements of a list (a hand-edited document) are dropped the same way.
    WorkspaceDocument Filled() => this with
    {
        Workspaces = [.. (Workspaces ?? []).OfType<Workspace>().Select(w => w with
        {
            Id = w.Id ?? "",
            Name = w.Name ?? "",
            Tabs = [.. (w.Tabs ?? []).OfType<WorkspaceTab>().Select(t => t with
            {
                Id = t.Id ?? "",
                Preset = t.Preset ?? LayoutPresets.Single,
                Panes = t.Panes ?? [null],
            })],
        })],
        Names = Names ?? new Dictionary<string, string>(),
        Programs = Programs?.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value with { Argv = p.Value.Argv ?? [] })
            is { Count: > 0 } programs ? programs : null,
        Looks = Looks?.Where(l => l.Value is not null).ToDictionary() is { Count: > 0 } looks ? looks : null,
    };

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, WorkspaceJsonContext.Default.WorkspaceDocument);
}

/// <summary>A command an agent ran in a terminal (<see cref="WorkspaceDocument.Programs"/>): its program and arguments, and where.</summary>
public sealed record TerminalProgram
{
    /// <summary>Program and arguments, as the OS had them.</summary>
    public IReadOnlyList<string> Argv { get; init; } = [];

    /// <summary>Its working folder; null when not known.</summary>
    public string? Cwd { get; init; }

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init
}

/// <summary>How one terminal looks where it differs (<see cref="WorkspaceDocument.Looks"/>); null: as the rest.</summary>
public sealed record TerminalLook
{
    /// <summary>Its colour scheme (<c>TerminalSchemes</c>); null: its workspace's.</summary>
    public string? Scheme { get; init; }

    /// <summary>Its font size in points; null: the one in Settings.</summary>
    public double? FontSize { get; init; }

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>Sets nothing (and keeps nothing a newer build set): no need to store it.</summary>
    [JsonIgnore]
    public bool IsEmpty => Scheme is null && FontSize is null && Extra is not { Count: > 0 };
}

/// <summary>A named group of terminals with its own tabs.</summary>
public sealed record Workspace
{
    /// <summary>Stable id; the value of the <c>peguwire.workspace</c> label.</summary>
    public string Id { get; init; } = "";

    /// <summary>Shown name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Tabs in strip order.</summary>
    public IReadOnlyList<WorkspaceTab> Tabs { get; init; } = [];

    /// <summary>
    /// The terminal colour scheme for this workspace's panes (<c>TerminalSchemes</c>); null: the default.
    /// In the core's document, so every viewer of this core shows the workspace the same way.
    /// </summary>
    public string? Scheme { get; init; }

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>The tab with <paramref name="id"/>, if any.</summary>
    public WorkspaceTab? FindTab(string? id) => id is null ? null : Tabs.FirstOrDefault(t => t.Id == id);

    /// <summary>Adds an empty single-pane tab at the end.</summary>
    public Workspace AddTab(string id) => this with { Tabs = [.. Tabs, WorkspaceTab.Create(id)] };

    /// <summary>Removes a tab (its panes detach; nothing ends).</summary>
    public Workspace RemoveTab(string id) => this with { Tabs = [.. Tabs.Where(t => t.Id != id)] };
}

/// <summary>
/// A tab: its layout (a preset, or a free <see cref="Split"/> tree) and the terminal shown in each of
/// its panes (null: empty pane).
/// </summary>
public sealed record WorkspaceTab
{
    /// <summary>Stable id.</summary>
    public string Id { get; init; } = "";

    /// <summary>Shown name; null: named after its first terminal.</summary>
    public string? Name { get; init; }

    /// <summary>A <see cref="LayoutPresets"/> word. Unknown words (a newer Peguwire) show as one pane and stay stored.</summary>
    public string Preset { get; init; } = LayoutPresets.Single;

    /// <summary>The free layout when <see cref="Preset"/> is <c>split</c>; ignored otherwise.</summary>
    public SplitNode? Split { get; init; }

    /// <summary>Terminal address shown in each pane (pane <c>i</c> of the layout); null for an empty pane.</summary>
    public IReadOnlyList<string?> Panes { get; init; } = [null];

    /// <summary>
    /// Each pane's terminals in tab order (ADR-0020), parallel to <see cref="Panes"/>, which names the one
    /// on screen. Null for a pane with one terminal, and the whole list null while no pane has tabs, so a
    /// layout without tabs is stored as before. Read through <see cref="StackAt"/>: an entry that no
    /// longer holds its pane's terminal (an older build moved panes and kept this as it was) is stale.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>?>? Stacks { get; init; }

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    internal static WorkspaceTab Create(string id) => new() { Id = id };

    /// <summary>Pane <paramref name="index"/>'s terminals in tab order, the shown one among them; empty for an empty pane.</summary>
    public IReadOnlyList<string> StackAt(int index)
    {
        if (index < 0 || index >= Panes.Count || Panes[index] is not { } shown)
            return [];
        return Stacks is { } stacks && index < stacks.Count && stacks[index] is { } stack && stack.Contains(shown)
            ? [.. stack.OfType<string>().Distinct()]
            : [shown];
    }

    /// <summary>The pane holding <paramref name="address"/>, on screen first, else in a hidden tab; -1 when none does.</summary>
    public int PaneHolding(string address)
    {
        var count = Math.Min(Panes.Count, PaneCount);
        for (var i = 0; i < count; i++)
            if (Panes[i] == address)
                return i;
        for (var i = 0; i < count; i++)
            if (StackAt(i).Contains(address))
                return i;
        return -1;
    }

    /// <summary>
    /// Adds <paramref name="address"/> to pane <paramref name="index"/> as a tab after the shown one, and
    /// shows it. Already there: shown. In another pane of this layout: moved here.
    /// </summary>
    public WorkspaceTab AddToPane(int index, string address)
    {
        var tab = this;
        for (int other; (other = tab.OtherPaneHolding(address, index)) >= 0;)
            tab = tab.CloseInPane(other, address);
        var stack = tab.StackAt(index).ToList();
        if (!stack.Contains(address))
            stack.Insert(stack.IndexOf(tab.PaneAt(index) ?? "") + 1, address);
        return tab.WithStack(index, address, stack);
    }

    /// <summary>Shows the tab <paramref name="address"/> of pane <paramref name="index"/>; unchanged when it holds no such tab.</summary>
    public WorkspaceTab ShowInPane(int index, string address)
    {
        var stack = StackAt(index);
        return stack.Contains(address) && PaneAt(index) != address ? WithStack(index, address, stack) : this;
    }

    /// <summary>
    /// Takes the tab <paramref name="address"/> out of pane <paramref name="index"/> (it detaches and runs
    /// on). The shown one leaving, the tab after it shows, or the one before; the last leaves the pane empty.
    /// </summary>
    public WorkspaceTab CloseInPane(int index, string address)
    {
        var stack = StackAt(index).ToList();
        var at = stack.IndexOf(address);
        if (at < 0)
            return this;
        stack.RemoveAt(at);
        var shown = PaneAt(index) != address ? PaneAt(index) : stack.Count == 0 ? null : stack[Math.Min(at, stack.Count - 1)];
        return WithStack(index, shown, stack);
    }

    /// <summary>Puts <paramref name="replacement"/> in <paramref name="address"/>'s place in every pane, shown or in a tab; the same instance when none holds it.</summary>
    public WorkspaceTab Replacing(string address, string replacement)
    {
        if (!Panes.Contains(address) && Stacks?.Any(s => s?.Contains(address) == true) != true)
            return this;
        string? Swap(string? a) => a == address ? replacement : a;
        return this with
        {
            Panes = [.. Panes.Select(Swap)],
            Stacks = Stacks is null ? null : [.. Stacks.Select(s => s is null ? null : (IReadOnlyList<string>)[.. s.Select(a => Swap(a)!)])],
        };
    }

    /// <summary>Takes <paramref name="address"/> out of every pane holding it, shown or in a tab; the same instance when none does.</summary>
    public WorkspaceTab Without(string address)
    {
        var tab = this;
        for (var i = 0; i < Panes.Count; i++)
            tab = tab.CloseInPane(i, address);
        return tab;
    }

    /// <summary>
    /// Split for the toolbar and shortcut (ADR-0020): a pane with tabs gives its shown one to the new
    /// pane, a pane with one terminal gets an empty pane beside it. Null at <see cref="LayoutPresets.MaxPanes"/>.
    /// </summary>
    public (WorkspaceTab Tab, int Pane)? SplitOutShown(int index, SplitSide side)
    {
        if (StackAt(index) is not { Count: > 1 } || PaneAt(index) is not { } shown)
            return SplitPane(index, side, null);
        return PaneCount >= LayoutPresets.MaxPanes ? null : CloseInPane(index, shown).SplitPane(index, side, shown);
    }

    string? PaneAt(int index) => index >= 0 && index < Panes.Count ? Panes[index] : null;

    int OtherPaneHolding(string address, int except)
    {
        for (var i = 0; i < Panes.Count; i++)
            if (i != except && StackAt(i).Contains(address))
                return i;
        return -1;
    }

    /// <summary>Every pane's stack, padded to <paramref name="count"/> panes, as lists to edit.</summary>
    List<List<string>> StackLists(int count) => [.. Enumerable.Range(0, count).Select(i => StackAt(i).ToList())];

    /// <summary>Pane <paramref name="index"/> shows <paramref name="shown"/> from <paramref name="stack"/>; out of range is ignored.</summary>
    WorkspaceTab WithStack(int index, string? shown, IReadOnlyList<string> stack)
    {
        var count = Math.Max(Panes.Count, PaneCount);
        if (index < 0 || index >= count)
            return this;
        var panes = Padded(count);
        var stacks = StackLists(count);
        panes[index] = shown;
        stacks[index] = [.. stack];
        return WithPanes(panes, stacks);
    }

    List<string?> Padded(int count)
    {
        var panes = Panes.Take(count).ToList();
        while (panes.Count < count)
            panes.Add(null); // written short by hand or by another version
        return panes;
    }

    /// <summary>The panes and their stacks; stacks of one are stored as null, and none at all leaves the field out.</summary>
    WorkspaceTab WithPanes(IReadOnlyList<string?> panes, IReadOnlyList<List<string>> stacks) => this with
    {
        Panes = panes,
        Stacks = stacks.Any(s => s.Count > 1) ? [.. stacks.Select(s => s.Count > 1 ? (IReadOnlyList<string>)s : null)] : null,
    };

    /// <summary>The layout as a tree: the free one, or the preset's; anything unreadable is one pane.</summary>
    [JsonIgnore]
    public SplitNode Tree => Preset == LayoutPresets.Split
        ? Split is { } s && s.IsValid(LayoutPresets.MaxPanes) ? s : SplitNode.Leaf(0)
        : LayoutPresets.Tree(Preset);

    /// <summary>How many panes the layout shows.</summary>
    [JsonIgnore]
    public int PaneCount => Tree.Leaves().Count();

    /// <summary>
    /// Switches to <paramref name="preset"/>. Fewer panes: shown terminals move to the front first, so
    /// only empty panes are dropped while there is room. More panes: empty ones are added.
    /// </summary>
    public WorkspaceTab WithPreset(string preset)
    {
        var count = LayoutPresets.PaneCount(preset);
        var stacks = StackLists(PaneCount);
        var order = Enumerable.Range(0, PaneCount).ToList();
        if (order.Count > count)
            order = [.. order.Where(i => stacks[i].Count > 0), .. order.Where(i => stacks[i].Count == 0)];
        var panes = Padded(PaneCount);
        var kept = order.Take(count).ToList();
        var newPanes = kept.Select(i => panes[i]).ToList();
        var newStacks = kept.Select(i => stacks[i]).ToList();
        while (newPanes.Count < count)
        {
            newPanes.Add(null);
            newStacks.Add([]);
        }

        return (this with { Preset = preset, Split = null }).WithPanes(newPanes, newStacks);
    }

    /// <summary>
    /// Splits pane <paramref name="index"/>: a new pane showing <paramref name="address"/> goes on
    /// <paramref name="side"/>, the two share its area. Returns the tab and the new pane's index, or
    /// null when the tab already has <see cref="LayoutPresets.MaxPanes"/> panes.
    /// </summary>
    public (WorkspaceTab Tab, int Pane)? SplitPane(int index, SplitSide side, string? address)
    {
        var tree = Tree;
        var count = PaneCount;
        if (count >= LayoutPresets.MaxPanes || tree.PathOf(index) is not { } path)
            return null;
        var dir = side is SplitSide.Left or SplitSide.Right ? SplitDirections.Row : SplitDirections.Column;
        var (old, added) = (SplitNode.Leaf(index), SplitNode.Leaf(count));
        var node = side is SplitSide.Left or SplitSide.Top ? SplitNode.Of(dir, added, old) : SplitNode.Of(dir, old, added);
        var panes = Padded(count);
        var stacks = StackLists(count);
        panes.Add(address);
        stacks.Add(address is null ? [] : [address]);
        return ((this with { Preset = LayoutPresets.Split, Split = tree.Replace(path, node) }).WithPanes(panes, stacks), count);
    }

    /// <summary>
    /// Removes pane <paramref name="index"/> from the layout: its neighbour takes its area and later
    /// panes move down one index. The last pane is only emptied. Its terminals, every tab, detach;
    /// nothing ends.
    /// </summary>
    public WorkspaceTab RemovePane(int index)
    {
        var tree = Tree;
        var count = PaneCount;
        if (count <= 1)
            return WithStack(index, null, []);
        if (tree.PathOf(index) is not { Length: > 0 } path)
            return this;
        var parent = path[..^1];
        var sibling = tree.At(parent + (path[^1] == 'a' ? 'b' : 'a'))!;
        var collapsed = tree.Replace(parent, sibling).Renumber(i => i > index ? i - 1 : i);
        var panes = Padded(count);
        var stacks = StackLists(count);
        panes.RemoveAt(index);
        stacks.RemoveAt(index);
        return (this with { Preset = LayoutPresets.Split, Split = collapsed }).WithPanes(panes, stacks);
    }

    /// <summary>Moves the divider of the split at <paramref name="path"/>; kept clear of both edges.</summary>
    public WorkspaceTab WithRatio(string path, double ratio)
    {
        var tree = Tree;
        if (tree.At(path) is not { IsLeaf: false } node)
            return this;
        var clamped = Math.Clamp(ratio, SplitNode.MinRatio, 1 - SplitNode.MinRatio);
        return this with { Preset = LayoutPresets.Split, Split = tree.Replace(path, node with { Ratio = clamped }) };
    }

    /// <summary>
    /// Grows pane <paramref name="index"/> by <paramref name="by"/> of its split's size along
    /// <paramref name="dir"/> (a row: wider; a column: taller); negative shrinks it. Moves the nearest
    /// divider that bounds it that way; unchanged when none does.
    /// </summary>
    public WorkspaceTab GrowPane(int index, string dir, double by)
    {
        var tree = Tree;
        if (tree.PathOf(index) is not { } path)
            return this;
        for (var cut = path.Length; cut > 0; cut--)
        {
            var parent = path[..(cut - 1)];
            if (tree.At(parent) is { IsLeaf: false } split && split.Dir == dir)
                return WithRatio(parent, split.Ratio + (path[cut - 1] == 'a' ? by : -by));
        }

        return this;
    }

    /// <summary>
    /// Shows <paramref name="address"/> in pane <paramref name="index"/> in place of its shown terminal
    /// (one of its tabs already: that tab shows); null takes the shown one out, as its ×. The pane's
    /// other tabs stay. Out of range is ignored.
    /// </summary>
    public WorkspaceTab WithPane(int index, string? address)
    {
        if (address is null)
            return PaneAt(index) is { } shown ? CloseInPane(index, shown) : this;
        var stack = StackAt(index).ToList();
        if (!stack.Contains(address))
        {
            var at = stack.IndexOf(PaneAt(index) ?? "");
            if (at >= 0)
                stack[at] = address;
            else
                stack.Add(address);
        }

        return WithStack(index, address, stack);
    }
}

/// <summary>
/// The quick layouts (P11), and <see cref="Split"/>, the free layout they turn into once a pane is
/// split, removed or resized (M9).
/// </summary>
public static class LayoutPresets
{
    /// <summary>A free layout: the tab's <c>split</c> tree.</summary>
    public const string Split = "split";

    /// <summary>
    /// Most panes a tab shows: each visible pane is attached (ADR-0008), and a terminal narrower than
    /// a few dozen columns is no use.
    /// </summary>
    public const int MaxPanes = 8;

    /// <summary>The preset as a tree; an unknown word is one pane.</summary>
    public static SplitNode Tree(string preset) => preset switch
    {
        Columns => SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(1)),
        Rows => SplitNode.Of(SplitDirections.Column, SplitNode.Leaf(0), SplitNode.Leaf(1)),
        Grid => SplitNode.Of(SplitDirections.Column,
            SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(0), SplitNode.Leaf(1)),
            SplitNode.Of(SplitDirections.Row, SplitNode.Leaf(2), SplitNode.Leaf(3))),
        _ => SplitNode.Leaf(0),
    };

    /// <summary>One pane.</summary>
    public const string Single = "single";
    /// <summary>Two panes side by side.</summary>
    public const string Columns = "columns";
    /// <summary>Two panes, one above the other.</summary>
    public const string Rows = "rows";
    /// <summary>Four panes, two by two.</summary>
    public const string Grid = "grid";

    /// <summary>Every preset, in menu order.</summary>
    public static IReadOnlyList<string> All { get; } = [Single, Columns, Rows, Grid];

    /// <summary>Grid rows and columns; an unknown preset is one pane.</summary>
    public static (int Rows, int Columns) Shape(string preset) => preset switch
    {
        Columns => (1, 2),
        Rows => (2, 1),
        Grid => (2, 2),
        _ => (1, 1),
    };

    /// <summary>How many panes the preset shows.</summary>
    public static int PaneCount(string preset) => Shape(preset) is var (r, c) ? r * c : 1;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WorkspaceDocument))]
internal sealed partial class WorkspaceJsonContext : JsonSerializerContext;
