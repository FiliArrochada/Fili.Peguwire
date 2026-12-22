# 0009 — The app never ends programs or the core on its own

**Status:** accepted (2026-11-08); built in 0.1.0.

Proven so far: the probe's terminal survives a client restart (M0); the M1 window exits cleanly on
close with its terminal still live. [0022](0022-cores-started-over-ssh-run-unelevated.md) applies
this record to restarting a locked-out core (confirmed, *Restart Herdr Core here*).

**Context.** The product promise: closing or crashing Peguwire never kills a session. herdr-core
keeps every program in a holder independent of viewers; a viewer leaves by sending CLOSE.

**Decision.** Ending the app, a pane or a connection only sends CLOSE on streams and closes the
transport. `terminal.kill` and `terminal.rm` run only from explicit, confirmed user actions on a
named terminal. `server.stop` and `server.restart` are not in the SDK at all. Tests and spikes use
a scratch `HC_SESSION` and kill only terminals they started.

**Amendment (2026-11-08): nor does it start a core someone stopped.** `hc connect` starts the
session's core when none runs, so the supervisor's fallback to it is allowed only before the
first connection (launching the app, like any `hc` command) or on an explicit "Start Herdr Core".
After a loss with nothing listening, the supervisor reports `CoreStopped` and keeps trying the
endpoint only. Found live: before this, a `hc server stop` was undone 2.5 s later by the app.

**Consequences.** A crash is harmless to the work in progress. "Close terminal" in the UI means
detach; ending a program is a separate, deliberate command.
2026-12-04: one exception since 0.3.0 (owner, 2026-11-28): once *Start again*'s new terminal runs,
it removes the ended record it replaced (`StartAgainCoreAsync`: rm only, never kill; a failed start
leaves it).

**Amendment (2026-12-22): a second removal, on an agent's call.** The owner chose (D88) that
`peguwire again` (design 36), an agent's call and not the person's press, removes the ended record
it replaced once the new terminal runs, exactly as *Start again* does: rm only, never kill, only the
ended record that terminal replaced, and a failed start leaves it. What keeps it within this record's
promise: the record is already ended, so no program dies; the verb starts only what Peguwire recorded
as resumable in that terminal's place, never a command the caller gives (D90); and every removal is
told to `RemovalWatch` first, like the app's. What it gives up: an agent can now make an ended
terminal's record disappear without the person seeing it go, so a record the person meant to read
later is replaced by the running terminal that resumed it. Nothing else changes: the verbs still
never end a running terminal, and `terminal.kill` stays the person's confirmed action alone.

**Alternatives.** Offer stop/restart behind a setting (one mistaken click away from killing every
agent the user runs, including those started from the CLI).
