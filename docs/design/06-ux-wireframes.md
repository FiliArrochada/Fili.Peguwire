# 06 — UX wireframes and improvement passes (Deliverable 6)

Status: **draft for the MVP (2026-11-08)**. Built on the final architecture (`04`) and the
decisions in `../adr/`. Wireframes are ASCII so they diff. Every state the screens show comes from
the core (ADR-0007): nothing here is inferred from screen text.

## 1. Who and what

**One person running several long-lived terminals and coding agents** (Claude Code, Codex, shells,
build watchers) on one or more cores. They switch between them all day and close the app often.

Jobs, in order of frequency:

1. See which agents need me, which are working and which finished a turn I haven't read.
2. Jump to one, read it, type into it.
3. Start a new terminal or agent in a folder.
4. Close the app (or lose the connection) and come back to exactly what was running.
5. Organise terminals into workspaces; split, pin, rename.

Non-goals for the UI: editing files, a chat view on top of the terminal, guessing agent state from
output, ending anything the person didn't explicitly ask to end.

## 2. Baseline (iteration 0)

The simplest UI that serves jobs 1–4: a list on the left, one terminal on the right.

```
┌ Peguwire ───────────────────────────────────────────────────────── ─ □ × ┐
│ ● Connected · default                                                   │
├──────────────────────┬──────────────────────────────────────────────────┤
│ TERMINALS        [+] │ t7 · api-agent · claude                          │
│ ● t7  api-agent      │ ┌──────────────────────────────────────────────┐ │
│ ● t9  web-agent      │ │                                              │ │
│ ○ t3  pwsh           │ │           (attached terminal view)           │ │
│ ○ t4  build-watch    │ │                                              │ │
│ ✕ t2  migrate (0)    │ │                                              │ │
│                      │ └──────────────────────────────────────────────┘ │
└──────────────────────┴──────────────────────────────────────────────────┘
```

### 2.1 Evaluation of iteration 0

| # | Finding | Severity |
|---|---|---|
| U1 | One dot colour carries status, unread and liveness at once; "needs you" and "finished, unread" look the same | high: job 1 fails |
| U2 | No workspaces: 15 terminals become a flat list | medium |
| U3 | Only one terminal visible; comparing two agents means switching back and forth | medium |
| U4 | Connection header shows a word, not what to do when it's wrong (core not installed, incompatible) | high: first run fails silently |
| U5 | `+` needs a command line; no folder or template choice | medium |
| U6 | Exited terminals look like live ones with an ✕; no way to read their last screen or remove them | low |
| U7 | Keyboard-only use undefined: the terminal eats every key | high for the audience |

## 3. Iteration 1

### 3.1 Changes

| # | Fixes | Change | Trade-off |
|---|---|---|---|
| P1 | U1 | **Two channels per row**: a status tag (*needs you*, *working*, *done*, *idle*, *no status*; a coloured dot and the word in that colour, the same in sidebar, pane header and tab badge, `14`) from the `herdr.*` rules, and a separate **unread dot** (turn > `herdr.seen`). Liveness by text style: finished rows dim, with the exit code | Two signals to learn; matches the official clients' vocabulary, so nothing new for existing users |
| P2 | U2 | **Workspaces** as collapsible groups in the sidebar (document `peguwire`, membership by label); an *Unassigned* group always exists for terminals started elsewhere | A terminal belongs to one workspace at a time |
| P3 | U3 | **Tabs** per workspace, each tab a **split layout** (horizontal/vertical, max 4 panes in the MVP) | Layout editing is the hardest UI to get right; MVP keeps it to splits, no free docking |
| P4 | U4 | **Connection banner** with one action per failure: *Install hc*, *Choose hc…*, *Retry*, *Show details* | Banner takes a row when something's wrong |
| P5 | U5 | **New terminal dialog**: program (shell, a template, or a command), folder, name, workspace | One more dialog |
| P6 | U7 | **Command palette** (`Ctrl+Shift+P`) and an app chord prefix (`Ctrl+Shift+…`) never sent to the program; everything else goes to the terminal | Chords taken from the terminal; user-configurable |

### 3.2 Wireframe

```
┌ Peguwire ──────────────────────────────────────────────────────────── ─ □ × ┐
│ ⚠ Reconnecting to default… (attempt 2, next in 2 s)          [Retry now]   │
├───────────────────────┬────────────────────────────────────────────────────┤
│ ▾ api            [+]  │ [ agents ][ build ][ + ]                           │
│   t7 api-agent  ⬤ •   │ ┌ t7 api-agent · NEEDS YOU ───┬ t9 web-agent · WORK ┐│
│   t9 web-agent  ◐     │ │                             │                     ││
│   t3 pwsh       ·     │ │                             │                     ││
│ ▾ infra               │ │                             │                     ││
│   t4 build-watch ◐    │ │                             │                     ││
│   t2 migrate  exit 0  │ │                             │                     ││
│ ▸ Unassigned (3)      │ └─────────────────────────────┴─────────────────────┘│
│                       │                                                    │
│ ⚙  Ctrl+Shift+P       │                                                    │
└───────────────────────┴────────────────────────────────────────────────────┘
legend: ⬤ needs you  ◐ working  ✓ done  · idle  (blank) no status   • unread
```

### 3.3 Evaluation of iteration 1

| # | Finding | Severity |
|---|---|---|
| U8 | Hidden tabs are detached (ADR-0008), so a hidden "needs you" agent is visible only in the sidebar; the tab strip says nothing | medium |
| U9 | Unread clears when? If on attach, a pane that's merely visible in a split clears it without being read | high: lies about job 1 |
| U10 | Split panes each show a title bar plus the tab title plus the sidebar row: three places for the same name | low |
| U11 | Reconnect banner is right, but panes go blank during the gap; reading the last screen is still useful | medium |
| U12 | Four panes at once means four attaches and four parsers; with D9 that's fine, but the layout allows more than the person can read | low |
| U13 | "Sized by another viewer": when another client is active the pane silently reflows | medium |
| U14 | Killing and removing sit next to harmless actions in the context menu | high: ADR-0009 needs a guard in the UI too |

## 4. Iteration 2

### 4.1 Changes

| # | Fixes | Change | Trade-off |
|---|---|---|---|
| P7 | U8 | **Tab badges** aggregate their panes: the worst status chip plus an unread count; the window title and taskbar badge carry the global "needs you" count | Badge noise with many agents; only *needs you* and *unread* are aggregated |
| P8 | U9 | **Unread clears on focus, not on attach**: `herdr.seen` is set to the current `turn` when the pane has keyboard focus for 1 s, or on an explicit *Mark read* | A glance without focusing leaves it unread, which is the honest outcome |
| P9 | U10 | **Pane title bar only in splits**; a single-pane tab shows nothing but the terminal; the sidebar is the place for names | — |
| P10 | U11 | **Panes keep their last screen** while reconnecting, greyed, with an overlay *Reconnecting…*; on reattach the first paint replaces it (`Reset` then feed) | Last screen may be stale by seconds; the overlay says so |
| P11 | U12 | **MVP: max 4 panes per tab**, layout presets (1, 2 side by side, 2 stacked, 2×2) instead of free dragging | Power users wait for free docking (roadmap) |
| P12 | U13 | **"Sized by another viewer" hint** in the pane corner when an unsolicited size arrives (needs `resize_notifications`); click to take the size back (send RESIZE) | Depends on the SDK addition |
| P13 | U14 | **Context menu in two sections**: view actions (rename, pin, move to workspace, mark read, copy address); below a separator, *End terminal…* and *Remove from list…*, each with a confirmation naming the program. Keyboard: no default binding | Two clicks to end a program, deliberately |

### 4.2 Wireframes

**Main window, normal**

```
┌ Peguwire — 1 needs you ─────────────────────────────────────────────── ─ □ × ┐
├───────────────────────┬─────────────────────────────────────────────────────┤
│ 🔍 filter             │ [ agents ⬤ 1 ][ build ◐ ][ + ]                      │
│ ▾ api            [+]  │ ┌ t7 api-agent ⬤ ─────────────┬ t9 web-agent ◐ ────┐ │
│   t7 api-agent  ⬤ •   │ │ > Allow edit to src/api.cs? │ Running tests…      │ │
│   t9 web-agent  ◐     │ │   1. Yes  2. No             │                     │ │
│   t3 pwsh       ·     │ │                             │                     │ │
│ ▾ infra               │ │                             │                     │ │
│   t4 build-watch ◐    │ │                             │                     │ │
│   t2 migrate  exit 0  │ │                             │      ⇲ sized by     │ │
│ ▸ Unassigned (3)      │ │                             │      another viewer │ │
│                       │ └─────────────────────────────┴─────────────────────┘ │
│ ● default · hc 0.1.18 │                                                     │
└───────────────────────┴─────────────────────────────────────────────────────┘
```

**Connection states** (status bar + banner; the wireframe above predates the status bar, which
holds the connection line, the terminal counts and the palette chord since 2026-11-09, `14`)

```
NotInstalled   ┌ hc was not found. Peguwire needs Herdr Core running on this machine. ┐
               │ [Install instructions]  [Choose hc…]  [Retry]                         │
Incompatible   │ This core speaks protocol generation 2; Peguwire speaks 1. [Details] │
Reconnecting   │ Reconnecting to default… attempt 3, next in 5 s   [Retry now]        │
Connected      ● default · hc 0.1.18           (no banner)
```

**New terminal** (`Ctrl+Shift+T`)

```
┌ New terminal ─────────────────────────────────────────┐
│ Program   (●) Shell   ( ) Template [ claude      ▾ ]  │
│           ( ) Command [                           ]   │
│ Folder    [ D:\src\api                      ] [ … ]   │
│ Name      [ api-agent          ]  (optional, a-z0-9-_.)│
│ Workspace [ api                ▾ ]                    │
│ Open in   (●) new tab  ( ) split right  ( ) split down│
│                                  [ Cancel ] [ Start ] │
└───────────────────────────────────────────────────────┘
```

**Pane states** (ADR-0008 lifecycle)

```
Measuring/Attaching   blank, no spinner for < 150 ms, then "Attaching t7…"
Live                  terminal
Reconnecting          last screen, greyed, "Reconnecting…" overlay
Ended: exited         last screen, footer "exited 0" (no *Restart as shell*: core 0.1.18 has no method; a kept terminal gets its new shell from the core)
Ended: killed/lost    last screen, footer "killed" / "lost — waiting for restart"
Detached (hidden tab) nothing rendered; reattaches on show
```

**End terminal confirmation**

```
┌ End t7 "api-agent"? ──────────────────────────────────┐
│ This stops claude in D:\src\api. Other viewers lose it│
│ too. Closing the pane instead keeps it running.       │
│                     [ Close pane only ] [ End it ]    │
└───────────────────────────────────────────────────────┘
```

### 4.3 Evaluation of iteration 2

Remaining, accepted for the MVP:

- Free docking and drag-to-split: roadmap (`08`), after the split model has been used. M9
  (ADR-0012): any pane splits right or down (toolbar, keys, palette) up to 8; × closes a pane and its
  neighbour takes the room; dividers drag (stored on release); a terminal dragged from the sidebar
  or a pane's title onto a pane swaps into its middle or splits at an edge, with a preview of where
  it lands. The presets stay as quick layouts.
- Multiple cores / machines in one window: the sidebar has room for a machine level
  (`machine.list`), but the MVP shows one core and lists remote terminals by `machine/tN` address.
  M8 (ADR-0011) kept that: one core per window (another core opens in a new window from the
  palette), and a *Machines* section at the foot of the sidebar shows the core's own machines with
  a dot, their line in words and *Reconnect* when one is down. A cut remote line shows the
  *Disconnected* banner with *Reconnect*, which says it may start Herdr Core there.
- Accessibility: the status chips carry text, not only colour; the terminal itself is only as
  accessible as the control (Devolutions has no screen-reader support today). Recorded as a risk.
  M9: sidebar rows and panes carry spoken names (state, unread, pinned; which terminal, pane n of m
  in reading order), glyph buttons are named, notices and the banner are live regions, the sidebar
  is reachable by `Ctrl+Shift+E` (Esc returns), and dividers move from the palette too.
- Per-workspace themes (M9): a workspace's terminal colours, one of the control's schemes, stored
  in the core's document so every viewer shows it alike. The app's own theme stays per device.

## 5. Interaction rules

| Action | Default binding | Goes to |
|---|---|---|
| Command palette | `Ctrl+Shift+P` | app |
| New terminal | `Ctrl+Shift+T` | app |
| Next / previous tab | `Ctrl+Tab` / `Ctrl+Shift+Tab` | app |
| Focus pane left/right/up/down | `Ctrl+Shift+Arrow` | app |
| Jump to next "needs you" | `Ctrl+Shift+N` | app |
| Mark read | `Ctrl+Shift+R` | app (sets `herdr.seen`) |
| Copy / paste | `Ctrl+Shift+C` / `Ctrl+Shift+V`, right-click menu | app → paste as DATA (bracketed if the program asked) |
| Everything else | — | the focused terminal, as DATA |

On macOS the defaults use Cmd instead of Ctrl+Shift (Cmd+Shift+P, Cmd+C / Cmd+V, …), keeping
Ctrl+Tab for tabs; Ctrl there stays the program's (Ctrl+C interrupts).

Rules: app chords are configurable and never reach the program; ending a program has no default
binding; closing a pane, a tab or the window only detaches.

## 6. What the UI reads and writes in the core

| UI element | Read from | Written to |
|---|---|---|
| Status chip | `Terminal.Status` (OSC 7501) via mirror | — |
| Unread dot | `turn` vs label `herdr.seen` | label `herdr.seen` (P8) |
| Pin | label `herdr.pinned` | same |
| Workspace groups, tab layout | document `peguwire`, label `peguwire.workspace` | same (version check, retry on `conflict`) |
| Names | `Terminal.Name` | `terminal.run` only (rename is not in schema 0.1.18: rename shows only in Peguwire, stored in the document) |
| Pane size | measured | attach `cols`/`rows`, RESIZE |
