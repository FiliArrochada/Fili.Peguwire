# 0018 — A workspace is one layout: no tabs

**Status:** accepted, amended by [0020](0020-terminal-tabs-in-a-pane.md) (2026-11-16); built in 0.1.0.

Decided by the owner. [0020](0020-terminal-tabs-in-a-pane.md) brings tabs back inside a pane, not
over the workspace. Amends [0006](0006-workspaces-in-core-document.md) (how the layout
document is read) and [0008](0008-attach-visible-at-real-size.md) (only the shown layout is attached,
which was "only the visible tab").

**Context.** The window had three levels above a terminal: a workspace in the sidebar, tabs in the
bar over the panes, and the split layout of the visible tab. The sidebar lists every terminal and
opening one puts it in the focused pane, so the tab strip mostly showed one tab named after what was
in it, and a tab that was hidden kept its *needs action* out of sight. The owner's rule
for the main window: everything in it must have a purpose. Tabs had none that workspaces did not
already serve.

**Decision.** A workspace has exactly one layout. The tab strip, new and close tab, next and
previous tab (and their shortcuts, `nextTab`/`previousTab`), renaming a tab and *open in a new tab*
are gone. The layout document keeps its format: a workspace's layout is the first entry of its
`tabs`, which new workspaces still create, so a document reads the same in every build. Later
entries, written by builds that had tabs, are read and kept unchanged (no write ever drops them) but
never shown; `WorkspaceDocument.Locate` looks only at the first, so a terminal that was only in a
later tab is not "shown" and opening it places it in the layout like any other. A saved shortcut for
a gone action is ignored, and Ctrl+Tab reaches the program again.

**Consequences.** One level fewer, and the bar over the panes holds only the window's title bar and
the tools that act on panes and the window (split and layout, new terminal, theme, settings); on a
narrow view, the drawer button and the workspace's name. Several arrangements of the same terminals
are now several workspaces. A layout in a second tab from an older build is not lost but is not
reachable from this build; nothing migrates it, since moving panes between layouts is a choice the
app should not make for the person.

**Alternatives.** Hide the strip until a second tab exists (keeps a level nobody asked for, and its
hidden-tab blind spot). Make tabs the workspace switcher and the sidebar a plain terminal list (a
larger change, and it moves workspaces away from the agents and computers they sit with). Rewrite
the document without `tabs` (orphans every stored layout and breaks older builds reading it).
