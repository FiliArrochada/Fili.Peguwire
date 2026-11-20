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

    /// <summary>Fields this build does not know, kept as they were.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>The workspace with <paramref name="id"/>, if any.</summary>
    public Workspace? Find(string? id) => id is null ? null : Workspaces.FirstOrDefault(w => w.Id == id);

    /// <summary>
    /// Every place <paramref name="address"/> is shown: workspace, its layout and pane index. A workspace
    /// is one layout, its first stored tab; tabs after it (written by builds that had a tab strip) show
    /// nothing and are kept only so the document reads back as it was.
    /// </summary>
    public IEnumerable<(Workspace Workspace, WorkspaceTab Tab, int Pane)> Locate(string address)
    {
        foreach (var w in Workspaces)
            foreach (var t in w.Tabs.Take(1))
                for (var i = 0; i < Math.Min(t.Panes.Count, t.PaneCount); i++)
                    if (t.Panes[i] == address)
                        yield return (w, t, i);
    }

    /// <summary>Adds a workspace with one empty single-pane tab.</summary>
    public WorkspaceDocument AddWorkspace(string id, string name, string tabId) =>
        this with { Workspaces = [.. Workspaces, new Workspace { Id = id, Name = name, Tabs = [WorkspaceTab.Create(tabId)] }] };

    /// <summary>Removes a workspace and its tabs. Its terminals keep their label and show as unassigned.</summary>
    public WorkspaceDocument RemoveWorkspace(string id) => this with { Workspaces = [.. Workspaces.Where(w => w.Id != id)] };

    /// <summary>Empties every pane showing <paramref name="address"/> and drops its display name (its record was removed).</summary>
    public WorkspaceDocument ForgetTerminal(string address) => this with
    {
        Workspaces = [.. Workspaces.Select(w => w with
        {
            Tabs = [.. w.Tabs.Select(t => t.Panes.Contains(address) ? t with { Panes = [.. t.Panes.Select(p => p == address ? null : p)] } : t)],
        })],
        Names = Names.Where(n => n.Key != address).ToDictionary(),
    };

    /// <summary>
    /// Forgets every terminal of this document's own core that <paramref name="exists"/> says is gone: its
    /// panes empty and its name drops, as <see cref="ForgetTerminal"/>. Another computer's terminals
    /// (<c>@core:address</c>) are left alone. The same instance when nothing is gone, so no write follows.
    /// The core gives a removed terminal's address to the next one it starts: a pane left naming it would
    /// show that new terminal, and opening it there would make it join the workspace.
    /// </summary>
    public WorkspaceDocument ForgetGone(Func<string, bool> exists)
    {
        var gone = Workspaces.SelectMany(w => w.Tabs).SelectMany(t => t.Panes)
            .Concat(Names.Keys)
            .OfType<string>()
            .Where(p => PaneRef.Parse(p).Core is null && !exists(p))
            .Distinct()
            .ToList();
        return gone.Aggregate(this, (d, address) => d.ForgetTerminal(address));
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
    };

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, WorkspaceJsonContext.Default.WorkspaceDocument);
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

    /// <summary>Terminal address per pane (pane <c>i</c> of the layout); null for an empty pane.</summary>
    public IReadOnlyList<string?> Panes { get; init; } = [null];

    /// <summary>Fields this build does not know.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    internal static WorkspaceTab Create(string id) => new() { Id = id };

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
        var panes = Panes.Take(PaneCount).ToList();
        if (panes.Count > count)
            panes = [.. panes.Where(p => p is not null), .. panes.Where(p => p is null)];
        while (panes.Count < count)
            panes.Add(null);
        return this with { Preset = preset, Split = null, Panes = panes.Take(count).ToList() };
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
        var panes = Panes.Take(count).ToList();
        while (panes.Count < count)
            panes.Add(null);
        panes.Add(address);
        return (this with { Preset = LayoutPresets.Split, Split = tree.Replace(path, node), Panes = panes }, count);
    }

    /// <summary>
    /// Removes pane <paramref name="index"/> from the layout: its neighbour takes its area and later
    /// panes move down one index. The last pane is only emptied. Its terminal detaches; nothing ends.
    /// </summary>
    public WorkspaceTab RemovePane(int index)
    {
        var tree = Tree;
        var count = PaneCount;
        if (count <= 1)
            return WithPane(index, null);
        if (tree.PathOf(index) is not { Length: > 0 } path)
            return this;
        var parent = path[..^1];
        var sibling = tree.At(parent + (path[^1] == 'a' ? 'b' : 'a'))!;
        var collapsed = tree.Replace(parent, sibling).Renumber(i => i > index ? i - 1 : i);
        var panes = Panes.Take(count).ToList();
        while (panes.Count < count)
            panes.Add(null);
        panes.RemoveAt(index);
        return this with { Preset = LayoutPresets.Split, Split = collapsed, Panes = panes };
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

    /// <summary>Shows <paramref name="address"/> (null: nothing) in pane <paramref name="index"/>; out of range is ignored.</summary>
    public WorkspaceTab WithPane(int index, string? address)
    {
        var count = Math.Max(Panes.Count, PaneCount);
        if (index < 0 || index >= count)
            return this;
        var panes = Panes.ToList();
        while (panes.Count < count)
            panes.Add(null); // written short by hand or by another version
        panes[index] = address;
        return this with { Panes = panes };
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
