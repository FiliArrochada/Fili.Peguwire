namespace Fili.Peguwire.Workspaces;

/// <summary>Where a terminal opens, and the document change that puts it there (none when it is already shown).</summary>
/// <param name="Workspace">The workspace to show.</param>
/// <param name="Tab">The workspace's layout (its first stored tab).</param>
/// <param name="Pane">The pane to focus.</param>
/// <param name="Change">The edit to store; null when nothing changes.</param>
public sealed record Placement(string Workspace, string Tab, int Pane, Func<WorkspaceDocument, WorkspaceDocument>? Change);

/// <summary>Pure layout decisions, kept apart from the view models so they are tested on their own.</summary>
public static class LayoutPlanner
{
    /// <summary>
    /// Opening <paramref name="address"/> from the sidebar. Already shown here: focus it. Shown in another
    /// workspace: go there, its own workspace first. Otherwise put it in a pane of its workspace (or the
    /// current one, or a new one): the focused pane if empty, else the first empty pane. Every pane full:
    /// a lone pane shows it instead (or takes it as one more tab, when it holds tabs); a split gets a new pane, the focused one split along its longer
    /// side (<paramref name="areaAspect"/>: the pane area's width over its height), so nothing arranged
    /// is swapped out (owner, 2026-11-17); at <see cref="LayoutPresets.MaxPanes"/> it becomes a tab of the
    /// focused pane (ADR-0020). In a hidden tab already, that tab shows. A workspace is one layout, its
    /// first stored tab.
    /// </summary>
    public static Placement Place(WorkspaceDocument document, string address, string? membership,
        string? currentWorkspace, int focusedPane, Func<string, string>? newId = null, double areaAspect = 16.0 / 9,
        string workspaceName = DefaultWorkspaceName)
    {
        newId ??= WorkspaceDocument.NewId;
        var current = document.Find(currentWorkspace);
        var visible = current?.Tabs.FirstOrDefault();
        if (visible is not null && visible.PaneHolding(address) is var shown and >= 0)
            return Reveal(current!.Id, visible, shown, address);

        var elsewhere = document.Locate(address)
            .OrderBy(l => l.Workspace.Id == membership ? 0 : l.Workspace.Id == currentWorkspace ? 1 : 2)
            .Select(l => (Found: true, l.Workspace, l.Tab, l.Pane))
            .FirstOrDefault();
        if (elsewhere.Found)
            return Reveal(elsewhere.Workspace.Id, elsewhere.Tab, elsewhere.Pane, address);

        var target = document.Find(membership) ?? current ?? document.Workspaces.FirstOrDefault();
        if (target is null)
        {
            var w = newId("w-");
            var t = newId("t-");
            return new(w, t, 0, d => d.AddWorkspace(w, NextWorkspaceName(d, workspaceName), t).WithTab(w, t, x => x.WithPane(0, address)));
        }

        var tab = target.Tabs.FirstOrDefault();
        if (tab is null)
        {
            var t = newId("t-");
            var id = target.Id;
            return new(id, t, 0, d => d.WithWorkspace(id, w => w.AddTab(t)).WithTab(id, t, x => x.WithPane(0, address)));
        }

        // The focused pane if it is empty, else the first empty one; replace only when every pane is full.
        var count = PaneCount(tab);
        var focused = tab == visible ? Math.Clamp(focusedPane, 0, count - 1) : 0;
        // "First" as read on screen: indices follow the order panes were made in, not where they are.
        var pane = PaneAt(tab, focused) is null ? focused : tab.Tree.Leaves().FirstOrDefault(i => PaneAt(tab, i) is null, -1);
        var (workspaceId, tabId) = (target.Id, tab.Id);
        // A lone pane holding tabs takes one more: replacing would drop the shown tab from it.
        if (pane < 0 && count == 1 && tab.StackAt(focused).Count > 1)
            return new(workspaceId, tabId, focused, d => d.WithTab(workspaceId, tabId, x => x.AddToPane(focused, address)));
        if (pane >= 0 || count == 1)
        {
            var into = pane >= 0 ? pane : focused;   // an empty pane, else the lone one
            return new(workspaceId, tabId, into, d => d.WithTab(workspaceId, tabId, x => x.WithPane(into, address)));
        }

        var rect = SplitGeometry.Rects(tab.Tree).GetValueOrDefault(focused, new UnitRect(0, 0, 1, 1));
        var side = rect.W * areaAspect >= rect.H ? SplitSide.Right : SplitSide.Bottom;
        if (tab.SplitPane(focused, side, address) is { } split)
            return new(workspaceId, tabId, split.Pane, d => d.WithTab(workspaceId, tabId, x => x.SplitPane(focused, side, address)?.Tab ?? x.AddToPane(focused, address)));
        return new(workspaceId, tabId, focused, d => d.WithTab(workspaceId, tabId, x => x.AddToPane(focused, address)));
    }

    /// <summary>
    /// Opens <paramref name="address"/> as a tab of the focused pane (a row's <i>Open as tab</i>): of the
    /// current workspace's layout, or as <see cref="Place"/> would where there is none. Shown or in a tab of
    /// another pane already: it moves here.
    /// </summary>
    public static Placement PlaceAsTab(WorkspaceDocument document, string address, string? membership,
        string? currentWorkspace, int focusedPane, Func<string, string>? newId = null)
    {
        if (document.Find(currentWorkspace) is not { } current || current.Tabs.FirstOrDefault() is not { } tab)
            return Place(document, address, membership, currentWorkspace, focusedPane, newId);
        var pane = Math.Clamp(focusedPane, 0, PaneCount(tab) - 1);
        var (w, t) = (current.Id, tab.Id);
        return new(w, t, pane, d => d.WithTab(w, t, x => x.AddToPane(pane, address)));
    }

    /// <summary>Focus the pane holding <paramref name="address"/>, showing its tab when it is hidden.</summary>
    static Placement Reveal(string workspace, WorkspaceTab tab, int pane, string address) =>
        PaneAt(tab, pane) == address
            ? new(workspace, tab.Id, pane, null)
            : new(workspace, tab.Id, pane, d => d.WithTab(workspace, tab.Id, x => x.ShowInPane(pane, address)));

    /// <summary>Panes the tab shows: its layout's count (a list written short is padded with empty panes).</summary>
    public static int PaneCount(WorkspaceTab tab) => tab.PaneCount;

    /// <summary>The terminal in pane <paramref name="index"/>, or null.</summary>
    public static string? PaneAt(WorkspaceTab tab, int index) => index < tab.Panes.Count ? tab.Panes[index] : null;

    /// <summary>A new workspace's name when none is given, in English: the app passes its own language's.</summary>
    public const string DefaultWorkspaceName = "Workspace {0}";

    /// <summary>"Workspace N" (<paramref name="format"/>, N its <c>{0}</c>), the first N not taken.</summary>
    public static string NextWorkspaceName(WorkspaceDocument document, string format = DefaultWorkspaceName)
    {
        for (var n = document.Workspaces.Count + 1; ; n++)
        {
            var name = string.Format(System.Globalization.CultureInfo.CurrentCulture, format, n);
            if (document.Workspaces.All(w => w.Name != name))
                return name;
        }
    }
}
