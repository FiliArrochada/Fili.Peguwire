# 14 — UI refinement log

> **Status:** living log (2026-12-04). Passes 1–34 are built; each row says how it was checked. What
> is still unchecked by hand is under *Unresolved* at the end, and the open items are in
> [plan.md](../plan.md) (hand checks, motion on Android and iOS).

A running record of the progressive visual pass: one area at a time, each change built, run against
a scratch core and checked on a screenshot before the next. Reference: the official Herdr app's
default layout as its public gallery shows it (sidebar with spaces and agents by status, small pill
tabs, framed panes with a header, a status bar with counts and the palette chord). Peguwire is
compared with it on hierarchy, density, alignment, colour and discoverability, never copied.

## Pass 1 (2026-11-09)

Baseline: Windows 11, dark theme, scratch core with four terminals (one plain shell, three programs
reporting *working*, *blocked* and *done* through OSC 7501).

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 1 | Sidebar rows | Every state was the same grey pill; *needs you* did not stand out. Detail named the process (`pwsh.exe`), not the program | State is a coloured dot plus the word in that colour (error, warning, success, else secondary text); detail prefers the reported `app` and `msg`; title `body2`, tighter rows | screenshot; unit test for the detail line |
| 2 | Tab bar | 72 px tall, all-caps buttons, layout glyphs spread wide, a stray vertical scrollbar in the tab list | 44 px bar; sentence case app-wide (`FiliButtonTextTransform` = `none`); one quiet `tool` button style; separators between split, preset and settings groups; tab pills 30 px; vertical scroll off | screenshots, zoomed crop |
| 3 | State everywhere | Pane headers and tab badges still used grey pills | One `StateTag` template (sidebar, pane header); tab badge coloured by `BadgeState`; pane and tab × the same size and colour | screenshot with a split (also confirmed the layout restores after restart) |
| 4 | Status bar | Counts only in the window title; the palette had no visible entry point | 26 px status bar under the panes: connection line (moved from the sidebar footer), "4 terminals · 1 working", "1 needs you" in the error colour, the palette chord on the right. Always present, so it never resizes terminals by appearing | screenshot; unit test for the counts |
| 5 | Sidebar groups | Terminal rows indented ~73 px into a 280 px sidebar; groups had no visual identity | Tree indent 0 in this tree only (rows line up under the group name); workspace groups get a lettered tile in a palette colour stable per workspace id, its letter in that colour's contrast text | zoomed before/after crop |
| 6 | Empty state | One grey sentence | Heading, one-line hint, a primary *New terminal*, the palette chord | screenshot |
| 7 | New terminal dialog | Labels far from their fields; radio labels ~8 px above their inputs' text | Label and field grouped (`section`, 4 px), sections 18 px apart; radios aligned to the field's text line (±2 px) | zoomed before/after crop |
| 8 | Settings | Same loose spacing; "dark" in lower case; *Start with* off its box's text line | Same sections; stored theme words shown capitalised (value unchanged); label aligned | screenshot, zoomed crop |

Tests: 135 pass (two added). Build clean, no warnings.

## Pass 2 (2026-11-09): window chrome, Windows

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 9 | Title bar | A stock title bar in a different grey above the app: a band of nothing, the app's top edge doubled | The client area extends into the decorations (`PlatformDefaults.ExtendIntoTitleBar`, Windows only, 44 px hint): the tab bar and the sidebar's top band are the title bar (`WindowDecorationProperties.ElementRole` `TitleBar`; buttons and the tab list `User`); the sidebar band carries the wordmark (*pegu* light, *wire* bold); space kept right of *Settings* for the caption buttons; the drawn title text hidden (the taskbar still carries the title and its "needs you" count) and the full-screen caption button dropped (three buttons, as on any Windows window) | screenshots and a crop of the caption row; 17 points hit-tested through `WM_NCHITTEST` (no mouse moved): wordmark and empty bar drag, tabs, tab ×, every toolbar button and the sidebar + stay clickable, minimise/maximise/close and the top and left resize edges are the OS's; closing still detaches first |

## Pass 3 (2026-11-09): agents section

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 10 | Sidebar | Who needs you was only findable by scanning every workspace's rows; the official app's strongest idea is one list of agents by state | *Agents* section at the sidebar's foot (`AgentsViewModel`): every live terminal whose program reported a status, grouped *Needs you*, *Working*, *Done*, *Idle* with counts in the state's colour, most urgent first; empty groups and the whole section hide; a row opens its terminal as a tree row does (`OpenAgentCommand`); a plain shell is no agent (ADR-0007). Scrolls past 280 px | unit test (grouping, order, counts, plain shell excluded, ended excluded); screenshot; a row invoked through UI Automation opened its terminal |

Found on the way: the first build crashed at start with a stack overflow, because a `Run`'s `Text`
binds two-way and its `StringFormat` was written back into `Detail`. Both runs are `OneWay` now.

## Pass 4 (2026-11-09): command palette

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 11 | Way in | The palette opened only by chord; nothing a pointer could reach | The status bar's "Ctrl+Shift+P commands" is a button that opens it (named *Command palette*) | opened through UI Automation |
| 12 | Rows | Shortcuts glued to titles ("Next tabCtrl+Tab"); 48 px rows | Items stretch, shortcut flush right with a 16 px gap; 34 px rows (eight fit, was seven) | screenshot |
| 13 | Order | Typing a terminal's name put *Pin web-shop* above *Go to web-shop*, so Enter pinned | *Go to* entries come before the actions on one terminal or workspace; general actions still lead an empty query | text set through UI Automation (`ValuePattern`), before/after crop; existing palette tests pass |

## Pass 5 (2026-11-09): selection follows focus, palette tags

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 14 | Sidebar tree | Opening a terminal from the agents section, the palette or a click in a pane left the tree highlighting the last row clicked there | `SyncTreeSelection`: the tree selects the focused pane's terminal (none for an empty pane) after each refresh and focus move, under the refresh guard so following focus never opens anything | tree selection read back through UI Automation across restore, an agents row, a new empty split and a second agents row; screenshot |
| 15 | Palette | Terminal entries carried their state as words in the title, unlike everywhere else | *Go to* entries carry their terminal (`PaletteCommand.Terminal`) and draw the shared `StateTag` on the right; the query still matches the state in words (`SearchText`: "needs" finds who needs you) | unit test; screenshot |

## Pass 6 (2026-11-09): light theme, idle tools

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 16 | Trying a theme | No way to run with other settings without changing the person's own `settings.json` (on Windows the app-data folder is a known folder, not an environment variable) | `--settings FILE`: this run reads and writes that file instead (like `--session`, not passed to windows opened from the palette) | light run from a scratch file; the person's file's timestamp unchanged |
| 17 | Light theme, caption buttons | Minimise, maximise and close were white on white: the theme gives drawn caption buttons the app-bar text colour, right for a coloured Material app bar, wrong on the tab bar | `CaptionButtonForeground` / `CaptionButtonBackground` overridden in the app to the window's text and hover colours (close keeps its red hover from the template) | caption row in light and dark, crop |
| 18 | Light theme, the rest | — | Sidebar, tags, tile, status bar, agents section and palette colours all follow the theme and stay legible; no change needed | screenshot with three panes |
| 19 | Toolbar | Split and layout tools showed with no tab, doing nothing | Shown only while a tab is (`HasTab`); both commands were no-ops without one | crop with the last tab closed; none left in the automation tree |

## Pass 7 (2026-11-09): connection states and endings

Run against the scratch core only: stopped with a pane shown, started again from the banner, then
stopped with `--hc` naming a missing file.

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 20 | Core stopped | Banner, status bar ("Herdr Core stopped") and dimmed rows were clear; nothing to change. *Start Herdr Core* started it and the window reconnected by itself, banner gone | — | screenshots before, during, after |
| 21 | How a terminal ended | Pane said "t2: server_stop 1" (wire words); rows said "exited 1" for programs the core's stop ended | `TerminalDisplayRules.EndedText`: a known reason before the exit code ("core stopped", "killed", "lost"), then "exited N", then the core's word without underscores; rows and pane notes both use it ("t2 ended: core stopped") | unit tests (five cases); screenshot |
| 22 | Opening an ended terminal | "t2 ended: t2 has finished (read what it left: hc read t2)": the core's error, repeated and pointing at the CLI | The core's `finished` error ends the pane quietly: "t2 had already ended" (its row says how) | before/after crop |
| 23 | Unread colour | The tab's unread count was green (done) while the sidebar's unread dot was purple: one signal, two colours | Unread dots take done's colour too (sidebar row, agents row) | screenshot |
| 24 | Not connected | The empty state offered "Pick a terminal… New terminal" above a banner saying there was no core | With no connection the empty state says "Waiting for Herdr Core" and points at the banner, with no button | before/after crop with `--hc` missing |

## Pass 8 (2026-11-09): an ended terminal's last screen

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 25 | Opening an ended terminal | A blank black pane: attach fails with `finished`, and nothing was drawn | The session reads what the core kept (`terminal.read`, plain text), starts the view and feeds it: the pane shows the last screen, and its note says so ("…its last screen, as the core kept it (no colours)"). Read-only: with no stream, typed input is dropped. `LastScreenBytes` ends lines in CR LF and drops every control character but tab, so the text is only ever drawn, never obeyed (an ESC in it would start a sequence: an OSC 52 clipboard write, say). Nothing of the text is logged, only its size | unit test (an embedded OSC 52 comes out as plain text); live with a scratch terminal that exited 2: the first try showed nothing (the control draws only once started), fixed and shown |

## Pass 9 (2026-11-09): where pane notes sit

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 26 | Ended notes | At the top, a note covered a last screen's first lines | An ended pane's note sits at the pane's foot (`OverlayAtFoot`); attaching and waiting notes stay at the top, seen first | screenshot |
| 27 | Note and banner | At the foot, "t7 ended: core stopped" landed on the connection banner's text (reproduced by stopping the scratch core under a shown pane) | A foot note hides while the banner shows (`PaneNoteVisible`): the banner says what happened and the row says how the terminal ended; it returns when the banner goes | crops with the core stopped (banner alone) and started again (note back) |

Testing note: launching the app against a stopped core starts it (`hc connect`, first connection),
as ADR-0009's amendment allows; only a loss afterwards waits for *Start Herdr Core*. To see the
stopped state, stop the core while the app runs.

## Pass 10 (2026-11-09): a dropped remote line

Windows app against the Linux VM's scratch core through a profile (`ssh … hc connect --session
pw-ui`, from a scratch `--settings` file with its own known-hosts file); the line dropped by ending
only the app's own `ssh` child; the VM's core and its program untouched.

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 28 | Banner | "Lost the connection to vm (ssh.exe (a command) closed the connection.). Terminals there keep running." — nested brackets, doubled stop, and a promise the app cannot see to be true | "Lost the connection to vm: ssh.exe (a command) closed the connection. Its terminals keep running unless its core stopped too: from here the two look the same. Peguwire does not reconnect on its own; Reconnect starts Herdr Core there if it was stopped." | unit test updated; screenshot |
| 29 | Stale lists | While disconnected the sidebar, agents section and status kept saying *working* as if live | Terminal tree and agents section dim (`StaleOpacity`) while not connected: what they show is the last thing known | screenshots dropped and reconnected |
| 30 | Reconnect | — | *Reconnect* (through UI Automation) reattached the pane to the still-running remote program; the dimming lifted and the status bar reads "peguwire-linux · hc 0.1.19 · via vm"; nothing reconnected before it was pressed | screenshot; log |

## Pass 11 (2026-11-09): a settings file that does not read

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 31 | Settings | A file that is not valid JSON read as empty without a word, and the window's next save (it saves its view often) wrote the defaults over it: one typo lost every setting | `SettingsStore` keeps the file once as `settings.unreadable-<time>.json` beside it before anything is written, and sets `Problem`; the window shows it when it opens, for 30 s (`ShowStartupProblems`). A passing I/O error (another window writing) is not treated so. Notices are at most 640 px wide | unit tests (the copy holds the person's text; a save after still works; a good file has no problem); live with a broken scratch file |

## Pass 12 (2026-11-09): Linux desktop

A self-contained `linux-x64` publish (patched control) on the Debian VM's Xfce desktop (X11),
against the VM's scratch core, with a scratch `--settings`; screenshots through VirtualBox, clicks
with `xdotool` on the VM's own display.

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 32 | Everything since Pass 1 | Rows, tags, tile, agents section, status bar, wordmark, toolbar, palette hint and pane notes look as on Windows; the system title bar stays (as designed); a real click opens a row | — | screenshots |
| 33 | A removed terminal | The restored layout named a terminal removed since: "t1 ended: no terminal "t1" (see `hc ls --all`)" | The core's `not_found` ends the pane as gone: "t1 is gone: it was removed from the core, so closing this pane loses nothing." | screenshot |
| 34 | SIGTERM | A logout or `kill` reached the host ("Application is shutting down…") but not Avalonia: the window stayed up, half stopped | `ApplicationStopping` closes the main window the normal way: panes detach, then the app exits (Ctrl+C in a console too) | on the VM: `kill` with a pane shown logs "Detached t3", then "Hosting stopped"; the program stays live in the core |
| 35 | Window class | Xfce's taskbar named grouped windows "Fili.Peguwire" (the assembly) | `X11PlatformOptions.WmClass = "Peguwire"` | `xprop`: `WM_CLASS "Fili.Peguwire", "Peguwire"`; taskbar reads "Peguwire" |

## Pass 13 (2026-11-09): Linux title bar tried; whole-window review

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 36 | Drawn title bar on Linux | — | Tried: on X11 under Xfce, Avalonia 12 does not extend into the decorations (the window manager's frame stays, `_NET_FRAME_EXTENTS` top 24, `IsExtendedIntoWindowDecorations` false) and the app correctly keeps no room for caption buttons. Reverted to Windows only, with the reason in `PlatformDefaults`; drawing our own decorations there would take over resize, snapping and focus from the window manager | `xprop` on the VM; screenshot |
| 37 | One program, two spellings | The shell's row said "pwsh.exe" (its process) beside build-job's "pwsh" (its command line) | `.exe` dropped from the process name | unit test; crop |
| 38 | A last screen's cursor | The cursor blinked after "Build FAILED.", inviting typing into a pane that sends nothing | After drawing a last screen the session hides the cursor (DECTCEM, written by the app, never taken from the text) | crop |

Whole-window review (three panes: working, needs you, an ended build; agents section; status bar):
the same state tag in rows, pane headers, tab badge and palette; one unread colour; sentence case
throughout; dividers, focus border and notes consistent; nothing found that needs another pass
without the owner's decisions below.

## Pass 14 (2026-11-09): drawn title bar, by hand on Windows

The owner checked the Windows title bar with a real mouse and keyboard (dark theme, then light).
All of these passed: dragging by the empty tab bar and by the wordmark, with tabs and buttons in
the bar still clicking; double-click to maximise and restore; a maximised window with nothing
clipped; snap layouts when hovering maximise; Win+arrows and dragging to the top edge to snap;
minimise, maximise and close (close only detaches); and the caption buttons in the light theme. No
change was needed. The check did not include a second display scale.

## Comparison with the real Herdr app (2026-11-09)

Passes 1–14 were compared against a still image from Herdr's public gallery: a themed variant,
with no interaction. Here, the owner's installed Herdr desktop app was run on the scratch core
instead: a scratch `HERDR_APP_HOME` and `HC_SESSION=pw-ui`. It held one space with three panes,
each running a demo agent (working, blocked, done). Its own `herdr-app shot` was used in dark and
light. Peguwire was captured at the same window size, 1280×820, with the same terminals. Measured
differences, largest first:

| Area | Herdr | Peguwire | Gap |
|---|---|---|---|
| Terminal colours | Follow the app's appearance (`paper` light, `graphite` dark); a layout can set its own | Their own scheme, dark in both themes (owner's decision, kept) | Intended; the light window still has a black block |
| Panes | Each pane is a card: rounded, 1 px border, ~8 px gutters on the canvas. The header shows the app icon, its name, the folder (`~`) and the status at the right (spinner, red *Needs you* pill). The focused pane has an accent border | A single pane runs edge to edge with no header; splits have headers but no cards or gutters | **Large** |
| Sidebar | *Spaces* lists spaces only, one compact row each (lettered tile). *Agents* takes the lower half: icon, `space · t16`, age (`<1m`, `1m`), status icon | Every terminal has a two-line row under its workspace, and agents appear again in *Agents*, so web-shop is listed twice; no age | **Large**: longer, repeated, no age |
| Tab bar | A tab pill with app icon, unread dot and ×. On the right only `+`, *Files*, *Changes* and thin caption glyphs; splits and layouts are in keys and the palette | *New terminal*, two split buttons, four layout glyphs and *Settings*: nine controls | Medium: busier |
| Sidebar header and footer | Logo with *Herdr*, then search and collapse-sidebar icons; *Settings* and *Add machine* at the foot | Wordmark only; *Settings* is in the tab bar | Small |
| Status bar | `This computer · 3 agents · 1 needs you` … `Ctrl+Shift+P commands` | `desktop-… · hc 0.1.19 · 6 terminals · 1 working · 2 need you` … the same chord | Parity |
| State words | Icons in the agents list (spinner, `!`, hollow circle); a pill only for *Needs you* | Dot plus word everywhere | Peguwire says more in words; Herdr is quieter |
| Chrome colours | Warm off-white sidebar and canvas, white cards (light); graphite (dark) | Theme white with a lavender selection (light) | Small, theme-level |

The state's age needs no new core field: `terminal.get` and `terminal.list` give `status_ms`
("when that word last changed"). The live `status` event leaves it out (seen with `hc events`:
data is `records`, `reported` and `status` only), so the mirror's copy goes stale after a live
change. When a status event changes the word, the time it arrives is the time to show.

Screenshots: Herdr in the scratch `pwh/shots` (`02-dark.png`, `03-light.png`), Peguwire
`60-pegu-dark.png` (light theme, despite the name).

## Pass 15 (2026-11-09): panes as cards

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 39 | Panes | Panes were flush with each other and the window. A split showed only a 1 px frame, and a lone pane had no edge at all (the largest gap to Herdr above) | Every pane is a card: 4 px margin each side (8 px gutters, where the 8 px divider grips already sat), radius 8, a 1 px divider border, and the terminal clipped to the rounded corners. The accent border marks only the focused pane of a split (`ShowsFocus`) | single pane and three-pane split, light; corner zoom |
| 40 | Pane header | 24 px header with no separation from the terminal | 30 px, with a divider line under it, as in Herdr | split screenshot |

Kept: P9, no header on a lone pane, confirmed by the owner (2026-11-09). Herdr shows one on every
pane, but on a lone pane it would repeat the tab's name and cost 31 px, and the state is already in
the sidebar.

## Pass 16 (2026-11-09): a sidebar to see whole; how long a state has lasted

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 41 | Terminal rows | Two lines per terminal (name, then address, program and message), so nine terminals overflowed the tree. Program and message also showed again in *Agents* | One line: name, then the address in secondary text; state tag and unread on the right. The full detail is the row's tooltip, and the accessible name is unchanged | screenshot: nine rows fit, no scrollbar |
| 42 | Agents: age | No sign of how long an agent had waited or worked (Herdr shows `<1m`, `1m`) | The age at the right of each agent row (`<1m`, `5m`, `2h`, `3d`), from the core's `status_ms`. The live `status` event carries no time, so a word seen changing is dated when it arrives. On first sight with no time it shows nothing, never a guess. A 20 s window timer moves the ages on | ages equal `hc get` `status_ms` (9.28 h → 9h, 2.17 h → 2h); a live change to *blocked* shows `<1m`; 9 unit tests |

Kept: an agent shows both in the tree (by place) and in *Agents* (by state). These are two views,
as in Herdr (spaces and agents). With one-line rows, the repetition now costs one short line.

## Pass 17 (2026-11-09): a calmer tab bar

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 43 | Tab bar | Nine standing controls: new tab, *New terminal*, two split glyphs, four layout glyphs, *Settings*, plus three separators. Herdr shows three | Splits and presets live in one *Layout* menu (Split pane right/down, then One pane, Two side by side, Two stacked, Two by two). They are also in the palette and on chords, as before. The bar is now +, *New terminal*, *Layout*, *Settings* | screenshot; UI Automation opens the menu and lists all six items; *Split pane down* from the menu made 3 panes into 4; `WM_NCHITTEST` 12 of 12 (empty bar and wordmark drag, every button is client, caption buttons as before) |

The menu's own look was not captured: PrintWindow takes the main window, and a flyout is its own
popup. It is the theme's standard menu.

## Pass 18 (2026-11-09): the agents section's share

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 44 | Agents section | A fixed 280 px cap: it scrolled past six rows even with room to spare | Its cap is half the sidebar, less its header, set as the sidebar resizes (at least 120 px), as in Herdr's split | sidebar at window heights 820 and 600: at 820 tree and agents both fit without scrolling; at 600 each takes about half and scrolls |

## Pass 19 (2026-11-09): icons rather than words (owner's request)

Icons are Material Design glyphs (the `Material.Icons` package, path data only, MIT) drawn as the
theme's `PathIcon` through `{icons:PeguIcon Kind}` (`Icons/PeguIcon.cs`), so the theme's icon
classes and `Button.icon` sizing apply. Every icon-only button keeps its words as `ToolTip.Tip`
and `AutomationProperties.Name` (`IconTests` reads every view and fails on one without both), and
a state icon sits beside the state's word.

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 45 | Tab bar | Words in the bar (*New terminal*, *Layout*, *Settings*) and a typed `+`, where Herdr shows glyphs | Four small icon buttons: `Plus` new tab, `ConsoleLine` new terminal, `ViewQuiltOutline` layout, `CogOutline` settings. *Settings* gained the tooltip and accessible name it lacked | screenshot, 4× zoom of the icons; `WM_NCHITTEST` 14 of 14 (wordmark, workspace name, empty bar and the gap before the caption buttons drag; tab, tab ×, all four icons and a pane × are client; caption buttons as before); UI Automation lists every button by name |
| 46 | Tab and pane × | A typed `×` | Material `Close` at 14 px in a small icon button | screenshot, split of four panes |
| 47 | Sidebar | A typed `+` by *Workspaces*; no way into the palette from the sidebar | `Plus` icon button; a `Magnify` button in the wordmark band opens the palette (as Herdr's search), marked `User` so the band still drags | `WM_NCHITTEST` 6 of 6 (band and wordmark drag, search and + client); UI Automation invoke opened the palette |
| 48 | States | A coloured dot: colour alone told *needs you* from *working* until the word was read | `StateTag` draws an icon in the state's colour beside the word: `AlertCircle` needs you, `ProgressClock` working, `CheckCircle` done, `CircleOutline` idle, `MinusCircleOutline` ended. *Agents* rows show the same icon (their word is the group header). The tree's pinned word became a `PinOutline` with the word as tooltip (it stays in the row's accessible name) | light and dark screenshots; 2× zoom of the tags. `StopCircleOutline` for ended was tried first and read as a radio button at 12 px |
| 49 | Status bar | A typed `●` before the connection line | `MonitorSmall` (connected) or `MonitorOff`, then the line; `KeyboardOutline` before the palette chord | screenshot, light and dark |
| 50 | Menus | Text-only menus | *Layout*: one glyph per action (`ArrowSplitVertical`/`Horizontal`, `SquareOutline`, `ViewParallelOutline`, `ViewSequentialOutline`, `ViewGridOutline`). Terminal and workspace context menus: a glyph per item (pencil, pin, shield for *keep*, folder move, copy, stop, delete, palette); the current terminal colours carry a `Check` in the icon column instead of a typed `✓` | popup windows captured on their own (PrintWindow of the process's other top-level windows), Portuguese, light. `ViewSplitVertical`/`Horizontal` were tried first for the presets and read as list glyphs |
| 51 | Connection banner | Text only | `AlertOutline` in the alert's own icon slot (size, gap and colour are the theme's) | browser head (headless Edge), where the banner always shows: icon at the alert's start, warning colour; the status bar's crossed-out monitor beside *Sem ligação* |
| 52 | Notice and palette | The notice and the palette both sat at the top centre, on their own: an open palette's search box was hidden under a notice | One column at the top: the palette, then the notice under it; with the palette closed the notice sits where it did | browser head, a broken stored value (which shows a notice) with the palette open, then closed |
| 53 | App icon | None: the platform's default everywhere | Placeholder: two pegs and the wire between them, white on the primary (`#594AE2`, a light-to-deep gradient), rounded square; `build/icon/peguwire.svg`, every size from `build/icon.ps1` | exe in Explorer and the window's own icon (`WM_GETICON`) on Windows; BlueStacks (Android 7.1) home screen; favicon served and linked (headless Edge has no tab strip). Read at 16 px. Not seen: Android 8+'s adaptive icon (checked against a circle and a squircle mask in a contact sheet), iOS (needs a Mac), Linux |
| 54 | Narrow views (a phone) | The 280 px sidebar stood beside the panes at every width: on a phone it took most of the screen and squeezed the connection banner to one word | Below 760 px the sidebar is a drawer: a menu button at the start of the tab bar opens it over a scrim; a tap on the scrim, opening a terminal or an agent, any button in it (search, new workspace) or Android's Back closes it. The palette shrinks to the view (16 px margins, at most 560 px) | browser head at 492 px: drawer open and closed, search from the drawer, palette filtered and fitting; at 1200 px nothing changed (sidebar docked, no menu button) |
| 55 | Palette, by mouse | An entry ran on Enter or a double click only | One click or tap on an entry runs it; a tap on the list's scroll bar or padding does not | browser head: one click on *Definicoes...* opened Settings |
| 56 | Connection banner's action | A text button (*Try again*, *Reconnect*, *Start the core*, *Pair...*) | An icon button, the words as its tooltip and accessible name: refresh, link, play, QR code | built and installed on BlueStacks; not yet seen there with a failing connection |
| 57 | Several computers (docs/design/16) | One computer's workspaces | Sidebar *Computers*: one node per computer (icon with a connected dot, name, badge, what its connection says, Reconnect while it waits, + a workspace), its workspaces under it, greyed while away; agents from every computer in one list, each row with the computer's badge (initials on its colour), also on pane titles and palette rows | desktop on scratch settings: PC, SB and AW nodes, AW greyed with Reconnect; agents and panes marked PC; scratch-b's terminal opened into its own workspace |
| 58 | Mixed panes (docs/design/16, phase D) | A tab showed one computer's terminals | A pane may show any computer's terminal: its title has that computer's badge, its accessible name adds the computer's name; while that computer is away a card over the pane says "X is not connected" with its Reconnect icon (tooltip: why); a terminal on a computer this window lacks keeps its pane with a line saying so | desktop on scratch settings: scratch-b's `probe-b2` (SB) live in this computer's tab beside three PC panes; 6 tests |
| 59 | Settings and the one list (docs/design/16, phase E) | Settings had *Start with*, which no longer chose anything; badges were always the initials; the sidebar had one look | *Connections* opens with a row for this computer, then each connection with its badge (up to three letters) and colour (a swatch and "Colour n", automatic first) on a second line, as the command needs the width at 600 px (the first try put them on one line and the command ran under the badge); *Sidebar*: by computer or one list. One list: workspaces of every connected computer with their badges, an away computer keeps its node; the header says Workspaces | desktop on scratch settings: one list with PC and B2 (colour 4) badges, Settings scrolled to Connections before and after the second line |
| 60 | New terminal, several computers | It started on the focused terminal's computer without saying which | *Computer* first, only with more than one connected; choosing a remote one empties the folder, hides *Browse* and shows the remote-folder note, and its templates load | desktop on scratch settings: dialog before and after choosing scratch-b; the shell it started shown with its B2 badge |
| 61 | A pane whose computer is away | Two notes in one pane: the terminal's *Waiting for the connection…* at its top and the away card with *Reconnect* below it, touching in a short pane | The away card alone; the waiting note stays for this computer's own panes | desktop on scratch settings: scratch-b's `hc connect` ended by hand (its core kept running), both B2 panes showed the card alone; the pane's *Reconnect* brought both back (reattached in under 2 ms) |
| 63 | Sidebar tree with several computers | Every level at one depth: a computer, its workspaces and their terminals all started at the same edge (the tree's indent was 0, chosen when it held only workspaces) | A 14 px step per level (the theme's is 17; the sidebar is narrow), so it reads computer › workspace › terminal; with one computer, terminals step in under their workspace | desktop on scratch settings, by-computer sidebar, *Sem área* expanded: three levels, states still fit |
| 62 | New terminal's folder | The folder's hint floated above the filled path, a second label under *Folder* | No placeholder (the field is usually filled; a remote computer's empty folder has its note) | desktop in Spanish on scratch settings, before and after |

Not changed: dialogs' buttons (optional in the brief; their words are the action, and a confirm's
verb must stay readable), the empty state's *New terminal* button, the machines' *Reconnect*.

## Comparison with Herdr again, after Passes 15–18 (2026-11-09)

Same method as before: Herdr in light on the scratch core, and Peguwire in light at 1280×820, one
stacked over the other (`68-compare.png`). Status per area:

| Area | Now |
|---|---|
| Panes | Comparable: cards, gutters, 30 px header with the state on the right, accent on the focused pane |
| Sidebar | Comparable in kind: agents by state with ages, one-line rows. Peguwire's sidebar still holds more (every terminal under its workspace), by design |
| Tab bar | Comparable: four controls against Herdr's three |
| Status bar | Parity |
| Remaining visible gaps | (a) Herdr highlights, in *Agents*, the agent of the focused pane; Peguwire marks it in the tree only. (b) Herdr's canvas is tinted, so its white cards stand off it; Peguwire's canvas and cards are both white, so only the 1 px border separates them. (c) Herdr shows each agent's app icon (Claude, Codex) where Peguwire shows a state dot. (d) The terminal is a dark block in light (owner's decision) |
| Not compared | Hover, animation, keyboard flows, how it feels in use: still screenshots only |

No claim of parity overall: the areas above are comparable on a still screenshot, and (a)–(c)
remain.

## Pass 20 (2026-11-13): the audit's first round (docs/design/18)

Owner's decisions (2026-11-13): phone use comes first; identity colours apart from status colours,
hues picked here; quick wins plus design tokens. Checked on the desktop (scratch core `pw-ux`,
scratch `--settings`, dark and light, 1280 and 700 px wide, driven through UI Automation) and on
BlueStacks (portrait, not paired; taps still do not reach the app there).

| # | Area | Problem seen | Change | Verified |
|---|---|---|---|---|
| 64 | Tokens | Literal type sizes (10–16), five radii, two scrims, two dialog paddings | `Themes/Tokens.axaml` (surface radius, scrim, row/badge/wordmark sizes, dialog padding, section gap, hit targets) and `Themes/PeguStyles.axaml` (`TextBlock.row`, `.badge`, `.stale`, `.ended`); views use them or the theme's (`FiliCornerRadius`, `FiliCaptionFontSize`, type classes) | build, no AVLN; screenshots |
| 65 | Identity colours | Workspace tiles and badges cycled the status colours, so a workspace could be alarm-red | `IdentityPalette`: six hues (teal, pink, brown, blue grey, olive, mauve), deep with white text in light, light with near-black text in dark, recoloured on a theme switch; same count as `MachineBadge.Accents`, so stored colours keep their slot | test: ≥ 4.5:1 for every fill in both sets; teal tile in dark and light screenshots |
| 66 | State colours | *Working* in the warning colour (the banner's); unread in done's green | *Working* in the info colour; unread dots in the primary colour | test suite; not seen with a reporting program (the OSC 7501 syntax tried did not register on the scratch core) |
| 67 | Stale and ended rows | Opacity 0.55 / 0.6 took text under 4.5:1 | Classes `stale` / `ended`: text to the secondary colour, glyphs at 0.6; a state word keeps its colour | core stopped under two panes (dark); ended rows in light |
| 68 | Banner and away card | The one recovery action was a bare glyph | Text button: glyph and the action's words (*Iniciar o Herdr Core*) | core stopped from `hc server stop`; started again from the button through UI Automation |
| 69 | One pane at a time | Below 760 px every split pane squeezed into the width | `MainViewModel.OnePane` (set by the view when compact): the focused pane alone, full size; a ‹ *n of m* › strip; no pane header, Layout button, dividers or split palette entries; the document is never edited | tests (shown pane, wrap-round, document unchanged, palette); 700 px: switcher both ways, back to 1280 with the split intact |
| 70 | Touch density | Desktop sizes on touch | Class `touch` on the view (a phone head, then whatever pressed last): 44 px icon buttons, 48 px rows, 40 px tabs, the chord hint hidden; counts hidden when compact | BlueStacks portrait: toolbar targets, banner, no chord hint |
| 71 | Key row | A touch keyboard has no Esc, Tab, Ctrl or arrows | Touch only: Esc, Tab, ⇧Tab, Ctrl and Alt held for one key, four arrows; never focusable; keys go through the control as key events (`TerminalPaneViewModel.PressKey`), so modes and win32-input-mode apply; a letter typed while Ctrl is held becomes Ctrl+letter | tests for the latch; **not seen**: needs a paired phone |
| 72 | Row actions on touch | Right click only; details only in tooltips | ⋮ on each terminal and workspace row (on hover with a pointer, always on touch) opening the same menu; the detail as a second line on touch; a long press clears the pending tap | **not seen**: hover needs a real pointer, touch needs a phone |
| 73 | Touch scrolling the sidebar | A finger moving on a row started a drag | A touch press never drags: moving cancels it (the list scrolls), a tap opens; pane-title drags are pointer only | **not seen on a device** |
| 74 | Dialogs on a phone | New terminal fixed at 520 px; overlay focus stayed behind the scrim | New terminal 520 in a window, at most 520 in a view; overlay cards full width under 600 px, forms full screen; Tab cycles in the card, focus goes in and comes back; rename prompt has the theme's padding, its title in a window, a filled OK | build; desktop dialogs unchanged; overlay **not seen** on a phone with a core |
| 75 | Drawer | Opened without focus; Esc did nothing | Focus to the selected row on open; Esc closes it and returns to the pane; Tab cycles inside | 700 px: focus ring on the row; scrim dims (55 → 30) |
| 76 | Glyphs and targets | Two `+` with different meanings; 20 px close buttons | Folder-plus (workspace), link-plus (add a computer), tab-plus (tab); tab and pane × at 24 px; status-bar palette button 24 px | screenshots |

Tests: 296 pass (19 added). Owner to see: the ⋮ on hover, the key row and touch scrolling on a
real phone, and whether the status bar's counts belong on the right (moved there so the connection
line can shorten).

## Pass 21 (2026-11-13): touch, on BlueStacks paired with this computer

BlueStacks (Android 7.1) paired with the scratch core `pw-ux` through *Let a device in* (the
person accepted the UAC prompt; the link handed over as a `peguwire-pair:` intent) and driven by
**raw touchscreen events** (`sendevent` to its virtual touch device): `adb shell input tap` on that
Android version injects a tool type Avalonia does not take for a finger (a hover, no button), which
is why taps "did not reach the app" in pass 20. Typing went through `adb shell input text`; what the
shell received was read with `hc read`.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 77 | Rows 71–75 on a device | — | — | Key row: Ctrl lit while held, Ctrl+`c` stopped a `sleep 100` and released itself; ↑ recalled it, Esc cleared it, Tab completed `Get-ChildI`. Row ⋮ opens the menu without selecting. A swipe scrolls the list, no drag. One pane at a time in portrait, ‹ moves between panes. Dialogs fit the width |
| 78 | New terminal from a phone | The folder defaulted to the phone's own app folder (`/data/user/0/…`), with a picker on the phone's files; *Iniciar* failed (`cannot start "pwsh.exe": O nome do diretório é inválido`) | `ActiveConnection.Elsewhere`: a head with no core of its own (`CoreAccess.OnComputer` false) counts whatever it reaches as another machine, so the folder starts empty and there is no picker | tests (single view remote, desktop local); on the device the folder was empty and `phone-test` started and opened |
| 79 | Long press | It opened the row as well as its menu: the tree selected it on release | The release after a finger's long press is handled (`_heldTouch`, or a still finger past 450 ms): the menu only | long press on `docs`: menu, the pane kept `notes`; a quick tap still opens a row |
| 80 | Android Back | Closed only the drawer | Back closes, topmost first, a dialog (`OverlayDialogHost.CancelTop`), the palette, the drawer | dialog closed by Back, the app stayed |
| 81 | Focus after a finger | Keyboard focus rings after opening the drawer or a dialog by touch; Settings opened on *Cancelar* | On touch, the drawer focuses its row and a dialog its card with no ring (and no field, so no on-screen keyboard); with a keyboard a dialog starts at its first field, not the first stop (a form docks its buttons first) | drawer and new-terminal dialog by finger: no ring; the keyboard rule **not seen** on the desktop |

| 82 | Pairing names | The dialog said *dispositivo*, one tab *dispositivo* and the other *computador* (owner: "why not the same name?") | Owner's choice: the dialog is *Emparelhar* (Pair, Vincular, Associer), its tabs *Dar acesso* / *Aceder* (Give access / Get access, Dar acceso / Acceder, Donner accès / Accéder); the + tooltip, the palette entry, the phone's directions and the not-paired banner (which still said "Pair a phone") follow; README and CLAUDE.md too. The design docs and ADR keep the names of their day | desktop dialog screenshot; 298 tests |

| 83 | Turned away by the computer | After *Desemparelhar* the phone logged in every 5 s (sshd began penalising the address), counted down to the next try, kept *em uso* with its check, and wrote "…de novo., nova tentativa"; the open dialog kept "Em uso: …" after *Esquecer* | `PairingRefusedException` (key refused, or another server key): `SshCarrier` remembers it and fails without dialling until *Tentar de novo* (`IRefusingCarrier.AllowAgain`) or a new pairing; the banner has no countdown, the footer says *Não emparelhado*; a reason's own stop is dropped before the countdown; the computer row shows *em uso* and its check only while connected, else *sem ligação* in the secondary colour; the dialog's in-use line and list refresh after *Esquecer*, the heading hides when the list is empty | tests (banner both states, single stop, Try again re-allows, row words); seen live in pass 22 (row 91) |

Tests: 303 pass.

**Still open from this pass:** Back with a row's menu open does nothing (the menu takes the key, and
neither the view's nor the popup's `BackRequested` came; tapping outside closes it, and that tap also
reaches what is beneath, e.g. focuses a pane). Group rows ("Sem área") stay about 32 dp on touch, under
the 48 the `touch` style sets; terminal rows are about 52 dp (two lines and the ⋮). The new-terminal
hint says an empty folder is the account's home; on this core it was the folder the core started in.
Not seen: the on-screen keyboard (BlueStacks types from the PC's), Alt, ⇧Tab, the ⋮ on hover with a mouse.

**Unpaired after the pass** (2026-11-14, the person accepted UAC): *Desemparelhar* on the desktop removed
the line, and sshd refused the key ("failed authentication"). Seen on the phone then: it went on
retrying every 5 s, and sshd's penalty for failed logins dropped some attempts, which the banner showed
as "No herdr-core is listening" before the right reason (*já não aceita a chave deste dispositivo: foi
desemparelhado lá*); a refused key should stop the retries. The computer row kept *em uso* through the
failures; the banner reads "…Emparelhe de novo., nova tentativa em 5 s" (two stops); the open *Pair a
device* dialog kept "Em uso: …" after *Esquecer*. *Esquecer* on the phone removed the computer and its
key, and the attempts stopped.

## Pass 22 (2026-11-14): the small leftovers, notice history, the focused agent

BlueStacks (not paired) with temporary logging read from logcat (removed after), and the desktop
against the scratch core.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 84 | Tree rows on touch | Group rows ~32 dp: logging showed `touch` on the view, yet the row's `MinHeight` at the theme's 32; a plain tree-local style did win, so the view's `MainView.touch TreeViewItem` rule never matched the rows (the view is their logical ancestor; cause in Avalonia not found) | The view sets `touch` on the tree too; the rule is `TreeView.touch TreeViewItem` in the tree's styles | logcat: `min=48 h=48`; drawer row visibly taller |
| 85 | Android's Back | Arrives as **Escape** at the focused element (logcat), not as `BackRequested`: a tree row took it (its Esc goes to the pane), so Back left the drawer and a finger-opened menu open | A tunnel Escape handler on the top level closes an open row or tab menu, else the drawer (focus back to the pane); a dialog keeps its own Escape, and with nothing open Escape reaches the program | Back closed the drawer; menus seen in row 91 |
| 86 | First focus in dialogs | Desktop dialog windows set none (the first Tab went to whatever is docked first) | `DialogFocus.FirstField` for windows and the overlay: the first field, not selectable text, else the first button | Recent messages window: focus on its button, no box on the text; Settings in a window **not seen** (needs the foreground) |
| 87 | Double-encoded words | "telemÃ³vel", "Associer…" in 19 strings (pairing names, folder hint, three keys of pass 20), from an edit script decoded with the wrong code page; on screen in the phone's banner | Repaired; `LocalizationTests.No_string_is_double_encoded` | tests; banner |
| 88 | New-terminal folder hint | Said an empty folder is the login's home | "Left empty, Herdr Core chooses one there" | — |
| 89 | Notice history (UX-008) | A notice cleared itself after 6–30 s, errors too | Errors stay until dismissed (×); the rest still clear; the last 10 under *Mensagens recentes* (palette, and a history button in the status bar once there is one), each with its time | tests (error stays, info clears, ten kept, palette entry); desktop: notice, button, dialog |
| 90 | The focused pane's agent (UI-016) | Agents rows did not say which one the focused pane shows | `TerminalItemViewModel.IsInFocusedPane`, set as focus moves; that row tinted as the tree's selected row | test (mark follows focus); **not seen** (no reporting program on the scratch core) |

| 91 | Seen paired (2026-11-14, two UAC prompts accepted) | Back on menus and the refusal, live | A drawer closing takes an open row menu with it (a ⋮ tapped just before Back left it floating over the pane); a refusal is worded at each attempt (the first came before the app had its language and stayed in English) | Long-press menu, then Back: menu closed, drawer and selection kept; Back again: drawer closed. ⋮ and Back in quick succession: same. After *Desemparelhar*: one failed login in 45 s at the SSH server (was one per 5 s), banner in Portuguese with no countdown and one stop, footer *Não emparelhado*, the row *sem ligação* without its check; *Esquecer* dropped the in-use line and the empty heading |

Tests: 312 pass.

## Pass 23 (2026-11-14): owner's choices, dialog windows on a small screen, Settings in pages

Owner (2026-11-14): the canvas may be darker, but with the theme's own colours, not customisation;
the status bar's counts stay on the right. Built in Release (Visual Studio held the Debug output),
desktop against the scratch core on this machine's 1366×768 screen (720 px above the taskbar).

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 92 | Dialog windows on a small screen (owner) | The pair window, ~786 px tall, was centred over a maximized main window with its title bar and close button above the screen | A dialog window is never taller or wider than the owner screen's working area; a short dialog's content scrolls; its position is kept on that screen | Maximized main window: pair window from 4 to 715 px, close button visible |
| 93 | Canvas (UI-017) | Panes (surface) on a background of nearly the same colour | The panes' area is the theme's `FiliBackgroundGrayBrush` (#27272F under #373740 cards in dark, #F5F5F5 under white in light); no colour of the app's own | Dark screenshot |
| 94 | Settings (UX-009) | One long form: language to sixteen shortcuts, connections in the middle | The theme's tabs: *Geral* (language, theme, font, sidebar, updates), *Ligações* (hc, connections; computers only), *Atalhos*; one Save, the error under the pages | Desktop: three pages; BlueStacks: *Geral* and *Atalhos* only |
| 95 | First focus | Settings in a window started on its first tab header | `DialogFocus.FirstField` skips tab headers as well as selectable text | Settings window: focus on *Idioma* (closes pass 22's open check) |

Tests: 312 pass.

## Pass 24 (2026-11-16): one plane of chrome, a neutral accent (owner's request)

Owner (2026-11-16): "not a fan of the visual"; agreed to the direction below. **This supersedes
Pass 23's "the theme's own colours, not customisation"**: Peguwire now sets its own surfaces and
accent over the theme (`App.axaml`, `ThemeDictionaries`, Light and Dark). Seen and checked with
Spyglass (read-only MCP) on a scratch build against a scratch core, before and after.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 96 | Surfaces | Three unrelated darks: a raised violet-grey sidebar (paper, elevation 1), a grey bar, near-black terminals | One chrome surface (#111113, close to the terminal's black) for sidebar, bars and canvas; pane cards #18181B; the sidebar set off by a 1 px divider, no shadow | Dark and light screenshots |
| 97 | Accent | The theme's stock violet on focus, selection and the primary button | A neutral primary (#E4E4E7 dark, #27272A light) with its text and non-text keys: colour in the window now means a state or a workspace's identity only | Screenshots |
| 98 | Focused pane | Violet ring | `FocusBrush` takes `FiliPrimaryNonTextBrush` (#A1A1AA dark): 3:1, quieter than the fill | Screenshot |
| 99 | Sidebar type | Five levels: letter-spaced overline, 14 px workspace names bold when shown, 13 px rows | Three: `section` (caption, Medium, secondary), `group` (row size, Medium; no bold-for-shown on workspaces), rows. Medium, not SemiBold: the theme's Roboto has no SemiBold and a synthesised one smeared | Screenshot, zoomed |
| 100 | Unassigned | No tile, so its name sat at the tiles' indent | An outlined tile with an inbox glyph | Screenshot |
| 101 | Tab bar | The workspace's name repeated before the tabs | Shown only when the sidebar is a drawer (`compact`) | Desktop screenshot; compact not yet seen |
| 102 | Terminal voice | Addresses and counts in the UI font | `PeguMonoFontFamily` (Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono) for `t3`, the status bar's connection line and counts | Screenshot |
| 103 | Radius | 8 px surfaces | 6 px (`PeguRadiusSurface`) | Screenshot |
| 104 | Clipped detail | *core parado* cut at the sidebar's edge; the search glyph drawn over the tab bar | Both gone once the sidebar lost its elevation | Screenshot |
| 105 | Theme in the tab bar (owner) | The theme only in Settings | A theme button (light/dark glyph) left of Settings: a menu of the four themes, the one in use checked; a choice is saved and applied at once (`MainViewModel.SetTheme`) | Button seen in a screenshot; the menu needs a click (Spyglass ran read-only); command unit-tested |
| 106 | High contrast (owner) | The theme's high-contrast variant unreachable | Fourth theme word `high-contrast` (`FiliThemeVariants.HighContrast`), in Settings and the menu; its own entries in `App.axaml` (black surfaces, white accent), since it inherits Dark and would otherwise take Peguwire's dark values | Screenshot |

Tests: 337 pass.

## Pass 25 (2026-11-16): icons first, in pixel art; states that move (owner's request)

Owner (2026-11-16): "more icon centric", pixel art icons, and states as "icons that move and stand
still"; all four areas; motion follows the OS. **This changes the state rule**: a state is its picture,
a shape per state; the word is its tooltip and in the accessible name, and visible only in the pane
header. This machine runs at 100 % (96 dpi) with Windows' *Animation effects* off, so motion stayed off
by default and was checked with Settings › Motion on (scratch settings). Spyglass captures at 125 % unless
asked for 1280 px; the 1:1 captures are the ones that show the pixels.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 107 | Pixel icon | Material glyphs, smooth vectors at any size | `PixelIcon`: draws `PixelArt` with each art pixel a whole number of screen pixels, aliased; measured again when it joins a window (a template had measured it at scale 1) | 1:1 screenshots; `PixelsPerUnit` unit-tested at 100/125/200 % |
| 108 | States | Material icon plus the word everywhere | Peguwire's own 12-pixel art (`StateArt`): working three blocks circling (8 steps of 140 ms), needs you an exclamation mark that hops twice every ~3 s, done a check, idle an empty square, ended a filled one. Picture alone in the tree, tabs and agents; picture plus word in the pane header | Screenshots; frame change seen with motion on; shapes, steps and the 3-per-second ceiling unit-tested |
| 109 | Motion | None | `PixelMotion`: one timer for every moving icon, only while one is shown; Settings › Motion (as the system says / on / off), the system's answer from `SPI_GETCLIENTAREAANIMATION` on Windows, on elsewhere | Off by default here (system off); on via settings; choice saved and unit-tested |
| 110 | Bars and menus | Material glyphs | pixelarticons 2.4.2 (MIT; 41 copied into `Icons/Pixelarticons`, credited in every head's notices) and two of Peguwire's own (`PixelOwn`: two panes side by side, stacked) at 24 px; `build/pixel-icons.ps1` generates `PixelIconKind` | Screenshot; every path on whole pixels unit-tested |
| 111 | Small places | 12–14 px Material glyphs (tab and pane ×, status bar, pin, notes) | `SmallArt`, Peguwire's own 12-pixel set: close, keyboard, clock, screen (and crossed out), pin, tray, alert, terminal, robot, folder, dot | Screenshot; shapes distinct and on the grid, unit-tested |
| 112 | Status bar | "3 terminals · 1 working", "1 needs you", "Ctrl+Shift+P commands" | A terminal and 3, the working picture and 1, the needs-you picture and 1, a keyboard and the chord; the words are each group's tooltip and name | Screenshot; counts unit-tested |
| 113 | Tabs | Badge in words ("needs you 1 • 2") | The needs-you picture and its count, a dot and the unread count; the tab's accessible name adds the badge in words | Screenshot; name unit-tested |
| 114 | Sidebar | Section titles and agent groups in words | A folder, a screen or a robot before each title; each agent group is its state's picture and count, its words the tooltip and name | Screenshot |
| 115 | Pane header | Title only | A robot before an agent's title (it reports its status), a terminal before any other | Screenshot |

**Revised the same day (owner): "I only want pixel art for the states".** Rows 110 and 111 are undone:
bars, menus and small places are Material `PathIcon`s again (pixelarticons, `PixelOwn`, `SmallArt`,
`build/pixel-icons.ps1` and the notices entry removed), and the unread marks are round dots again. The
icon-first layout of rows 112–115 stays, with Material glyphs (terminal, robot, folder, screen) wherever
it is not a state; the state pictures (rows 107–109, and the needs-you and working pictures in the
status bar, tabs and agent groups) stay pixel art. Agent group headings show the picture and their words
again ("Working 2"): the list is divided by state, so the heading names it (owner); the rows under it show
the picture alone. The count sits in a pill (`Border.count`), so the number reads apart from the words;
the pill is tinted with the state's colour at 16 % and the number drawn in it (owner). The theme menu's four items carry their glyphs (light-dark, sun, moon, contrast).
Portuguese says "requer ação" for needs you, not "precisa de si" (owner). Working's still frame
(motion off) was three blocks in a column, the ⋮ "more actions" glyph beside it; it now rests as a turn
(an L), unit-tested. Seen in light, high contrast and compact (600 px): pills, colours and the drawer
layout hold.

Not yet: a screen reader has not been run over the pictures (their names are unchanged or added, as
listed); motion seen as a frame change only, not watched by a person.

Tests: 354 pass.

## Pass 26 (2026-11-16): dialogs in line with the main window (owner's request)

Captured with Windows' own `PrintWindow` of a scratch window, not Spyglass: Spyglass's bitmap left
Settings' *Save* blank while the window showed it.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 116 | Settings, New terminal | A small label, a gap, then the field: about 100 px a field, four on screen in Settings | A lone dropdown takes its name as the theme's floating label (`PlaceholderText`), so label and value share one field; sections of several controls keep a heading in the quiet `section` style the sidebar uses. Settings shows six sections where it showed four; New terminal is about 100 px shorter | Captures in dark, light and high contrast |
| 117 | Pairing dialog | `overline` labels | `section` headings, as above | Not seen (the scratch core has one computer, so its button is hidden) |
| 118 | Motion on Linux | *As the system says* meant on: no Linux setting was read | `PlatformDefaults.LinuxAllowsMotion`: GTK's `settings.ini` (`gtk-enable-animations`), KDE's `AnimationDurationFactor` (0 is off), GNOME's `enable-animations` (gsettings, on GNOME), then Xfce's XSETTINGS `/Gtk/EnableAnimations` (xfconf-query); the first that answers wins, a tool only if installed and for a second at most; none: on | Parsing unit-tested; live in the Linux test machine (Xfce 4.20): unset, *working* moved (two screenshots differ only at its pictures); set to false, both identical and *working* at its resting corner |
| 119 | Linux look | Not seen since Pass 23 | Nothing to change: the 12-pixel states stay sharp at 100 %, pills, section icons and Settings' floating labels as on Windows | Screenshots of the main window and Settings |

Not done (and not an issue, owner, Pass 28): **the tabs in Settings stay uppercase**. The theme draws a tab's header uppercase (as
MudBlazor's tab does) through an attached property it keeps internal; set from this app it compiles,
then throws when the window opens (`FieldAccessException`). Sentence case there needs the theme to
offer a tab-case resource. No test builds the views, which is how that slipped past the build.
Settings' Motion note names only Windows' setting; on Linux it is read too (row 118), unsaid. macOS's
reduce-motion is still not read.

Tests: 364 pass.

## Pass 27 (2026-11-16): no tabs, "needs action" everywhere, a demo to start from (owner's request)

Owner: "lets drop the tabs i see no functional purpose, everything of main window must have a
functional purpose". [ADR-0018](../adr/0018-a-workspace-is-one-layout.md) has the decision.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 120 | Bar over the panes | A tab strip that mostly held one tab named after its terminals, a new-tab button, and a hidden tab's *needs action* out of sight | No tabs: a workspace is one layout. The bar is the title bar plus split and layout, new terminal, theme and settings; narrow, the drawer button and the workspace's name. Gone with it: next/previous tab and their shortcuts, rename and close tab, *open in a new tab*, 13 strings in four languages | Demo screenshot; tests for the ignored saved shortcuts, the one-layout document and a new workspace |
| 121 | Words | Portuguese said "requer ação", the others still "needs you" | English "needs action", French "requiert une action", Spanish "requiere acción", in every string that said it | Tests (English and Portuguese) |
| 122 | Closing | `ObjectDisposedException` from `SshAskpass` on every close | Disposing twice is safe: the container disposes it as itself and as `ICommandEnvironment` | Unit test; demo closed through its window with nothing logged |
| 123 | Demo | Looking at the UI meant hand-made scratch cores | The desktop's *Demo* launch profile (`--demo`, debug builds): before the window, `DemoRun` fills core `peguwire-demo` with two workspaces, an agent per state, a shell and an ended job, the agents being the system's shell (PowerShell on Windows, sh elsewhere) printing text and reports built in C#: the app's own exe printed nothing (a Windows window program has no console), and its DLL under `dotnet` locked the build output for as long as the agents lived, so F5 could not rebuild. Agents run with `--rm`, so after `hc server stop` the next start is fresh; the layout is rewritten whenever terminals were started again. Settings in `artifacts/demo/`. All C#: an earlier PowerShell version was dropped (owner) | Started from nothing, stopped, started again: states, layout and the ended job right each time; captured |
| 124 | Motion | *Working* circled all the time (a turn a second); *needs action* hopped twice every ~3 s: the busy state drew more eye than the one waiting for a person | *Needs action* hops all the time (rest 0.42 s, up 0.28 s: 2.9 changes a second, under WCAG 2.3.1's three); *working* steps every 0.56 s (1.8 a second, a turn in 4.5 s) (owner) | Unit-tested: needs action changes more often than working, under three a second |
| 125 | Which terminal, which workspace | A lone pane had no title bar (only splits did), and with the tab bar gone nothing said which workspace was shown: the owner could not tell which terminal a workspace showed | Every pane has its title bar on the desktop (`ShowsHeader`; one pane at a time the switcher bar says it); the shown workspace's name is bold in the sidebar again | Demo screenshot; unit test for the lone pane's header |
| 126 | Terminals in no workspace | An *Unassigned* group that looked like a workspace but showed nothing when chosen (it has no layout) | No group: those terminals sit at the workspaces' level, after them, a line above the first (none when there is no workspace, so a new person sees a plain list). The menu's *Move to › Unassigned* is *Remove from workspace*; New terminal offers *No workspace*. In one list, every connected computer's loose terminals follow all the workspaces (owner) | Demo screenshot; tests for the order, the line, a plain list and an away computer |

## Pass 28 (2026-11-16): views under test, a terminal dragged out of its workspace (owner's request)

The owner chose these two from Pass 27's leftovers, and said Settings' uppercase tabs are not an
issue: they stay as the theme draws them, and nothing more is planned for them.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 127 | Tests | No test built a view: a style setting a property the theme keeps internal compiled and then threw as the window opened (Pass 26) | `tst/Fili.Peguwire.ViewTests`: the real app (its XAML, theme and styles) on Avalonia's headless platform builds the main view with a split workspace, a loose terminal and every state, opens Settings and the palette in it, builds it narrow, builds the main window, and builds Settings, New terminal and About, in dark, light and high contrast; any error Avalonia logs (a binding, a template) fails the test, and so does a dialog that failed to open. A project of its own: Avalonia's UI thread is whichever thread touches it first, which in the unit tests' process is any test that makes a brush | Breaking a binding's fallback back fails four of the tests |
| 128 | Pane title bar | Two bindings logged an error on every pane without a terminal yet: `FallbackValue=False` given to a geometry (the program icon) and to an alignment (the pane note), where a fallback is the target's type, not the converter's input | Fallbacks of the right type: the terminal glyph, and `Top` | Found by row 127's test, which now passes |
| 129 | Sidebar | Taking a terminal out of its workspace was only in its menu | Dragged from the sidebar or a pane's title, a terminal in a workspace shows a zone under the tree (*Drop here to remove from workspace*, four languages); dropped on it or on the tree where there is no row, it leaves its workspace and sits beside the workspaces, as the menu's *Remove from workspace* does. A row is a place of its own, so a drop on one does nothing (superseded by row 130) | Unit test (only a terminal in a workspace drops out); a headless drop on the empty area and on a row (breaking the row check fails it) |
| 130 | Sidebar | Owner: "the drop zone is too small, i moved to out of workspace and now i cannot move back". The zone was one line of caption text, and a drop could only take a terminal out | The zone is a target: at least 120 px, a 24 px icon over the words, centred, a 2 px outline. A drop goes where it lands: on a workspace, or a terminal in one, it joins that workspace (lit while it would); on a terminal in no workspace, the empty area or the zone, it leaves its workspace. Never across computers; a drop where it already is sends nothing | Unit test for every target; a headless drag into a workspace (row lit) and out again |
| 131 | Sidebar | Owner asked what order a drop gives: none, the list sorts itself (pinned, live, then by number), yet lighting the one row under the pointer suggested the terminal would land there | Kept the automatic order (it never jumps with status; pinning puts terminals first; position on screen is the layout's) and made the drop say so: the whole destination lights, a workspace's row outlined with every terminal under it, or each terminal in no workspace with the zone. After the drop, once the core has the label, its group opens if closed, the row scrolls into view and is outlined for 1.5 s; it is not selected, which would open it in a pane (owner agreed) | Headless test: over a loose row the loose rows light and the workspace does not, over a row in the workspace the workspace lights, the moved row is marked and not opened |
| 132 | Sidebar | Owner: "drop here to remove from workspace doesnt dissapper, also i see no need for that message. cant we hightlight the whole group?" The zone stayed after a drag, and rows lit one by one did not read as one place | No zone and no message (its string gone from the four languages). One outline over the tree round the whole destination: a workspace's row with all its terminals, or, out of a workspace, from the first terminal in none down to the list's end, the empty area included. Placed again on every move, so it follows a scroll. Supersedes the zone of rows 129–130 and the per-row tint of row 131 | Headless test: the outline spans the workspace exactly, or the loose terminals to the end; it goes on the drop. The owner tried it with a real mouse: ok |

## Pass 29 (2026-11-16): the Motion note, the pairing dialog seen, what a screen reader hears (owner's request)

The view tests now draw for real (Skia on the headless platform): a run with `PEGUWIRE_CAPTURE`
set to a folder saves each view as a picture and writes what a screen reader is told
(`spoken-main.txt`: the automation tree Narrator and Orca read, element by element). Driving the
running app through Windows UI Automation was refused by this session's permission check, so both
were done there. The pairing dialog was not run end to end with the Linux test machine.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 133 | Settings › Motion | The note named only Windows' setting, though Linux's is read too and macOS's (and a phone's) is not read at all | The note says what moves, then one sentence for the system it runs on: Windows' *Animation effects*, the Linux desktop's animation setting, or elsewhere that the setting is not read, so *As the system says* means on (four languages) | Unit test for the three systems |
| 134 | Pairing dialog | Its section headings (row 117) never seen | Nothing to change: both sides draw their headings in the quiet `section` style, the paired list under them, in dark, light and high contrast | Pictures of *Give access* and *Get access* in each theme; a view test builds both |
| 135 | Screen reader: sidebar | The tree's expand arrows were nameless buttons ("button"); the shown workspace was marked only in bold | The arrows are left out of what is read (`AccessibilityView` Raw: the row itself expands and says so); the shown workspace is read as "Workspace 1, shown" (four languages) | View test: no nameless button, picture, field, menu item, tree row or list; the shown workspace's name |
| 136 | Screen reader: lists | Each state's list of agents, the panes and the pane dividers were nameless lists ("list") | Named: by the state's heading ("Needs action 1"), *Panes*, *Pane dividers* (four languages) | Same test |
| 137 | Screen reader: QR code | Its name was English in every language ("Pairing QR code") | Translated (`Pair_QrCode`) | Build; every key in four languages |

| 138 | Sidebar | Owner (the outline tested and ok): "if the screen is small the drag does not move the scroll hence i cannot drop in anything out of sight" | A drag held within 40 px of the list's top or bottom edge scrolls it, faster the nearer the edge (up to 900 px a second, by elapsed time, so the system's timer does not set the speed), while the pointer rests there; the outline follows what comes under the pointer, and a drop lands on the row under the pointer now (hit-tested, not the event's source, which is the row there at the last move) | Headless test: a list three times its room, scrolled to the end; a drag held at the top edge scrolls to the workspace in under 2.5 s, the workspace lights, a drop without moving joins it; in the middle nothing scrolls. The owner tried it with a real mouse: ok |

Each terminal row is read with its state in words ("shell, needs action, t2, shell, unread"), and the
pane header says the state as text: the state pictures are never the only cue (tested).

## Pass 30: the owner with Narrator

The owner ran the demo with Narrator on (Windows) and reported three things.

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 139 | Screen reader: agents | Owner: "agents strip doesnt read state". Read item by item (Caps Lock + arrows), a row was its texts, title and age: the state is only its picture | The row's texts are left out (`AccessibilityView` Raw on each: a style setting it did not reach a TextBlock), so the row is its name; every terminal's name says the state right after the title, before the address and the program's message | View test: each agent row's name starts with title and state, and nothing under it is read |
| 140 | Keyboard | Owner: "ctrl-shift-p doesnt open with narrator". Found after the change: it fails with Narrator off too, and in other programs, while Peguwire's other shortcuts work, so another program on that machine holds Ctrl+Shift+P system-wide and no window receives it. Also seen: the app's shortcuts were taken by the main view, so with focus outside it (on the window itself) they would not arrive | Shortcuts are taken by the window, before anything in it (kept: it covers focus outside the view). For a key held system-wide, Settings › Shortcuts rebinds the palette | View test: focus on nothing in the view, Ctrl+Shift+P opens the palette |
| 141 | Pairing dialog | Owner: "when i enter qr i cant cancel or go back". *Add key* replaced the form with the code and took focus with it, so nothing had focus; and a dialog window ignored Escape | The code has *Cancel* (owner: named "cancelar", and it goes back) beside *Done*: it takes the key just added out again and returns to the form as typed, saying why when the key could not be taken out; each step puts focus on its first control; Escape closes a dialog window, with focus anywhere (as the overlay did). A code that could not be made offers *Back* to the form (`Common_Back`, four languages) | View tests: the code's step focuses *Done*; *Cancel* removes the key and returns to the form with its text kept and focused, and when refused says why; Escape closes a dialog whose focused button went away |

Heard by the owner afterwards: not yet.

Then the first CI run (GitHub, Windows runner) failed the edge-scroll test, the one seen failing once locally:

| # | Where | Problem | Fix | Evidence |
|---|---|---|---|---|
| 142 | Sidebar drag at the edge (row 138) | On a busy machine the list reached the workspace but no outline came: the step that reached the end hit-tested the drawn scene, a step behind the layout, and later ticks stopped looking. And the speed fell under load: each step's own work was left out of the time it moved by | Every tick while the drag rests at the edge asks again what is under the pointer, at the end of the list too; a step moves by all the time since the last one, its work included | The test passed 30 of 30 with six copies running at once (failed 1 in 18 with the first fix alone, on the speed) |
| 143 | Pane dividers | Owner: dragging a divider "doesnt redraw it waits until i let go": only a line showed where it would land | The panes follow the divider while it is dragged (`PreviewRatio`: the slots' rects, the dividers untouched so the held one keeps its capture); the place is stored once, when let go. A terminal sends RESIZE only when its columns or rows change, as when the window is resized. Then owner: "jitters": every resize made the terminals report, and that refresh put the panes back at the stored place until the next move; the place held is now kept until stored (`_heldRatio`, used by `SyncSlots`). Owner asked next: a double-click puts a divider back in the middle (`SplitNode.DefaultRatio`), taken in a tunnel handler before the thumb, so it starts no drag; a click that moves nothing stores nothing | View test: 200 px to the left narrows the left pane on screen by 200 px with nothing stored, a refresh mid-drag keeps it there (fails without the fix), letting go stores that place, and a double-click returns it to the middle |
| 144 | Sidebar | Owner: "i cant resize the sidebar": fixed at 280 px | Its right edge is a grip (a line under the pointer): 200 to 600 px, never leaving the panes less than 360; kept in `settings.json` (`SidebarWidth`) and applied at start and on every resize. The drawer on a narrow view keeps 280. A double-click on the edge puts it back at 280 (owner) | View test: dragging sets and keeps the width, both limits hold, a narrower window narrows it without losing the width kept, a double-click restores and keeps the default |
| 145 | Workspaces and panes | Owner: "an unassigned shell can go in a group divider of a workspace, does it make sense?" A terminal in no workspace opened from the sidebar went into the shown workspace's split, while the sidebar still listed it under no workspace (membership is a label, the layout a document) | Owner chose: a workspace's split holds only its own terminals. Opened or dropped into one's panes, a terminal in no workspace joins it; moved out of a workspace (menu, sidebar drop), its pane there empties and the program runs on; started in *No workspace*, it goes into no split. Another computer's terminal in a pane is exempt | Unit test: open and drop join, a member sends nothing, leaving empties the pane with nothing ended, a no-workspace start leaves the layout alone |
| 146 | Opening into a full split | Owner: does it make sense to replace the focused shell when several panes are full? Opening a terminal not on screen swapped out the focused pane's, silently changing an arranged layout | Owner chose: the focused pane splits along its longer side on screen (the pane area's aspect, from the view), so nothing shown is swapped out. A lone pane still shows the new terminal instead; at 8 panes the focused one is replaced, with a notice (`Notice_PaneReplaced`, four languages). `Notice_MaxPanes` said "a tab": now "a workspace" | Unit tests: a full split gains a pane below or beside by the area's shape with every terminal still shown; at the limit the focused pane is replaced and the placement says so |

## Pass 31 (2026-11-20): ended names, open and closed rows (owner's request)

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 147 | Ended terminals | Owner: "make dead terminal have a striketrough". Ended rows were only dimmed, beside their state word | The name is struck through wherever it is named: the sidebar row (the name's run only, so the line does not cross the gap and the address), the pane title and the tab (`TextBlock.struck`). Still beside the dimming and the word, never the only cue | View capture: the ended row's name struck, its address not |
| 148 | Sidebar | Owner: a way to tell a closed row from an open one "without adding the chevron arrow" | Shown on the icon that opens it: a workspace's lettered tile is filled while open and an outline in its colour while closed; a computer's icon sits on a neutral tile (`FiliActionDefaultHoverBrush`) while open and stands bare while closed. The tooltip and accessible name still say Expand or Collapse | View test: closing a workspace hides the filled tile and shows the outline, and back; capture of both. The computer's tile is not captured (the view tests show one computer) |

## Pass 32 (2026-11-29): the sheepdog and the gate in the Pasture (design 23, step 2)

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 149 | Pasture | First dog sat facing right in front of the waiting sheep's rear (spot 24 wide): in Dark its white chest ran into the fleece, in Light it was a dark blob in the sheep's outline; neither read as a dog | Spots are 32 art pixels wide (sizes 96/64/32 dip, so the sheep keep their size; a paddock fits fewer to a row): the dog sits on the left, facing out, ears up, its tail toward the sheep and two pixels clear of it; the sheep moved right; the gate stands before its nose. Three dogs drawn and compared in Dark and Light before choosing | View capture `pasture-dog-*` in Dark, Light, High Contrast: four shapes apart (sheep, dog, calling sheep, gate); spoken tree names the dog once |
| 150 | Pasture | A sheep's card (design 23 step 3) first captured see-through, with its hint line twice: the window's frame (`CaptureRenderedFrame`) does not draw a popup faithfully | Captured the flyout itself (`CaptureControl`, `RenderTargetBitmap`): opaque, one hint line. The name field labelled as the app's others are (placeholder floated as label, the hint as the theme's helper text); a margin so text no longer touches the card's edge | View capture `pasture-card-*` in three themes |
| 151 | Pasture (prototype, superseded by Pass 33) | Ended agents left trodden ground on their spots; the Pasture's settings were only in Settings | A barn per computer after the paddocks (its picture, "Barn — 2 ended", its sheep lying down at the middle size) and the shepherd's house at the top (picture and name, a card with the Pasture's four settings). With both, the field scrolls in a smaller window, and the theme's scroll bar page buttons are nameless: left out of the spoken tree from code (no style may reach two templates down) | View capture `pasture-barn-*`, `pasture-house-*` in three themes; spoken tree names house and barn, no nameless button |

Rows 149 and 151 were drawn into the code-drawn Pasture, which the sprite scene replaces (owner,
2026-11-29: "stop adding to the proto"): their dog, gate, barn and house pictures and the 32-wide spot
are gone; High Contrast is back to the 24-wide spots of before and says the dog and the gate in words.

## Pass 33 (2026-11-29): the Pasture as a sprite scene (design 23, ADR-0024)

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 152 | Pasture | The code-drawn paddock rows | Every theme but High Contrast draws Mini World sprites, nearest-neighbour, each art pixel 3, 2 or 1 whole screen pixels by how many sheep share a paddock: a grass field fenced round with a gate mid-way along its bottom (the gate post flying the workspace's colour), the hillside open grass; sheep 48 × 32 art-pixel spots with the dog on the left and the gate before the nose. Poses from facts (grazing, calling, lying; made from the pack's own sheep) and ambling only for idle and no status. High Contrast keeps the code-drawn Pasture | View captures `pasture-*` in Dark, Light, High Contrast |
| 153 | Pasture | First scene: the fence's right corner and its sides stopped short of the rails (a field not a whole number of cells), and the bottom rail showed through the gate | The last cell of each line is pulled in to end on the corner; the gate takes its cell of the bottom rail | `pasture-dog-dark` |
| 154 | Pasture | In Dark the state pictures (pastel, made for a dark page) were faint on the bright grass, and a collapsed paddock's small pictures were lost in it | Each state picture sits on a small speech bubble of the theme's own background, outlined in the sheets' ink, with a tail to its sheep: the same contrast as in the sidebar. A collapsed paddock (more than 40) keeps the plain page inside its fence | `pasture-dog-*`, `pasture-full-dark` |
| 155 | Pasture | The workspace's colour was only on the sign | A 2 × 2 mark of it on each sheep's fleece (a raddle mark) and the flag on the gate's post; bells (Settings › Pasture) hang under the chin in the same colour | `pasture-dog-*`, `pasture-looks-*` |
| 156 | Pasture | Leaning on a gate, the shepherd was hidden by it, all but its hat | Behind the gate it stands four pixels higher, so its head and shoulders show over the gate | `shepherd-at-gate`, `shepherd-beside` |

## Pass 34 (2026-12-01): lambs, looks, light and the agent's facts in the Pasture (design 23 §Q)

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 157 | Pasture | Lambs had no picture; a first one, a box of a head on long legs, read as a dog | A 10 × 7 lamb in the sheep's own palette and outline, a rounded head and short legs, at most two at a sheep's feet, facing its way | Upscaled preview against the sheep; view capture `lamb` |
| 158 | Pasture | Day and night as a look | Dawn, dusk and night wash the grass and fence only; sheep, state pictures, dog, gate and buildings are drawn over it as by day | View capture `pasture-night`; the sheep's picture identical by night and day (tested) |
| 159 | Pasture | Fleeces and the shepherd's shirt | Palette swaps of five colours each (wool's whites and greys; the template's undyed greys), every other pixel kept, so outline, face and eyes never change; a black fleece is a warm dark grey, never the outline's black | Upscaled preview of every dye; the outline and clear pixels of each dyed sheet unchanged (tested) |
| 160 | Pasture | Growing the wool: column by column it grew spikes at the ears; pushed out step by step it grew one-pixel spikes; a round reach of two or three pixels gave the side views wings | Two growths only: one pixel round the body (never beside the face, never under the belly), then one more row along the back; outline always closed | Upscaled previews of every frame at each stage (scratch `wool.py`); view capture `pasture-fleece-full` |
| 161 | Pasture | Rate limited: nothing drawn | The pack's dry trough beside the sheep before its nose (behind it at a gate) | View capture `pasture-trough` |
| 162 | Pasture | The shut gate read as a stretch of fence with a dot in it, in the paddock's rail and before a waiting sheep alike | A farm gate's diagonal brace, two pixels thick (dark wood over its shadow), from the latch post's foot to the hinge post's top; the dot gone | Upscaled before/after between fence cells (scratch `gate.py`); `shepherd-at-gate` |
| 163 | Pasture | Quests had no place | The pack's quest board on a workspace paddock's sign (bare, one note, several) with "2 quests open"; its card a plain list of boxes to tick, each with a × to take it off (named "Remove …"), and a field to add one | View captures `pasture-quests-empty`, `pasture-quests` |
| 164 | Pasture | Breeds (design 23 §D) | Black-faced: the face's tan and yellows taken to a warm dark brown (the eye stays black, so it is darker than the face only by a little, as a Suffolk's); curly: every fourth white of the wool, on a slant, in the wool's own grey, so a brown or black fleece curls too | Upscaled preview of each breed and pose (scratch); view test: each breed draws differently |
| 165 | App bar | The Pasture opened a second window (a dialog over the view on a phone), so the panes and the Pasture competed for the screen | The Pasture or the panes, never both (owner): a sheep in the app bar, beside *New terminal*, shows the Pasture in the panes' place; the same place then holds *Back to the terminals*. The layout menu, pane switcher and key row hide while it shows; sidebar, status bar, palette, notices and banner stay | View test at 1200 and 400 wide (button, Escape, palette, a sheep's terminal and a new workspace all switch back; 6 plants red); captures `pasture-in-view-1200`, `pasture-in-view-400` |

## Pass 35 (2026-12-13): the cutaway's yards and sheep (owner's request)

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 166 | Pasture | A sheep took a 76 × 58 slot, mostly its cue's words; a sheep that left kept its slot as an empty box; a yard was at least 186 px tall and its column's full width | Each sheep stands on one 32-px tile of the fence's own grid, side by side with no gaps; a yard is the rails round its rows, as tall and as wide as its sheep need (never narrower than its name), wrapping where its column ends | View test: every sheep one tile, on the grid, its yard 3 tiles tall and (2 + sheep) tiles wide; plants (a gap, off-grid, 186 px, full width) red; captures `pasture-native-cutaway-*` |
| 167 | Pasture | The cue said "? Question" / "! Permission", then symbols of its own (`?` `!` `…` `×` `›` `✓`), unlike the sidebar | The terminal's own state icon, the sidebar's (`StateArt` in `StateBrush`), on a patch of the theme's surface on the sheep's corner; grey while its farm is out of reach; High Contrast the icon and the name. What it waits on stays the tooltip and accessible status | View test: needs-you and working icons are the sidebar's (a wrong icon planted, red) |
| 168 | Pasture | Every sheep stood still whatever its agent did | On the pixel clock, still while motion is off: working grazes side-on, neighbours alternating; needs-you paces two steps each way and back inside its tile; done hops three times (4 art px, touching no other drawing) every 5 s (owner) | `PenSheepTests` (poses, pace, hop timing and height; each with a plant red); view test: a done sheep is up and down over one round; frame grids and GIF from `frames.sh` |
| 169 | Demo | "No movement" in the demo, even the state icons | Not the code: the demo's own settings (`artifacts/demo/settings.json`) had Motion off; that line was removed, so the demo follows the system again | Owner saw it move after restarting the demo |

## Pass 36 (2026-12-13): plan leftovers (the owner's "everything that needs no wait")

| # | Area | Seen | Change | Verified |
|---|---|---|---|---|
| 170 | Pasture | A computer with one workspace showed its room in half the farm, the other half empty | A lone room spans both of the farm's columns; with yards trimmed to their sheep, its row only wraps later | View test: the lone room spans 2, a farm of two rooms 1 each (the old span planted, red); capture compared |
| 171 | Views | Literal sizes left (UI-012): radii 3, 2 and 4, font sizes 12, 11, 10 and 20, monospace families named in views | The theme's `FiliCornerRadius`, `FiliCaptionFontSize`, `h6`, `PeguBadgeFontSize` and the platform's terminal font, through `TokenOf` in code; the cutaway's farm title and bridge sign now the theme's sizes (the title the same, the sign 1 px smaller) | `TokenTests` scans `src` (a literal planted, red); cutaway capture diffed: the title's glyphs and the bridge's "SSH" only |
| 172 | Settings | A phone's Settings offered keyboard shortcuts (UX-009) | The *Shortcuts* page shows only where a keyboard is the usual way in (`PlatformDefaults.HasKeyboard`: not Android or iOS); its values are kept | View test: a phone's pages lack it, a computer's have it (the page always shown planted, red) |
| 173 | Updates | A ready update said only its number | *What's new* beside *Restart to update* opens the version's notes from the feed as words: headings, items with their bold headline, links as their text; the version's own heading left to the dialog's title | `ReleaseNotesTextTests`, `UpdatesViewModelTests`, view test with a fake update (each with a plant red); capture `update-notes-dark` |
| 174 | Banner | With the sidebar and the companion's panel open at 1280 px, the connection banner squeezed its words into a sliver beside three buttons | Below 760 px of banner the buttons go under the words, at the right | View test at 1000 and 1600 px (the buttons always beside planted: the words got 265 px, red); capture `banner-1000` |
| 175 | Companion | *Elsewhere kept* named agents and providers where the panel offers neither | Shown only where an agent or a provider can be a brain (`OffersOthers`) | Unit test (always shown planted, red) |
| 176 | Settings | The font-size box's arrows were the theme's "Increase"/"Decrease" in English for a screen reader in every language (checked in French, 2026-12-14) | Named *Larger*/*Smaller* in the person's language, with a tooltip (`SettingsView.NameArrows`); the *Browse* picker for `hc` titled from the translations | View test in French (naming left out planted, red) |
| 177 | Onboarding (design 19 §4 D) | Nothing said what a row's state icon is, where the palette is, or that closing a pane leaves its program running | Three one-time tips in a flyout with *Got it*, one a run; the states tip beside the row (anchored on the icon it covered the row's dot; anchored on the row it sits over the panes), with padding inside the theme's bare presenter | View test, capture `tip-states-dark` (wrong words and *Got it* not closing planted, red); unit tests (four plants, red) |
| 178 | Theme and language menus | Row 105 said the theme in use was checked, but the theme package draws no mark for a checked menu item that has an icon: all four themes (and every language) looked the same | A check after the chosen item's words, in the accent colour (`MenuItem:checked` in `PeguStyles`); its glyph stays | View test in dark, light and high contrast: each glyph before its words, the check on the chosen item alone (the style turned off planted, red), and the same on the language menu; captures `theme-menu-*`; seen on Linux (2026-12-14, test VM): the check on *Dark*, moved to *Light* once chosen, and on the language menu's *Same as the system* |
| 179 | Onboarding (design 19 §4 A) | A first run's empty area said only *No terminal shown* and *New terminal* | A *Get started* card under it: each step an empty circle, then the accent's tick and no button once done, its button level with the step's first line; *Don't show again* at the right; the palette opens the same card as a dialog, and *Show me* each state's pixel icon, word and meaning | View test, captures `get-started-dark`, `get-started-states-dark` (*Show me* unwired planted, red); seen live 2026-12-14 on a scratch core in Portuguese: steps 1–3 ticked by a terminal, a restart and a printed report |
| 180 | Agents asking to look (design 21 §5) | An agent had no way to ask for the person; it could only change its state | Under the notice, one paper card per ask: "*helper* asks you to look", the agent's note in caption type below, *Show* and *Dismiss* as text buttons; the card's name says both for a screen reader; nothing takes focus | `MainView.axaml` (`AskList`), `AskNotice`; view test `An_agents_ask_shows_…` |
| 181 | Settings › Agents, the skill (design 21 §10) | Teaching an agent Peguwire had no place | Under each agent's row, a caption line *Peguwire skill · state* with its file, and *Teach…*/*Update…* (outlined) or *Remove* (text) in the row's own columns; shown only for an agent that reads skills and is on that computer (a not-found row stays one line); *Teach all…* (outlined) under the computer's name; the confirmation is the setup's dialog with *Teach* as its button; the skill's *Remove* is named "Remove the Peguwire skill" for a screen reader | `SettingsView.axaml`, `AgentSetupViewModel`; view test `The_agents_tab_lists_…` (Teach bound to Remove planted: red; the line on every row planted: red); captures `settings-agents-teach-dark`, `teach-confirm-dark` |
| 182 | Pasture, a yard's fence (owner: "I dislike the fence not connecting on the corners") | Every corner was a whole rail tile: its rails ran past the corner post, and the side posts stopped a pixel under the top rail | A corner is an L made of the tiles' own pixels: the rail only on the yard's side of its post (columns 6 to 10), and the side's post carried on to it; the side posts start a cell down and the last ends exactly at the bottom rail, whatever the yard's height | `HutYard.Rail`, `HutYard.SidePosts`, `PastureScene.DrawPart`; view test `A_yards_fence_meets_at_its_corners_…` (full rails at the corners planted: red; the old side posts planted: red); captures compared, `pasture-native-cutaway-1120-dark` |
| 183 | Pasture, a farm's rooms (owner: "why the houses … some are different?", "optimize space between workspaces") | A farm's rooms each took half its width, the second pinned to the middle; a third and later room took a row to itself with a thatched hut, so a hut changed with a workspace's place in the list | The rooms flow side by side, half a fence tile apart (`RoomGap`), wrapping only where the farm's width ends (supersedes row 170's lone room spanning both columns: a lone room now simply stands at the left); every hut on a farm is its computer's, windowed here and timber on another (`HutFor`), the thatched one unused | `ValleyCutawayView` (`_rooms` a `WrapPanel`, `HutFor`); view test `Cutaway_anchors_live_agents_to_rooms_…` (the old 5 px gap planted: red; one hut for every computer planted: red); capture `pasture-native-cutaway-1120-dark` |
| 184 | New terminal, the folder (owner: "when opening a terminal, the folder should be the first input seen"; "before the shell and after the dropdowns") | The folder sat below the program and the administrator box, and the keyboard started on the computer or workspace | The folder section moved between the dropdowns (computer, workspace) and *Program*; it has the keyboard when the dialog opens (class `first-field`, which `DialogFocus.FirstField` prefers; on a touch screen the card keeps the focus, as before) | view test `New_terminal_opens_on_its_folder` (two computers: focus on the folder, both dropdowns above it, the program choice below); red with the class ignored and with the section back in its old place |
| 185 | New terminal, *Run as administrator* (owner: "execute as admin is only for shell so it should be under the shell option") | The box stood alone below both program choices, as if it applied to an agent too (it was only disabled there) | The box and its note sit under *Shell*, indented as the command box, and hide with *Agent*; still disabled while a command is typed | view test `Run_as_administrator_sits_under_the_shell_choice` (between Shell and Agent, hidden with Agent); red with the box always shown and with it back in its old place |
| 186 | Updates, the ready line (owner: "the buttons take much space and the 'version is ready' is squished to the left") | *What's new* and *Restart to update* were text buttons on the line's right, leaving the words a narrow wrapped column | The words take the sidebar's width; under them two icon buttons side by side, *What's new* (`NewBox`) then the apply icon by how the head applies (`UpdatesViewModel.ApplyIcon`: restart, download, refresh, store), their words as tooltip and name. The phrase is not the button: there are two actions, and the restart detaches every pane, so it stays a deliberate target | view test `A_ready_update_says_so_across_the_sidebar_with_its_two_icons_under_the_words` (red with the words beside the icons and with the icons stacked), `UpdatesViewModelTests.The_apply_icon_shows_how_this_head_applies_an_update` (red with a wrong glyph); capture `update-ready-dark` |
| 187 | Theme and language menus (theme 1.2.2) | Row 178's check after the words was Peguwire's own, added because the theme drew no mark; theme package 1.2.2 draws its own, so the chosen row showed two | Peguwire's check style removed: each row ends in the theme's round mark, filled on the one in use | View tests count every mark on a row (two before the removal, red; one after); capture `theme-menu-dark` shows the filled mark on *Dark* (2026-12-22) |
| 188 | Every view and dialog (workspace rule "icons first", 2026-12-22, D96) | 47 buttons in eight views and 53 built in code (27 of them through the pairing dialogs' helper) were words alone | A common action is an icon button with its words as tooltip and name (*Browse* a folder, *Remove*, *Dismiss*, the companion's *Settings*); every other button leads with an icon beside its label, the theme's `start-icon` (`DialogParts.WithIcon` in code, which also names it; a confirmation takes its action's icon). Left as words: the touch key row's *Esc*, *Tab* and *Shift+Tab* caps (a key's name is what it says), a suggested question in the companion and an address to pick in *Get access* (the button is the item itself) | `IconTests.No_button_is_words_alone` (one XAML button and two in code planted back to words: red); view tests find a button by its words, text or name; captures `ask-link-dark`, `fresh-confirm-dark`, `settings-agents-dark`, `template-editor-high-contrast` |
| 189 | Rows, mail between agents (design 35 §4 item 3, D84) | Nothing showed that another agent had left a terminal a message | An envelope with the count beside the state on a live terminal's row, in the sidebar and among the agents, in the secondary text colour; "2 messages waiting" its tooltip, in the row's tooltip and in its spoken name; never a message's words | `MailStoreTests` (roles, ended terminals and expiry, the row's words: five plants red), view test `Waiting_mail_is_a_count_on_the_row_…` (the mark always shown planted: red); capture `waiting-mail-dark` |
| 190 | The asks notice, a handed command (design 35 §4 item 4, D85) | An agent's "run this" lived only in its terminal's scrollback | "*lead* hands you a command to run", the command word for word in the monospace font and selectable, "Peguwire never runs it" in the caption style, and a copy icon button (tooltip and name *Copy command*) before *Show* and *Dismiss*; copying keeps the notice | `HandedCommandTests`, the view test's command part (the copy button hidden planted: red); captures `ask-command-dark` and a running window (Portuguese). At small size `--` looked like a long dash; zoomed, the glyphs are two hyphens, unchanged |
| 191 | Sidebar, a computer not connected (D99) | With a node per computer, one not connected stayed in the tree, greyed, among the connected ones | It leaves the tree in either look and waits under *Computers* below it, with why and its reconnect icon; back in the tree once connected | `MachineRegistryTests` (one not connected kept in the tree planted: red), `SeveralComputersTests`, the view test's drop step; capture `computers-away-dark` |
| 192 | Sidebar, where a computer not connected waits (D99) | 0.10.5 listed it in a *Computers* pane of its own, under the agents: a second pane beside *Machines* | One *Machines* pane: the core's machines, then the computers not connected, each with its reconnect; its heading counts both | `MachineRegistryTests` (the heading leaving the computers out planted: red), the view test (the pane showing only for the core's machines, and its list of computers dropped, planted: red); capture `computers-away-dark` |
| 193 | Pasture, a phone or a page paired with no computer (D107) | A "This computer · Offline" house with *Reconnect*; then, with no farm, a plain dark area | The usual meadow, empty, with one line (*Pair a computer to see its farms here.*) and the banner's pair button on a card; High Contrast shows the card alone. Gone once a computer is paired | View tests `An_unpaired_pasture_…` (no hint added planted: red; the button without its command planted: red) and `A_pasture_with_no_way_to_a_core_…` (the hint shown with nothing to pair planted: red); captures `pasture-unpaired-1100-dark`, `pasture-unpaired-390-high-contrast` |
| 194 | Settings, a field scrolled half out of its scroll area | Its keyboard focus ring drew over the dialog's title (seen on a page at 400 px, 2026-12-24): the theme's ring, drawn outside its control, was clipped by nothing | The ring stops at the scroll area's edge and still draws inside it: the theme (1.2.4) clips it to the scroll viewers round its control | View test `A_focus_ring_scrolled_half_out_…` (the theme back at 1.2.3 planted: red); capture `settings-focus-ring-scrolled` |
| 195 | A list or menu row with keyboard focus | With the theme at 1.2.4 the ring, drawn outside the row and clipped by the list round it, kept only its bottom stroke (2026-12-27) | The theme (1.2.5) draws a row's ring inside the row, all four sides | View tests `A_list_rows_focus_ring_…` and `A_menu_rows_focus_ring_…` (the theme back at 1.2.4 planted: red, no top stroke; the ring off planted: red); captures `list-row-focus-ring`, `menu-row-focus-ring`. Each side is checked against the same focus with the ring off (`FiliFocusRing` False), since the focus tint alone also changes the row's edges |
| 196 | A sidebar (tree) row with keyboard focus | With the theme at 1.2.5 a tree row's ring kept no top stroke, as a list row's had (2026-12-27) | The theme (1.2.6) draws a tree row's ring inside the row, all four sides | View test `A_tree_rows_focus_ring_…` (the theme back at 1.2.5 planted: red, no top stroke; the ring off planted: red); capture `tree-row-focus-ring` |

## Unresolved
- **The drawn title bar at another display scale** (say 150%): unverified. The 150 px kept for the
  caption buttons is measured at this machine's scale only. The rest of the title bar passed by
  hand (Pass 14). macOS and Linux still use the system title bar.
- **Terminal colours (decided 2026-11-09, owner):** terminals keep their own colour selection and do
  not follow the app theme. A workspace sets its colours from the sidebar menu or the palette. In
  the light theme that leaves a dark block, which is intended. Every scheme the control ships
  (Campbell, One Half Dark, Solarized Dark) is dark.
- **Palette keys unverified** in these passes (arrows, Enter, Escape): they need a keyboard. The
  floating label over a filled query box is the theme's text-box look, kept.
- **Not seen yet:** the *system* theme following the OS and macOS rendering. Narrator was run once
  by the owner (Pass 30, three fixes not yet heard again); Orca never; what a reader is told is
  tested (Pass 29).
- The reported `msg` did not reach the core from the scratch program used here (its OSC syntax),
  so the detail line's message is covered by a unit test only.

## Next priorities

1. (Done in Pass 15 except the lone pane's header, which is the owner's call.)
2. (Done in Pass 16: one-line rows, ages.)
3. (Done in Pass 17: one *Layout* menu.)
3a. From the second comparison: highlight the focused pane's agent in *Agents*; a tinted canvas
    behind the pane cards (a colour choice, so shown to the owner first). (Done: the highlight in
    Pass 22, row 90; the canvas with design 18's UI-017 in Passes 22–24.)
4. The drawn title bar at a second display scale (the rest passed by hand, Pass 14). Linux keeps
   the system title bar (Pass 13); macOS needs a Mac.
5. An app icon: the Xfce taskbar shows a generic one (also left in M6, for the owner). (Done: the
   approved icon ships since 0.3.0, `Assets/fili-icon.png`.)
