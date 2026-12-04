# 0015 — The desktop window shows every computer

**Status:** accepted (2026-11-10); built in 0.1.0.

Amends [0011](0011-remote-cores-one-per-window.md): replaces its "one core per window" on the desktop; the rest
of ADR-0011 (profiles, the command run without a shell, a remote coming back only on request,
machines shown and not managed) stands. Built in phases A–E of `docs/design/16-multi-machine.md`,
each checked live on scratch cores (a second hc session through `hc connect`, and a host that does
not resolve).

**Context.** ADR-0011 put one core in each window: another computer opened a second window, a
second process. Someone running coding agents on a desktop and a homelab box then watches two
windows for "which agent needs me?", and a tab cannot hold a terminal from each. Every view model
assumed one connection, which is why ADR-0011 chose separate windows.

**Decision.**

- **One window, every computer.** Without `--profile`, `--local` or `--session`, the desktop shows
  this computer's core (the primary) and every saved connection (*Settings › Connections*), each a
  `Machine` with its own supervisor, terminal list, layout document, joined machines and actions,
  made by `MachineRegistry` and connected **at start**. Settings changes add and remove computers
  in place; a removed one leaves with CLOSE only. *Start with* goes: the window shows them all.
- **A remote comes back only on request** (ADR-0011, ADR-0009): its command runs by itself only
  before its first connection, at most three times (`HerdrOptions.FirstAttempts`), then it waits for
  *Reconnect*, as after any loss. A dead host costs three `ssh` attempts, not one every few seconds.
  Except a computer reached through Remote Desktop, dialled again when its session opens (ADR-0011).
- **`--profile`, `--local` and `--session` stay one-computer runs**, so tests and scripts never dial
  the person's other computers. Phones keep one computer at a time (ADR-0014).
- **The sidebar**: by default a node per computer (its state, *Reconnect* while it waits, + for a
  workspace there) with its workspaces under it; or, by choice in Settings, every workspace in one
  list, each with its computer's badge (a computer that is away keeps its node). **Agents** is
  always one list across computers.
- **A badge** marks which computer a terminal is on wherever computers mix (agents, pane titles,
  palette, the one list): up to three letters on one of six colours, the initials and a colour from
  the key by default, the person's own in Settings. Shown only while there is more than one computer.
- **The window shows one computer's workspace at a time** (its tabs come from that core's
  document, ADR-0006), and **a pane may hold any computer's terminal**: in the document a pane
  showing another core's terminal is `@<coreId>:<address>` (core addresses never start with `@`),
  so `v` stays 1 and an older build shows that pane empty and keeps the value. Each computer's core
  id is kept in settings once seen, so the pane still finds its computer while it is away; it waits
  for that connection and offers its *Reconnect*. Names and workspace membership stay with the
  terminal's own core; actions (pin, read, keep, end, remove) go there. Removing a terminal empties
  its panes in every computer's layout.
- **Where new things go**: a new terminal starts on the focused terminal's computer; a computer's
  own + makes a workspace there; opening another computer's terminal shows its own workspace if it
  is in one, otherwise it opens in the shown tab.

**Consequences.** The palette's "open in a new window" is offered only in one-computer runs. More
connections are held open at once (one `ssh` per reachable computer). The same address (`t1`) exists
on several computers, so rows, panes and actions resolve through their computer, never by address
alone. A computer reached twice (two saved connections to one core) shows twice, the second saying
which it duplicates.

**Alternatives.** Keeping a window per computer (ADR-0011: the agents across computers were the
point); one merged workspace list as the only look (workspaces live in each core's own document,
and "where is my web-shop work?" groups by computer); reconnecting a dead host forever (an `ssh`
every few seconds, and ADR-0009); writing other cores' terminals into a single shared document
(each core owns its layout; another viewer of that core would see terminals it cannot reach).
