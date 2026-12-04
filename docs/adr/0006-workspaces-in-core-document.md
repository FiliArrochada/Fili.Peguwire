# 0006 — Workspaces in core document `peguwire`, membership by label

**Status:** accepted (2026-11-08). Built in M4 (2026-11-08); format in `Workspaces/WorkspaceDocument.cs` (with ADR-0012, 0018, 0020).

**Context.** herdr-core has no workspace concept. It offers versioned opaque documents (`doc.get`,
`doc.set`, ≤ 1 MiB, stale writes fail with `conflict`) and free-form terminal labels. herdr-app
keeps its own layout in document `herdr-app`.

**Decision.** Workspace names, order and pane layout live in core document `peguwire`. A terminal
belongs to a workspace through label `peguwire.workspace=<id>`, set when Peguwire starts it and
editable later. Writes read-modify-write with the version, retrying on `conflict`. Local-only
preferences (fonts, theme, window bounds, keybindings, hc path) stay in `%AppData%\Peguwire`.

**Consequences.** The layout follows the core, not the machine: reinstalling the app or opening it
elsewhere against the same core restores it. Terminals started outside Peguwire can join a
workspace by label. Other clients see the label (prefixed, harmless) and can ignore the document.

**Alternatives.** Local file (lost per machine, diverges from the core); one document per
workspace (more round trips, no atomic reorder).
