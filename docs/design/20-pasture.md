# 20 — The Pasture: the agents as a flock

> **Status: built, then revised by [23](23-living-pasture.md) and
> [ADR-0024](../adr/0024-the-pasture-becomes-a-game.md)** (shipped 0.2.0, sprite scene in place of the
> panes in 0.3.0). Where this page and the app differ, the app is right, and
> [24](24-pasture-review.md) lists the gaps: ambling, the shepherd, day and night and sound were
> brought back by ADR-0024; a click opens the card and a double-click the terminal; touch targets are
> 24 px; a needs-you sheep can scroll out of sight and is not announced in the window; quests, names
> and looks exist only in the Pasture; the day's tally is not built; §7's file table is out of date.

Status: **beta built** (owner, 2026-11-26; decisions in §2, rule change in
[ADR-0021](../adr/0021-pixel-art-for-the-pasture.md)). Built: everything in §3's v1 and §7, seen
live on the demo session: the palette entry and Ctrl+Shift+H, Settings › Pasture, the
computer's badge on a paddock's sign while several computers are shown, and a paddock of more than
40 sheep, or too narrow for four, collapsing to its state pictures (`PastureLayout`). v2 (owner,
2026-11-26): a sheep dragged with a mouse to another paddock moves its terminal there by the
sidebar's rules (`IPastureHost`, outlined like the sidebar; it carries the sidebar's drag format, so
it also drops on the main window's sidebar and panes); a tapped sheep opens its terminal; and
two looks in Settings › Pasture, chosen by the owner from four offered: bells (hung below the chin,
in the workspace's colour, never moving) and seasons (`PastureLooks`: meteorological, by the
hemisphere the person picks, tinting the fence and washing the grass faintly). Tinted wool and
per-sheep looks were offered and not chosen.

**Revised 2026-12-01 (owner): the Pasture or the panes, never both.** "Add to the app bar a button that
switches the window to the Pasture. We either use one or the other." The Pasture is no longer a window
of its own: the main window shows either the panes or the Pasture in their place, under the same app
bar, the same on every head (computer, phone, page). A sheep in the app bar switches to it, and the same
place then holds the way back (*Back to the terminals*); the palette entry and Ctrl+Shift+H switch both
ways, and on a phone Back (Escape) goes back. Opening a terminal or a workspace, from a sheep or
anywhere else, brings the panes back. *Keep on top* and the window's remembered place went with the
window (an older `settings.json` keeps `pastureOnTop` and `pasturePlace` until its next save, which
drops them); *open at start* became *open on the Pasture* (`PastureAtStart`). D2 below records the
change; the sidebar, status bar, palette, notices and banner stay as they are while the Pasture shows.
(`MainViewModel.ShowsPasture`, `SwitchPastureCommand`; `MainView.ShowPastureOrPanes`.)

Herdr herds; the person is the shepherd and the agents are the flock. The Pasture is a pixel-game
view where each agent is a sheep in a field, posed by what its program reported. It is a second
way to look at the same terminals, never a second source of truth.

Reviewed from five sides (art direction, product/UX, Avalonia architecture, accessibility and
ethics, Herdr data); where they disagreed, the resolution is stated.

## 1. What it is for

- **Job:** ambient awareness. The sidebar answers "which agents need me?" when you look at it; the
  Pasture answers it at a glance, one click away from the panes. One sheep with
  its head up, calling, among sheep grazing heads-down, is seen at a glance.
- **Not triage.** Triage stays in the sidebar and *Next needing you*. If the fun ever drowns out
  the needs-you signal, the view has failed.
- **Nothing new is shown or hidden.** Same states, same unread marks (ADR-0007, ADR-0017), same
  order as the sidebar. Every action it offers exists in the sidebar too.

## 2. Owner decisions (2026-11-26)

| # | Question | Decision |
|---|---|---|
| D1 | Pixel art beyond states? | **Yes**, for the Pasture only, whose every picture is a state shown larger (ADR-0021). Nothing decorative elsewhere. |
| D2 | Its own window, or in place of the panes? | **In place of the panes** (owner, 2026-12-01: "we either use one or the other"), switched by a button in the app bar, on every head. First decided as its own window on the desktop (2026-11-26), to watch it while working in the panes; the owner chose one view at a time instead, so there is no second window to keep on top or place. |
| D3 | Does a finished turn animate? | **No.** Only working and needs-you move; done is a still pose. |
| D4 | The character? | **Sheep, and the person is the shepherd.** No gender or skin tone to choose; a sheep's silhouette reads at 16 px. |

## 3. Scope

**v1 (ship):** the Pasture window; one paddock per workspace plus the open hillside for terminals in
no workspace; fixed spots in sidebar order; poses from reported state; click opens the terminal in
the main window; hover shows name, state word, the reported `msg` and how long in that state;
palette entry *Open the Pasture* and a chord; setting *Open the Pasture at start*; an optional
always-on-top; accessible names; four languages.

**Deferred (since built in v2, see Status):**
- *Drag a sheep to another paddock* (move workspace), with the sidebar's drop rules. A view meant
  for glancing must not make accidental moves easy: mouse only, past a threshold, never a touch.
- *A day's tally*: only as "seen by this window since HH:MM", counts of reported turns and of times
  blocked. Never totals, averages, trends or "answer time" (the app cannot see when you answered;
  another client may have).
- *Looks* (bells, wool colours, paddock seasons): all available from the start, as plain choices
  like themes, kept in local `settings.json`.
- *Phones*: the same view full-screen, after the desktop window has proven itself.

**Cut:**
- Unlocks or a growing flock earned by turns: rewards running more agents (cost, waste).
- Streaks, daily goals, anything lost by not playing.
- Anything that rewards answering fast: pressure to approve without reading, in a tool that runs code.
- Leaderboards or comparisons; no stat leaves the device.
- Sound (if ever: opt-in, a bleat for needs-you only, silent while the window has focus).
- Confetti, sheep wandering about, a shepherd or dog sprite, day/night.

## 4. Art direction

- **Paddock** = a workspace: a fenced patch of grass; the workspace's `IdentityPalette` colour is a
  flag on the gate post. A computer shows only as its existing badge on the paddock's sign.
- **Spot** = one terminal: one sheep on a 24×24 patch of grass, the sheep 16×16 art pixels.
- **Raddle mark**: each sheep carries a dab of its workspace's colour on its fleece, as farmers mark
  a flock. A sheep dragged (v2) or moved to another workspace takes that paddock's mark.
- **The hillside** = terminals in no workspace: open grass below the paddocks, no fence, no mark.
- **State bubble** = the existing 12-pixel `StateArt`, unchanged, above the head: the same picture
  means the same state everywhere.
- **Scale** in whole screen pixels per art pixel (`PixelIcon.PixelsPerUnit`): 3× up to 8 sheep in a
  paddock, 2× up to 24, 1× beyond. Past ~40, or a paddock narrower than 4 spots, it collapses to a
  row of bubbles. A needs-you sheep is never scrolled out of sight: the paddock's sign says
  "2 need you" in words.
- **Palette roles**, recoloured with the theme (Dark, Light, HighContrast): outline = foreground,
  fleece = secondary text, face and legs = foreground, raddle mark = workspace accent, bubble =
  `ShellConverters.StateBrush` (the only status colour), grass and fence = neutral surface tokens at
  low contrast, so the field reads as background in both themes.

| State (as `TerminalDisplayRules`) | Pose | Moves? |
|---|---|---|
| Working | side-on, **head down grazing**, jaw (2 frames), ring bubble | yes, on `Working`'s step |
| Needs you (blocked, error) | **head up, facing out, calling**, `!` bubble (its `kind` in the tooltip) | yes, on `NeedsYou`'s step |
| Done, unread | **lying down, legs folded, eyes open**, check bubble | no |
| Idle (reported something calm, nothing unread) | side-on, standing, head level, the idle bubble | no |
| No status (`Reported` false or null status) | the same standing sheep, no bubble; **never asleep** | no |
| Ended | an empty, trampled patch with the ended glyph; the sheep is gone, never shown dead | no |

Heads down for working and up for needs-you make the call a change of silhouette, before colour or
motion. With motion off every pose rests on frame 0. Spots never shuffle: the shepherd learns where
each sheep stands.

**Kitsch check:** one muted field palette, 2-pixel eyes, no speech text in the scene. If a 1:1
screenshot does not look calm, cut detail. Silhouette passes are logged in `14`.

## 5. Data (what is true, from `HerdrNet`)

- **Poses** come from `TerminalItemViewModel` (state, unread, `StateSince`), already reconciled
  from the mirror; nothing new is read from the core.
- **Sheep** are terminals whose program reported at least once (`Terminal.Reported`): agents. A
  plain shell is no sheep and stays in the sidebar only; an agent whose status is gone stands as
  "no status".
- **Spots** are kept while a sheep stays in its paddock: newcomers take the lowest free spot in
  sidebar order, and a pin or state change (which reorders the sidebar) never moves one. Keyboard
  and reading order follow the spots, as seen.
- **A finished turn** (if anything uses it: a later tally) is the `turn` event (`TurnData.State`
  not working, blocked or error), or `Turn` rising past what this window saw. Once per (address,
  turn); on first connect the current turns count as seen, so a restart or a `missed` snapshot never
  counts again. Never 100 % progress, never an exit. `TerminalMirror` drops `TurnData.State`: read
  `MirrorChange.Event.AsTurn()`.
- **Times** from event arrival (`StateSince`), never raw `StatusMs` (stale after a live change).
- **Storage:** v1 stores nothing in the core. Local `settings.json` (through `SettingsStore.Update`,
  which re-reads the file) keeps the window's place, always-on-top and the at-start switch. If shared
  data is ever needed, it goes in a separate core document `peguwire.pasture` (own size budget, no
  conflicts with layout edits; name frozen once published), as max-merged high-water marks only.
- **Never logged:** terminal bytes, `msg`, `title`. Counts and addresses only.

## 6. Accessibility and honesty rules

Must:
- Off by default: nothing opens it but the person (palette, chord, or the at-start setting they set).
- Poses only from reports; no invented behaviour (wandering, sleeping, "thinking").
- Showing or hovering a sheep never marks it read (ADR-0017).
- Each sheep is a real `Button` named "<name>, <state word>, <n> unread, <workspace>" with a
  tooltip; each paddock a named list. Arrow keys move in spot order, Enter opens. Targets ≥ 24 px,
  48 px with `touch`.
- Needs-you is announced once per change through the existing polite notice region.
- No flashing faster than 3 Hz (`PixelMotion` caps changes at 3/s); motion follows Settings › Motion.
- All copy in `IMessages`, four languages, written per language (pastoral words, not puns); Herdr's
  words and names untranslated.

Must not:
- End, remove, paste, answer a prompt, pair, or *Mark read* from the Pasture. No context menu in v1,
  no drag-to-trash, no sheep "dying" or being "culled".
- Guilt copy ("your flock misses you").

## 7. Implementation

Base library, new folder `src/Fili.Peguwire/Pasture/` (namespace `Fili.Peguwire.Pasture`):

| File | What |
|---|---|
| `PastureViewModel.cs` | Paddocks from each `Machine.Tree` (`WorkspaceGroupViewModel`, `WorkspaceTreeViewModel.Loose` for the hillside); synced at the end of `MainViewModel.Refresh()`; reuses the `TerminalItemViewModel`s |
| `SheepViewModel.cs` | One item plus a stable spot and a pose |
| `PastureArt.cs`, `PixelSprite.cs` | Art in C# like `StateArt`: layers of `(SpriteInk, PixelArt)`, ink resolved to theme, state or accent brush. ~12 drawings (5 poses, frames, grass, fence, gate, flag, trampled patch) |
| `PaddockCanvas.cs` | One `Control` per paddock, drawn in `Render`, `EdgeMode.Aliased`, origin snapped to device pixels |
| `PastureView.axaml(.cs)` | Paddocks; over each canvas an `ItemsControl` of transparent `Button`s placed like `UnitPanel`, which gives focus, Invoke and names; canvas `AccessibilityView` Raw |
| `IPastureWindow` | Planned, then built as `PastureWindow`; gone since 2026-12-01: the view sits in `MainView` in place of the panes (D2) |

Changes: `Icons/PixelMotion.cs` (register an `IPixelStepper`, not `PixelIcon` only),
`Icons/PixelIcon.cs`, `Shell/MainViewModel.cs` (`Pasture`, the palette command, open via
`OpenAgentCommand`), `Shell/ChordMap.cs`, `Settings/*`, `Fili.Peguwire.Desktop` (the window),
`Translations` (`Pasture_*` keys, four languages), `docs/versions/unreleased.md`.

Order (sizes rough):
1. `IPixelStepper` refactor of `PixelMotion`, existing tests green (S).
2. `PixelSprite` + `PastureArt`, unit tests: cells inside the grid, each pose a distinct shape,
   frames within the motion cap (M).
3. `PastureViewModel`/`SheepViewModel`: paddocks, stable spots, pose per state (M).
4. `PaddockCanvas` + `PastureView` with the button overlay (M–L).
5. Desktop window, palette entry, chord, at-start and always-on-top settings (S).
6. Translations (S).
7. ViewTests: per theme, on the demo fill, capture `pasture-<theme>`, `spoken-pasture.txt`, nothing
   nameless, clicking a sheep shows it in a slot, no logged problems (S–M).
8. Release note.

## 8. Success criteria

- Every pose and unread mark matches the sidebar, tested over the demo session.
- A click opens the terminal in the main window in one action, a hidden tab included.
- Light, dark and high-contrast captures pass; the spoken tree has no nameless element.
- 30 agents, nothing changing: under 1 % CPU. Motion off: nothing animates.
- No chord, menu or drag in the Pasture can end, remove or move a terminal.
- In use: the owner switches to it as they work for a week and notices needs-you sooner than with
  the sidebar alone. If not, the Pasture is cut.
