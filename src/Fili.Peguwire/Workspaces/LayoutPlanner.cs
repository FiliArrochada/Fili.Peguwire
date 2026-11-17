using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Workspaces;

/// <summary>Where a terminal opens, and the document change that puts it there (none when it is already shown).</summary>
/// <param name="Workspace">The workspace to show.</param>
/// <param name="Tab">The workspace's layout (its first stored tab).</param>
/// <param name="Pane">The pane to focus.</param>
/// <param name="Change">The edit to store; null when nothing changes.</param>
/// <param name="Replaced">A full split at its limit: the focused pane's terminal was replaced (it runs on, unshown).</param>
public sealed record Placement(string Workspace, string Tab, int Pane, Func<WorkspaceDocument, WorkspaceDocument>? Change, bool Replaced = false);

/// <summary>Pure layout decisions, kept apart from the view models so they are tested on their own.</summary>
public static class LayoutPlanner
{
    /// <summary>
    /// Opening <paramref name="address"/> from the sidebar. Already shown here: focus it. Shown in another
    /// workspace: go there, its own workspace first. Otherwise put it in a pane of its workspace (or the
    /// current one, or a new one): the focused pane if empty, else the first empty pane. Every pane full:
    /// a lone pane shows it instead; a split gets a new pane, the focused one split along its longer
    /// side (<paramref name="areaAspect"/>: the pane area's width over its height), so nothing arranged
    /// is swapped out (owner, 2026-11-17); at <see cref="LayoutPresets.MaxPanes"/> the focused pane's
    /// terminal is replaced, and the placement says so. A workspace is one layout, its first stored tab.
    /// </summary>
    public static Placement Place(WorkspaceDocument document, string address, string? membership,
        string? currentWorkspace, int focusedPane, Func<string, string>? newId = null, double areaAspect = 16.0 / 9)
    {
        newId ??= WorkspaceDocument.NewId;
        var current = document.Find(currentWorkspace);
        var visible = current?.Tabs.FirstOrDefault();
        if (visible is not null && IndexOf(visible, address) is var shown and >= 0)
            return new(current!.Id, visible.Id, shown, null);

        var elsewhere = document.Locate(address)
            .OrderBy(l => l.Workspace.Id == membership ? 0 : l.Workspace.Id == currentWorkspace ? 1 : 2)
            .Select(l => (Found: true, l.Workspace, l.Tab, l.Pane))
            .FirstOrDefault();
        if (elsewhere.Found)
            return new(elsewhere.Workspace.Id, elsewhere.Tab.Id, elsewhere.Pane, null);

        var target = document.Find(membership) ?? current ?? document.Workspaces.FirstOrDefault();
        if (target is null)
        {
            var w = newId("w-");
            var t = newId("t-");
            return new(w, t, 0, d => d.AddWorkspace(w, NextWorkspaceName(d), t).WithTab(w, t, x => x.WithPane(0, address)));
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
        if (pane >= 0 || count == 1)
        {
            var into = pane >= 0 ? pane : focused;   // an empty pane, else the lone one
            return new(workspaceId, tabId, into, d => d.WithTab(workspaceId, tabId, x => x.WithPane(into, address)));
        }

        var rect = SplitGeometry.Rects(tab.Tree).GetValueOrDefault(focused, new UnitRect(0, 0, 1, 1));
        var side = rect.W * areaAspect >= rect.H ? SplitSide.Right : SplitSide.Bottom;
        if (tab.SplitPane(focused, side, address) is { } split)
            return new(workspaceId, tabId, split.Pane, d => d.WithTab(workspaceId, tabId, x => x.SplitPane(focused, side, address)?.Tab ?? x.WithPane(focused, address)));
        return new(workspaceId, tabId, focused, d => d.WithTab(workspaceId, tabId, x => x.WithPane(focused, address)), Replaced: true);
    }

    /// <summary>Panes the tab shows: its layout's count (a list written short is padded with empty panes).</summary>
    public static int PaneCount(WorkspaceTab tab) => tab.PaneCount;

    /// <summary>The terminal in pane <paramref name="index"/>, or null.</summary>
    public static string? PaneAt(WorkspaceTab tab, int index) => index < tab.Panes.Count ? tab.Panes[index] : null;

    /// <summary>"Workspace N", the first N not taken.</summary>
    public static string NextWorkspaceName(WorkspaceDocument document)
    {
        for (var n = document.Workspaces.Count + 1; ; n++)
        {
            var name = Fmt(Tr.Workspaces_Default, n);
            if (document.Workspaces.All(w => w.Name != name))
                return name;
        }
    }

    static int IndexOf(WorkspaceTab tab, string address)
    {
        for (var i = 0; i < Math.Min(tab.Panes.Count, PaneCount(tab)); i++)
            if (tab.Panes[i] == address)
                return i;
        return -1;
    }
}
