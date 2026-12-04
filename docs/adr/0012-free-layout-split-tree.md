# 0012 — Free layouts are a split tree beside the pane list, at most eight panes

**Status:** accepted, amended by [0018](0018-a-workspace-is-one-layout.md) and
[0020](0020-terminal-tabs-in-a-pane.md) (2026-11-09); built in 0.1.0.

[0018](0018-a-workspace-is-one-layout.md) leaves one layout per workspace (the "tab" below);
[0020](0020-terminal-tabs-in-a-pane.md) lets a leaf hold a stack of terminals. Live against a scratch core: a two-stacked tab drawn as before;
its top pane split right into a layout no preset had; closing a pane detached only its terminal
while the others kept their attach (log); a workspace's colours set from another client reattached
only what it showed.

**Context.** The MVP had four presets (one, two side by side, two stacked, two by two) and a pane
list by index (P11). M9 asks for free docking and drag to split. The layout lives in the core's
document (ADR-0006), which older Peguwire builds also read and write: they show an unknown preset as
one pane and keep unknown fields. Every visible pane is attached (ADR-0008), so the pane count has a
real cost. A pane's slot holds its terminal view, and the view has no detach handling of its own.

**Decision.**

- A tab keeps its `panes` list (pane `i` shows `panes[i]`) and gains `split`, a binary tree of
  `{"pane": i}` leaves and `{"dir": "row"|"column", "ratio", "a", "b"}` splits, under the new preset
  word `split`. Presets are trees too (two by two is a column of two rows), so one renderer draws
  every layout. A tree that does not hold exactly panes `0..n-1` is shown as one pane, as is an
  unknown preset. No version bump: an older build shows such a tab as one pane and writes `split`
  back untouched.
- Edits are pure functions of the tab: split a pane to one side (the new pane takes the next index),
  remove one (its sibling takes the room; later indices move down), move a divider (kept between
  10 % and 90 %), grow a pane by a tenth. A preset replaces the tree.
- At most **8 panes** per tab.
- The view places each slot by its rectangle (`UnitPanel`) instead of a grid, and a slot follows its
  terminal when indices move, so no view changes parent and only panes whose terminal changed
  detach or attach. A divider drag shows a line and stores the ratio once, on release (each resize
  is a RESIZE to the core). Terminals are dragged from the sidebar or a pane's title bar: a pane's
  middle swaps or replaces, its outer quarter on a side splits there; a press on a sidebar row opens
  the terminal only when let go without dragging.
- Positions for people (focus moves, "first empty pane", the tab's name, screen-reader numbering)
  follow the tree's reading order and on-screen geometry, never indices.
- Workspace **terminal colours** (`scheme` on the workspace: one of the control's schemes) are set
  when a pane attaches; a change reattaches what is shown.

**Consequences.** Layouts are no longer limited to the presets, and the document stays readable to
earlier builds. Indices are only identities; anything shown to a person reads the tree. Dropping
onto a full tab only rearranges (a pane moved out frees a place).
2026-12-04: since 0.1.1 a dragged divider moves the panes live (`MainViewModel.PreviewRatio`) and
is still stored once, on release; since 0.1.2 a sidebar row dropped on a pane's header joins that
pane's tabs, full layout or not (ADR-0020).

**Alternatives.** A docking library (tabs inside panes, floating windows: more than a terminal
viewer needs, and its model would not live in the core's document); a grid with spans (cannot say
"split this pane"); a new document version (would make every older build read-only on the layout).
