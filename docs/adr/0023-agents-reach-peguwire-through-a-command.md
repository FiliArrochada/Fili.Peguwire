# 0023 — agents reach Peguwire through a command, not an MCP server first

**Status:** accepted (2026-11-28); built in 0.3.0 (`report` only).

The program and its name are built and shipped (with `report` only, design 22); since 2026-12-14 the
layout verbs, `peguwire --skill`, *Teach agents Peguwire* and the `peguwire mcp` wrapper are built too
(built.md), and since 2026-12-22 `peguwire link`, as a request only: it never runs `hc machine add`
itself, even outside a terminal (decisions.md C1). Design
in [design 21](../design/21-agent-control.md). Keeps ADR-0006 (the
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
2026-12-04: only the console program is built, as the reporter (`src/Fili.Peguwire.Command`, built
per system by `build/reporters.cs`). The layout code has not moved to a project of its own, and
`peguwire.asks` does not exist yet.

**Amended 2026-11-30 (owner): the command is `peguwire`, and agents are taught it through
*Teach agents Peguwire*** (design 21 §10).

- **Name:** `peguwire`, with no short alias. It is the reporter's program (`src/Fili.Peguwire.Command`),
  so one console program serves reporting, arranging and linking.
- **A skill per agent, on an option of its own:** Settings › Agents › *Teach agents Peguwire*,
  separate from *Set up reporting*, per computer and per agent, shown first and confirmed, through
  that computer's core, undone by *Remove*. It writes one small file per agent in that agent's skills
  folder (Claude Code: `skills/peguwire/SKILL.md`), whole, marked as Peguwire's in its opening lines,
  and deleted only while it still says so. The skill name `peguwire` is frozen once published.
- **The skill points at the manual, never copies it:** it tells the agent when to use Peguwire and
  Herdr Core's other machines, gives the few commands it needs most (including talking to a terminal
  on a linked computer: `hc send <machine>/<t>`, `hc wait`, `hc read`, `peguwire place`), and sends it
  to `peguwire --skill` and `hc --skill` for the rest. Its text comes from the binary
  (`peguwire --skill --as <agent>`), so it matches the version on that computer.
- **It holds nothing of the person's:** no computer names, paths, addresses or tokens.
- **Agents cannot link computers:** linking is the person's choice (§9.1). `peguwire link` run from
  a terminal (`HC_TERMINAL_ID` set) links nothing and leaves the person a request in
  `peguwire.asks`, with *Link* (the same confirmation as *Get access*) and *Dismiss*; the skill says so.
- **Of `hc`, the skill teaches only the cross-machine part** and points at `hc --skill` for the rest.
- **One row per agent found, plus *Teach all*:** each row teaches, updates or removes its agent;
  *Teach all* teaches every agent not yet taught under one confirmation listing every file.
- **No instructions files:** `AGENTS.md`, `CLAUDE.md` and the like belong to the person and are read
  every turn; an agent without skills is not offered the option.

Consequences of the amendment: one adapter per agent for the skill's location and format, as for
hooks; a test per adapter on the printed file; the skill's name and folder join the frozen names.

**Alternatives.** An MCP server first: per-agent setup and a server to keep running, and only
MCP-speaking agents reach it. Commands inside `hc`: not ours to add. A mode of the desktop app: on
Windows a shell neither waits for a GUI-subsystem program nor gets its output (as in ADR-0022). An
HTTP API in the running app: works only while it runs, and needs its own authentication.
