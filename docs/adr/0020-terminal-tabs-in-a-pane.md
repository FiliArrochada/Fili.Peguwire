# 0020 — Terminal tabs in a pane

**Status:** accepted (2026-11-20); built in 0.1.2.

Decided by the owner. Amends [0018](0018-a-workspace-is-one-layout.md) (a pane, not a
workspace, may hold several terminals), [0012](0012-free-layout-split-tree.md) (a leaf holds a stack)
and [0008](0008-attach-visible-at-real-size.md) (a stack's hidden terminals are not attached).

**Context.** A workspace is one split layout (0018), at most `MaxPanes` (8) panes, one terminal each.
More terminals than panes meant swapping one out of sight (at the limit, opening a terminal replaced
the focused pane's with a notice) or making another workspace. The owner wants terminals as tabs.
0018 removed the workspace's tab strip because it mostly held one tab and a hidden tab hid a terminal
that needed the person; any new tab must not bring either back.

**Decision.** A pane holds a *stack* of terminals, one on screen. Options weighed by the owner: a
strip over all panes (duplicates the sidebar, close to what 0018 removed) and a phone-only strip; the
stack in a pane was chosen, as it adds no level to the window and the phone gets it too.

- **Look.** A pane with one terminal keeps its header. With two or more its header is a tab strip:
  each tab the terminal's state art (`StateTag`), its name and a ×; the strip scrolls when full. A
  hidden tab shows its state and unread mark like a sidebar row, from the terminal list, so a terminal
  that needs the person is never out of sight. On a narrow view (one pane) the strip is the same.
- **Becoming a tab.** A sidebar row dropped on a pane's header joins its stack; dropped on the body it
  still takes the pane. A row's menu has *Open as tab* (the focused pane). A full split at
  `MaxPanes` stacks the new terminal on the focused pane, where it used to replace it. Opening still
  fills an empty pane, else splits (owner, 2026-11-17).
- **Closing.** A tab's × takes it out of the stack: it detaches and runs on (0009); its neighbour
  shows. The last tab out leaves the pane empty. Closing a pane drops its whole stack.
- **Split** on a pane with tabs moves the shown tab into the new pane (owner); with one terminal the
  new pane is empty, as before.
- **Keys.** Ctrl+PageDown / Ctrl+PageUp next and previous tab, Alt+1–9 the n-th tab of the focused
  pane (owner). A tab dragged to another pane (built after 0.8.0) leaves its own pane, which keeps its
  other tabs; dropped there it goes where a sidebar row would (a tab on the header, a new pane at an
  edge), except in the middle, where it joins that pane's tabs (owner, 2026-12-14: it took the pane
  and sent that pane's terminal to the sidebar). A pane's only terminal still moves the whole pane.
- **Attach.** Only a stack's shown terminal is attached; switching tabs detaches one and attaches the
  other at the pane's size. Unread clears on focus (0017), so a hidden tab stays unread.
- **Membership.** A stack holds only its workspace's terminals, as a pane does (owner, 2026-11-17).

**Document.** `panes[i]` stays the terminal pane `i` shows, so a build without tabs reads every pane as
it was. The stacks are a new field of the layout, `stacks`, parallel to `panes`: `stacks[i]` lists pane
`i`'s terminals in tab order, `panes[i]` among them; a pane with one terminal has `null`, and a layout
with no tabs leaves the field out, so the document is unchanged until a tab exists. An older build
keeps the field untouched (`Extra`) while it moves panes: a stack that no longer contains its
`panes[i]` is stale and read as that terminal alone. Its hidden terminals then drop out of the layout
(they run on, in the sidebar); nothing is lost but the grouping.

**Consequences.** `Locate` finds a terminal in a hidden tab too; opening it shows that tab. Every edit
that took a terminal out of a pane (`ForgetTerminal`, leaving a workspace) takes it out of a stack.
