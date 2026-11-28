# 0023 — agents reach Peguwire through a command, not an MCP server first

**Status:** proposed (2026-11-28). Design in `docs/design/21-agent-control.md`. Keeps ADR-0006 (the
layout is core document `peguwire`), ADR-0009 (nothing ends a program on its own) and ADR-0017
(unread).

**Context.** Agents run in Herdr Core terminals and drive terminals through `hc`, which they learn
from `hc --skill`. They cannot arrange Peguwire's layout or ask the person to look at a terminal:
`hc` does not arrange windows, and only the workspace label is reachable through it.

**Decision.**

- **A console program, `peguwire`, shipped beside the app**, with `peguwire --skill` as its manual
  for agents. It talks to the core through HerdrNet and edits core document `peguwire` with the app's
  own pure layout edits, moved to an Avalonia-free project both reference. It works whether or not
  the app is running, and every viewer of that core follows.
- **Only what is Peguwire's:** workspaces, placing in panes, names, membership, and asking the person
  to look (unread again plus a notice they can dismiss). Starting, typing and reading stay `hc`'s.
- **No end, remove or kill, and no focus taken:** the command has none, and never switches what a
  window shows.
- **MCP later, as a wrapper** over the same commands, for agents outside a terminal.
- **It links computers over any transport** (owner, 2026-11-28: "any transport type should be able
  to talk to any transport type"): `peguwire link <computer>` runs `hc machine add --via` with the
  desktop's existing `bridge` (0.2.2, every way in), so no one needs the bridge copy's path; *Get
  access* offers the same, off by default (design 21 §9.1).

**Consequences.** Every agent that can run a shell command can use it, with nothing to configure.
The layout code moves to its own project. A new core document (`peguwire.asks`) holds open requests
to look; its name is frozen once published. A console program joins each package (the desktop app
cannot serve a shell on Windows).

**Alternatives.** An MCP server first: per-agent setup and a server to keep running, and only
MCP-speaking agents reach it. Commands inside `hc`: not ours to add. A mode of the desktop app: on
Windows a shell neither waits for a GUI-subsystem program nor gets its output (as in ADR-0022). An
HTTP API in the running app: works only while it runs, and needs its own authentication.
