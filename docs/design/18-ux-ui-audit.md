# 18 — UX/UI audit (2026-11-12)

A critical review of Peguwire's interface by three roles (UX architect, UI/design-system designer,
Avalonia cross-platform architect), against Material Design 3 and the MudBlazor visual language
that the theme package `Fili.MudAvalonia.Theme` transcribes.

> **Status (2026-12-04): fixed, but for the medium-width rail (parked) and two leftovers below.** UX-003 was
> tried on BlueStacks and an Android phone (keyboard fixes in 0.1.2), UX-008 is *Recent messages*,
> UX-009 is Settings' pages, UI-016 and UI-017 were done in `14` passes 22–24. Leftovers: two literal
> radii (UI-012) and Settings › Shortcuts still shown on phones (UX-009). The evidence below is as of
> 2026-11-12.

## Decisions and status (2026-11-13)

The owner chose: phone use first; identity colours apart from status colours (hues picked here:
`IdentityPalette`); the quick wins and the design tokens now. Done in `14` pass 20: UX-001, UX-002,
UX-004, UX-005, UX-006, UX-007, UI-010, UI-011, UI-012 (views moved to tokens; not every literal
margin), A11Y-013, A11Y-014, A11Y-015, D1 (density by input) and the key row of UX-003. Open:
UX-003 on a real phone (soft keyboard, key row), UX-008 (notice history), UX-009 (Settings
sections), UI-016, UI-017, the medium-width rail, and every "not seen" in pass 20.

## Evidence and its limits

Read for this audit: `Shell/MainView.axaml` and `.axaml.cs`, `Settings/SettingsView.axaml`,
`NewTerminal/NewTerminalView.axaml`, `Shell/DialogHost.cs`, `Shell/ShellConverters.cs`,
`App.axaml(.cs)`, `MainWindow.axaml`, the theme's geometry, typography and focus-ring tokens, and
this folder's `06` (since retired), `14` (19 refinement passes with screenshots) and `15`.

**No new screenshots were taken.** Desktop findings lean on `14`'s verified passes plus the code.
Mobile findings come from the code alone: `15` records that the Android head has never been tapped
through on a phone ("not seen on a phone yet"; adb taps do not reach the app on BlueStacks), and
the narrow layout was only seen in the browser head at 492 px. Every finding below is marked
**Observed** (in code or a recorded screenshot) or **Hypothesis** (follows from the code, needs a
device to confirm). No usability testing was run; none is claimed.

---

## A. Executive summary

**UX, desktop: strong.** The core loop (see who needs you → jump there → answer → move on) is well
served: an *Agents* list sorted by urgency with ages, `NextNeedsYou` on a chord, a command palette
reachable by key, by status-bar button and by the sidebar's search, unread cleared by focus rather
than by glance, every destructive action behind a confirmation whose safe answer is the default,
and honest status (no invented "idle"). Loading, empty, disconnected, ended and removed states all
have words. This is above the usual standard for a developer tool.

**UI, desktop: good, slightly ad hoc underneath.** It reads as one product (one `StateTag`
everywhere, sentence case, cards for panes, a quiet 4-icon toolbar). Under the surface the views
bypass the theme's tokens: literal font sizes (10, 11, 12, 13, 16) beside type classes, five
corner radii (3, 4, 5, 6, 8) where the theme has one, literal margins instead of the 4 px
`FiliSpacingN` scale, two different scrim opacities. Nothing looks broken; it will drift.

**Cross-platform readiness: low.** The compact layout is a single breakpoint (760 px) that moves the
sidebar into a drawer. Everything else is the desktop UI at phone width: a 520 px fixed-width
New terminal dialog (its *Start* button falls off a 360–412 px screen), 20–26 px hit targets,
hover-only details, right-click-only row actions, a drag gesture on the sidebar that is likely to
eat touch scrolling, up to 8 split panes with 8 px divider grips, and no on-screen key row for a
terminal (Esc, Tab, Ctrl, arrows), without which a phone cannot drive a coding agent.

**Design-system consistency: medium.** Semantic colours are overloaded: *error* means "needs
you", *warning* means "working", *success* means both "done" and "unread", and the same six
semantic brushes are reused as identity colours for workspace tiles and computer badges, so a
workspace can be alarm-red beside a red *Needs you*.

**Most critical weaknesses**
1. Phone layouts that clip or cannot be operated (fixed widths, tiny targets, no key row).
2. The connection banner's one recovery action is an unlabeled icon.
3. Semantic colour overload (status vs. identity vs. unread).
4. Touch has no route to row actions or row details (context menu and tooltips only).
5. Token bypass in views (type, radius, spacing) that makes density modes impossible.

**Highest-value improvements:** a label on the banner's action (minutes); a compact *density*
class driven by input type, separate from the width breakpoint (a day); responsive dialog widths
(an hour); a terminal key row on touch heads (days); an identity palette apart from the status
palette (an hour plus a decision).

---

## B. Scorecard

| Category | Score | Evidence | Main weakness | Recommended improvement |
|---|---|---|---|---|
| Navigation | 8 | Sidebar tree + Agents + tabs + palette + chords; `FocusSidebar`, Esc back to pane (`MainView.axaml.cs` 457–472) | Two adjacent `+` glyphs with different meanings in by-computer mode | Distinct glyphs for *add computer* and *new workspace* |
| Information hierarchy | 7 | Agents by urgency, state word + icon, status bar counts (`14` passes 1, 10, 16) | Sidebar stacks five sections (Computers, Workspaces tree, Agents, Updates, Machines) with equal-weight overlines | Collapse rarely-changing sections (Machines, Updates) into the computer node / status bar |
| Visual consistency | 7 | One `StateTag` template, one unread colour (`14` pass 23) | Radii 3/4/5/6/8; two scrims (#66000000 vs 45 % black) | Radius and scrim tokens |
| Typography | 6 | `caption`, `body2`, `subtitle2`, `h6`, `overline` classes used | Literal sizes 10/11/12/13/16 mixed in (`MainView.axaml` 23, 91–92, 165–170, 251, 278–279) | Map every literal to a type class; add one `label` (13 px) role if 13 is wanted |
| Spacing and layout | 6 | Section rhythm 4/18–22 in dialogs (`14` pass 7) | Literal margins throughout; 18 vs 22 section gaps; Prompt dialog 16 px padding vs 24×16 elsewhere | Use `FiliSpacingN`; one dialog padding token |
| Component design | 7 | Cards with focus accent, pill tabs, layout menu with shape icons | Banner action icon-only; tab/pane × at ~20 px | Labeled tonal button in the banner; 24 px minimum close targets |
| Desktop usability | 8 | Drawn title bar hit-tested (`14` passes 9, 14, 17), chords, palette, drag & drop | Row actions only by right-click (no visible affordance) | Row overflow (⋮) on hover/selection |
| Mobile usability | 3 (low confidence) | Code only: `NewTerminalView` `Width="520"`; targets 20–30 px; tooltips/context menus as sole routes; no key row | Not operable for the core task; never seen on a phone | See P0 items |
| Accessibility | 7 | Every icon button named (`IconTests`), live regions on notice/banner, theme focus ring, colour never alone | Stale/ended rows dimmed by opacity (0.55, 0.6; 0.33 together) below text contrast; overlay dialogs and drawer don't move or trap focus; sub-24 px targets | Dim with a token colour that keeps 4.5:1; focus management for overlays |
| Responsive behaviour | 4 | Drawer below 760 px, palette shrinks (`14` pass 54) | One breakpoint; width used as a proxy for touch; dialogs fixed-width; splits unbounded on a phone | Width for layout, input type for density; compact pane mode |
| Interaction feedback | 7 | Attaching/waiting notes, ended last screen, notices, update line, drop preview, divider preview line | Notices clear themselves with no history; drag on touch untested | Keep the last few notices reachable (palette entry or status bar) |
| Theme consistency | 7 | Light pass checked (`14` pass 18), caption buttons fixed for light (pass 17) | Identity colours borrowed from status colours; dark terminal block in light (owner's choice) | Separate categorical palette |

---

## C. Identified problems

**UX-001 — Banner's recovery action is an icon only**
- *Screen:* connection banner (`MainView.axaml` 626–644, `14` pass 56). *Observed.*
- *Problem:* when the window cannot work at all, the one thing to do (Try again / Reconnect /
  Start Herdr Core / Pair…) is a refresh, link, play or QR glyph whose meaning is in a tooltip.
  "Play" for "start the core" and "link" for "reconnect" are guesses. On touch there is no tooltip.
- *Severity:* High. *Platforms:* Both.
- *Impact:* the most important button in an error state is the least discoverable; the
  *Install instructions* and *Choose hc…* beside it are text, so the bar mixes both styles.
- *Solution:* a text (or tonal) button with icon + verb: "⟳ Try again", "▶ Start Herdr Core".
  Material: an alert/banner's action is a labeled text button.
- *Avalonia:* `Button Classes="text"` with a `StackPanel` of `PathIcon` + `TextBlock` bound to
  `ActionText`; drop `Classes="icon"`. `IconTests` still passes (it has words).
- *Effort:* Low.

**UX-002 — New terminal dialog is fixed at 520 px**
- *Screen:* `NewTerminalView.axaml` line 9. *Observed (code); Hypothesis (on-device look).*
- *Problem:* inside `OverlayDialogHost` (16 px card margin, horizontal scroll disabled) a 520 px
  panel on a 360–412 px phone clips its right side; *Cancel*/*Start* are right-aligned, so *Start*
  is the part cut off. The browser head never showed it (New terminal needs a core).
- *Severity:* Critical on phones (a paired phone can connect, `15` phase 4). *Platforms:* Mobile.
- *Solution:* `MaxWidth="520"` with `HorizontalAlignment="Stretch"`; radios' 110 px label column
  above the field below ~420 px; full-screen dialog on compact (Material: full-screen dialogs on
  small screens).
- *Avalonia:* replace `Width` with `MaxWidth`; `OverlayDialogHost` gets a compact mode that
  stretches the card and drops its margin. *Effort:* Low.

**UX-003 — No key row for a terminal on touch**
- *Screen:* terminal pane on Android/iOS. *Hypothesis* (nothing in `TerminalPane/` handles soft
  input or extra keys; not run on a phone).
- *Problem:* a soft keyboard has no Esc, Tab, Ctrl, arrows or Ctrl+C. Coding agents ask for
  exactly those (arrow to pick, Enter, Esc to cancel). Also unknown whether a tap even raises the
  soft keyboard over the Devolutions control.
- *Severity:* Critical (the task cannot be completed). *Platforms:* Mobile.
- *Solution:* a key row docked above the soft keyboard (Esc, Tab, Ctrl latch, ↑ ↓ ← →, a few
  agent answers such as `1`/`2`/`y`), shown only while a pane has focus on a touch head; bytes go
  through the same ordered DATA queue as typing (ADR-0005).
- *Avalonia:* a `UserControl` docked bottom in `MainView`, visible from a `TouchHead` flag;
  `TopLevel.InputPane` (`IInputPane.OccludedRect`, Avalonia 11.1+) to sit above the keyboard; the
  control's `TextInputMethodClient` support needs checking first. *Effort:* Medium–High.

**UX-004 — Sidebar drag likely swallows touch scrolling**
- *Screen:* sidebar tree. *Hypothesis.*
- *Problem:* `OnTreePointerPressed` marks every left press on a terminal row handled (touch
  contacts report as the left button) and `OnDragPointerMoved` starts a drag after 6 px. A finger
  that starts a scroll on a row will start a terminal drag instead of scrolling the list.
- *Severity:* High. *Platforms:* Mobile (and touch laptops).
- *Solution:* on touch, start a drag only after a hold (≈400 ms), otherwise let the scroll gesture
  have it; or turn drag-from-tree off on compact layouts (the palette and *Move to* cover it).
- *Avalonia:* check `e.Pointer.Type == PointerType.Touch` in the tunnel handler and return without
  handling; optionally use the `Holding` gesture to arm a drag. *Effort:* Low.

**UX-005 — Row actions and row details have no touch route**
- *Screen:* tree rows, tabs, machines, computer nodes. *Observed (code).*
- *Problem:* Pin, Rename, Keep, Move to, Copy address, End, Remove exist only in `ContextRequested`
  menus; a row's program and message (`Detail`) and a machine's *why* are only in `ToolTip.Tip`.
  Desktop users must know to right-click; touch users have no hover. Whether Avalonia raises
  `ContextRequested` on a long press here is untested (and the tunnel handler in UX-004 may stop
  the hold gesture).
- *Severity:* High (mobile), Medium (desktop discoverability). *Platforms:* Both.
- *Solution:* a ⋮ button on the selected/hovered row (desktop) and on every row (compact) opening
  the same menu; on compact, show `Detail` as the row's second line (the one-line row was a
  desktop density choice, `14` pass 41).
- *Avalonia:* the menu builders already exist (`OnTreeContextRequested`); move them to a method
  that takes the node, call it from the button's `Flyout`. Visibility by `:pointerover`/`:selected`
  style on the row. *Effort:* Medium.

**UX-006 — Two `+` buttons, two meanings, side by side**
- *Screen:* sidebar header in by-computer mode (`MainView.axaml` 189–198, 228–233). *Observed.*
- *Problem:* the header `+` pairs a device; each computer row's `+` makes a workspace. Same glyph,
  meaning in the tooltip only. The tab bar adds two more creation glyphs (`+` new tab, console new
  terminal).
- *Severity:* Medium. *Platforms:* Both.
- *Solution:* `LaptopPlus`/`LinkPlus` for adding a computer, `FolderPlusOutline` for a workspace,
  `TabPlus` for a tab. Keep the console glyph for terminal.
- *Avalonia:* glyph swap via `PeguIcon` kinds. *Effort:* Low.

**UX-007 — Splits are unbounded on a phone**
- *Screen:* pane grid. *Hypothesis.*
- *Problem:* a layout made on the desktop (up to 8 panes) is restored on a phone into 360 px:
  terminals of ~40 columns or less, 8 px divider grips, 30 px pane headers. Layout is shared
  through the core document, so this will happen as soon as a phone opens the same computer.
- *Severity:* High. *Platforms:* Mobile.
- *Solution:* compact mode shows one pane at a time (the focused one) with a pane switcher (a
  segmented control or swipe between panes) and **never edits the shared split tree**; dividers
  and the Layout menu hidden.
- *Avalonia:* `UnitPanel` already places by rectangle: give compact mode a rect of 0,0,1,1 for the
  focused slot and zero for the rest (detach the hidden ones as for hidden tabs). *Effort:* Medium.

**UX-008 — Notices disappear with no history**
- *Screen:* notice card (`MainView.axaml` 619–622). *Observed.*
- *Problem:* errors from the core show for a while and clear; a person who looked away has no way
  to read one again. A Material snackbar is for low-stakes confirmations; errors from actions want
  persistence or a log.
- *Severity:* Medium. *Platforms:* Both.
- *Solution:* keep the last ~10 notices; a palette entry "Recent messages" and a click on the status
  bar opening them. Errors stay until dismissed; confirmations time out.
- *Effort:* Low–Medium.

**UX-009 — Settings is one long modal form for very different things**
- *Screen:* `SettingsView.axaml`. *Observed.*
- *Problem:* language, theme, font, hc path, connections (a small editor of its own), sidebar mode,
  updates and sixteen shortcuts in one scroll with one Save. Connections in particular are
  data, not preferences: an error in one row blocks saving the theme.
- *Severity:* Medium (desktop), Low (mobile shows fewer sections). *Platforms:* Both.
- *Solution:* section navigation (a left list on desktop ≥ 600 px wide, a list → page on compact);
  Connections becomes its own page or dialog; shortcuts hidden on touch-only heads.
- *Avalonia:* `TabControl` with `TabStripPlacement="Left"` on wide, a `ListBox` → content swap on
  compact. *Effort:* Medium.

**UI-010 — Semantic colours overloaded**
- *Screen:* everywhere states and identities show (`ShellConverters` 63–120). *Observed.*
- *Problem:* error = needs you; warning = working (a normal state painted as caution); success =
  done and unread; workspace tiles and computer badges cycle through primary, info, success,
  warning, error, secondary. A red workspace tile reads as an alarm; an amber "working" competes
  with real warnings (the banner is `alert warning`).
- *Severity:* Medium–High. *Platforms:* Both.
- *Solution:* status keeps error (needs you), success (done), and moves working to info/primary
  (activity, not caution; Herdr itself uses a neutral spinner). Unread gets the primary colour (or
  a filled dot in text-primary). Identity uses a separate categorical palette of 8 hues that never
  equal a status hue, each with a contrast text colour.
- *Avalonia:* app-level brushes `PeguIdentity1..8Brush` (+ `ContrastText`) per theme variant in
  `App.axaml`'s `ThemeDictionaries`; `AccentKeys` points at them. *Effort:* Low (code), needs the
  owner's colour decision.

**UI-011 — Literal type sizes beside type classes**
- *Screen:* `MainView.axaml` (badge 10, computer detail 11, rows 12/13, wordmark 16, status button 12). *Observed.*
- *Problem:* the theme's scale (caption 12, body2 14, subtitle2 14 medium, overline 10/12 caps…)
  is half used; 13 and 11 are not on it. A density change or user font scaling must find every
  literal.
- *Severity:* Medium. *Platforms:* Both.
- *Solution:* every text through a class. If 13 px rows are wanted for density, define one app
  role (`TextBlock.row`, 13/18) once, in one place.
- *Effort:* Low.

**UI-012 — Radius, spacing and scrim are literals**
- *Observed.* Radii: badge 3, palette item 4, workspace tile 5, tab 6, pane card 8. Scrims:
  `#66000000` (drawer) and 45 % black (dialogs). Margins: 18/22 section gaps, 16 vs 24×16 dialog padding
  (`Prompt` vs `Message`, `MainView.axaml.cs` 688, 719).
- *Severity:* Low–Medium. *Platforms:* Both.
- *Solution:* three radii (4 controls/chips, 8 cards/panes/tabs, pill), one scrim token, one dialog
  padding; spacing from `FiliSpacingN`.
- *Effort:* Low.

**A11Y-013 — Dimming by opacity drops text contrast**
- *Screen:* tree and agents while disconnected (0.55), ended rows (0.6), both (0.33). *Observed.*
- *Problem:* secondary text at 55 % opacity on the sidebar surface very likely falls below 4.5:1
  (and 3:1 at 33 %). The rows stay interactive, so WCAG's inactive-component exemption does not
  apply.
- *Severity:* Medium. *Platforms:* Both.
- *Solution:* dim by switching foreground to text-secondary (not opacity) and say "last known" once
  in the section header; ended rows keep a 4.5:1 secondary colour plus their *Ended* tag.
- *Avalonia:* a `.stale` class on the section toggling `Foreground` via `DynamicResource`.
  *Effort:* Low.

**A11Y-014 — Overlays don't manage focus**
- *Screen:* drawer and overlay dialogs (`MainView.axaml.cs` 73, `DialogHost.cs` 105–161). *Observed (code); effect Hypothesis.*
- *Problem:* opening the drawer leaves focus where it was; Esc doesn't close it (only Back or the
  scrim); overlay dialogs don't trap Tab, so focus can walk to controls under the scrim. Matters in
  the browser head and with hardware keyboards on tablets.
- *Severity:* Medium. *Platforms:* Mobile/Browser.
- *Solution:* focus the first row on open, Esc closes, `KeyboardNavigation.TabNavigation="Cycle"`
  on the drawer host and the dialog card, restore focus on close.
- *Effort:* Low.

**A11Y-015 — Hit targets under 24 px**
- *Screen:* tab × and pane × (14 px glyph + 3 px padding ≈ 20 px), status-bar palette button 22 px,
  badges, unread dots. *Observed.*
- *Problem:* below WCAG 2.2's 24×24 minimum on desktop and far below 44–48 px on touch.
- *Severity:* Medium (desktop), High (touch). *Platforms:* Both.
- *Solution:* keep the glyph size, grow the hit area (padding 5 → 24 px) on desktop; 40–48 px on
  compact density.
- *Effort:* Low.

**UI-016 — Agents rows don't mark the focused pane's agent**
- Already in `14` "Next priorities 3a". *Observed.* Low. Keep it on that list.

**UI-017 — Canvas and cards are the same colour**
- Already in `14` (b). *Observed.* Low. A `background` (Material surface-container-low) canvas
  behind `surface` cards; owner's call.

---

## D. Recommended design improvements

### D1. Two axes: layout by width, density by input
1. *Weakness:* `SetCompact` uses width alone, so width stands in for touch: a 1200 px touch tablet
   gets the desktop's 20 px targets, and no width ever gets touch-sized ones.
2. *Proposed:* `Layout` = Expanded (≥ 1000), Medium (760–1000: sidebar collapsible to a 56 px
   rail of computer/workspace tiles), Compact (< 760: drawer). `Density` = Pointer or Touch, from
   the head (`BuildSingleView` on Android/iOS → Touch) and updated from the last `PointerType`.
3. *Why:* Material 3 window size classes + touch target guidance; keeps desktop dense.
4. *Desktop:* unchanged at Expanded; Medium gains the rail instead of jumping straight to a drawer.
5. *Mobile:* Compact + Touch: 48 px rows and buttons, one pane at a time, key row, ⋮ on every row.
6. *Principle:* M3 window size classes; M3 minimum target 48 dp.
7. *Avalonia:* classes on the `MainView` root (`compact`, `medium`, `touch`) set in `SizeChanged`
   and on pointer events; styles `MainView.touch Button.icon { MinWidth: 48; MinHeight: 48 }` etc.
   Keep the selectors anchored on a class, not a bare control type, to stay cheap.

### D2. Banner with a labeled action (see UX-001)
Before: `[!] Lost the connection to vm… [⟳]`. After: `[!] Lost the connection to vm…  [⟳ Reconnect]`.
Same height, one more word; the button text already exists (`ActionText`).

### D3. Status vs. identity colours (see UI-010)
Before: workspace "api" red tile, "web" amber tile, agent *Working* amber, *Needs you* red.
After: tiles in eight identity hues (teal, indigo, rose, olive…), *Working* in info blue with its
clock, *Needs you* the only red thing on the screen besides real errors.

### D4. Compact pane mode (see UX-007)
One pane fills the content; a strip under the tab bar shows `◀ 2 of 4 · web-shop [!] ▶`; a swipe
or tap switches. The shared layout document is read, never written, from compact mode.

### D5. Row overflow menu (see UX-005)
Desktop: ⋮ appears on the hovered or selected row, at the right, replacing the state tag's space
only while hovered. Compact: always shown, 48 px target. Same items as today's context menu, End
and Remove still below a separator and still confirmed.

---

## E. Design system recommendations

**Tokens (app-level, defined once in `App.axaml`, everything else references them)**

| Group | Tokens |
|---|---|
| Status colour | `PeguStatusNeedsYou` → theme error; `PeguStatusWorking` → info; `PeguStatusDone` → success; `PeguStatusQuiet` → text-secondary; `PeguUnread` → primary |
| Identity colour | `PeguIdentity1..8` + `…ContrastText`, per light/dark, none equal to a status hue |
| Typography | theme classes only: `h6` (dialog/empty titles), `subtitle2` (group headers), `body2` (rows, fields), `caption` (meta, status bar), `overline` (section heads); one app role `row` 13/18 if the denser row stays |
| Spacing | `FiliSpacing1..6` (4–24); section gap 20; dialog padding 24 |
| Radius | 4 (chips, badges, inputs, palette rows), 8 (tabs, cards, panes, dialogs), pill |
| Elevation | 0 canvas, 1 sidebar, 4 notes/notices, 8 palette/dialogs (as now) |
| Scrim | one `PeguScrimBrush` (black 45 %) |
| Density | `PeguRowHeight` 28 pointer / 48 touch; `PeguIconButtonSize` 28 / 48; `PeguCloseTarget` 24 / 44 |

**Components (styles on classes, built on the tokens)**
- *Buttons:* filled primary = the one forward action in a dialog; text = secondary/cancel; filled
  error = destructive confirm only; icon = toolbar only, never the sole action in an error state.
- *Inputs:* the theme's floating-label field; never a placeholder on a usually-filled field (rule
  already in `CLAUDE.md`); errors as caption under the field (as now).
- *State tag:* icon + word, `StateTag` template (keep).
- *Badge/tile:* identity colours, radius 4, `caption` semibold.
- *Navigation:* sidebar (expanded) → rail (medium) → drawer (compact); tabs as pills; palette as
  the universal route.
- *Dialogs:* window on desktop (keep), overlay card on single-view; full-screen sheet on compact;
  title always shown once (fix `Prompt`, which shows none in a window).
- *States:* hover = theme state layer; focus = theme focus ring (keep); selected tab = state layer
  (keep); disabled = theme; stale = secondary foreground, not opacity; loading = the pane notes
  (keep).
- *Light/dark:* every app brush defined in both `ThemeDictionaries`; terminals stay dark (owner).

---

## F. Prioritized roadmap

| Pri | Item | Impact | Effort | Depends on |
|---|---|---|---|---|
| P0 | UX-002 dialog widths (`MaxWidth`, compact full-screen) | Phone can start a terminal | Low | — |
| P0 | UX-003 terminal key row + soft keyboard on touch heads | Phone can answer an agent | Med–High | a phone to test on; control's IME support |
| P0 | UX-004 no drag on touch press (scroll works) | Phone sidebar usable | Low | — |
| P0 | Run the Android head on a real device once, end to end, before more mobile work | Turns hypotheses into facts | Low | a device |
| P1 | D1 density axis (touch targets, `touch` class) | All touch use | Med | token table (E) |
| P1 | UX-001 labeled banner action | Recovery discoverable | Low | — |
| P1 | UX-005 row ⋮ menu + compact two-line rows | Touch route to actions; desktop discoverability | Med | D1 |
| P1 | UX-007 compact single-pane mode | Phone shows a readable terminal | Med | D1 |
| P1 | UI-010 status/identity palettes | Colour means one thing | Low | owner's hues |
| P1 | A11Y-013 dim without opacity | Contrast | Low | — |
| P2 | UI-011/UI-012 tokens for type, radius, spacing, scrim | Consistency, density possible | Low | E |
| P2 | A11Y-014 drawer/overlay focus | Keyboard in browser/tablet | Low | — |
| P2 | A11Y-015 24 px desktop targets | WCAG 2.2 | Low | — |
| P2 | UX-006 distinct creation glyphs | Fewer mis-clicks | Low | — |
| P2 | UX-008 notice history | Errors not lost | Low–Med | — |
| P2 | UI-016 focused agent highlight, UI-017 tinted canvas | Polish | Low | owner (canvas) |
| P3 | UX-009 Settings sections, Connections as its own page | Scales as settings grow | Med | — |
| P3 | Medium layout (sidebar rail) | Better 760–1000 px windows | Med | D1 |

---

## Three-persona review

**UX architect**
- Findings: (1) the phone cannot finish the core task (no key row, clipped dialog); (2) the error
  state's only action is a glyph; (3) row actions are invisible without right-click.
- Strongest recommendation: compact mode as its own interaction model (one pane, key row, ⋮ rows),
  not the desktop squeezed.
- Disagrees with: `14` pass 56 (banner action to icon) and pass 19's general push to icons in
  places where the action is rare and consequential.
- Risk: the shared layout document; a phone that writes layout edits will rearrange the desktop.

**UI / design-system designer**
- Findings: (1) semantic colours carry three meanings each; (2) literal type sizes and five radii;
  (3) opacity dimming costs contrast.
- Strongest recommendation: an app token table (E) before any further visual pass, so later passes
  change tokens, not views.
- Disagrees with: identity colours drawn from the status palette (`ShellConverters.AccentKeys`).
- Risk: the dark terminal block in light theme will keep the light theme looking unfinished;
  accepted by the owner, so the canvas tint (UI-017) matters more there.

**Avalonia architect**
- Findings: (1) width is used as a proxy for touch; (2) the tree's tunnel press handler conflicts
  with touch scroll and hold gestures; (3) dialogs sized by fixed `Width`.
- Strongest recommendation: root classes (`compact`, `touch`) and class-anchored styles: cheap,
  testable headlessly, no template forks.
- Disagrees with the UX architect on a medium-width rail now: it adds a third sidebar shape to keep
  in sync for little gain until desktop users ask for it (left at P3).
- Risk: soft-keyboard and IME behaviour of the third-party terminal control is unknown on Android
  and iOS; it may need a patch in the same clone as the input-source patch.

**Unresolved trade-off:** hit-target size on desktop. The UX side wants 24 px everywhere; the UI side
wants the 20 px tab × kept for density. Proposed: grow the hit area, not the glyph (both satisfied).

---

## Final decision

1. **Five biggest weaknesses:** unoperable phone layout (fixed widths, no key row, splits);
   touch gestures conflicting (drag vs scroll) with no route to actions or details; icon-only
   recovery action; overloaded semantic colours; tokens bypassed in views.
2. **Preserve:** the `StateTag` (icon + word, colour never alone); *Agents* by urgency with ages;
   unread on focus; confirmations with the safe default; pane cards with a focus accent; no header
   on a lone pane; the 4-icon toolbar and the Layout menu; the palette with its three entry points;
   the drawn title bar on Windows; the status bar that never resizes terminals; overlays that never
   take layout space (ADR-0008); dark terminals.
3. **Redesign first:** the connection banner; dialog sizing (`OverlayDialogHost` + New terminal);
   the sidebar row (⋮, touch height, second line on compact); the pane grid's compact mode.
4. **Desktop vs mobile:** desktop keeps splits, drag & drop, chords, hover affordances, one-line
   rows, dialogs as windows. Mobile: one pane at a time, a key row, 48 px targets, two-line rows,
   ⋮ always visible, full-screen dialogs, no drag from the sidebar, no shortcut settings.
5. **How close to MudBlazor:** for tokens (palette, type scale, spacing, elevation, field style),
   follow it through the theme. For layout and interaction, follow Material 3's adaptive guidance
   and the terminal domain instead: MudBlazor is a web component set and has nothing for split
   panes, terminals or touch key rows.
6. **Standardize first:** status and identity colours, density (row height, icon-button size,
   close target), radius, scrim; then the row template, the dialog frame, the banner.
7. **Most benefit for least effort:** banner label (UX-001), `MaxWidth` on dialogs (UX-002), no drag
   on touch presses (UX-004), opacity → foreground for stale rows (A11Y-013), distinct `+` glyphs
   (UX-006): each well under an hour.
8. **Risks:** the terminal control's soft-keyboard support; the shared layout document written
   from a small screen; no phone in the test loop (every mobile claim here is code-derived); the
   drawn title bar at other display scales (still open in `14`); identity hues being an owner
   decision that could stall P1.
