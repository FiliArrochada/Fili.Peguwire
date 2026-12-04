# 0008 — Attach only visible panes, at their real size

**Status:** accepted, amended by [0018](0018-a-workspace-is-one-layout.md) and
[0020](0020-terminal-tabs-in-a-pane.md) (2026-11-08); built in 0.1.0.

The reattach target (< 150 ms) was met in M1: reattach to a drawn first paint p50 2.8–6.8 ms, max
15 ms ([design 04](../design/04-final-architecture.md)). [0018](0018-a-workspace-is-one-layout.md):
only the shown workspace's layout is attached (there are no tabs); [0020](0020-terminal-tabs-in-a-pane.md):
only the shown terminal of a pane's stack.

**Context.** Each attach holds up to 256 KiB of credit and a parser, and the last active viewer
sets the terminal's size. M0: the core sizes an unviewed terminal to 200×120. M1: attaching at a
default size and resizing afterwards, repeated, left PSReadLine redrawing over stale rows, and the
core's own screen showed the damage.

**Decision.** Only visible panes are attached; hiding a pane detaches it and showing it reattaches
with `history`. Before attaching, the view measures its cells and the attach carries that size;
resizes after that follow real layout changes only. After a reconnect, panes reattach with
`resumed: true`.

**Consequences.** Bounded memory and CPU with many agents. Switching panes costs a reattach and a
first paint (local reattach measured at 0.6 ms in M0, plus the paint). Fewer size changes reach
programs, so fewer redraw glitches.

**Alternatives.** Keep every terminal attached (unbounded cost); attach hidden panes as `observe`
(still a parser per terminal; worth revisiting for thumbnails).
