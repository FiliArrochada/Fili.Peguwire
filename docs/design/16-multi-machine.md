# 16 — Several machines in one desktop window

> **Status:** built (2026-11-10, phases A–E; shipped in 0.1.0). It replaces ADR-0011's "one core per
> window" on the desktop ([ADR-0015](../adr/0015-every-computer-in-one-window.md)); phones keep one
> computer at a time (`ComputerPairing`, ADR-0014). Built differently from §Identity: there is no
> `TerminalRef` type (note there). Since then a computer can also be joined by pairing (design 17),
> and two kinds of computer redial by themselves (Remote Desktop, a phone coming back to the front).
> Nothing here is open.

## As built

- `Connection/MachineRegistry.cs`: `Machine` (one computer: supervisor, terminals, layout store,
  flock, badge, `KnownCoreId`) and `MachineRegistry` (`All`, `Primary`, `Find`, `FindByCore`,
  `Reconcile`). `Connection/MachineFactory.cs` makes a remote's machine (`FirstAttempts` 3, then it
  waits for *Reconnect*); `CarrierWatch` and `ResumeReconnect` are the two exceptions.
- Sidebar: `Connection/ComputersViewModel.cs` (`ComputerNodeViewModel`, a node per computer with
  badge, state and *Reconnect*), one list or by computer (Settings › *Sidebar*). `MachineBadge`
  (initials or the person's badge, an `IdentityPalette` colour) on agent rows, pane titles and palette
  rows when more than one computer shows.
- Panes: `Workspaces/PaneRef.cs` (`@<coreId>:<address>` for another core's terminal);
  `MainViewModel.Resolve`/`ItemOf` find a pane's terminal on any computer. Settings `CoreIds` keeps
  each computer's core id while it is away.
- New terminal: *Computer* choice when more than one is connected (`NewTerminalRequest.Computer`).
- Tests: `MachineRegistryTests`, `SeveralComputersTests`, `MainViewModelTests`.

## What the owner decided

- **Separate cores over SSH.** The desktop window connects to this machine's core and to every saved
  connection (Settings › Connections) **at start**. After a loss a remote still waits for the person
  (*Reconnect*, which may start its core), as ADR-0011 says.
- **Any machine's terminal opens in this window's panes**: a tab or split may hold terminals from
  different machines side by side.
- **Sidebar default: a tree per machine for workspaces, one unified Agents list.** A setting switches
  workspaces to a unified look. Every row from a machine carries its **badge** (short name in the
  machine's colour), also on pane titles and palette rows.

- **The top-level nodes are "Computers"**, as on the phone. Herdr's own joined machines (`hc machine
  add`, terminals `machine/tN`) show nested under the computer whose core joined them.
- **A remote that does not answer at start gets a few tries (about 3, with backoff), then waits**
  as unreachable with *Reconnect*: each attempt runs `ssh` and may start its core. This needs a small
  HerdrNet option on the supervisor.
- **A new workspace or tab goes to the focused terminal's computer**; a computer's own node in the
  tree has a + for its own.
- **`--profile X`, `--local` and `--session` stay as one-computer runs** (tests and scripts never
  dial the person's other computers); the palette's "open in a new window" goes.

Reasoned with one persona: a developer running coding agents on a desktop and a homelab box. "Which
agent needs me, anywhere?" is urgent, so Agents is one list with a badge for context; "where is my
web-shop work?" is organisational, and workspaces live in each core's own document anyway, so they
group per machine.

## Identity

A terminal across cores is `TerminalRef(CoreId, Address)`; `CoreId` is the core's `hello` id, learnt
on first connect and cached per profile in settings so references resolve while a machine is
offline. Every place that keys by a bare address moves to the ref: list rows, `Find`, `SeenTracker`,
pane slots, `LayoutPlanner`, the drag payload, menus and confirmations; actions (kill/rm) resolve per
machine and keep their signature. (As built: no `TerminalRef` type. A row knows its computer through
`TerminalItemViewModel.Owner`; panes, the read tracker and the drag payload use the pane value
(`PaneRef`, bare or `@<coreId>:<address>`), resolved by `MainViewModel.ItemOf`.)

**The layout document (ADR-0006).** A tab belongs to the core whose document holds its workspace. A
pane showing that core's own terminal stays a bare address; a pane showing another core's terminal
is stored in the same `panes` slot as `@<coreId>:<address>` (core addresses never start with `@`).
`v` stays 1: an older build shows such a pane as an unknown terminal and loses nothing. Names and
workspace membership stay in the terminal's own core. A pane whose machine is offline keeps its
slot, waits on that machine's connection and offers its *Reconnect*; removing a terminal forgets it
in every loaded document.

## Phases (each shippable, tests green, the app usable)

| Phase | What | Main files |
|---|---|---|
| A | `Machine` + `MachineRegistry` with still one machine; `MainViewModel` over the registry; the first tests that build a `MainViewModel` (fake documents and list) | `PeguwireServices`, `MainViewModel`, `App`, Desktop `Program` |
| B | One supervisor per saved connection plus the local core, reconciled when Settings change, deduplicated by core id; per-machine connection state (the global banner only for the local core); `--profile`/`--local`/`--session` run one machine | `ConnectionViewModel`, `PeguwireServices`, `Program`, `MainView` |
| C | `TerminalRef` everywhere; sidebar tree per machine; Agents across machines; badges on agent rows, palette and pane titles; last view `(core, workspace, tab)`; palette, chords and *next needs you* across machines; new-terminal dialog picks the machine | `MachineTreeViewModel`, `AgentsViewModel`, `TerminalItemViewModel`, `SeenTracker`, settings |
| D | Panes attach to any machine: `PaneRef` in the document, mixed tabs, drag payload v2, offline placeholders, removal across documents | `WorkspaceDocument`, `LayoutPlanner`, `MainViewModel`, `MainView` |
| E | Unified look setting; badge short name and colour in Settings; ADR-0015; CLAUDE.md; translations | `SettingsViewModel`, docs |

## Risks

- `MainViewModel` is the largest change and had no tests: phase A adds them before anything moves.
- A remote that does not answer at start is retried with backoff, each attempt allowed to start its
  core (`hc connect` over `ssh`): with several profiles a dead host spawns `ssh` every few seconds.
- Selection by object identity (`SelectedNode`) across several trees.

## Record

| Phase | Status | Verified |
|---|---|---|
| A | done (2026-11-10) | `Machine` (key, profile, supervisor, connection state, terminals, layout store, joined machines, actions; `CoreId` once connected) and `MachineRegistry` (`All`, `Primary`, `Find`, `FindByCore`) in `Connection/MachineRegistry.cs`; DI builds the one machine from the existing singletons, so phones and the browser are unchanged. `MainViewModel` takes the registry (`Computers`) and follows `Primary`. First tests that build a `MainViewModel` (`MainViewModelTests`: a real supervisor that never connects, an in-memory document, the list fed directly, recording actions): the registry, new tab without a workspace, opening from the sidebar into the document, split then close detaching without ending (ADR-0009), the phone's switch clearing the view. 212 pass; all four heads build. Desktop on the scratch core: unchanged (connected, workspaces, panes attached) |
| B | done (2026-11-10) | Without `--profile`/`--local`/`--session` the desktop shows every computer (`PeguwireStart.AllComputers`): this computer's core as the primary, then one `Machine` per saved connection (`MachineFactory`: its own supervisor over the command, `FirstAttempts` 3, list, store, joined machines, actions), made and started on the UI thread by `MachineRegistry.Reconcile` (at `MainViewModel` start and on Settings save; a removed or changed connection leaves with CLOSE only), in the person's order; `DuplicateOf` names a computer reaching a core listed above. HerdrNet: `HerdrOptions.FirstAttempts` (after that many attempts before a first connection, wait for `RetryNow`; tested) and `ConnectionSupervisor.Reconnect`. Sidebar *Computers* (desktop): icon (this computer or another), a connected dot, name, what its connection says (its core and hc version, or "X did not answer" once its tries are spent; the tooltip gives the reason), Reconnect while it waits; + opens Settings. The palette's "open in a new window" entries only in one-computer runs. 5 registry tests; 217 pass, HerdrNet 126. Live on scratch settings (primary `pw-ui`, a connection to scratch core `pw-b` through `hc connect`, one to `nowhere.invalid`): both cores connected, the dead host tried 3 times then waited, Reconnect made one more try; no `ssh` left running. The tree is still the primary's (phase C) |
| C | done (2026-11-10) | The window shows **one computer's workspace at a time** (`MainViewModel._current`: its tabs, panes, layout edits, new terminals; remembered as settings `LastComputer`); the sidebar and the agents show every computer. Rows and groups know their computer (`TerminalItemViewModel.Owner`, `WorkspaceGroupViewModel.Owner`, set by `Machine`): pin, keep, end, remove, rename and move go to the terminal's own core and layout. Opening a terminal or workspace on another computer makes it current (the old panes detach; its own last view, per core id). Tree (`TreeRoots`): one node per computer (`ComputerNodeViewModel`: icon with a connected dot, name, badge, what its connection says, Reconnect while it waits, + a workspace there; since D99 a computer not connected leaves the tree for the sidebar's *Machines* pane), its workspaces under it; flat with one computer on a phone or a one-computer run; the header says *Computers* with + adding one in Settings. Agents, status bar, title count, *next needs you* and the palette span every computer. **Badge** (`MachineBadge`): initials ("PC" for this computer, "scratch-b" → SB) on the computer's colour, on agent rows, pane titles and palette rows, only with more than one computer. Tests: `SeveralComputersTests` (node per computer, agents mixed with badges, opening on another computer writes its own layout, actions to the right core, the same address on two computers, badge text); 225 pass. Live on scratch settings: three nodes with badges PC/SB/AW, the unreachable one greyed with Reconnect; selecting scratch-b's terminal (UI Automation) made a workspace in pw-b's own layout and attached the pane live. **Not yet:** the new-terminal dialog starts on the current computer (no picker); an unreachable computer still lists an empty *Unassigned (0)* |
| D | done (2026-11-10) | A pane holds any computer's terminal (`PaneRef`: bare on the document's own core, `@<coreId>:<address>` for another core's; an older build keeps the value and shows nothing there). Each computer's core id is kept once seen (settings `CoreIds`, `Machine.KnownCoreId`), so a pane finds its computer while it is away. Panes attach through their own computer's supervisor and wait for it; while it is away a card over the pane offers its Reconnect; a core this window lacks leaves the pane in place with a note. Opening another computer's terminal: already in a pane here, go there; in a workspace or pane of its own computer, that computer's workspace shows (phase C); otherwise it opens in this tab. Dragging a sidebar row or pane carries the pane value (drag payload v2). Removing a terminal empties its panes in every computer's layout. A new terminal starts on the focused terminal's computer (its workspace label only on the shown computer's own). Read marks, pin and the rest go to the pane's computer. Fixed from C: the window now reopens on the computer shown last (the saved connections exist only after `Reconcile`), and this computer's core id is kept even when it connected before the window. Tests: pane value parse and round trip, an older build's view, opening another computer's unassigned terminal here, a drop from another computer splitting the tab, removal across layouts, a pane of a missing computer; 237 pass, all heads build. Live on scratch settings: scratch-b's `probe-b2` attached in this computer's tab beside three PC panes; reopened on scratch-b; both core ids saved. The away card was verified live later (`14` pass 61): with scratch-b's line cut, both of its panes showed it, and its *Reconnect* reattached them |
| E | done (2026-11-10) | **Settings**: *Sidebar* (by computer, the default, or one list); in *Connections* a first row for this computer and, on every connection, a **badge** (up to three letters or digits; blank: the initials) and its **colour** (automatic or one of six, each named for screen readers). Changing only a badge keeps the connection (`ConnectionProfile.SameReach`), and the badges apply at once (`Machine.SetBadge`). *Start with* is gone (the window shows every computer), and the connections note no longer says each opens in a window of its own. **One list**: every connected computer's workspaces side by side, each with its computer's badge; one that is away keeps its node, with its Reconnect; the header says *Workspaces* with + on the shown computer. An away computer with nothing listed no longer shows *Unassigned (0)* (the gap left from C). [ADR-0015](../adr/0015-every-computer-in-one-window.md) records the decision; ADR-0011 points to it; README and CLAUDE.md say so. Tests: badge text and colour from settings and back to the initials, the badge checks and round trip in Settings, a badge-only change keeping the connection, the window reopening on the last computer with each badge (a reconciling registry over a transport that never connects), one list with away computers; 241 pass, all heads build. Live: see `14` pass 59. Also fixed: the window picked the computer shown last only after its first refresh, so with this computer's core already connected its panes attached and detached at start (the log showed four *Detached* before the last computer's pane); now the saved connections are made first and the window starts on that computer, attaching only its panes |
| after E | done (2026-11-10) | The gap left from C: **the new-terminal dialog asks which computer** when more than one is connected (*Computer*, first; the focused terminal's by default). Choosing another reloads that computer's templates (a slower answer for the one before is dropped), and the folder follows it: this machine's home goes on a remote one (with the remote-folder note, no picker) and comes back here. The request names the computer (`NewTerminalRequest.Computer`); it starts there and opens in this window. Tests: no question with one computer, switching drops the folder and templates and asks for the new ones, a start on another computer runs there without this layout's workspace label and shows as its pane; 244 pass. Live: chose scratch-b, started a shell (`t3` on `pw-b`), shown with its B2 badge in this computer's tab and listed under scratch-b's *Unassigned* |
