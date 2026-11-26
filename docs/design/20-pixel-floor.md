# 20 — The Floor: a pixel-game view of the agents (proposal)

Status: **proposal, awaiting owner decisions** (§2). Nothing here is built.

The idea: make supervising agents feel like a small management game. Each agent is a pixel
character at a desk, in a room per workspace, posed by what its program reported. It is a second
way to look at the same terminals, never a second source of truth.

Reviewed from five sides (art direction, product/UX, Avalonia architecture, accessibility and
ethics, Herdr data); where they disagreed, the resolution is stated.

## 1. What it is for

- **Job:** ambient awareness. The sidebar answers "which agents need me?" when you look at it; the
  Floor answers it from across the desk, on a second monitor or beside your editor. A standing
  penguin with a raised flipper is visible at a glance.
- **Not triage.** Triage stays in the sidebar and *Next needing you*. If the fun ever drowns out
  the needs-you signal, the view has failed.
- **Nothing new is shown or hidden.** Same states, same unread marks (ADR-0007, ADR-0017), same
  order as the sidebar. Every action it offers exists in the sidebar too.

## 2. Owner decisions needed first

| # | Decision | Recommendation |
|---|---|---|
| D1 | **Pixel art beyond states.** The 2026-11-16 rule is "pixel art is for states only". The Floor needs characters, desks and rooms. | Amend, in a new ADR-0021: pixel art is for states *and the Floor*, whose every picture is a state shown larger. Nothing decorative anywhere else. |
| D2 | **Where it lives.** A window of its own (desktop) or in place of the panes in the main window. | **Its own window** on the desktop (ADR-0018: no second view of the same data inside the main window). The view itself is a `UserControl` in the base, so a phone or a wall tablet can host it later. |
| D3 | **A finished turn moves?** The motion rule lets only working and needs-you move. | **No motion on done.** A still "leaning back" pose and a pennant on the desk are the reward. Revisit only if the still pose proves too quiet. |
| D4 | **The character.** | **A penguin** (on brand, no skin tone or gender to choose, reads at 16 px). |

## 3. Scope

**v1 (ship):** the Floor window; one room per workspace plus a lobby for terminals in no workspace;
fixed seats in sidebar order; poses from reported state; click opens the terminal in the main
window; hover shows name, state word, the reported `msg` and how long in that state; palette entry
*Open the Floor* and a chord; setting *Open the Floor at start*; accessible names; four languages.

**Deferred:**
- *Drag a character to another room* (move workspace), with the sidebar's drop rules, in v2. A
  view meant for glancing must not make accidental moves easy.
- *Session summary*: only as "seen by this window since HH:MM", counts of reported turns and of
  times blocked. Never totals, averages, trends or "answer time" (the app cannot see when you
  answered; another client may have).
- *Cosmetics* (hats, desk plants, room themes): all available from the start, as plain choices like
  themes, kept in local `settings.json`.

**Cut:**
- Progression or unlocks earned by turns: rewards running more agents (cost, waste).
- Streaks, daily goals, anything lost by not playing.
- Anything that rewards answering fast: pressure to approve without reading, in a tool that runs code.
- Leaderboards or comparisons; no stat leaves the device.
- Sound (if ever: opt-in, needs-you only, silent while the window has focus).
- Confetti, walking characters, day/night.

## 4. Art direction

- **Room** = a workspace: one wall strip with the workspace's `IdentityPalette` colour as a stripe
  or pennant, a floor, a row of desks. A computer shows only as its existing badge on the room
  header.
- **Station** = one terminal: penguin, desk, monitor; 24×24 art pixels, the penguin 16×16.
- **State bubble** = the existing 12-pixel `StateArt`, unchanged, above the head: the same picture
  means the same state everywhere.
- **Scale** in whole screen pixels per art pixel (`PixelIcon.PixelsPerUnit`): 3× up to 8 stations
  in a room, 2× up to 24, 1× beyond. Past ~40, or a room narrower than 4 stations, it collapses to a
  bench of bubbles. A needs-you station is never scrolled out of sight: the room header says
  "2 need you" in words.
- **Palette roles**, recoloured with the theme (Dark, Light, HighContrast): outline = foreground,
  body = secondary text, scarf = workspace accent, bubble = `ShellConverters.StateBrush` (the only
  status colour), furniture = a neutral surface token at low contrast.

| State (as `TerminalDisplayRules`) | Pose | Moves? |
|---|---|---|
| Working | seated, typing (2 frames), monitor scanline, ring bubble | yes, on `Working`'s step |
| Needs you (blocked, error) | **standing**, facing out, flipper raised, `!` bubble (its `kind` in the tooltip) | yes, on `NeedsYou`'s step |
| Done, unread | seated, leaning back, check bubble, pennant on the desk | no |
| No status (`Reported` false or null status) | seated upright, monitor dim, no bubble, **never asleep** | no |
| Ended | empty chair, monitor off, the ended glyph on the desk | no |

Standing breaks the seated row line, so needs-you stands out by shape before colour or motion. With
motion off every pose rests on frame 0. Positions never shuffle: people learn where an agent sits.

**Kitsch check:** one muted furniture palette, 2-pixel eyes, no speech text in the scene. If a 1:1
screenshot does not look calm, cut detail. Silhouette passes are logged in `14`.

## 5. Data (what is true, from `HerdrNet`)

- **Poses** come from `TerminalItemViewModel` (state, unread, `StateSince`), already reconciled
  from the mirror; nothing new is read from the core.
- **Characters** are terminals where `HasState` is true (the `AgentsViewModel` rule), plus every
  terminal in the lobby that never reported, shown as "no status".
- **A finished turn** (if anything uses it: the pennant, a later summary) is the `turn` event
  (`TurnData.State` not working, blocked or error), or `Turn` rising past what this window saw.
  Once per (address, turn); on first connect the current turns count as seen, so a restart or a
  `missed` snapshot never fires again. Never 100 % progress, never an exit. `TerminalMirror` drops
  `TurnData.State`: read `MirrorChange.Event.AsTurn()`.
- **Times** from event arrival (`StateSince`), never raw `StatusMs` (stale after a live change).
- **Storage:** v1 stores nothing in the core. Local `settings.json` (through `SettingsStore.Update`,
  which re-reads the file) keeps the window's place and the at-start switch. If shared data is ever
  needed, it goes in a separate core document `peguwire.floor` (own size budget, no conflicts with
  layout edits; name frozen once published), as max-merged high-water marks only.
- **Never logged:** terminal bytes, `msg`, `title`. Counts and addresses only.

## 6. Accessibility and honesty rules

Must:
- Off by default; one switch.
- Poses only from reports; no invented behaviour (wandering, thinking, sleeping).
- Showing or hovering a character never marks it read (ADR-0017).
- Each character is a real `Button` named "<name>, <state word>, <n> unread, <workspace>" with a
  tooltip; each room a named list. Arrow keys move in sidebar order, Enter opens. Targets ≥ 24 px,
  48 px with `touch`.
- Needs-you is announced once per change through the existing polite notice region.
- No flashing faster than 3 Hz (`PixelMotion` caps changes at 3/s); motion follows Settings › Motion.
- All copy in `IMessages`, four languages, written per language (no puns or idioms); Herdr's words
  and names untranslated.

Must not:
- End, remove, paste, answer a prompt, pair, or *Mark read* from the Floor. No context menu in v1,
  no drag-to-trash, no character "dying".
- Guilt copy ("your agents miss you").

## 7. Implementation

Base library, new folder `src/Fili.Peguwire/Floor/` (namespace `Fili.Peguwire.Floor`):

| File | What |
|---|---|
| `FloorViewModel.cs` | Rooms from each `Machine.Tree` (`WorkspaceGroupViewModel`, `WorkspaceTreeViewModel.Loose`); synced at the end of `MainViewModel.Refresh()`; reuses the `TerminalItemViewModel`s |
| `FloorActorViewModel.cs` | One item plus a stable seat and a pose |
| `FloorArt.cs`, `PixelSprite.cs` | Art in C# like `StateArt`: layers of `(SpriteInk, PixelArt)`, ink resolved to theme, state or accent brush. ~12 drawings |
| `FloorCanvas.cs` | One `Control` per room, drawn in `Render`, `EdgeMode.Aliased`, origin snapped to device pixels |
| `FloorView.axaml(.cs)` | Rooms; over each canvas an `ItemsControl` of transparent `Button`s placed like `UnitPanel`, which gives focus, Invoke and names; canvas `AccessibilityView` Raw |
| `IFloorWindow` | Opens the view; the desktop head implements it as a `Window` (place and size in settings) |

Changes: `Icons/PixelMotion.cs` (register an `IPixelStepper`, not `PixelIcon` only),
`Icons/PixelIcon.cs`, `Shell/MainViewModel.cs` (`Floor`, the palette command, open via
`OpenAgentCommand`), `Shell/ChordMap.cs`, `Settings/*` (at-start switch, window place),
`Fili.Peguwire.Desktop` (the window), `Translations` (`Floor_*` keys, four languages),
`docs/versions/unreleased.md`, and the new ADR-0021.

Order (sizes rough):
1. ADR-0021 and the owner's answers to §2.
2. `IPixelStepper` refactor of `PixelMotion`, existing tests green (S).
3. `PixelSprite` + `FloorArt`, unit tests: cells inside the grid, each pose a distinct shape,
   frames within the motion cap (M).
4. `FloorViewModel`/`FloorActorViewModel`: rooms, stable seats, pose per state (M).
5. `FloorCanvas` + `FloorView` with the button overlay (M–L).
6. Desktop window, palette entry, chord, at-start setting (S).
7. Translations (S).
8. ViewTests: per theme, on the demo fill, capture `floor-<theme>`, `spoken-floor.txt`, nothing
   nameless, clicking an actor shows it in a slot, no logged problems (S–M).
9. Release note.

## 8. Success criteria

- Every pose and unread mark matches the sidebar, tested over the demo session.
- A click opens the terminal in the main window in one action, a hidden tab included.
- Light, dark and high-contrast captures pass; the spoken tree has no nameless element.
- 30 agents, nothing changing: under 1 % CPU. Motion off: nothing animates.
- No chord, menu or drag in the Floor can end, remove or move a terminal.
- In use: the owner keeps it open on a second screen for a week and notices needs-you sooner than
  with the sidebar alone. If not, the Floor is cut.
