# 0005 — Route input by source

**Status:** accepted (2026-11-08); built in 0.1.0.

**Context.** herdr-core's attach contract: keys as DATA (win32-input-mode encoded when the first
paint said `?9001h`); focus as a FOCUS frame (the core reports it to the program if asked);
automatic replies from the viewer's engine as AUTOMATIC_INPUT, "tagged at their source, never by
inspecting their bytes"; size as RESIZE. M1 showed what breaks otherwise: a control that typed
`ESC [ I` on focus made the shell drop the commands typed after it.

**Decision.** The terminal seam raises four separate events (`Typed`, `Replied`, `FocusChanged`,
`Resized`); `TerminalSession` maps them to DATA, AUTOMATIC_INPUT (DATA when not negotiated), FOCUS
and RESIZE. DATA and AUTOMATIC_INPUT go through one queue, in arrival order. No component ever
classifies bytes after the fact.

**Consequences.** Focus is reported on every change, whether or not the program enabled focus
reporting (the core decides). Human-activity tracking in the core (quiet periods, size ownership)
stays accurate. A control that cannot tell sources apart is not acceptable (ADR-0004's patch).

**Alternatives.** Filtering known reply patterns out of the input stream (explicitly forbidden by
the contract; replies may be split anywhere).
