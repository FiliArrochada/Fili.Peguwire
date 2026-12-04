# 0007 — Show status only from what programs report

**Status:** accepted, amended by [0017](0017-unread-clears-on-focus.md) (2026-11-08); built in 0.1.0.

[0017](0017-unread-clears-on-focus.md) makes precise when viewing marks read: a second of keyboard
focus, not attach.

**Context.** A terminal's status in herdr-core is whatever its program reported through OSC 7501
(`idle`, `working`, `done`, `blocked`, `error`, …, with an optional `kind` and message); the core
never infers it. It also counts `turn`s. herdr's convention marks read turns with label
`herdr.seen=<turn>` and pinning with `herdr.pinned=1`.

**Decision.** The agent list shows exactly: the reported status (or "no status" when none was
ever reported, never "idle"), unread turns as `turn > herdr.seen`, pinned from `herdr.pinned`, and
lifecycle from `state`/`reason`. Viewing a terminal sets `herdr.seen` to its current turn. No
screen scraping, no process-name guessing.

**Consequences.** The dashboard is truthful and matches other herdr clients (they share the
labels). Programs that never report look plain until they adopt OSC 7501.
2026-12-04: since 0.3.0 an agent with no OSC 7501 of its own (Gemini, OpenCode) has its state
reported by the `peguwire` command once reporting is set up for it (ADR-0023); still what the agent
reported, never inferred. Other programs still look plain.

**Alternatives.** Heuristics from screen text or CPU use (wrong exactly when it matters, and
diverges from every other client).
