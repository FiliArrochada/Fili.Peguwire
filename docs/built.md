# What Peguwire does today

Every feature that is built, as of 2026-12-04 (`master`, v0.5.0). For each: what it does for
the person, where it lives, how we know it works, which docs describe it, which release shipped it and
what it does not do. What is left to build is in [plan.md](plan.md); how the docs fit together is in
[README.md](README.md).

*Shipped* names the first release that carried a feature (pages in [versions/](versions/README.md));
**next** means on `master` and listed in [unreleased.md](versions/unreleased.md). Paths are under
`src/Fili.Peguwire/` unless they name another project. Tests are classes in `tst/Fili.Peguwire.CoreTests` (the UI-free
libraries alone, C12) or `tst/Fili.Peguwire.UnitTests` (what needs the GUI, a transport or the command),
unless marked *view test* (`tst/Fili.Peguwire.ViewTests`, the real views on Avalonia's headless
platform). *Seen live* records where a person or a live run saw it work.

**Tests overall:** 938 unit test methods (798 facts, 140 theories) in 125 classes, and 58 view tests
(45 facts, 13 theories), as of 2026-12-04. A theory runs once per case, so a full run reports more
(1,342 green on 2026-12-02). CI runs both on Windows and Linux for every push to `master`.

**Mutation testing** (Stryker.NET from `tst/Fili.Peguwire.CoreTests`, its `stryker-config.json`; logging
and `ConfigureAwait` calls left out; run on a Linux test server, one library at a time). The floor,
`thresholds.break`, is 65: the lowest of the three, rounded down to 5, as one config serves them
(`low` 65, as Stryker refuses one below the floor; `high` 80).

| Library | Commit | Date | Score | Killed (with timeouts) | Survived | No coverage |
|---|---|---|---|---|---|---|
| `Fili.Peguwire.Layout` | `2529222` | 2026-12-27 | 84.73% | 516 | 87 | 6 |
| `Fili.Peguwire.Agents` | `2529222` | 2026-12-27 | 93.18% | 437 | 26 | 6 |
| `Fili.Peguwire` | `d7562eb` | 2026-12-28 | 72.50% | 6840 | 1841 | 754 |

Layout rose from 74.71% at `26ff760` and 76.86% at `4528ba1` with the tests that followed: `MailDocument` from
59.4% to 94.4%, `LayoutPlanner` from 65.7% to 78.6%, `SplitLayout` from 71.2% to 90.6%; its weakest files are now
`PaneRef` 76.9%, `TerminalRoles` 78.4%, `LayoutPlanner` 78.6% and `AsksDocument` 82.4%, and `WorkspaceDocument`
82.8% holds the most survivors (39). Agents rose from 91.47% at `a41adf1`: `ProjectId` from 56.2% to 81.2%,
`Lenient` from 73.1% to 96.2%; its weakest are now `SessionIds` and `HistoryDocument` 76.9%, and `AgentSessions`
87.9% holds most of its survivors (20); `AgentKinds` and `Origins` 100%. `Fili.Peguwire` rose from 64.41% at
`adebed9`: `PastureBleat` from 12.7% to 96.4%, `ValleyResearch` from 2.4% to 88.1%, `AppCompanionData` from 0% to
93.3%, `TerminalActions` from 23.4% to 87.2%, `ComputersViewModel` from 9.5% to 81.0%, and on to 72.50% at
`d7562eb` from 68.35% at `2529222`: `SetupPlans` from 71.3% to 84.9%, `MainViewModel` from 40.7% to 47.8%. Its lowest
are still the view models only a running app reaches: `MainViewModel` 47.8% (309 survivors, 189 not covered),
`AgentSetupViewModel` 48.1%, `CompanionViewModel` 50.2%, `PlatformDefaults` 59.1% (what each OS asks, read only on
that OS) and `ConnectionViewModel` 61.5%.

The board's files (design 38) were run on their own at `04f68a5` on this PC (`--since:05d5752`, `--mutate` on the
files the board changed). The reporter's six scored 76.14% (1,123 killed, 249 survived, 103 not covered), up from
48.98% before its tests moved to CoreTests (C15): `LayoutVerbs.Board` 98.7%, `LayoutVerbs.Wait` 96.6%,
`McpLayout` 74.4%, `LayoutVerbs` 68.2%, `LayoutVerbs.Mail` 62.0% and `LayoutCore` 25.0%. The companion's
`CompanionTools` scored 66.2% and `CompanionData` 100%; to reach them, CoreTests now names `Fili.Peguwire.Companion`
directly. In the app library, `BoardViewModel` scored 91.7% and `BoardStore` 33.3%. Tests then followed for what
`LayoutVerbs.Mail`, `LayoutCore` and `BoardStore` left alive: mail's refusals, answers, senders, clashes and a newer
build's mail; the core's clashes and refusals over a real connection; and the store's re-read filter and failed read.
`LayoutCore`'s wait loop and six stores' following of their connection (board, mail, asks, flock, saved
templates, layout) were then tested over `ScriptedCore`, which now serves a subscription and sends events.
A second `--since` run at `e09cae0` (2026-12-28, `--mutate` only) showed those tests at work. `LayoutVerbs.Mail`
and `LayoutCore` together scored 94.79% (200 killed, 10 survived, 1 not covered): `LayoutVerbs.Mail` 95.2% and
`LayoutCore` 91.7%. In the app library the seven stores' files scored 84.18% (279 killed, 3 timeouts, 38 survived,
15 not covered): `ComputerLinks` 95.9%, `BoardStore` 90.5%, `MailStore` 84.6%, `AsksStore` 79.6%,
`WorkspaceStore` 72.2%, `FlockStore` 69.2% and `SavedTemplatesStore` 61.1%. Tests then followed for what those four
left alive. Each store is now checked on the logger it is given and the names it logs under, and on listeners that
leave. Saved templates are checked on a lost core told on the UI thread, a sync's first call and its one watch per
copy. The flock is re-read only for a newer flock. The layout's `Clear` is checked on telling at once, an empty pane
logged only when it fails, a document that is not a layout replaced, and a conflict over a real connection. An ask
another viewer cleared first is dropped here too. A run on those four files at `7f303ab` scored 87.32% (121 killed, 3
timeouts, 12 survived, 6 not covered): `SavedTemplatesStore` 88.9%, `AsksStore` 88.6%, `FlockStore` 88.5% and
`WorkspaceStore` 83.3%.

Leases and the person's questions (design 39) were run at `e15c2ba` on this PC (2026-12-29, `--since:449a732`,
`--mutate` on their files). In the layout library, 93.53% (188 killed, 13 survived): `MailDocument` 94.4%,
`LeasesDocument` 93.5% and `AsksDocument` 93.1%. In the command, 88.13% (400 killed with 1 timeout, 35 survived):
`LayoutVerbs.Mail` 93.8%, `LayoutVerbs.Ask` 92.6%, `LayoutVerbs.Lease` 83.7%, `FreeMemory` 77.8% (each branch runs only
on its own OS) and `AskedQuestions` 73.5%. In the app library, 85.12% (143 killed, 13 survived): `AskList` 95.7%,
`AskNotice` 93.7%, `MailStore` 76.9% and `LeasesStore` 47.4%. Tests then followed for what those last three left
alive: the leases' store following its connection (`StoresFollowTheirCoreTests`); the asked-question files kept per
terminal under a safe name and replaced by a later question; and an answer sent again over another viewer's write,
given up after its retries with the gate left open.

The Linux runs never take a Windows branch, so the files with one ran on this PC on 2026-12-27, one file a
run, each kill checked to come from that file's own tests; then again with the tests written for what survived:

| File | First run (`3d0fc77`) | With the new tests | Survived after | Tests that reach it |
|---|---|---|---|---|
| `Common/FileSwap.cs` | 95.24% | 100.00% | 0 | CoreTests |
| `Common/FileLoggerProvider.cs` | 75.00% | 86.54% | 3 | CoreTests |
| `Common/SingleInstance.cs` | 66.67% | 69.23% | 10 | CoreTests |
| `Pasture/BleatFile.cs` | 63.16% | 68.42% | 1 | CoreTests |
| `UserOnlyFolder.cs` (companion) | 62.00% | 62.00% | 19 | UnitTests' `ContainmentTests`, `CopilotTests`, `SelfTestTests` |
| `AgentTree.cs` (companion) | 32.26% | 32.26%; 27.27% from CoreTests alone | 21 | the same; CoreTests' `AgentTreeTests` |

The two companion files ran from UnitTests (only tests that start the `peguwire` command reach them); from
CoreTests they first scored 0% with nothing covered, a broken run. The survivors that were real gaps got tests:
a log rolled twice, a file exactly at its size, a log held open by a reader, a short account name or home,
the home in another case on Windows; a copy left half done; a sound file a player still holds; the next start
answering once the first ends, and a caller that says nothing or something else; and the agent's grandchild
ended with its tree (each failed on its planted bug). What survives is the Linux branch (file modes, the
process group), resources left undisposed, and the job's own kill-on-close, which ends the tree whether or not
it is terminated first. `UserOnlyFolder`'s two path tables and `AgentTree`'s spawn queue and thread are
static, built once per test process, so each has its own `// Stryker disable all` line.

**Contents:** [Herdr Core and the connection](#herdr-core-and-the-connection) ·
[Terminals, panes and workspaces](#terminals-panes-and-workspaces) ·
[Look, accessibility and input](#look-accessibility-and-input) ·
[Several computers and pairing](#several-computers-and-pairing) · [Agents](#agents) ·
[The Pasture](#the-pasture) · [Platforms](#platforms) ·
[Settings, updates and releases](#settings-updates-and-releases) · [The user guide](#the-user-guide)

---

## Herdr Core and the connection

### Connecting to Herdr Core
- **Does:** finds this computer's core (its pipe or socket, else `hc connect`), shows its state in a
  banner (connecting, connected, reconnecting, stopped, not installed, incompatible) and reconnects
  after a loss. It never starts a core someone stopped unless the person presses *Start Herdr Core*.
  With no `hc`: *Install instructions*, *Choose hc…*, *Retry*. A line silent for 45 s counts as lost.
  A failed command says why in words. A core whose programs stop when its user logs out says so, with
  the `loginctl enable-linger` command.
- **Code:** the `HerdrNet` package (`ConnectionSupervisor`, `TerminalMirror`); `Connection/ConnectionViewModel.cs`,
  `MachineFactory.cs`, `CommandFailure.cs`, `LogoutNotes.cs`. Tests: `CommandLineTests`,
  `CoreElsewhereTests`, `ConnectionSettingsTests`, `RemoteConnectionViewModelTests` (file
  `Connection/RemoteTests.cs`), `CommandFailureTests`, `UnreachableTests`, `ChooseHcTests`, `LoggedCarrierTests`.
- **Docs:** design 04 §2, §4; ADR-0001, 0002, 0003, 0009.
- **Shipped:** 0.1.0; failures in words 0.4.0.
- **Limits:** a cut under 45 s goes unnoticed (by design). A chosen `hc` is checked by name and
  existence only. Never tried over a real WAN (only `tc netem` in a VM, 2026-11-15).

## Terminals, panes and workspaces

### Terminal list and states
- **Does:** the sidebar lists every terminal with the state its program reported (working, needs you,
  done, idle, no status, ended), progress, unread mark and pin. Ended ones are struck through. Status
  comes only from OSC 7501 reports and the `herdr.seen`/`herdr.pinned` labels, never guessed.
- **Code:** `Terminals/TerminalListViewModel.cs`, `TerminalItemViewModel.cs`, `TerminalDisplayRules.cs`,
  `NeedsYouOrder.cs`. Tests: `TerminalDisplayRulesTests`, `TerminalListViewModelTests`.
- **Docs:** ADR-0007; guide 02.
- **Shipped:** 0.1.0; struck-through names and counts per group 0.1.2.

### Panes: showing and typing into a terminal
- **Does:** a pane attaches at its measured size, shows the earlier screen and sends keys, the
  control's replies, focus and size as separate frames. Floods stay responsive. Closing a pane, the
  window or switching workspace only detaches, and frees the terminal control with its scrollback and
  drawing caches (`ITerminalView.DisposeAsync`). A terminal another viewer resized fits again once you
  type or click in it. Each terminal can have its own colours and font size (row menu), over its
  workspace's and Settings'.
- **Code:** `TerminalPane/TerminalSession.cs`, `DevolutionsTerminalView.cs`, `TerminalPaneViewModel.cs`.
  Tests: mostly indirect (fake views in `MainViewModelTests`); `LastScreenBytes` in
  `TerminalListViewModelTests`; a view test that the control's answer to a query is a reply, not typing;
  `TerminalSessionFrameTests` (against `ScriptedCore`, an in-memory core): each input in its frame
  kind, credit only once the view took the bytes, and a closed pane's view freed after its detach;
  view tests that a closed control leaves memory and a late start never revives it.
- **Docs:** design 04 §3; ADR-0004, 0005, 0008.
- **Shipped:** 0.1.0; refit-on-type, per-terminal colours and font size (10 pt, 9 pt on a phone) 0.1.2.
- **Limits:** IME never tried. Emoji width can drift.

### Workspaces and split layouts
- **Does:** workspaces group terminals in the sidebar; each has one split layout stored in core
  document `peguwire`, so every viewer of that core sees the same layout. Split any pane right or down,
  up to 8 panes; drag dividers live (double-click resets); drag a terminal from the sidebar or a pane
  title onto a pane (middle swaps, an edge splits) or onto the sidebar (moves it between workspaces; a
  drag held at the list's edge scrolls it). The palette offers layout presets (one pane, two side by
  side, two stacked, two by two) and *Wider*/*Narrower*/*Taller*/*Shorter*. Opening a terminal splits
  the focused pane rather than replacing one. A terminal in no workspace opens on its own. A
  workspace's menu renames, recolours or removes it (its terminals become unassigned; nothing ends).
  A layout written by a newer Peguwire is shown read-only. Which workspace shows is per device.
- **Membership:** a workspace's split holds only its own terminals: a terminal in no workspace dropped
  into its panes joins it (`JoinIfLooseAsync`), and leaving a workspace empties its pane there
  (`MoveToWorkspaceAsync`). A terminal in no workspace, or another computer's, opens on its own
  (`ShowLoose`): one pane outside every workspace, never stored (`IsLoose`); the workspace on screen
  comes back when that pane closes, a workspace opens or the terminal joins one.
- **Sidebar drop:** a terminal dropped on the sidebar goes where it lands (`MainViewModel.SidebarDropTarget`):
  on a workspace or a terminal in it, into that workspace; on a terminal in no workspace or the empty
  area, out of its workspace. Never across computers; where it already is, nothing is sent. The drop
  sets the group, never the place in it: the list keeps its own order (pinned, live, then by number),
  so a drag outlines the whole destination (`DropHighlight`), with no drop zone and no message (owner).
  The moved row is scrolled to and marked (`justMoved`), not selected. A drag held at the list's edge
  scrolls it (`ScrollWhileDragging`); the row under a drag is hit-tested at the pointer, as the
  event's source is stale once the list has scrolled.
- **Splitting and dividers:** with every pane full, `LayoutPlanner.Place` splits the focused pane along
  its longer side (`PaneAreaAspect`, set by the view); only a lone pane is replaced, and at `MaxPanes`
  the focused one, with a notice. A dragged divider leaves `Dividers` alone until it is let go and
  stored. A double-click resets a divider to the middle (`SplitNode.DefaultRatio`) or the sidebar to
  its default width; the sidebar's width is `settings.json` `SidebarWidth`, within `SidebarWidths`.
- **Code:** `Workspaces/` (`WorkspaceDocument`, `WorkspaceStore`, `LayoutPlanner`, `SplitLayout`,
  `WorkspaceTreeViewModel`, `PaneRef`), `Shell/UnitPanel.cs`, `PaneSlotViewModel.cs`, `MainViewModel`;
  the sidebar's edge `Shell/SidebarGripDrag.cs`, the dividers `Shell/DividerDrag.cs`, the tree's keys,
  presses, menus and open rows `Shell/SidebarTreeRows.cs`, its folds `Shell/SidebarFolds.cs`.
  Tests: `WorkspaceDocumentTests`, `WorkspaceStoreTests`, `LayoutPlannerTests`, `SplitLayoutTests`,
  `WorkspaceTreeViewModelTests`, `MainViewModelTests`; view tests (sidebar drag, edge scroll, divider drag,
  the sidebar's edge, the dividers, the tree's rows and the folds, each in the main view and on its own).
- **Docs:** ADR-0006, 0012, 0018; guide 04.
- **Shipped:** 0.1.0; live divider drag and split-instead-of-replace 0.1.1; a terminal in no workspace
  on its own 0.1.2.
- **Limits:** a second workspace tab saved by a build older than ADR-0018 is kept but never shown.
  Seen live on a scratch core (2026-11-09); drags tried by the owner with a mouse, never with a screen
  reader. The terminal control takes every drag over it, so the pane grid listens to handled drag
  events too, leaving a drag that is not a terminal to the control (2026-12-14; before, a drop on a
  pane showing a terminal did nothing; a view test with a stand-in that takes drags).

### Terminal tabs in a pane
- **Does:** a pane can hold several terminals as tabs; a hidden tab still shows its state and unread
  mark. Drop a row on a pane's title or use *Open as tab*; Ctrl+PageDown/PageUp and Alt+1–9 switch. At
  8 panes new terminals stack on the focused pane. A tab dragged to another pane leaves its own,
  which keeps the rest; in that pane's middle it joins its tabs (owner, 2026-12-14)
  (`MainViewModel.Drop`; the press in `TerminalDrag.OnPaneTitlePressed`).
- **Code:** `WorkspaceDocument` (`stacks`, `StackAt`, `AddToPane`, `ShowInPane`, `CloseInPane`).
  Tests: `PaneTabsTests`, a view test.
- **Docs:** ADR-0020; guide 04.
- **Shipped:** 0.1.2.
- **Limits:** a single tab cannot be dragged to another pane. Seen live on Linux (2026-12-14, test VM:
  onto a title, an empty pane, a pane's middle and its edge).

### Names, pin, keep, read and unread
- **Does:** rename a terminal (blank restores), pin it to the top, *Keep after loss*, mark read at once
  (Ctrl+Shift+R) or after 1 s of keyboard focus in the active window. A pane merely visible stays unread.
  *Copy address* in the row menu.
- **Code:** `Terminals/SeenTracker.cs`; names in the layout document's `names`. Tests: `SeenTrackerTests`,
  `RenameAndKeepTests`.
- **Docs:** ADR-0007, 0017.
- **Shipped:** 0.1.0.
- **Limits:** names are Peguwire's only: the core cannot rename, so other clients don't see them.

### End, remove, Start again
- **Does:** *End terminal…*, *Remove from list…* and *End and remove* only through a confirmation.
  *Start again* restarts an ended terminal's command in the same folder, name, workspace and pane,
  resumes a Claude conversation by id, and removes the ended record once the new one runs. A
  workspace's menu restarts all its ended terminals. A failed start leaves the ended record. An agent
  whose session was never recorded is not started again (design 32 §6): an ended terminal that
  reported (OSC 7501) with no command recorded, or whose recorded command names no session
  (`ResumesNothing`), has *Start again* greyed out in its menu with the reason as its tooltip, and a
  press anywhere else (the pane's note, the Pasture, a workspace's *Start all again*) starts nothing
  and says why (`NotResumable`). A program no agent reported in starts again as it was.
- **After a restart** (design 36 §5, D91; built 2026-12-22): when two or more of a computer's
  terminals ended in a restart (`reason` `stopped_by_restart` or `host_shutdown`), the window says so
  once, under the notice ("3 terminals ended when this computer restarted", another computer by its
  name), with *Start them again…* and *Dismiss*. The confirmation lists each, the reason in place of
  the name for one that cannot resume; on a yes, *Start again* runs for each that can, as from its own
  menu (`RebootedOffer`, `MainViewModel.ReviewRebootedAsync`). Offered once per computer while the
  window runs; each row's own *Start again* stays.
- **Removal watch:** every removal Peguwire sends is told to that computer's `RemovalWatch` first
  (`TerminalLifecycle.RemoveOnAsync`), and kill and rm are logged at warning level
  (`CoreTerminalActions.Destructive`), so the default log always has them. A row that leaves the list
  with no removal from Peguwire (`TerminalListViewModel.Gone`) is logged, and two or more within
  `RemovalWatch.Burst` (5 s) are said in a notice. The watch only reports; it never changes what is
  removed. It was added after ended terminals vanished from a rebooted computer's core (owner,
  2026-12-11), never reproduced.
- **Which program to start again:** on Windows the core's `foreground` is always the shell and its
  `cwd` the folder at the last prompt, so what an agent ran comes from the processes under the shell on
  this computer (`ILocalProcesses`). A Claude is recorded as `--resume <id>` (`ClaudeSessions`): first
  from `sessions\<pid>.json` in its `CLAUDE_CONFIG_DIR` (else `~\.claude`), trusted only when its
  `procStart` is the process's creation time; else from `CLAUDE_CODE_SESSION_ID`, which Claude gives
  the programs it starts (the newest says the conversation). This computer's terminals are looked at
  again every 30 s at a sync (`RecheckEvery`). A plain `claude` keeps a recorded id only while it is
  the same process. Those two variables are the only ones the reader keeps. What `AgentPrograms` keeps per
  terminal (its last report and conversation, when it was last looked at, the Claude seen in it) is
  dropped at the sync where that terminal is no longer listed (2026-12-29): a core reuses addresses, so a
  new terminal there is never taken for the one that left, and a long-open window does not grow with every
  terminal it has seen.
- **Code:** `Terminals/TerminalActions.cs`, `Terminals/RemovalWatch.cs`, `Shell/TerminalLifecycle.cs` (`EndConfirmedAsync`, `RemoveConfirmedAsync`,
  `StartAgainCoreAsync`), `Shell/RebootedOffer.cs`, `Common/ClaudeSessions.cs`, Desktop `WindowsLocalProcesses.cs`. Tests:
  `MainViewModelTests`, `AgentProgramTests`, `ForgetTerminalTests`; view test
  `After_a_restart_the_window_offers_once_to_start_its_terminals_again`.
- **Docs:** ADR-0009; design 22 §A, D22.
- **Shipped:** end/remove 0.1.0; *End and remove* and Start again 0.1.2; the right Claude conversation
  and tidy-up 0.3.0; unsafe command lines refused 0.4.0; a reused address recorded afresh 0.11.0.
- **Resume:** one row per agent, each in its `AgentKind` in `Fili.Peguwire.Agents/AgentKinds.cs` with its
  id shape, what its reporter counts and its comparison colour (2026-12-24, design patterns P2), and read
  through `AgentSessions.cs` (moved from the app on 2026-12-22, so `peguwire again` shares it; Claude, Copilot, Gemini, Codex, OpenCode,
  Kilo, Qwen, Droid, Grok, Kimi, Vibe, Cursor, Kiro, Pi, Junie, Goose, OpenHands, Hermes, Cline, Reasonix, Antigravity) says how its command line resumes, what *Start fresh*
  drops and how it takes a first prompt; `Fili.Peguwire.Agents/SessionIds` takes only each agent's
  exact id shape. An agent run under an interpreter is known by its package folder or npm's bin link
  (`node …/bin/gemini`). A terminal whose own program is the agent is recorded by the command it was
  started with (not the process under it, its renamed title or a missing foreground) and started
  again directly, never typed into (`RunsItself`, `ResumesNothing`, both on argv alone). A session the agent reported since replaces the
  one its command line named; a Gemini session counts only once a model answered in it. Tests:
  `AgentSessionsTests`, `AgentKindsTests`, `StartFreshTests`, `AgentProgramTests`.
- **Limits:** only those fourteen agents resume; design 32 covers the rest. All but Claude and Copilot
  were resumed live through *Start again* on Linux (design 32 §5, 2026-12-12). On another computer
  the command falls back to the reporting agent's name in the shell's folder.

### New terminal and templates
- **Does:** start a shell, an agent or a command, with folder (always sent), name and workspace, on
  any computer. *Run as administrator* types `sudo`. **Agent** (design 33): one built-in template per
  row of `AgentSessions` (21 agents), those the computer has first (found as Settings › Agents finds
  them); options as typed; a first task for the 15 proved to take one and stay open
  (`AgentRow.PromptChecked`; design 33 §5.1 and §8.1: all but Kimi, Reasonix, Goose, Junie, Hermes
  and Cline). The line is built by
  `AgentStart.Plan`, quoted through `ShellCommand.CommandLine` for that computer's shell (cmd or sh),
  and shown before *Start*. A task the shell would read (a line break, a leading `-`, cmd's `"` `%` `!`)
  or too long for Windows (8000) is written first through the core (`file.write`, which makes the
  folder) to `.peguwire/task-<date>-<time>.md`, and the agent is asked to read it; nothing starts if that
  fails. The agent, options and folder last used per computer are this device's (`AgentStarts`).
  **Saved templates** (§4.5): name, description, agent, options, instructions, in core document
  `peguwire.templates` on every computer (`SavedTemplatesStore`, one per `Machine`), merged per id by
  `SavedTemplatesSync` (newer `updated` wins; at the same time a deletion, then the larger JSON, so
  every order of meeting gives one document). A deletion stays as a marker; a save is dated after the
  copy it replaces, so a slow clock cannot lose an edit. A copy a newer build wrote, or one this build
  cannot read, is shown but never written or spread. Instructions go before the task. Herdr Core's
  templates (hidden since 0.5.2, `sh -c` fails on Windows, herdr-core#245) are removed.
- **Code:** `NewTerminal/` (`AgentStart`, `NewTerminalViewModel`), `Templates/` (`SavedTemplates`,
  `SavedTemplatesStore`, `TemplateEditorViewModel`). Tests: `AgentStartTests`, `SavedTemplatesTests`,
  `SavedTemplatesSyncTests`, `TemplateEditorTests`, `DailyUseTests`; view test
  `An_agent_from_its_template_shows_the_line_it_runs_word_for_word`.
- **Docs:** guide 02 and 03; design 33.
- **Shipped:** dialog 0.1.0; run as administrator 0.1.2; template editor and task box 0.2.0; templates
  hidden 0.5.2; Agent and saved templates in the next version.
- **Limits:** Windows' `sudo` must be switched on (*Inline*) and asks on that computer's own screen.
  *Run as administrator* was never recorded live; New terminal from a phone was (BlueStacks,
  2026-11-13). Proved live on this PC (2026-12-12): Copilot started through cmd with a task file
  holding `%` and `;` and read it; saved templates kept in step across two scratch cores, a deletion
  made while one was away winning when it came back. The dialog itself was not driven live. A wrong
  clock on one computer can make an older edit win over a newer one made elsewhere.

### Palette, shortcuts, copy and paste
- **Does:** Ctrl+Shift+P opens the palette: *Go to* each terminal first, then every action (pin,
  layouts, *Pair…*, *Recent messages…*, *Check for updates*, *About*, *Compare agents*, *Show the
  Pasture*). App chords are taken before the terminal sees them, each needs Ctrl or Alt, and can be
  rebound or turned off in Settings (Cmd on macOS). Defaults: new terminal Ctrl+Shift+T; next needing
  you Ctrl+Shift+N (longest wait first); mark read Ctrl+Shift+R; split Alt+Shift+Plus/Minus; close pane
  Ctrl+Shift+W; focus moves Ctrl+Shift+arrows; tabs Ctrl+PageDown/PageUp, Alt+1–9; the sidebar
  Ctrl+Shift+E; the Pasture Ctrl+Shift+H. Ctrl+Shift+C/V copy and paste through the control; a
  multi-line or large paste asks first; *Copy selection as one line*.
- **Code:** `Shell/ChordMap.cs`, `CommandPaletteViewModel.cs`, `ClipboardAttempts.cs`,
  `MainViewModel.OpenPalette`. Tests: `ChordMapTests`, `CommandPaletteTests`, `ClipboardAttemptsTests`,
  `MainViewModelTests`; view tests (palette with focus nowhere, copy as one line).
- **Docs:** guide 08.
- **Shipped:** 0.1.0; next-needing-you order and one-line copy 0.3.0.
- **Limits:** a system-wide hotkey elsewhere can take Ctrl+Shift+P (rebind it). Linux clipboard never
  checked by hand. Palette keys never checked by hand.

## Look, accessibility and input

### Themes and tokens
- **Does:** Dark, Light, High Contrast and *system*, switched from the bar or Settings at once. One calm
  surface with pane cards; colour means a state or an identity only. Sizes, radii and the scrim are tokens.
- **Code:** `Themes/Tokens.axaml`, `Themes/PeguStyles.axaml`, `App.axaml`. Tests: view tests build the
  main view, every dialog and both pairing sides in Dark, Light and High Contrast; every view test fails
  on any Avalonia error; `MainViewModelTests` (theme menu).
- **Docs:** design 14 (passes 20, 24, 31), 18 §E.
- **Shipped:** 0.1.0.
- **Limits:** terminals stay dark in Light (owner's choice). *System* following the OS never seen live.
  Literal sizes left in a few views (listed in [plan.md](plan.md#terminals-and-look)).

### Identity colours
- **Does:** workspace tiles and computer badges use six identity hues, never a status colour.
- **Code:** `Shell/IdentityPalette.cs`, `MachineBadge`. Tests: `TouchAndIdentityTests` (4.5:1 contrast).
- **Docs:** design 14, 18 UI-010.
- **Shipped:** 0.1.0.

### State pictures and motion
- **Does:** each state is a 12-pixel picture with its own shape, drawn on whole screen pixels. The word
  is always the tooltip and the accessible name, and beside the picture in the pane header (`StateTag`
  alone in dense places, `StateTagWord` in the header). Icons in bars use `Button.icon small`. Only working
  and needs-you move, under three changes a second. Settings › Motion: as the system says / on / off.
- **Code:** `Icons/StateArt.cs`, `PixelIcon.cs`, `PixelMotion.cs`, `Common/PlatformDefaults.cs`
  (Windows and Linux motion settings; Android's through `HeadAllowsMotion`, set by its head). Every other icon is a Material `PathIcon`. Tests:
  `PixelArtTests`, `IconTests`.
- **Docs:** design 14 (passes 25–29).
- **Shipped:** 0.1.0.
- **Limits:** macOS and iOS motion settings are not read (motion on there); Android's never seen on a device.

### Screen readers
- **Does:** every button, picture, field, menu item, tree row and list has a name in words; rows say
  their state after the title; notices, the banner and pairing steps are live regions.
- **Code:** `AutomationProperties` in the views; `TerminalPaneViewModel.SetAccessibleName`. Tests: view
  tests fail on a nameless element (`PEGUWIRE_CAPTURE` writes `spoken-main.txt`).
- **Docs:** design 14 (passes 29–30).
- **Shipped:** 0.1.0.
- **Limits:** Narrator was run once (pass 30); its three fixes were never heard again. Orca never run.
  The terminal control itself gives a screen reader no text.

### Keyboard and focus
- **Does:** dialogs and the drawer take focus, cycle Tab and give it back; Esc closes them; first
  focus goes to the first field, or to one marked `first-field` (New terminal's folder, which sits
  after the computer and workspace and before the program; since 2026-12-16).
- **Code:** `Shell/DialogHost.cs` (`DialogFocus`), `DrawerHost`. Tests: view tests (Escape closes a
  dialog with focus anywhere, the pairing code's focus steps); `CommandPaletteTests` (arrows wrap,
  Enter runs).
- **Docs:** design 14 (passes 20–23, 30).
- **Shipped:** 0.1.0.
- **Limits:** first focus in the Settings window on the desktop not seen.

### Narrow screens and touch
- **Does:** under 760 px the sidebar is a drawer and one pane shows at a time (‹ n of m ›), without
  editing the shared layout. A finger press (or a phone) turns on touch density: 44 px buttons, 48 px
  rows, row ⋮ menus always shown, no drag from a touch press, long press opens the menu. On touch, a key
  row (Esc, Tab, ⇧Tab, Ctrl, Alt, arrows) sits above the on-screen keyboard; tapping the terminal brings
  the keyboard back; finger scrolling and long-press selection work in the terminal.
- **Code:** `Shell/MainView.axaml(.cs)` (`SetCompact`, `SetTouch`, `KeyRow`), `MainViewModel.OnePane`,
  `Shell/TouchKeys.cs`. Tests: `MainViewModelTests`, `TouchAndIdentityTests` (`TouchKeys`); view test
  of the narrow main view.
- **Docs:** design 14 (passes 19–22), 18 D1, UX-003/004/005/007.
- **Shipped:** 0.1.0; keyboard and in-terminal touch fixes 0.1.2.
- **Limits:** no medium-width rail (760–1000 px). Alt and
  ⇧Tab never seen on a device. Never run on iOS.

### Dialogs and notices
- **Does:** dialogs are windows on the desktop (never larger than the screen, not minimisable) and
  overlay cards on phones and pages (full screen under 600 px); Android Back closes the topmost one.
  Errors stay until dismissed, other notices clear; the last ten are under *Recent messages*.
- **Code:** `Shell/DialogHost.cs` (`WindowDialogHost`, `OverlayDialogHost`); notices
  `Shell/NoticesViewModel.cs` (`MainViewModel.Notices`). Tests: `MainViewModelTests` (errors stay, last
  ten kept), `NoticesViewModelTests`; view tests (every dialog in three themes).
- **Docs:** design 14, 15 phase 2, 18 UX-008.
- **Shipped:** 0.1.0; dialogs not minimisable 0.3.0.

### One-time tips
- **Does:** three tips, each shown once per device when the person first reaches what it is about
  (design 19 §4 D): beside the first sidebar row showing a state, beside the palette's chord in the
  status bar (keyboard devices, once there is a terminal), beside the sidebar after a pane whose
  program was running is closed. One a run; a tip counts as seen only once on screen.
- **Code:** `Shell/Tips.cs` (the frozen words), `MainViewModel.Reached`, `MainView.ShowTip`;
  `AppSettings.TipsSeen`. Tests: `MainViewModelTests.A_tip_*`; view test
  `A_first_state_in_the_sidebar_brings_its_one_time_tip_beside_the_row`. Every other view test starts
  with all three seen.
- **Docs:** design 19 §4 D.
- **Shipped:** not yet.

### Get started
- **Does:** a card under *No terminal shown* (design 19 §4 A) with steps ticked by doing them, never
  by a click on the step: start a terminal (*New terminal*); close Peguwire and open it again, ticked
  on a later start with that same terminal still running (address and start time, so a new terminal at
  an old address is another; any terminal seen running before this start counts, up to the newest 32,
  so a computer that lists its terminals late still ticks it); run an
  agent, ticked by its first reported state (*Show me* opens how each state looks, its icon beside
  its word and meaning, for someone without an agent: the owner's demo fallback, made without a core,
  as the app never starts one); and, only where this device lets others in, reach your terminals
  from your phone (*Give access*), ticked once any way in lists a device, checked off the UI thread at
  start and when the pairing dialog closes. A done step keeps its tick and loses its button. Seen live
  2026-12-14 on a scratch core: steps 1–3 ticked by a terminal, a restart and a printed report. It
  goes once every step is done or on *Don't show
  again*; the palette's *Get started* opens it as a dialog and brings it back.
- **Code:** `Shell/GetStarted.cs` (`GetStartedViewModel`, the frozen step words `terminal`, `reopen`,
  `agent`, `phone`), `Shell/GetStartedView.axaml`, `Shell/AgentStatesView.axaml`,
  `MainViewModel.GetStarted`/`CheckPaired`; `AppSettings.GetStartedDone`, `GetStartedTerminals`,
  `GetStartedHidden`. Tests: `GetStartedTests`, `MainViewModelTests.Get_started_*`; view test
  `Get_started_opens_from_the_palette_and_show_me_shows_each_state_with_its_word`. Every other view
  test starts with it put away.
- **Docs:** design 19 §4 A, §6 Q2.
- **Shipped:** not yet.

### Four languages
- **Does:** every user-facing string in English, Portuguese (Portugal), Spanish and French; follows the
  system (the browser's language on the page) or a choice in Settings or the bar's flag, switched live.
- **Code:** `src/Fili.Peguwire.Translations` (`IMessages.<letter>.cs`, `Languages/`, `Localizer`, `Texts`).
  Tests: `LocalizationTests`, `LanguageSwitchTests`.
- **Docs:** design 15 phases 5a–5b.
- **Shipped:** 0.1.0; flag button and live switch 0.1.2.
- **Limits:** left in English: the settings-file problem notice, logs, *Copy diagnostics*, command-line
  errors, Herdr Core's and ssh's own words. No native speaker has reviewed Spanish or French.

## Several computers and pairing

### Every computer in one window
- **Does:** the desktop shows this computer's core and every saved or paired computer at once, each a
  sidebar node with its state and + for a workspace (or, a Settings choice, every
  computer's workspaces in one list). A computer that is not connected leaves the tree in either look and
  waits in the *Machines* pane, with why and its reconnect icon, until it connects again (D99). A saved
  computer's menu has *Disconnect* (D124): it waits there as *Disconnected by you*, never dialled (not at a
  start, nor by `CarrierWatch` or `ResumeReconnect`) until its *Connect*; the mark is the connection's
  `Off`, kept by a Settings save, and none of its terminals shows anywhere, those another core reaches as
  its machine included (`MachineRegistry.Reached`/`ListedElsewhere`; a pane holding one is empty). Agents form one list across them; a badge (up to three letters,
  a colour, set in Settings › Connections) marks each terminal's computer; a pane can show another
  computer's terminal; *New terminal* asks which computer. This computer can be given a name in place
  of its hostname, shown in its status line and in the codes it gives.
- **Code:** `Connection/` (`Machine`, `MachineRegistry`, `MachineFactory`, `ComputersViewModel`,
  `CarrierWatch`, `ResumeReconnect`), `Workspaces/PaneRef.cs`, `MainViewModel.Resolve`; the sidebar's
  tree (its computer nodes, the one-list look, the computers it leaves to the Machines pane) is
  `Shell/SidebarTreeViewModel.cs`, which `MainViewModel.Sidebar` composes. Tests:
  `SeveralComputersTests`, `MachineRegistryTests`, `CarrierWatchTests`, `HiddenAlertTests`, `ComputerNameTests`.
- **Docs:** design 16; ADR-0011, 0015; guide 04.
- **Shipped:** 0.1.0; this computer's name and the Remote Desktop redial 0.1.2; a phone redialling on
  return 0.3.0.
- **Limits:** a remote is dialled at most 3 times before its first connection, then (and after any
  loss, or a refused key) waits for *Reconnect*. Two exceptions redial by themselves: Remote Desktop
  when its window opens, and a phone coming back to the front. A phone holds one computer at a time and
  switches (never seen switching on a phone; `ComputerPairing.Switch`, HerdrNet's
  `ConnectionSupervisor.Reconnect`). The Remote Desktop exception is a carrier that can see its
  computer without dialling (`Transport.IReachableCarrier`; `RdpCarrier` lists the pipes, never opens
  one), watched by `CarrierWatch`; the phone's is `Connection/ResumeReconnect`. This computer's badge is
  Settings `LocalBadge`/`LocalAccent`, applied through `Machine.SetBadge`; a connection is made again
  only when its name or command changes (`ConnectionProfile.SameReach`).

### Machines a core added (`hc machine add`)
- **Does:** the sidebar's *Machines* lists the machines the connected core added, then each computer here that
  is not connected (D99; its heading counts both: *Machines · 2 not connected*), each with the host it
  reached and its line (connected, connecting, needs login, unreachable); their terminals show in the
  list as `machine/tN`. The lines that are not connected wait behind the heading's (i) button (D109), hidden at
  every start (C14) while the heading still counts them; the button shows them and hides them again, its
  tooltip and spoken name saying which (`MachinesPaneViewModel.ShowsDown`, `ShownMachines`). Its reconnect icon (tooltip *Reconnect*) asks the core to dial one again. A
  machine whose programs stop at logout says so, with the warning sign. It is drawn by the same
  `ComputerLine` template as a computer not connected (D99), and its reconnect is the `ReconnectButton`
  every computer row uses, the tree's included (`Connection/IComputerLine.cs`, D81). A machine that is also
  a computer here not connected (the same core id, as after pairing) is listed once, as that computer
  (`MachinesPaneViewModel.PaneMachines`).
- **Code:** `Connection/MachinesViewModel.cs` (read every 10 s while connected), `LogoutNotes.cs`; the pane,
  with the computers not connected and its heading, is `Connection/MachinesPaneViewModel.cs`, which
  `MainViewModel.MachinesPane` composes and tells which computers are away (`SyncAway`). Tests:
  `MachinesViewModelTests`.
- **Docs:** ADR-0011.
- **Shipped:** 0.1.0 (the logout note needs hc 0.1.21+).
- **Limits:** Peguwire never adds, renames or removes a machine (that is `hc machine`). The list is
  polled: the protocol announces no machine changes.

### Saved connections, with ssh asking through the app
- **Does:** Settings › Connections takes a name and a command (`ssh box hc connect --session s`). When
  ssh needs a password, passphrase or new host key, Peguwire asks in its own dialog and keeps no answer.
  A failing command says why (key turned away, host key changed, unknown name, no answer, `hc` not found).
- **Code:** `Connection/MachineFactory.AskThrough`, `SshQuestions`, `CommandFailure`;
  `Fili.Peguwire.Transport.Ssh.Host` (`SshAskpass`, `ParentProcess`). Tests: `SshQuestionsTests`,
  `CommandFailureTests`.
- **Docs:** ADR-0011, 0016; guide 06.
- **Shipped:** 0.1.0; failures in words 0.4.0.
- **Limits:** needs OpenSSH 8.4+. A changed host key is refused with no question: fix `known_hosts` by
  hand. Seen live: host-key and password questions answered through the app from Windows and Debian 13.
  A declined question stays declined for that connection until `ConnectionViewModel.Retry`
  (`SshQuestions.Reset`). ssh's words are shown untranslated.

### Pairing: Give access / Get access, four ways
- **Does:** *Pair* (the + beside *Computers*, or the palette) has two sides. *Give access* makes a code
  (QR, text, *Copy the code*) and lists *Paired devices* with *Unpair*. *Get access* reads a code
  (pasted, or a `peguwire-pair:` link from the camera, which only fills in the code) and lists joined
  computers with *Forget*. Each side shows numbered steps for the other device; the computer shows
  *Waiting for X…* then *X is paired*. *Away from home* fills in a VPN address (Tailscale, ZeroTier,
  WireGuard, NetBird, Nebula, Hamachi). *Pair* connects once before saving and names the step that
  failed, with *Copy details for help* and *Save anyway*. Where this computer has a core, a joined
  computer's row offers *Let this computer's terminals reach it* (design 21 §9.1): after a
  confirmation saying what it allows, this core adds it as a machine reached by the bridge
  (`Pairing/ComputerLinks`, `PairingDialogs.LinkLine`; the core's `machine.add`/`machine.rm` through
  `CoreLinker`, a refusal in the core's own kind and words), shown only once the core says how it stands; *Stop letting them*
  removes it. The machine is named as hc allows (`MachineNameFor`: lowercase, `-` for anything else,
  32 at most, never shaped like `t7`; `-2` to `-9` added when a machine the person added has that
  name, which unlinking never touches) and recognised by its bridge line without quotes, as hc lists
  it; a `--settings` run passes its file to the bridge. The link is on this computer's own core
  (`MachineRegistry.Local`), never a `--profile` run's other computer. An agent asks for one with
  `peguwire link` (*Agents arrange the layout*), never makes one. The bridge finds a computer by
  name, so a computer forgotten (in *Pair*, in Settings, or when it unpairs this desktop:
  `JoinedComputers.Forgotten`) or renamed in Settings loses its link too (`ForgetLinkAsync`), or a
  computer joined later under that name would inherit it unconfirmed. With the core out of reach then,
  the link stays on the core, but the person's confirmation is kept beside the computer
  (`ConnectionProfile.Linked`, set by *Link*, cleared by unlink, forget and a rename; Settings save
  the store's mark, not the one the window opened with, `SavedConnections`) and the bridge
  carries hc's dial only for a computer marked so (`Bridge_NotLinked` otherwise); a link found on the
  core unmarked is offered again, and *Link* marks it without adding it twice. Tests:
  `ComputerLinksTests`, `JoinedComputersTests`, `ComputerBridgeTests`, a view test;
  run live between two scratch instances on one Windows computer (2026-12-14). The mark seen in the
  published Linux build (test VM, 2026-12-14): hc's dial to an unmarked computer refused with
  `Bridge_NotLinked` (exit 2), a marked one let through to the key check, a run by hand unaffected.
- **Ways in** (desktop offers SSH, Web, Relay everywhere and RDP on Windows; phones join SSH, Web,
  Relay; the browser joins Web and Relay):
  - **SSH:** an ed25519 key whose line may only run `hc connect`, tagged `peguwire-device:`; the device
    checks the server key in the code. Windows administrators get the line in
    `administrators_authorized_keys` after one UAC prompt. The address shows the sshd port, network and
    firewall notes, and sshd's log while the code waits (Windows). The firewall note judges only
    rules that can apply to sshd: a rule with an owner or a package (the ones an app package's
    capabilities make, some allowing everything) or for another service does not count (seen on a
    stock Windows 11, 2026-12-14). Unpair takes out only that device's lines, every other byte kept
    (`SshPairingMethod.WithoutDevice`), and swaps the file in whole, keeping its mode or access rules
    (`ReplaceKeysFile`; `KeysFileTests`): a failed write never cuts the account's keys short. The
    elevated scripts that remove a device or move its command in `administrators_authorized_keys` do
    the same (`AdminKeysScript`: every line keeps its own ending, the file is swapped in with
    `File.Replace`, which keeps its ACL; `AdminKeysScriptTests`). Both keep a byte-order mark the
    file had, and add none.
  - **Web gateway:** TLS on port 8822 with a pinned self-signed certificate, only while the app runs and
    a device uses it; it also serves the browser page. Unpairing closes that device's sockets with
    status 4001 (`WebCode.UnpairedCloseStatus`, frozen once published), and a phone, page or desktop
    that hears it forgets the computer (a desktop only if the key it was refused is still the one it
    keeps for it: one joined again since stays); any other close forgets nothing,
    as a computer asleep looks the same.
  - **Relay:** both ends dial out to a relay the person runs ([relay.md](relay.md)); TLS runs through
    it, pinned, so the relay sees only ciphertext. It also serves the browser page without a warning.
  - **Remote Desktop:** a virtual channel inside an open mstsc session (Windows both ends), no port and
    no server; the device redials when a Remote Desktop window to that computer opens.
- **How the pieces fit:** each transport reads its own codes (`IPairingTransport.Read`); the stored
  `PairedMachine.Kind` (SSH too) picks the transport in `ComputerPairing`/`JoinedComputers`.
  A joined computer's key is read when its carrier first dials, off the UI thread, never as the window
  lists it (owner, 2026-12-14: a locked Linux keyring answers a read with an unlock prompt, which held
  the window up to 30 s per computer): `JoinedComputers.For` hands out a `DeferredCarrier`, which
  shows what the carrier can do from one made without a key and makes the real one, key and all, in
  its first `OpenAsync`; the unpair signal is heard from that one (`DeferredCarrier.Made`). A dial
  that finds no key (a locked keyring's prompt unanswered) fails and keeps nothing, so the next
  dial, *Reconnect* once unlocked, reads it again.
  On Linux every key goes into the keyring on one line (D105, `OneLineSecretStore` around
  `SecretToolStore`: `peguwire-b64:` and the key's UTF-8 in base64, the mark frozen): GNOME Keyring
  writes a secret raw into a keyring kept without a password and cannot read that file back when the
  secret spans lines, which lost every secret in it (found 2026-12-25). A key kept before, on several
  lines, is read as it is and rewritten on one line; a failed rewrite still gives the key and the next
  read tries again. **Seen live** (2026-12-25) on the Linux test machine's unencrypted keyring, through
  these two classes as built (a harness, not a join): a new key and an old multi-line one, rewritten on
  its first read, both stood in the keyring file as one `peguwire-b64:` line and both read back after
  the keyring daemon restarted, the keyring loading cleanly; cleared afterwards.
  *Give access* polls this computer's core for the device's arrival (`CoreDeviceArrivals`), which the
  device writes from its own connection once its key is kept (`DeviceArrival.Announce`), never from the
  check before (`PairingCheck`): keeping can still fail, which says why and, on a phone or a page as
  on a desktop, leaves the pairing already there and its key (`ComputerPairing.Pair` drops a replaced
  key only after the new one is kept). A one-computer run on the joining side (`--local`, `--session`,
  `--profile`) connects no joined computer, so there the giving side waits for *Done*. A computer
  not reached is explained by `Unreachable.Explain` (no answer, refused, unknown name). SSH:
  `SshCarrier`, `ServerKey`, `SshTransport`; every SSH failure is a `HerdrConnectionException` in
  words. Web: `Fili.Peguwire.Transport.Web.Host` (`WebGateway`, `WebPairingMethod`); the carrier hears
  the unpair close through `IUnpairingCarrier`; the code carries the certificate's SHA-256
  (`PairedMachine.HostKey`); no secret store means no web way (`Pair_WebNoStore`). The gateway serves
  most page files only as `.br` (`index.html` too), decompressed for a browser without `br`, and only
  files of a known type; a page keeps its token in `SiteSecretStore` (`Peguwire.secret.<id>`). Relay:
  `/wait` and `/accept` need the key (`Authorization: Bearer`), `/join` does not; `RelayCarrier` runs
  TLS through the relay, `RelayListener` and `RelayPairingMethod` (`.Relay.Host`) wait on it only
  while a device is let in that way; a relay key the secret store cannot keep leaves the setup as it
  was and says so (`Pair_RelayKeyNotKept`); the offer names the page (`RelayAddress.Page`, built by
  `relay.cs --site`). Remote Desktop: `Fili.Peguwire.Transport.Rdp.Host` (`RdpPairingMethod`,
  `RdpListener`, `RdpChannels`) keeps one channel `Peguwire::Core` open per device (`RdpDevices`,
  token hashes), its first message naming the computer (`RdpComputer`); the plug-in offers it on pipe
  `peguwire-rdp-<id>`, current user only.
- **Code:** `Pairing/` (`PairingDialogs`, `ComputerPairing`, `JoinedComputers`, `DeviceArrival`,
  `PairingCheck`); `src/Fili.Peguwire.Transport*` (one project per way, `.Host` for the giving side,
  `.Relay.Server` for the relay). Tests: `ComputerPairingTests`, `JoinedComputersTests`,
  `PairingCheckTests`, `DeviceArrivalTests` (the arrival document against `ScriptedCore`), `PairingTests`, `RefusedPairingTests`, `QrViewTests`, `LocalNetworkTests`,
  `SafeTextTests`; per way `SshAccessTests`, `SshdConfigTests`, `SshServerSeesTests`, `SshCommandEndTests`,
  `WebGatewayTests`, `WebPairingTests`, `SitePagesTests`, `RelayTests`, `RdpTests`; seven view tests of
  the dialog.
- **Docs:** design 17, 19 §4 B; ADR-0014, 0019; guide 05, 06, 07; [relay.md](relay.md).
- **Shipped:** SSH 0.1.0; Web, Relay, RDP and the `peguwire-pair:1:<kind>:` codes 0.1.2; steps, arrival,
  away from home, named failures 0.2.0; check before saving, network, firewall and sshd notes 0.4.0.
- **Limits:** a desktop can join only where it can keep keys (Windows DPAPI, Linux `secret-tool`; not
  macOS). Relay and RDP send no "unpaired" signal. A device on an older build never says it arrived
  (*Done* by hand). A browser trusts the certificate the person accepted. The relay and gateway work
  only while Peguwire is open on the computer. RDP needs an installed build (a development build has no
  plug-in). Seen live: two desktops both ways over SSH (Windows and the Debian VM, 2026-11-11), a phone
  over SSH (BlueStacks, 2026-11-13), the gateway in headless Chrome (2026-11-17) and from an Android
  phone (2026-11-30), the relay as its own process, Remote Desktop to a Windows Server 2025 VM
  (2026-11-18). Never recorded: a phone over the relay, or over real Wi-Fi or mobile data.

### Cores started over SSH run unelevated (Windows administrators)
- **Does:** an administrator's key runs `Fili.Peguwire.HcConnect.exe`, which starts a missing core and
  runs `hc connect` without the administrator's rights, so a phone connecting after a restart does not
  lock the desktop out. If a core does run elevated, the banner offers *Restart Herdr Core here* (one
  UAC step, which also rewrites the device lines).
- **Code:** `src/Fili.Peguwire.HcConnect`; `Transport.Ssh.Host` (`HcConnectHelper`, `ElevatedCoreLockout`,
  `AdminKeysScript`). Tests: `HcConnectTests`, `CoreLockoutTests`, `AdminKeysScriptTests`,
  `FileSwapTests`, `FolderCopyTests`.
- **Docs:** ADR-0022; [upstream/herdr-core-elevated-ssh-autostart.md](upstream/herdr-core-elevated-ssh-autostart.md).
- **Shipped:** core start 0.2.3 (first released in 0.3.0); `hc connect` 0.3.0; helper path without the
  junction 0.4.1 (devices paired before must pair again).
- **Limits:** the core runs with no network credentials. Uninstalling the app breaks such devices. The
  development build's helper was proven over a real elevated login (Windows 11, 2026-11-29); the
  installed NativeAOT helper of 0.4.1 never was.

### Herdr Core through Peguwire (`bridge`)
- **Does:** `hc machine add --via "<…>\PeguwireBridge\current\Fili.Peguwire.Desktop.exe bridge desk"`
  lets `hc read/send/run --on desk` reach a paired computer through whichever way the desktop paired.
  The bridge refuses anything but `hc connect`.
- **Code:** `Pairing/ComputerBridge.cs`, Desktop `BridgeCommand`, `BridgeCopy`. Tests: `ComputerBridgeTests`.
- **Docs:** 0.2.2 notes; design 21 §9 (how agents would use it). No guide page.
- **Shipped:** 0.2.2.
- **Limits:** the bridge's own copy (a path that survives updates) is made on Windows only; elsewhere
  `--via` must name the installed app (never run on Linux). Needs hc 0.1.21+. `hc machine update` cannot copy hc this way. Run through
  `hc` on Windows (2026-11-27); which ways in were tried is not recorded.

## Agents

### The `peguwire report` reporter
- **Does:** an agent's hooks (and Claude's status line) run `peguwire report <agent> [<event>]`. It keeps
  numbers and ids only and puts them on the terminal as label `peguwire.agent`, only when something
  changed. A hook call always exits 0, prints nothing and ends within 6 s; the status line form prints
  the person's own status line unchanged.
- **Inside:** Claude's status line runs `--statusline -- <the person's command>`. The formats are
  `AgentRecord` (`ToLabel`/`FromLabel`), `HistoryDocument`/`HistoryEntry`, `Origins`, `SessionRef` and
  `ProjectId`. `RecordStore` writes each terminal's record whole through a temporary file; the label
  goes on after, always the newest record (`Publish`), so a failed `hc label` loses no count. A fresh
  start passes the session it replaces in `PEGUWIRE_FROM` (`<agent>:<session>`). `project` and `tree`
  are HMACs under `project.salt` beside the reporter (the tree's root found by looking for `.git`
  upwards, never running `git`). A failed call counts only from a stated failure (Claude's
  `PostToolUseFailure`, Gemini's `tool_response.error`), under a key (`IAgentFiles.KeyOf`) kept in the
  store file; the label carries only `sameFails`. `hc` has no document command, so the reporter
  writes `peguwire.history` itself (`CoreHistory`), again on a conflict.
- **Code:** `src/Fili.Peguwire.Command` (assembly `peguwire`, NativeAOT; one adapter per agent); formats
  in `src/Fili.Peguwire.Agents`. Built per system by `build/reporters.cs`; the desktop ships them in
  `reporters/<rid>`. Tests: `ReporterTests`, `RecordStoreTests`, `RecordStoreFileTests`, `HookCallTests`,
  `ClaudeAdapterTests`, `CodexAdapterTests`, `GeminiAdapterTests`, `CopilotAdapterTests`,
  `OpenCodeAdapterTests`, `SessionDataTests`, `ProjectIdTests`, `TurnCostTests`, `HistoryTests`,
  `SameFailsTests`, `AgentContractTests`.
- **Docs:** design 22 §I, §L; 22d; ADR-0023 (the name).
- **Shipped:** 0.3.0; reliability fixes 0.4.0; `tree` and `sameFails` 0.5.0.
- **Limits:** `report` is its only verb (design 21's verbs are not built). Without `HC_SESSION` it reports
  to the default core, which is right: a default-core terminal has no `HC_SESSION` (22d #14). No macOS build.

#### What each agent reports

| | Claude Code | Codex | Gemini CLI | Copilot CLI | OpenCode |
|---|---|---|---|---|---|
| State | its own | its own | from hooks | its own | from plugin events |
| Context | used, size, %, over 200k | used, size, % | used only | used only | used only |
| Last request | new, cache read, cache write, out | cache read | none | none | none |
| Session tokens | none (its `total_input_tokens` is the last request's) | in/out/cache | none | none | in/out/cache |
| Prompt cache | warm or cold, expiry, lifetime, share read, written, misses, re-cache size | none | none | none | none |
| Cost | yes, per turn too | none | none | premium requests | yes |
| Usage limits | 5 h and 7 d | primary/secondary | none | none | none |
| Compactions | yes | yes (not seen live) | not counted | yes | yes |
| Same call failing | yes | never | tool errors only | never | never |

Seen live: set up and *Remove* for all five on the Linux VM in a scratch home (2026-11-29), and Claude's
wrapped status line on Windows; *Start fresh* for Claude on Windows (2026-11-29) and the other four on
the VM (2026-11-30). Claude was never signed in on the VM.

**Kilo CLI** reports through OpenCode's plugin under its own name (`OpenCodeAdapter("kilo")`), so it
reports what OpenCode does. **Qwen Code, Droid, Grok Build, Kimi Code, Mistral Vibe, Cursor CLI and
Kiro CLI, Junie, Goose, OpenHands CLI, Hermes Agent, Cline, Reasonix and Antigravity CLI** report through hooks (`HookAgentAdapter`, in Claude's, Vibe's, Cursor's, Kiro's,
Junie's, Hermes', Cline's, Reasonix's or Antigravity's dialect; Junie's `StopFailure` ends a turn its provider failed and dates a rate limit),
and **Pi** through an extension that passes its events in Claude's names:
state from hooks (waiting on a permission or, for Vibe, a question too), the model where named, compactions not
counted, failing calls from a stated tool failure. Context used where the payload says it: Qwen with
its size, Kimi (its input and cache counts), Vibe (each request's usage), Cursor and Pi (with its
size), Hermes (each request's usage, with its size); none from Droid, Grok, Kiro, Junie, Goose, OpenHands, Cline, Reasonix or Antigravity. Goose reads hooks only from a plugin, so its set-up writes
two files of Peguwire's own, the hooks and the plugin's manifest (`SetupPlans.Companion`), shows both and *Remove*
deletes both. Cline runs a program per event, so its set-up writes two scripts of Peguwire's own
(`~/.cline/hooks/TaskComplete` and `TaskStart`, made executable; not on Windows); Hermes' is a
`hooks:` map appended to `~/.hermes/config.yaml`, which Hermes asks the person to allow once (Peguwire
never allows it). Hermes writes OSC 7501 itself, so the reporter writes no state for it.
**Hermes and Cline run their hooks in a shared process** (Hermes' gateway, Cline's hub) that has the
environment of whichever terminal started it, so for them (`IAgentAdapter.Shared`) the reporter
ignores `HC_TERMINAL_ID`: `ClientTerminals` lists the core's live terminals (`hc ls`, at most 32,
each `hc get` within a second) and takes the one whose foreground runs the agent, for Cline in the
folder the call names (`workspaceInfo.rootPath`); with none or two it reports nothing. Cline's state
goes to that foreground's pts (Linux). No project or tree is recorded for them: the process's folder
is not the session's. **Reasonix** inserts into `~/.reasonix/settings.json` (`%APPDATA%\reasonix` on
Windows) entries `{command, timeout: 10000}`, as its own 5 s on a prompt going in is under the
reporter's deadline; a planner's or subagent's `<id>:<role>` session is not read, and a hook run under
`REASONIX_AGENT_CHILD` for another agent (Reasonix runs Claude's hooks too) labels nothing.
**Antigravity CLI** gets a named hook `peguwire` in `~/.gemini/config/hooks.json` (timeout 10 s); it
writes OSC 7501 itself, so the reporter writes none, and it reports as `antigravity` though its
command is `agy` (`AgentProgram` takes a program its `AgentSessions` row names). Set up and *Remove*
for all sixteen were seen live on the VM (2026-12-12), and *Start again* for Hermes and Cline with a
second one running beside it. Crush
(only a `PreToolUse` hook) and Aider have no adapter.

### Set up reporting (Settings › Agents)
- **Does:** per computer and agent, shows the change line by line, backs the file up, inserts Peguwire's
  hooks (Claude's status line is chained), copies the reporter there through that computer's core.
  *Remove* gives the file back byte for byte. *Update…* re-plans a set-up an older build made. On each
  connection Peguwire silently replaces its own reporter copy when its stamp differs, unless an app as
  new or newer put it there: `peguwire.version` beside it names the version that installed it and that
  copy's stamp (`1.2.0 <sha256>`; owner, 2026-12-14; name and format frozen once published), so two
  versions, or two builds of one, never undo each other, and a file left behind by a copy an app from
  before it wrote says nothing (its stamp no longer matches). A run started with `--session` (a test run
  on a scratch core, `PeguwireStart.TestRun`) refreshes nothing (D123, 2026-12-29): it shares the person's
  own Peguwire folder, and a scratch 0.11.0 run once tried to replace the reporter their agents ran.
- **Code:** `AgentSetup/` (`SetupKinds`: one `SetupKind` per agent with its title, folders, files and plan;
  `SetupPlans`, `AgentSetupService`, `ReporterRefresh`, `AgentSetupViewModel`).
  Tests: `SetupPlansTests`, `SetupKindsTests` (every agent's folders, files and title, Windows and Linux),
  `AgentSetupServiceTests` (with the refresh's stamp), `ReporterRefreshTests` (a test run asks no computer),
  `AgentSetupViewModelTests`, a view test.
- **Docs:** design 22 §L step 3, D9, D18, D23, D123; design 27 §8; guide 03.
- **Shipped:** 0.3.0; private backups and reporter refresh 0.4.0; *Update…* 0.5.0.
- **Limits:** a file needing a rewrite is refused (set it up by hand). Codex asks the person to trust the
  hooks itself. Reporters exist for win-x64, linux-x64, linux-arm64 only. A development build offers no
  set-up until `build/reporters.cs` has been run.

### Context, tokens, cost and usage limits
- **Does:** a thin context bar on the agent row; the pane header says "context 42% · 84k tokens per
  request · last turn US$0.09 · compacted 2 times"; a click opens *Agent details* (model, tokens, cost,
  each usage window with its reset). The status bar warns only at 80 %+, when a window will fill before
  its reset ("full ≈ 15:00"), or when stopped on a limit. A rate-limited agent shows "until 15:00".
  A window longer than a day forecasts from the last day's use once a reading 20 h old is kept
  (`UsagePace`, an hourly reading for 25 h in settings, per window and reset, so two accounts of one
  agent keep each their own; design 34 option C), else from its average.
- **Code:** `Terminals/AgentReport.cs`, `AgentTexts.cs`, `UsagePace.cs`. Tests: `AgentReportTests`,
  `AgentReportLanguageTests`, `TurnCostTests`, `UsagePaceTests`, three view tests.
- **Docs:** design 22 §L steps 2 and 4, D21; design 34; guide 03.
- **Shipped:** 0.3.0; the day's pace not yet.
- **Limits:** usage is per agent, not per account. The 7-day forecast needs a day of readings on this
  device; a device opened only now and then forecasts from the window's average. No
  label means no data, never zero. Only Claude and Codex report limits. Copilot's premium count never
  seen live.

### Alerts and system notifications
- **Does:** a usage limit's reset is said in the window's notice; an agent coming to need you shows in
  the sidebar, the title and the badge, and while the Pasture shows also in the window's notice (its
  sheep show it only as a picture). While the window is not in front, each also gets a system
  notification of its own (off by default on a computer, on on a phone), withdrawn once answered; a
  click opens that terminal. The reset notice names that agent's sessions worth a fresh start. Android
  offers *Keep running in the background*, whose ongoing notice says when a computer's line is lost and
  waits for Reconnect (`Connection/KeepRunningNotice`); when the line comes back, an agent that came to
  need you meanwhile is announced (`AgentAlertWatch` keeps a terminal out of sight as it was, for
  `AwayFor`, a day; owner, 2026-12-14; a new terminal at its address, a core started again, is
  another and found as it is, by its start time). Settings says when Android blocks the app's notifications
  (`ISystemNotifications.Blocked`), with a button to Android's page for them. The Windows taskbar badge
  counts agents needing you and done.
- **Routing:** `AgentAlertWatch.Route` sends each alert to a system notification of its own (keyed by
  `AgentAlertWatch.SystemKey`) only while the window is not in front (`MainViewModel.WindowActive`; a
  phone's background through `IActivatableLifetime`). A head whose service fails tries again after
  `RetryGate.Wait`. Windows calls WinRT as COM (app id `FiliArrochada.Peguwire`, registered under HKCU at
  the first notification); Linux uses `org.freedesktop.Notifications` over D-Bus.
- **Code:** `Terminals/AgentAlerts.cs` (`AgentAlertWatch`), `AlertDesk.cs`, `Common/NotificationLink.cs`,
  `RetryGate.cs`; the status bar's counts and the badge's `Shell/StatusBarViewModel.cs`
  (`MainViewModel.StatusBar`), drawn by `MainWindow.ShowBadge`; Desktop `WindowsNotifications`,
  `LinuxNotifications`, `WindowsTaskbarBadge`; Android `AndroidNotifications`, `KeepRunningService`. Tests:
  `AgentAlertTests`, `HiddenAlertTests`, `NotificationLinkTests`, `KeepRunningNoticeTests`,
  `StatusBarViewModelTests`; view test *the app badge follows the status bar's counts*. The heads'
  notification code has no unit tests.
- **Docs:** design 22 §L step 4, D15; guide 03.
- **Shipped:** badge 0.2.0; notifications 0.3.0 (on Android from the first APK, 0.3.1); one per agent,
  withdrawn when answered, retried after a refusal 0.4.0.
- **Limits:** none on macOS, iOS or the browser. Seen live on Windows, Linux (Xfce) and an Android phone
  (Honor, 2026-11-30), a click opening the terminal on all three. Withdrawing was proved only on
  Windows; Linux's close and Android's cancel were never tried live.

### Start fresh with a handoff
- **Does:** for a reporting agent between turns, confirms first (showing word for word what it will
  type), asks the agent to write `.peguwire/handoff-<time>.md`, checks the file exists without reading
  it, then starts the same agent fresh in a new terminal with "read the handoff" as its first prompt.
  The new terminal takes the old one's place in every pane that showed it; once the fresh agent has the
  handoff, the old one is ended (kept listed, ended), as the confirmation says (D31). The first time the
  offer appears for a terminal, a line runs twice round it (`Icons/TraceOutline`, motion allowing).
  The pane header offers "↻ ≈ 20.6k" from 50 % context or a compaction, only if it pays back within 20
  requests. For Claude the payback counts the session's cache misses (each a rewrite of the whole
  conversation, more of which a smaller session saves) and prices a cache write by the cache's lifetime
  (2× for the one-hour cache); a cold cache is said in the tooltip and the confirmation, never a
  reason by itself (D30).
  The fresh terminal takes the old one's place through `TerminalLifecycle.TakePlaceAsync`, as *Start again* does.
  Success is the file, never the turn's end (an agent may decline). Nothing happens at compaction:
  Claude gives the agent no turn at `PreCompact`.
- **Code:** `Terminals/StartFresh.cs`, `Sessions/FreshSizes.cs`, `Icons/TraceOutline.cs`. Tests:
  `StartFreshTests`, `FreshCueTests`, `MainViewModelTests`, a view test.
- **Docs:** design 22 §L, D11, D19, D21, D30, D31; guide 03.
- **Shipped:** 0.3.0; measured cue with payback 0.4.0.
- **Limits:** a measured fresh size needs history (seen live for Claude only). Payback uses list prices.

### Started by (lineage)
- **Does:** a terminal started from another through `hc run` says "started by lead"; the parent lists
  what it started.
- **Code:** `Terminals/TerminalLineage.cs`. Tests: `TerminalLineageTests`.
- **Docs:** design 22 §L, D20.
- **Shipped:** 0.3.0.
- **Limits:** only the core's `parent` was seen live (scratch core, 2026-11-29); the rows were never
  looked at by eye.

### Session history
- **Does:** the reporter keeps one entry per agent session in core document `peguwire.history` (turns,
  tokens, cost, compactions, limit hits, context sizes, active time, models, project id), rotated under
  768 KiB. The app copies every entry it sees to `history/<core id>.json` beside its settings, so
  rotation loses nothing it saw.
- **Code:** `src/Fili.Peguwire.Command/Reporting/History.cs`, `src/Fili.Peguwire.Agents/HistoryDocument.cs`,
  `Sessions/HistoryArchive.cs`. Tests: `HistoryTests`, `HistoryFieldTests`, `HistoryArchiveTests`.
- **Docs:** design 22 §L step 5, D14.
- **Shipped:** 0.3.0 (no release note said so); more fields 0.4.0.
- **Limits:** a browser page keeps no archive. Gemini and Copilot record no token totals.

### Agents arrange the layout (`peguwire ls`, `move`, `place`, `flag`…)

- **Does:** design 21 §4–§6. From a Herdr Core terminal an agent runs `peguwire ls` (workspaces, their
  terminals, what each pane shows and its tabs, terminals in none), `workspace new <name>` (prints the
  id), `workspace remove <workspace>` (only an empty one: refused, naming them, while any terminal
  carries its label, a finished one included; the app's `RemoveWorkspace`, no label or terminal
  touched), `move <t> <workspace|none>` (label `peguwire.workspace`; leaving one takes it off its panes, as
  the app does), `place [<t>] [--beside <t>] [--tab]` (split to the right of the caller, or of
  `--beside`, when on screen in its workspace, or a tab in that pane, always once at
  `LayoutPresets.MaxPanes`; otherwise where the app would open it, `LayoutPlanner.Place`; a terminal in
  no workspace is refused), `name <t> <name>` ("" gives the core's back) and `flag [<t>] [--note
  <text>]`. `<t>` is an address or a name (a name two share is refused, never guessed); left out, the
  caller (`HC_TERMINAL_ID`, only when the session is its own). JSON when piped or `--json`; exit 0
  done, 1 not done (why on stderr), 2 usage, 3 no core. `peguwire --skill` prints the manual.
- **Flag** (§5): drops `herdr.seen` (unread again) and writes core document **`peguwire.asks`** (name
  and fields frozen once published: `v`, `asks` by address, each `at`, `by`, `note` ≤ 200 characters;
  unknown fields kept), one ask per terminal, a new flag replacing its last (owner, 2026-12-14). Every
  viewer of that core shows it under the notice, with the terminal's name and the note as written:
  *Show* opens it by the usual rules, *Show* or *Dismiss* clears it for every viewer, never one asked
  again since it was shown. Nothing moves focus or switches a window.
- **Link and unlink** (§9.1, §10.3, §10.5; built 2026-12-22): `peguwire link <computer> [--note <text>]`
  and `unlink` link nothing. From a terminal they leave the person a request in `peguwire.asks`, keyed
  by the asking terminal and replacing its last ask (fields `link` or `unlink`, the computer as the agent
  gave it, ≤ 64 characters, one line; added fields, so an older build keeps them and shows a plain ask
  on the asking terminal). Outside a terminal there is no one asking, so it is refused with where to do
  it. The notice reads "*lead* asks for this computer's terminals to reach *desk*". The window on the
  asking terminal's own computer (`MachineRegistry.Local`), where that computer was joined, adds
  *Review*: the joined computer's own link line (`PairingDialogs.LinkAsked` around `LinkLine`), the
  same option and confirmation as in *Get access*, and the ask is cleared once it closes. Any other
  window says why it cannot (not joined here, or only Peguwire on that computer can). C1–C3.
- **Hand** (design 35 §4 item 4, D85, C10; built 2026-12-22): `peguwire hand [--note <text>] [--] <command>`
  (MCP `peguwire_hand`) leaves the person a command only they should run, such as a commit script or a
  push, in `peguwire.asks` as the added field `command`, keyed by the asking terminal and replacing its
  last ask. Kept only whole: one line, at most 1,000 characters once trimmed, no control character
  (`AsksDocument.IsCommand`); anything else is refused, never cut or joined, and a command something
  else wrote that fails the rule shows as a plain ask. The notice reads "*lead* hands you a command to run",
  then the command word for word in the monospace font (selectable), "Peguwire never runs it: copy it and
  run it where you choose.", and a copy icon button (*Copy command*) that puts it on the clipboard as it
  is and keeps the notice; *Show* and *Dismiss* clear it as for any ask. Nothing in Peguwire runs it.
  Outside a terminal it is refused. Every viewer's asks list is the person's list of commands, across
  terminals and computers. Seen live (2026-12-22, scratch core): handed from t1 with a `--` inside, shown
  word for word in Portuguese with its note; the copy button was not pressed there (the clipboard is the
  person's), its path is tested from the core document to the clipboard. Used by a real agent (2026-12-22,
  scratch core): Claude Code (`-p`, only `peguwire` allowed) told the person must push, ran `peguwire --skill`,
  then handed `git -C "H:/scratch/repo" push origin main` with its own note, and the app showed it. On Windows
  Claude Code ran `peguwire` through its PowerShell tool: an allow rule for Bash alone left it waiting for
  permission, and it fell back to saying the command in its answer. Copilot CLI did the same the same day (D98,
  `-p`, only `shell(peguwire)` allowed): through PowerShell it passed the whole command as one quoted argument
  after `--`, and the notice showed it as given.
- **Again** (design 36, D88–D93; built 2026-12-22): `peguwire again <t>... | --workspace <w> |
  --restarted` starts ended terminals again in their own place, as *Start again*: only what Peguwire
  recorded (the layout's `Programs`, else the terminal's own command), never anything the caller gives;
  refused, each with its reason, for a live terminal, another computer's (`machine/t7`), an agent whose
  session cannot be resumed (`AgentSessions.ResumesNothing`), or a program not found from the asking
  terminal. The agent runs as the new terminal's own program, never typed (D93): quitting it ends the
  terminal. Its program is given to the core as a full path, found through PATH (and PATHEXT on
  Windows) where the command runs (`ProgramPath`): a Windows core takes a bare `claude` or `copilot`
  for a script and fails on `sh` (spike, 2026-12-22). Off Windows, a script run through
  `#!/usr/bin/env <interpreter>` (Codex, Copilot: Node scripts) is given as that interpreter, found on the
  same PATH, then the script (`ProgramPath.Command`): a core with a shorter PATH than the shell's cannot
  find `node` itself. Same folder, name (unless a live terminal took
  it), labels but the read mark and the last report, keep, and no parent. A start must still be running
  after 3 s (`StartSettle`); one that ended at once is said, with its exit code, and the ended terminal is
  left as it was, with its place. Then it takes the ended one's
  place in the layout (`Replacing`), then the ended record is removed (D88, ADR-0009's second
  amendment: rm only, a failed start leaves it) and its notes forgotten. Prints each new address;
  exit 1 when any was refused. `--restarted` takes `stopped_by_restart` and `host_shutdown`.
  **Live run** (2026-12-29, D120, the Linux test machine, Herdr Core 0.1.21): a core restarted with
  `PATH=/usr/bin:/bin`, `again` run from a login shell. Codex (an `env node` script) ended at once, "env:
  'node': No such file or directory", exit 127, while `again` said it started and removed the ended record.
  Both fixed and run again: Codex started through node, and with the made-up session id the run used it said
  "No saved session found" and ended; `again` said so and kept the ended terminal. Claude Code there is a
  native program; never signed in, it ran no real resume (an `again` of it was refused, as no session was
  recorded).
- **Roles** (design 35 §4.2, D86; built 2026-12-22): *Role…* in a terminal's row menu gives it a role
  (`lead`), label `peguwire.role` (`TerminalRoles`, frozen once published): a letter, then letters,
  digits and hyphens, at most 32, lowercased; empty takes it away. Only the person gives one; a role
  another live terminal on the same computer holds is refused with that terminal's name, so nothing is
  redirected without their word (another computer's may hold the same). Every verb's `<t>` takes a role
  after an address and before a name, resolved when the verb runs to the live terminal holding it (two
  holders, set at once by two viewers: the lowest address, the same for everyone). `ls` shows it, and
  the row's details say it. *Start again*, in the app and in `again`, carries it unless a live
  terminal took it meanwhile. Seen live (2026-12-22, scratch core): `name lead …` reached the terminal
  labelled `lead`, and `ls` listed its role. The menu in a running window on 2026-12-24 (Linux test
  machine, scratch core): *Role…* with "Lead" stored `lead`, `ls` listed it, and giving a second
  terminal `lead` was refused with the first terminal named.
- **Mail** (design 35 §4 item 3; built 2026-12-22): `peguwire mail <to> [--kind
  report|task] [--state done|blocked|waiting|script] [--] <text>` leaves a message in core document
  `peguwire.mail` (`MailDocument`, frozen once published): by role, kept as the role, so whoever holds
  it when the mail is read gets it (one nobody holds yet waits); by address or name, kept as the address.
  2,000 characters, 7 days unread, 200 per core, oldest dropped first (C5–C7). `peguwire inbox [--keep]`
  gives the caller its own (its address, or the role it holds now), oldest first, framed as other
  agents' words, never the person's, and takes them out unless `--keep`. MCP tools `peguwire_mail` and
  `peguwire_inbox`; the taught skill says when to use them. A message is an agent's words: never
  logged. On a linked computer (D87, C8), `desk/lead` or `desk/t3` is resolved among that computer's
  terminals as this core lists them and kept in that computer's own `peguwire.mail`, through this core
  (HerdrNet's documents with `on`, D95), under its address there (`t3`) and with `from_computer`; a
  computer this core lists no terminal on, or one that does not answer, gets nothing and is said. A role
  is resolved only on the computer named: here, never a linked one's holder. Seen live (2026-12-22, scratch core): t2's report to `lead`
  reached t1 (the holder), not t2's own inbox, and was gone once t1 read it. Across a link (2026-12-23,
  two scratch cores, the second added to the first as `desk` with `hc machine add --via`): from a shell
  terminal on the first, `mail desk/lead` reached the lead's holder on `desk` and `mail desk/t1` the same
  terminal by address; `inbox` there gave both, each from its sender on its computer, and none the
  second time. Across two real computers (2026-12-29, this PC and the Windows test machine, Herdr Core
  0.1.21 on both, linked by `hc machine add --via` over ssh): a task and a done report from a shell terminal
  here to `vm/t2` were left at once; there `inbox --wait` woke, `inbox` gave both, each from "t2 on" this PC
  with its kind, dated in that computer's own time zone, and the second `inbox` none.
  **Handed over at a turn end** (D83, D94, C9): Claude Code's `Stop` and Copilot's `agentStop` hooks,
  which setup already writes, answer `{"decision": "block", "reason": …}` with the terminal's messages
  (`TurnEndMail`), framed as `inbox` frames them under a line saying they were handed over; they are
  taken out of the mail first, so the second turn end (`stop_hook_active`) finds none and the agent is
  never held twice. No setup change: both agents already read the hook's output. Any other agent, event
  or a failure prints nothing, as before. Seen live (2026-12-22, scratch core, the hook called as Claude
  Code calls it): t2's report reached t1's turn end once; the second call printed nothing; `inbox` was empty.
  **Waking an idle agent** (design 37 §2.1, D108): `peguwire inbox --wait [--role <r>] [--timeout 90s|30m|2h]`
  blocks until mail waits for the caller (its address, or the role it holds when the mail comes) or for
  `--role`, then prints only the count (`2 messages`, JSON `{"messages": 2}`) and takes nothing out; at the
  timeout (default 1 h, at most 24 h) it reads the mail once more and prints that count, `0 messages` when none;
  both exit 0. It hears the core's events (one `events.subscribe` with no filter, keeping a change to
  `peguwire.mail`, any event of the caller's terminal and a fresh snapshot: a core before 0.1.22 has no document
  filter, and its terminal filter keeps every document's change out) and reads the mail again on each, never
  polling. Its own terminal ending ends it (exit 1), so a wait left behind never outlives its agent. A lost
  core is connected to again after 5 s, doubling to a minute, each try waiting what is left of the timeout;
  a core still away at the end says so (exit 3). So the agent is woken once, never at every loss. Not an MCP
  tool: a blocking tool call wakes nothing. A lead runs it as a background command; the agent is told when it
  ends (seen in the spike and with the real verb on core 0.1.21, design 37 §3). Tests: `MailWaitTests`.
  Copilot CLI with the real verb (2026-12-29, D122, Windows, Copilot CLI 1.0.129 on its default model, a scratch
  core, given its instruction on the command line): it started the wait as a detached shell, chained with one
  `inbox` read; a report from a shell terminal ended the wait, Copilot took a turn with no typing and said "t2
  sent a report: the build on the test machine passed.", and its inbox was empty after.
  **Counted on the row** (D84): the app reads each computer's `peguwire.mail` (`MailStore`, never written)
  and shows on a live terminal's row, in the sidebar and among the agents, an envelope with how many wait
  for it, by its address or the role it holds (`MailStore.Waiting`, as `inbox` resolves it); the words
  "2 messages waiting" are the mark's tooltip and part of the row's name. Never a message's words. A role
  nobody holds counts on no row. View test and capture `waiting-mail-dark`; seen in a running window
  (2026-12-22, scratch core): ✉1 on *lead*'s row, ✉2 seconds after a second message, its spoken name
  "lead, 2 mensagens à espera, t1, cmd". The companion reads the same counts (below).
  **The companion's count** (design 35 §4 item 5, D84, C11): `peguwire_agents` gives each terminal
  `mailWaiting` (how many messages wait for it) and `asksPerson` (`look`, `link` or `command`: what its
  agent asks of the person), from the rows (`TerminalItemViewModel.WaitingMail`, `AskWaiting`), and lists
  a terminal with no reporting agent when something on it waits on the person. Counts and kinds only:
  never a message, note or command. Still seven tools. Seen live (2026-12-22, scratch core, Claude Code
  self-tested and chosen in a scratch settings file): asked "What is waiting on me?", it named helper (a
  command to run), worker (to look) and lead (2 messages), and said it could see only the kind of each request.
  The companion's buttons-only brain answers *Who needs me?* the same way: each terminal's ask, by the notice's
  words, then its waiting mail (`Br5Brain.Asking`).
  **The board** (design 38, D112–D114, C16): core document `peguwire.board` (`BoardDocument`, frozen once
  published) holds each terminal's own task line (`peguwire board task "<text>"`, written only by that terminal,
  dropped by the next write once it ends), and the lead's part, written only from the terminal holding role
  `lead`: lanes and their holders (`board lane`), each lane's queue, an item queued (maybe `--for` someone) or
  given (`board queue <lane> give <n> --to <who>`, kept until `done`, so a restarted lead does not hand it out
  twice), checks within 7 days (`board schedule add --in 30m|--at <time>`), and grants in the person's words
  with an end within 14 days (`board grant`). Every edit is pure and re-applied on a clash; caps: a line of
  200 characters, 32 lanes, 50 items a queue, 20 checks, 20 grants; a refused edit says why. `peguwire board`
  prints it framed as agents' words, each holder resolved to the live terminal holding it, and **grants as a
  count only**, never their words, holder or time (design 38 §2.1), so no agent, the lead included, reads one
  back. For the lead, `inbox --wait` also ends when a check falls due (D114): it hears `peguwire.board` too,
  sleeps until the next check, and prints `0 messages, 1 check due` (JSON `{"messages": 0, "due": 1}`, the
  `due` field for the lead only); a check stays due until done. The skill and the manual name the board and
  the wait as a lead's state and alarm, not its session's own timers (found in the spike, design 38 §7), and a
  grant as never approval. Six MCP tools do the same (`peguwire_board`, `_task`, `_lane`, `_queue`,
  `_schedule`, `_grant`). Tests: `BoardDocumentTests`, `BoardVerbTests`, `BoardWaitTests`, `McpBoardTests`,
  `AgentSkillTests`; 80 planted bugs, each caught.
  **Items with ids, needs and blocks** (design 40 §2–§3, C21): each queue item has an id (`#7`) never changed or
  given again (`next_item`; older items numbered on the next write), the ids it `needs` (added `--needs 3,5`, or
  `board queue <lane> needs <n> [ids]`), and a `blocked` mark; each lane counts its items `done`. An item reads as
  ready, given or blocked (marked, or something it needs still on the board; `BoardDocument.StateOf`). `add`,
  `give` and `needs` are the lead's; `done` and `block`/`unblock` also come from the terminal the item was given
  to (its address or a role it holds). The verbs take a place or `#id`; `peguwire board` prints ids, blocks, waits
  and done counts, the MCP tool takes the same actions, and the skill names the queue as the list of what is left.
  **The Board page** (design 38 §5): a computer's row in the sidebar has a menu with *Board*, and the palette
  has *Board: <computer>* for each connected computer; where the sidebar lists no computers (one computer, a
  phone, one list), an icon button beside its heading (`TreeBoard`, `OpenShownBoardCommand`) opens the shown
  computer's. The page (`BoardViewModel`, `BoardView`, a large dialog)
  reads `peguwire.board` through `BoardStore`, which never writes it, and is read again while open whenever the
  board, that computer's terminals or its asks change. It shows each live agent with its state picture and its
  own task line (*No task line* when it has none), each lane with its holder resolved to a terminal's name
  (*worker, held by api*; *no one*; *ended*), its numbered queue (queued, queued for someone, given to someone),
  the next checks soonest first (*Due now* once due), *Lanes and checks written … by …*, what waits on the person
  from the asks (with *Show*), and *Grants, as the lead wrote them* under "Written by an agent. Not proof you said
  it: check in that terminal.", a grant past its end dimmed for a day and then left out. The agents' words are
  shown as written; nothing on it acts but *Show*, an icon button whose translated name and tooltip say whose terminal it shows
  (*Show api*). Tests: `BoardViewModelTests`, `BoardStoreTests`, `SeveralComputersTests` (the menu, the palette,
  following and letting go), `MainViewModelTests` (one computer: the heading), view tests `The_board_page_…` in
  three themes (captures `board-<theme>`) and `With_one_computer_the_trees_heading_…`; 41 planted bugs, each
  caught. The verbs' `--json` output is written with the relaxed encoder (`LayoutVerbs.Printed`), so an
  apostrophe or accent prints as itself, not `\u0027`. Live run on a scratch core (2026-12-28): every verb, the
  role guard, grants as a count, the due wake of the lead alone, and the page from the palette with *Show*
  attaching its terminal. **The companion's board counts** (D84, C17): `peguwire_agents` gives the terminal holding
  role `lead` a `board` field, `{lanes, queued, checksDue}` (`BoardStore.Counts`: items given to someone are not queued),
  set on its row (`TerminalItemViewModel.Board`) whenever the board or the terminals change, and lists it even with no
  agent reporting there; an empty board says nothing, and no other row carries it. Counts only, still seven tools. Tests:
  `CompanionToolsTests`, `MainViewModelTests` (the counts follow the board and the role); 11 planted bugs, each caught.
  **Leases** (design 39 §2, D116, C18): core document `peguwire.leases` (`LeasesDocument`, frozen once published)
  holds, per resource, its holder, from and until when, and a first-come queue (`who`, `at`, `min_free`).
  `peguwire lease take <name> --ttl 30m|2h [--min-free <GB>]` takes a free lease for the calling terminal (its
  own is renewed) or refuses, naming the holder or who waits ahead; refusing never queues. `--wait` joins the
  queue once and waits on the core's events (`peguwire.leases` and its own terminal), with timers only for the
  holder's end, every 10 s while a waiter has a memory floor, and every minute while someone waits ahead (an
  ended waiter raises no event it hears); it prints `{"lease":..,"until":..}`, ends with its own terminal, and on
  its timeout (default and most 24 h) leaves the queue. `LayoutRun` carries it across a lost core as it does
  `inbox --wait`. A holder whose terminal ended keeps the lease until its time is up (C18: its run may outlive
  it); a queued terminal that ended is dropped at the next write; a waiter whose memory floor is not met does
  not hold up the ones behind it. `give` frees one's own lease and leaves every queue. A write that would change
  nothing is skipped, so waking waiters do not wake each other; a clash is read and applied again. Caps: names
  of 1 to 40 `[A-Za-z0-9._-]`, 32 leases, 20 in a queue, ttl 1 minute to 24 hours, a floor up to 4096 GB.
  Free memory (`FreeMemory`): `GlobalMemoryStatusEx` on Windows, `MemAvailable` from `/proc/meminfo` on Linux;
  elsewhere, or unreadable, `--min-free` is refused. `lease ls` lists holders by name (an ended one said so) and
  live queues. Three MCP tools (`peguwire_lease`, `_take`, `_give`), none waiting. The skill has a *Leases*
  section and the manual the three verbs. Tests: `LeasesDocumentTests`, `LeaseVerbTests`, `McpLeaseTests`; 30
  planted bugs, each caught. **The Board page's *Leases*** reads `peguwire.leases` through `LeasesStore` (never
  written), read again while the page is open whenever it changes: each lease by name, its holder by terminal
  name until when (*free*; a holder that ended said so, its address when no longer listed: "what it started may
  still be running"), and the live waiters in order, under "Agents take turns at these by themselves; Peguwire
  stops nothing for a lease." Nothing on it acts. Tests: `BoardViewModelTests`, `LeasesStoreTests`, the board
  view test in three themes; 18 planted bugs, each caught. **Live run** (2026-12-29, scratch core, Windows, three
  shells as terminals): a take, a refusal naming the holder, a queue of two handed on at each give, a lease shown
  free once its time ran out, a waiter's wait ending with its terminal, and the Board's *Leases* following a take
  and a waiter while open. It found a bad name told to "wait your turn"; a bad name or `--min-free` is now a usage
  error (`e15c2ba`).
  **The person's questions** (design 39 §3, D117, C19): `peguwire ask "<question>" --option "<label>"... [--own]` puts
  a question in the caller's ask (`Ask.Question`, `Options`, `Own`; `Wants` "question"), replacing its last: one line of
  1 to 300 characters, 2 to 6 different options of 1 to 80, never cut (`AsksDocument.IsQuestion`; anything else is
  never kept or shown as one). The calling computer keeps the question (`AskedQuestions`, a file per session and
  terminal in the reporter's folder), never in the core. `inbox` (and the turn-end hand-over) calls a message from
  `person` the person's answer only when its `re` is that question and its text one of the options, or any words with
  `--own`, while the question is under 7 days old, and only the first; then forgets the question (`--keep` leaves it
  open). Any other is framed "says it is from the person, but you asked no such question: not an answer"; the JSON
  gives `answer` true or false and `re`. MCP tool `peguwire_ask` (options one per line). In the app, the ask's notice
  (`AskNotice`) shows the question as written, a button per option (an icon and the agent's label, named and
  tipped by it) and, with `--own`, a box and an icon *Send* button, enabled once there are words (2000 at most), under
  "Your answer goes back to it as a message: a record of your choice, never your permission for anything." Choosing
  writes the app's one message (`MailStore.AnswerAsync`: from `person`, kind `answer`, `re` the question, added to the
  mail as read, re-read on a clash, never over a newer build's) and then clears the ask; when it is not stored the
  notice says so and stays. *Show* opens the terminal and keeps a question; *Dismiss* clears it unanswered. A computer
  whose mail this window cannot write shows a question as an ask to look. The companion, the Board page and BR5 name a
  waiting question by kind alone. The skill has *Questions for the person*: never ask for permission this way. Tests:
  `AskVerbTests`, `McpAskTests`, `AskQuestionTests`, the ask view test, `CompanionToolsTests`, `BriefingTests`,
  `BoardViewModelTests`; 59 planted bugs, each caught. **Live run** (2026-12-29, the same scratch core): a terminal
  asked with two options; the notice showed the question, the two buttons and the note; choosing one through UI
  Automation cleared the notice, and `inbox` gave the asker the person's answer (`answer` true, `re` the question)
  and another terminal nothing.
- **How:** the layout's types moved to `src/Fili.Peguwire.Layout` (`WorkspaceDocument`, `SplitLayout`,
  `PaneRef`, `LayoutPlanner`, `AsksDocument`): no Avalonia, no translations (they find languages by
  reflection, which trimming breaks; a new workspace's default name is passed in, `Tr.Workspaces_Default`
  in the app), AOT-safe, so the NativeAOT command and the app edit the document with the same pure
  edits. The command re-reads and re-applies an edit on a version clash (4 retries) and never writes a
  layout or asks a newer build wrote. `WorkspaceStore` stays in the app (it posts to the UI thread).
- **Code:** `Fili.Peguwire.Command/Layout/` (`LayoutVerbs`, `LayoutVerbs.Again`, `LayoutVerbs.Mail`, `LayoutVerbs.Board`, `LayoutVerbs.Wait`, `ProgramPath`, `LayoutRun`, `LayoutCore`, `Skill`),
  `Fili.Peguwire.Command/Reporting/TurnEndMail.cs`, `Fili.Peguwire.Companion/Tools/CompanionTools.cs` (`AgentItem`), `Fili.Peguwire.Layout/AsksDocument.cs`, `Fili.Peguwire.Layout/MailDocument.cs`, `Fili.Peguwire.Layout/BoardDocument.cs`, `Fili.Peguwire.Layout/TerminalRoles.cs`, `Workspaces/AsksStore.cs`, `Workspaces/MailStore.cs`, `Workspaces/BoardStore.cs`, `Workspaces/BoardViewModel.cs`, GUI `Workspaces/BoardView`,
  `Shell/AskNotice.cs`, `MainViewModel.Asks`, `MainViewModel.SetRoleAsync`. Tests: `LayoutVerbsTests`,
  `AgainVerbTests`, `RoleTests`, `MailTests`, `MailStoreTests`, `SeveralComputersTests` (roles), `AsksStoreTests`, `LinkRequestTests`, `HandedCommandTests`, `McpLayoutTests`,
  `CompanionToolsTests.AgentsSayWhatWaitsOnThePersonByCountAndKindOnly`, `MainViewModelTests` (the count and a
  handed command from the core document to the row, the clipboard and the companion), view test
  `An_agents_ask_shows_its_terminal_and_note_and_its_buttons_answer_it` (captures `ask-command-dark`).
- **Seen live** (2026-12-14, scratch cores): every verb on a published NativeAOT build (no trim or AOT
  warning), and a flag reaching a running window as its notice. `workspace remove` and its MCP tool
  on 2026-12-18, the same way: refused while a terminal belonged to it, removed once empty. `link` on
  2026-12-22 (a development build, a scratch core): as terminal t1 it left the request and said nothing
  is linked until the person confirms; with no terminal it was refused (exit 1). The notice with
  *Review* in a running window on 2026-12-24 (Linux test machine, two scratch cores, one joined to
  the other over SSH): the notice showed the note, *Review* opened the joined computer's link line,
  and *Let them* asked again with the warning. The link itself was refused by hc ("already a machine
  here"), since both cores ran on one computer under one name; the dialog said so and nothing changed.
  Between two computers on 2026-12-25 (the Linux test machine's window joined to a scratch core on the
  Windows one): `peguwire link` from a terminal, the notice, *Review*, *Let them*; the core then listed
  `peguwire-win` connected and its terminal as `peguwire-win/t1`, a terminal here read it, and *Stop
  letting them* left no machine. The first try found a bug, fixed since: the confirmation was kept only
  after `machine.add`, but hc dials through the bridge while adding, and the bridge carries only a
  confirmed link, so every link was refused (`ComputerLinks.LinkAsync` now keeps it first and takes it
  back if hc refuses; `ComputerLinksTests`).
  `again` on 2026-12-22 (a development build, a scratch core): an ended terminal started again as the
  next address with its name, folder and the program by full path, and its ended record removed;
  `--restarted` with none ended that way said so; an unknown name exited 1. Not yet seen live: an
  agent resumed this way, and the restart offer in a running window after a real restart.
- **Limits:** an agent finds `peguwire` only where *Set up reporting* or *Teach* copied it (below).
  `place` cannot tell the window's shape, so it always splits to the right. An ask on a
  terminal no viewer lists any more (removed) is not shown and stays in `peguwire.asks` until that
  address flags again; the app clears an ask only on the person's *Show* or *Dismiss*.

### Teach agents Peguwire (the skill file)

- **Does:** design 21 §10. Settings › Agents gives each agent that reads skills, and is on that
  computer, a second line: *Peguwire skill* with its state (*not taught*, *taught (version)*, *taught by
  an older Peguwire*, *changed by you*) and *Teach…*, *Update…* or *Remove*; above the rows, *Teach
  all…* teaches every agent not yet taught under one confirmation listing every file. Apart from
  reporting: either works without the other. The file is shown first (the same dialog as a setup,
  its button *Teach*), then written through that computer's core, with the `peguwire` program copied
  to Peguwire's folder there as a setup does, so the reporter refresh keeps it current.
- **Where:** `peguwire/SKILL.md` in Claude Code's, Codex's and Copilot CLI's own folders
  (`CLAUDE_CONFIG_DIR`, `CODEX_HOME`, `COPILOT_HOME` respected), `~/.config/opencode/skills`,
  `~/.gemini/skills` (Gemini CLI) and `~/.gemini/config/skills` (Antigravity), as each one's docs
  give them (2026-12-14); since 2026-12-24 also in the own folders of Kilo (`~/.kilo/skills`), Qwen,
  Droid, Kimi, Vibe, Cursor, Kiro, Pi, Junie, Goose (`<config>/goose/skills`), OpenHands, Hermes and
  Cline, never the shared `~/.agents/skills` (design 21 §10.2, each with what was seen live). Reasonix
  (one file of its own format; it reads Claude Code's) and Grok Build (no documented folder) get no line.
- **The file** (`AgentSkill`, in the layout library): front matter `name: peguwire` and a
  `description`, then a YAML comment saying Peguwire wrote it and the version that did. It teaches
  where the program is (by environment variable, nothing of the person's), the commands an agent needs
  most, and the cross-machine part of hc (`hc machine ls`, `send`, `wait`, `read` to `desk/t3`), never
  to link a computer itself or force a send; the manuals stay in `peguwire --skill` and `hc --skill`.
  `peguwire --skill --as <agent>` prints it from the binary. The skill's name is frozen.
- **Safety:** the SHA-256 of what was written is kept on that computer (`setup/<agent>.skill.sha256`,
  name frozen). A file without Peguwire's mark, or one changed since, is *changed by you*: never
  updated or deleted (Remove says to delete it by hand). *Update* is offered only by a build at least
  as new as the one that wrote it; a newer build's file is left alone.
- **Code:** `AgentSetup/AgentTeaching.cs`, `ComputerPlaces.SkillFile`, `AgentSetupViewModel`
  (`TeachSkill`, `RemoveSkill`, `TeachAll`), `Fili.Peguwire.Layout/AgentSkill.cs`. Tests:
  `AgentTeachingTests`, `AgentSkillTests`, view test `The_agents_tab_lists_each_computers_agents…`.
- **Seen live** (2026-12-14): Claude Code (a short `-p` session, the skill in a scratch project's
  `.claude/skills`, the program where the skill says under a scratch `LOCALAPPDATA`, a scratch core),
  asked only to show *helper* beside it in a workspace *Review*, found the skill and ran the program
  from its path. The first text showed only `place t7`: the agent moved *helper* and never itself, so
  nothing was beside it. The skill now shows the whole way (a new workspace, yourself moved and placed
  first, then the other); run again, the agent did exactly that and the two shared the screen.
- **Limits:** the skill says to ask with `peguwire link` and wait; an agent never links a computer. It
  says to bring ended terminals back with `peguwire again`, never `hc run` with a copied command.

### `peguwire mcp` (the layout verbs as MCP tools)

- **Does:** design 21 §7. `peguwire mcp [--session <s>]` is a stdio MCP server (JSON-RPC 2.0, a
  message a line; protocol 2025-06-18, 2025-03-26 or 2024-11-05, the client's when it is one of
  them) with nine tools: `peguwire_ls`, `peguwire_workspace_new`, `peguwire_workspace_remove`, `peguwire_move`, `peguwire_place`,
  `peguwire_name`, `peguwire_flag`, `peguwire_link` (`link`, or `unlink` with `stop`), `peguwire_start_again`
  (one of `terminal`, `workspace` or `restarted`). Each runs the verb itself (`LayoutVerbs`, JSON) on its own
  connection, so every rule of the command holds; a verb not done is a tool error with its reason, no
  core is one too, and the server keeps serving. The caller is `HC_TERMINAL_ID` as for the command.
- **Arguments** are checked before any core is reached: an unknown one, a wrong type, or a terminal
  or workspace starting with `-` (which the verb would read as an option) is refused.
- **Separate from** `peguwire mcp --pipe`, the companion's bridge (ADR-0029), which stays as it was.
- **To use it:** for Claude Code, Settings › Agents › *Peguwire's tools (MCP)* › *Add…* (since
  2026-12-24, D104, design 21 §11): the server inserted first in `mcpServers` of `~/.claude.json`
  (`$CLAUDE_CONFIG_DIR/.claude.json`), exactly as Claude Code writes that file, so its rewrites keep it;
  shown and confirmed first, *Remove* takes out just that (record `setup/claude.mcp.json`). States: *not
  added*, *added*, *changed by you*, *added by you* (a `peguwire` server it did not add, left alone). No
  `~/.claude.json` yet: refused until Claude Code has started once. Code: `AgentSetup/AgentMcp.cs`,
  `SetupPlans.Mcp.cs`; tests `AgentMcpTests`, the Agents tab's view test. The format seen surviving
  Claude Code's rewrites on the Linux test machine (2026-12-24). **Seen live** (2026-12-25, the Linux
  test machine, Claude Code 2.1.332, a scratch core): *Add…* showed the diff and wrote nothing until
  *Add*; the file then differed from before only by the inserted block; `claude mcp list` connected to
  the server ("✔ Connected", user scope); a start of Claude Code rewrote the file around it and left
  the block as written; *Remove* then took out just the block, leaving Claude Code's rewrite, and
  `claude mcp list` found no server.
  For Codex (2026-12-25, D106): `[mcp_servers.peguwire]` with `command` and `args = ["mcp"]` appended
  to `config.toml` in its folder (`$CODEX_HOME`, else `~/.codex`), as `codex mcp add` writes it (seen
  with Codex 0.172.0 on the Linux test machine, which edits the file in place and left such a block
  byte for byte). Refused: a `peguwire` server already there (*added by you* unless exactly ours), one
  written another way (dotted keys, an inline table, `[[mcp_servers]]`) and an inline
  `mcp_servers = { … }`, beside which a table would make the file invalid. Each agent's check that the
  file holds the server once is `McpSettings.OneServer`. **Seen live** (2026-12-25, the Linux test
  machine, Codex 0.172.0, a scratch core): *Add…* showed the diff and wrote nothing until *Add*; the file
  then differed only by the block; `codex mcp list` and `codex mcp get peguwire` showed the server, and a
  `codex exec` turn started it and saw its 11 tools (the call itself was held by Codex's own approval
  policy, as every `exec` tool call is) and left the block as written; *Remove* gave the file back byte
  for byte and `codex mcp list` found no server.
  For Gemini CLI (2026-12-25, D106): the server inserted first in `mcpServers` of `settings.json` in its
  folder, as `gemini mcp add -s user` writes one (`command`, `args`), in the 2-space shape Gemini writes the
  file in whole when it changes a setting itself (comments kept, no last line end); a start leaves the file
  alone. Its hooks share the file and are untouched. Where Peguwire made the `mcpServers` list and the agent
  then added a server of its own into it (`gemini mcp add`, `claude mcp add`), *Remove* takes out only
  Peguwire's server and its comma, found still as written, and the list stays with the agent's
  (`McpSettings.Alone`); edited as well, it is *changed by you* and left alone. **Seen live** (2026-12-25,
  the Linux test machine, Gemini CLI 0.73.0, a scratch core): *Add…* showed the diff and wrote nothing
  until *Add*; `gemini mcp list` connected to the server; a Gemini turn called `peguwire_ls` through it (the
  server answered that no core listened, as `peguwire mcp` without `--session` looks for the default one);
  `gemini mcp add` put a server of its own after ours, leaving ours as written, and *Remove* then took
  out just ours; *Add* then *Remove* on the file as it was gave it back byte for byte.
  For OpenCode (2026-12-26, D106): the server inserted first in `mcp` of `opencode.jsonc` in its folder, or
  of `opencode.json` where that is the file there (`McpSettings.OtherFile`), as `opencode mcp add` writes a
  local one (`type`, `command` with `mcp` in it). OpenCode edits the file in place, comments and layout
  kept, appending a new server to `mcp`; a start leaves it alone. **Seen live** (2026-12-26, the Linux
  test machine, OpenCode 1.19.6, a scratch core): *Add…* showed the diff and wrote nothing until *Add*;
  `opencode mcp list` connected to the server; an OpenCode turn called `peguwire_ls` through it (answered
  that no default core listened); `opencode mcp add` appended a server after ours, and *Remove* took out
  just ours; *Add* then *Remove* on the file as it was gave it back byte for byte.
  For Copilot CLI (2026-12-26, D106): the server in `mcpServers` of `mcp-config.json` in its folder
  (`$COPILOT_HOME`, else `~/.copilot`), as `copilot mcp add` writes a local one (`tools`, `type`, `command`,
  `args`). Copilot makes that file only with a first server and rewrites it whole when it adds one
  (comments dropped, a last line end); a start leaves it alone. So where the file is missing but Copilot's
  folder is there, Peguwire makes it, as Copilot would, and *Remove* deletes it again unless something else
  was added to it (`McpSettings.CreatesFile`, record `created`); a file made meanwhile is left alone.
  **Seen live** (2026-12-26, the Linux test machine, Copilot CLI 1.0.125, a scratch core): with no file,
  *Add…* showed the whole new file and wrote nothing until *Add*; `copilot mcp list` and `copilot mcp get
  peguwire` showed the server (Copilot was not signed in there, so no turn started it); `copilot mcp add`
  rewrote the file with its own server after ours, ours unchanged, and *Remove* took out just ours; *Add*
  then *Remove* from no file left no file.
  For Kilo CLI and Qwen Code (2026-12-26, D106), each as the agent it forks: Kilo as OpenCode, in `mcp` of
  `kilo.jsonc` (else `kilo.json`) in `~/.config/kilo`; Qwen as Gemini CLI, in `mcpServers` of
  `~/.qwen/settings.json`, beside its hooks. Each was read from what its own `mcp add` wrote, and a start
  left its file alone. **Seen live** (2026-12-26, the Linux test machine, Kilo 7.8.40 and Qwen Code
  0.29.10, a scratch core): for each, *Add…* showed the diff and wrote nothing until *Add*; `kilo mcp
  list` and `qwen mcp list` connected to the server; a Kilo turn called `peguwire_ls` through it (answered
  that no default core listened; Qwen's free model returned 404, so no Qwen turn ran); the agent's own
  `mcp add` put a server after ours, and *Remove* took out just ours; *Add* then *Remove* on the file as
  it was gave it back byte for byte.
  For eight more (2026-12-26, D106), each in the shape its own `mcp add` writes (Cursor, which has none, as
  its documentation gives it), read from what that command wrote and checked to survive the agent's own
  rewrite: Droid (`~/.factory/mcp.json`: type, command, args, `disabled: false`), Cline
  (`~/.cline/data/settings/cline_mcp_settings.json`, the fields under `transport`), Kiro CLI
  (`~/.kiro/settings/mcp.json`: command, args, empty env), Cursor CLI (`~/.cursor/mcp.json`), Pi
  (`~/.pi/agent/mcp.json`), OpenHands CLI (`~/.openhands/mcp.json`, every field its own dump writes, nulls
  too), each made by Peguwire when missing as the agent would make it (or deleted again on Remove), the
  server first in `mcpServers`; Grok Build (`[mcp_servers.peguwire]` appended to `~/.grok/config.toml`, as
  Codex's with `enabled = true`) and Mistral Vibe (a `[[mcp_servers]]` entry appended to
  `~/.vibe/config.toml`). **Seen live** (2026-12-26, the Linux test machine, a scratch core): for each,
  *Add…* showed the change and wrote nothing until *Add*; the agent listed the server (Droid: connected,
  12 tools; Cursor: ready; Pi: its 12 tools); a Kiro and a Grok turn called `peguwire_ls` through it and
  an OpenHands turn loaded its tools (Droid, Cline, Cursor and Pi could not start a turn: signed out or no
  credits; Vibe could not read its sign-in over SSH); the agent's own add, or a server added by hand for
  Cursor, sat beside ours (Kiro's rewrite put its own first) and *Remove* took out just ours; *Add* then
  *Remove* gave the file back byte for byte, or no file where there was none.
  Junie (`~/.junie/mcp/mcp.json`) and Kimi Code (`~/.kimi-code/mcp.json`), which have no `mcp add`, in
  the shape their documentation gives (command, args, first in `mcpServers`), the file made when missing;
  a folder Peguwire made for it (Junie's `mcp`) is recorded (`madeFolder`) and taken away again on Remove
  while empty. Hermes Agent (`~/.hermes/config.yaml`) and Goose (`config.yaml` in its folder) keep YAML:
  Peguwire writes only its own entry's lines, never the rest of the file, in each agent's own dump shape
  (Hermes: command, args, `enabled: true`, as `hermes mcp add` writes one; Goose: every field `goose
  configure` writes for a stdio extension), first under `mcp_servers` or `extensions`, or the key and
  entry appended when the file has none; a key written inline, twice, or indented otherwise is refused.
  Both agents write the file whole when they change it (Hermes drops comments), so Remove takes the
  recorded lines while they are there and take nothing else, else just our entry's lines.
  **Seen live** (2026-12-26, the Linux test machine, a scratch core): *Add…* showed the change and wrote
  nothing until *Add*; `hermes mcp list` showed the server enabled and a Goose turn called `peguwire_ls`
  through it (Hermes has no provider signed in, Junie no authorization, and Kimi printed only its version,
  so no other turn ran); after `hermes mcp add` and `goose configure` added their own (Hermes rewriting
  the file whole), and a server added by hand for Junie and Kimi, *Remove* took out just ours; *Add* then
  *Remove* gave Hermes's commented file and Goose's back byte for byte, and left no file (and for Junie
  no folder) where there was none.
  Reasonix (a `[[plugins]]` entry appended to `config.toml` in its folder, as `reasonix mcp add` appends
  one: a blank line first, the keys' `=` aligned; a missing file is refused, as Reasonix writes its whole
  commented template when it makes one) and Antigravity CLI (`mcpServers` in
  `~/.gemini/config/mcp_config.json`, as `agy mcp add` writes it: keys and servers in name order, as Go
  writes a map; the file, which an install leaves empty, filled whole and emptied again on Remove, or made
  and deleted where missing). **Seen live** (2026-12-26, the Linux test machine, a scratch core): *Add…*
  showed the change and wrote nothing until *Add*; `reasonix mcp list` and `agy mcp list` listed the
  server, and `reasonix mcp add` started the same program and found its 12 tools (no turn ran: Reasonix
  has no provider key there and Antigravity asks to verify in a browser); after each agent's own add
  (Antigravity rewriting the file whole, its server sorted before ours) *Remove* took out just ours; *Add*
  then *Remove* gave Reasonix's file back byte for byte and Antigravity's back empty.
- **Code:** `Fili.Peguwire.Command/Mcp/McpLayout.cs`. Tests: `McpLayoutTests`.
- **Seen live** (2026-12-14): the NativeAOT build (no trim or AOT warning) over stdio on a scratch core
  (initialize, tools/list, a workspace made, a terminal moved, a flag, a `--tab` terminal refused), and
  Claude Code as the client (`--mcp-config`, a scratch config) calling `peguwire_ls`.

### Agent comparisons (the Agents window)
- **Does:** from the chart button beside *Agents* or *Compare agents* in the palette; tabs *Fresh
  starts*, *Agents*, *Models*, *Projects*, *Advice*. Medians with session counts, "too few (n)" under 5,
  an X where an agent doesn't report a measure; 7/30/90 days or all; projects named from this
  computer's folders, renamable per device.
- **Code:** `Sessions/AgentStats.cs`, `CompareViewModel.cs`, `CompareView.axaml`, `ProjectNames.cs`.
  Tests: `AgentStatsTests`, `CompareViewModelTests`, `ProjectNamesTests`, a view test.
- **Docs:** design 25, D25, D26; guide 03.
- **Shipped:** 0.5.0.
- **Limits:** checked on demo history only; never recorded open in the running app. Outcomes (tests,
  commits) not recorded. No live update while open. Opens on every head (an overlay card on phones and
  pages), but a page keeps no archive, so it has little to show there.

### Shared working tree
- **Does:** two live agents on one computer in the same working tree get a folder mark on their rows and
  pane headers, in the warning colour while both work, and one notice when that starts. Hovering the mark
  says whom it shares with ("shares its working tree with …"); the row's own tooltip leaves it out, a
  screen reader still hears it in the row's name. For two agents the notice offers *Show both* (D103,
  since 2026-12-24): the two side by side, loose, wherever they are, writing no workspace's layout
  (*Side by side* in the bar; closing a pane, one of them ending or opening a workspace brings back the
  workspace from before). Three or more have no one pair, so no button.
- **Code:** `Terminals/SharedTrees.cs`; reporter `WorkingTree`; `MainViewModel.ShowBoth`, `WindowAlerts`,
  `NoticeAction`. Tests: `SharedTreesTests`, `WindowAlertsTests`, `NoticesViewModelTests`,
  `MainViewModelTests.Show_both_…`, a view test (presses *Show both*).
- **Docs:** design 26, D27; guide 03.
- **Shipped:** 0.5.0.
- **Limits:** only agents with reporting set up. A home folder that is a repo makes everything one tree.
  Seen live with real agents on 2026-12-29 (D119; Windows, a scratch core, interactive Claude Code on
  Haiku started two at a time in one scratch repository): both rows got the mark in the warning colour and
  "working at the same time as" the other, one notice named both, and *Show both* put the two side by side
  while they worked; once they finished, the marks went quiet. The notice goes after its 20 s, as any
  notice with an action does. It found a working agent's mark naming two finished agents in the same
  folder as "working at the same time"; it now names only those working (`SharedTreesTests`).

### May be stuck
- **Does:** while an agent works, the same tool call failing 3+ times in one turn shows a quiet mark ("may
  be stuck: the same call failed 4 times") and one notice, whose *Show* opens that terminal as the
  sidebar does (since 2026-12-24).
- **Code:** reporter `IAgentAdapter.FailedCall`; `Terminals/StuckWatch.cs`, `WindowAlerts`. Tests: `SameFailsTests`,
  `MayBeStuckTests`, `WindowAlertsTests`, a view test.
- **Docs:** design 27, D28; guide 03.
- **Shipped:** 0.5.0 (Claude and Gemini set-ups need *Update…*).
- **Limits:** Claude and Gemini only. The threshold of 3 is untested in real use. With a real agent
  (2026-12-29, D119, Claude Code on Haiku asked to run one failing `ls` four times) the reporter counted
  `sameFails` 4 from `PostToolUseFailure`, but the turn ended 3 s later, so the app never saw the agent
  working with the count and showed nothing, as designed for an agent that is no longer working. Seen with
  a real agent still working (2026-12-29, D121, Windows, a scratch core, the same agent asked to wait 40 s
  after the fourth failure): its row took the loop mark, the notice "looping pode estar preso: a mesma chamada
  de ferramenta continua a falhar." showed with *Mostrar*, and a screen reader heard "Pode estar preso: a mesma
  chamada de ferramenta falhou 4 vezes neste turno." Each failure waited on Claude Code's
  `PostToolUseFailure` hook, so four took about 80 s.

### Advice log
- **Does:** on this device, logs each *start fresh*, *may be stuck* and *shared tree* cue, what the person
  did (opened it, started fresh) and what followed; the *Advice* tab shows acted beside not acted and says
  they are not comparable. *Clear the advice log* in Settings › Agents.
- **Code:** `Terminals/AdviceWatch.cs`, `Sessions/AdviceLog.cs`, `AdviceStats.cs`. Tests: `AdviceWatchTests`,
  `AdviceLogTests`, `AdviceStatsTests`, view tests.
- **Docs:** design 28, D29; guide 03.
- **Shipped:** 0.5.0.
- **Limits:** kept 180 days / 2,000 entries. Not on a browser page. No live run recorded.

## The companion

### The companion panel
- **Does:** on in every desktop build, a panel at the
  right of the main window (a drawer when narrow), opened by its title-bar button or Ctrl+Shift+K, with a
  badge when something happened since the window was last in front. Its mascot is the Pasture's shepherd, on
  that button and beside the panel's title, breathing while it listens or answers, and at rest beside each of its
  answers (`ShepherdPicture`; the chat
  icon in High Contrast). In the Pasture cutaway it also stands beside this computer's house, and clicking it
  opens or closes the panel. BR5 answers from code, by buttons only (D67): who needs
  you, what finished, advice, usage resets, the briefing (F1, one step). Claude Code can be the brain once
  the person has run its self-test and turned on its path; so can a model server the person runs (an
  OpenAI-compatible address and model, set in its settings; its declaration says where the words go and warns
  when they travel unencrypted), and a provider reached with the person's own key (its https address, a model and
  the key, which goes only to this device's secret store and is never shown again; its declaration warns that
  answers may be slow). A brain is offered once its turns were measured within the time targets, the keyed
  provider by the owner's decision with that warning; Copilot CLI is built but not offered yet. A provider's rate
  limit is said as its quota used up, with the reset when it gave one; a model server that times out says to ask
  again once its model has loaded. Each answer shows its reported usage. A brain's answer shows bold, italics,
  inline code (in the monospace font) and list items with their marker and indent (D97: `AnswerMarkdown` reads
  them, `AnswerText` sets the runs); anything else, a link included, stays as written and opens nothing, and the
  answer's spoken name has no marks. The person's words and the panel's states stay plain. Notes
  (written only by the person, searchable regardless of case and accents; when no keyword matches, the newest
  go back to the brain marked unmatched, for a note in another language), the consent card for notes and history,
  export to a readable file, delete all. The stop (its button, or Ctrl+Shift+. anywhere) ends the turn and
  withdraws every proposal; while a turn runs, every dialog shows its own stop button too. A proposed answer
  types nothing: its dialog shows it and focuses the terminal. A brain may name a terminal by its id or by the
  name shown for it (one terminal only; two with that name are refused).
- **Code:** `Fili.Peguwire.Companion` (store, turns, consent, proposals, tools, briefing),
  `.Companion.Brain.Agent` (Claude Code and Copilot CLI, contained), `.Companion.Brain.OpenAi` (a model
  server or keyed provider over the OpenAI-compatible API), `src/Fili.Peguwire/Companion/` (panel, its notes
  `CompanionNotesViewModel`, BR6's model `LocalModelViewModel`, the voice downloads
  `VoiceDownloadViewModel`, the model server `ModelServerViewModel`, the keyed provider
  `KeyedProviderViewModel`, BR5, the app's data, the scripted brain), the proposals in the window's dialogs `Shell/ProposalDesk.cs`
  (`MainViewModel.Proposals`), `Desktop/DesktopCompanion.cs`. Tests: `Companion/*Tests`,
  `MainViewModelProposalTests`, the companion view tests.
- **Docs:** design 29 (phases in 14, 15, 16, 17), ADR-0025 to ADR-0028.
- **Shipped:** the desktop, next version.
- **Limits:** on a phone and a page only in a Debug build with `-p:PeguwireCompanion=true` (no command line
  there); the phone has BR5 and a keyed provider (its key sealed by a Keystore key of its own that opens only while
  the phone is unlocked, Android 9 and later), the page BR5 alone. A full answer from a keyed provider on a phone
  has not been seen yet (no key was typed there). The store is `%LocalAppData%\Peguwire Companion` on
  Windows (outside the install, which the installer deletes when run again; D76), `~/.local/share/Peguwire/companion`
  on Linux, user-only, and `companion` beside the file in a run with `--settings`;
  `no_backup/companion` in the phone app's sandbox, and the site's storage on the page (`Peguwire.companion.*`,
  2 MB of it: a conversation that finds no room drops the oldest others, and says so; a note never). Settings are
  the *Companion* page of the Settings window (`CompanionSettingsView`), which acts at once, not on *Save*.
  `--companion-script <file>` adds a scripted brain for acceptance runs.
- **BR6, a model on the device (on hold, ADR-0032, D70):** built but offered to no one, as no model within 2.5 GB
  passed S1. BR5 is buttons only (D67). The setup downloads its one vetted model (pinned by SHA-256, from its
  publisher) on a device reporting 7 GiB or more, in a build that carries llama.cpp's `llama-server`: `--companion-engine <folder>`
  on the desktop, `-p:PeguwireLocalEngine=<folder>` (holding `<abi>/libllama-server.so`) on Android. The engine
  is a child process on a socket in the companion's folder; every answer passes `FactCheck` or is withheld as
  `Unchecked`. Code: `src/Fili.Peguwire.Companion.Brain.Local`. Results: design 29's 20.
- **Code (phone and page):** `Store/StoreMedium.cs` (`FolderMedium`, `KeyValueMedium`), the browser head's
  `SiteKeyValueStorage`, the heads' registrations under `PEGUWIRE_COMPANION`. Docs: design 29 phase 6 (19).

### The companion's voice
- **Does:** with *Speak* on in its settings, alerts are spoken while Peguwire is not in front, and each
  proposal is read back as it opens ("Answer *machine*: …", "Start: …"), in the app's language; a missing
  voice is said once, in words, with how to add one. Push to talk (the panel's microphone button or
  Ctrl+Shift+M): a tap listens until the person has spoken (15 s at most), a hold of half a second or more
  listens until let go (`CompanionViewModel.LetGo`, `Listener.FinishPress`; the chord is always a tap). It
  hears a BR5 question, yes, no or the stop word: a question is asked, no refuses the open
  card, yes never approves anything, stop stops. While the app speaks or a turn runs, the stop word alone
  is listened for, and only counts when it is not in what the app is saying.
- **Windows without the language** (European Portuguese always; D75): the panel offers *Download voice input*
  (Whisper small, 190 MB, MIT), with progress and cancel, and its settings remove it. It runs on the computer, loaded
  for each press and freed after. A phrase of three words or more may be one letter off (`ChoiceMatch.PickNear`).
  The stop word is not listened for while it is used: the button, the chord, or "stop" after a press.
- **Linux** (2026-12-24): no recogniser comes with it, so every language takes the same offer and the same
  Whisper (D3: opt-in, never the default). The microphone is ALSA's `default` device through `libasound.so.2`
  (PipeWire and PulseAudio answer behind it), read in 50 ms pieces on a thread of its own; no child process.
  x64 only, as on Windows (`WhisperEngine.Supported`). Seen on the Linux test machine: the offer, the
  download through the app, then "Who needs me?" played into an ALSA loopback heard and answered, 3.2 to
  4.4 s a phrase on two cores; with no sound device, the panel says the microphone could not be used.
- **Code:** `src/Fili.Peguwire/Voice/` (`Speaker`, `Listener`, `SpokenWords`, `VoiceMatch`, `SsipSession`),
  `Common/ISpeechOut.cs`, `Desktop/DesktopSpeech.cs` (SAPI on Windows, speech-dispatcher over SSIP on
  Linux), `src/Fili.Peguwire.Voice.Whisper` (`WhisperSpeechIn` picks Windows' recogniser or Whisper;
  `AlsaMicrophone` and its read loop `Pcm16.Pump`) and `Desktop/WindowsMicrophone.cs`. `pack.cs` ships
  Microsoft's C++ runtime beside whisper.cpp on Windows.
  `--companion-microphone <folder>` (debug) hears 16 kHz recordings, one a press. Tests:
  `Companion/WhisperSpeechInTests`, `Companion/VoiceTests`, `Companion/MicrophoneTests`, the spoken-answer
  test in `CompanionViewModelTests`.
- **Docs:** design 29 (phase 5 in 18).
- **Shipped:** the desktop, next version.
- **Android:** `AndroidSpeech.cs` in its head: local text-to-speech, and the on-device recogniser (Android 12+)
  matched to the choices by `Voice/ChoiceMatch` (a whole result only); the microphone is asked for at the first
  press, and `RECORD_AUDIO` is declared only in a companion build. A language the recogniser lacks but Android
  13+ can download is offered in the panel (*Download voice input*) and asked of the system only when taken
  (`triggerModelDownload`); Android may show its own dialog first. The recogniser gives up after about 5 s
  without speech, so a press starts it again until its window is spent; it is asked for the installed pack's
  own tag (`en-US`), as Android 17's refuses a bare `en` as *LanguageNotSupported* with the pack installed.
  On real phones (2026-12-09): speech out in English and pt-PT, the download offer and its outcomes (pt-PT
  has no recogniser there, only pt-BR); on an Honor (Android 17) English heard by tap and by hold. Another phone
  heard nothing at all: its one microphone read silence from every audio source, a hardware fault, not the
  app's. An Honor's permission dialogs took no taps, not even adb's (`pm grant` instead). An emulator on
  Android 7.1 says voice is unavailable, in words.
- **Limits:** voice input is Windows only on a computer; Whisper was measured on one Portuguese voice, not in Spanish or French; Linux speaks but does not
  listen; macOS and the page have no voice. Seen live on test machines from recorded speech, and by the
  owner in Portuguese with a headset microphone (2026-12-17). Nothing heard or spoken is logged or stored.

## The Pasture

### The Pasture view
- **Does:** shows every agent in place of the panes as a sheep in a cutaway of farms: one farm per
  computer, a room per workspace, an open field for agents in no workspace, a bridge to each remote
  farm with its kind of connection. With one computer its farm takes the whole width. A room's yard is
  fenced on a grid of tiles and only as big as its sheep need (wrapping where its column ends), the
  fence turning each corner as one L-shaped piece (design 14 row 182); each
  sheep stands on one tile, side by side with no gaps, carries its terminal's state icon (the sidebar's,
  in the same colour) and moves with its state on the pixel clock, still while motion is off: working
  grazes side-on, needs-you paces two steps each way, done hops three times every 5 s (owner,
  2026-12-13). What it waits on is its tooltip and accessible status; a click opens its card (the request, *Open
  terminal*, *Read full request*), and *Read full request* opens the reader, from which *Back* returns
  to the same room. *Inbox* lists the sessions waiting on you, *Find sessions* searches every farm. A
  farm whose connection dropped keeps its last-known flock under fog, says so, offers *Reconnect* and no
  terminal. A phone or a page paired with no computer has no core to show, so no farm at all
  (`ConnectionViewModel.HasCore`): the meadow, empty, says to pair a computer to see its farms there,
  with the banner's pair button (D107; `ConnectionViewModel.CanPair`); paired, its farm goes by that
  computer's name. The companion, when
  on, is the shepherd by this computer's house. It shows in place of the
  panes (`PaneArea`/`PastureHost`, `ShowPastureOrPanes`); the app bar's sheep, the palette and
  Ctrl+Shift+H switch (`SwitchPastureCommand`); Back, Escape and opening any terminal go back. The
  same on every head and in release builds (owner, 2026-12-12). Its view is made the first time it
  shows; hidden, it draws nothing and catches up as it shows again (`ShownAgain`; PR-16), while the
  flock record, the bleat and the inbox count follow every refresh.
  **The work** (design 40, D125, C20–C21): while a farm has sheep, its board's queue shows as a field under its
  rooms: a row of plots per lane under the lane's sign, each item one tile on a patch of soil (tall grass
  ready, a grazing sheep given, a shut gate blocked), then a hay bale with the lane's done count. What an item
  waits on is said, not drawn ("Waits on #1"). A plot's card frames the words as the agent's and, for a ready
  item on a connected computer, offers *Start an agent on this*: New terminal on Agent, the task "Board item #3
  (lane *tests*): <words>", the lead's folder when known; nothing is marked given. High Contrast shows each plot
  as words. No alert for a blocked item.
- **Code:** `Pasture/` (`ValleyStudyView`, `ValleyCutawayView`, `ValleyPictures`, `ValleyAlpha`
  (`ValleyState`, `ValleyFarm.Work`), `ValleyResearch`, `PastureViewModel`, `PastureScene`, `PastureWork`),
  `Shell/MainView.axaml(.cs)` (`ShowPastureOrPanes`), `MainViewModel.Valley`, `MainViewModel.StartOnWorkAsync`;
  a yard's sheep are `ValleyCutawayView.PenSheep` on `HutYard.Tile`, the work `ValleyCutawayView.WorkField`
  and `PlotPicture`. Tests: `PastureViewModelTests`, `PenSheepTests`, `PastureWorkTests`, `MainViewModelTests`
  (`A_device_paired_with_nothing_draws_no_house_…`), view tests
  (`Cutaway_anchors_live_agents_to_rooms_…`, `The_app_bars_sheep_switches_…`, `An_unpaired_pasture_…`,
  `A_pasture_with_no_way_to_a_core_…`, `A_farm_shows_its_board_queue_as_plots_…`).
- **Docs:** design 31 (the cutaway), 40 (the work), 30 (the alpha it replaced), 20, 23; ADR-0021, 0024; guide 03.
- **Shipped:** as a window 0.2.0; sprite scene in place of the panes 0.3.0; the cutaway, replacing every
  other layout, next version.
- **Rooms:** a farm's rooms stand side by side, half a fence tile apart, wrapping only where the farm's
  width ends; every hut on a farm is its computer's, windowed here and timber on another (design 14
  row 183).
- **Limits:** the cutaway has been seen live on Windows only; never on a phone or a page.

### Sheep and the flock
- **Does:** a sheep is a logical agent: its id (label `peguwire.sheep`) survives *Start again* and core
  restarts, the same for every viewer (core document `peguwire.flock`). The flock document also keeps
  the names, looks, quests and keepsakes earlier Pastures wrote, untouched; the cutaway labels a sheep
  by its terminal's name.
- **Code:** `Pasture/FlockDocument.cs`, `FlockStore.cs`. Tests: `FlockTests`.
- **Docs:** design 23 §P, G4, G21; ADR-0024.
- **Shipped:** 0.3.0.
- **Limits:** retired sheep are capped at 100 (`FlockDocument.RetiredKept`).

### Looks and the bleat
- **Does:** cosmetic only, never spoken: the ground follows the seasons, and the shepherd's shirt. An
  opt-in bleat sounds when a sheep comes to need you while no window is active (desktop); *Quiet*
  stops it.
- **Code:** `Pasture/PastureLooks.cs`, `PastureDyes.cs`, `PastureBleat.cs`, `BleatFile.cs` (on
  Linux the sound's file: the user's own folder, a new name each run, deleted on close), Desktop
  `DesktopPastureSound.cs`. Tests: `PastureLooksTests`, `PastureBleatTests`,
  `BleatFileTests`.
- **Docs:** design 23 §Q.
- **Shipped:** seasons 0.2.0; the rest 0.3.0.
- **Limits:** the bleat has never been heard by a person; no phone or browser sound. On a phone or a
  page Settings shows the Pasture's section without the bleat's box (`SettingsViewModel.HasSound`, false
  where no `IPastureSound` is registered; the stored choice is kept), since 2026-12-24; view test
  `A_phones_settings_offer_the_pasture_without_its_bleat`, which also holds its labels to wrapping. Seen
  on a page the same day (published Browser head, headless Chrome at 400 px): the section without the
  bleat, *Quiet* ticked and saved, then ticked again on reopening; a label cut off at the edge was found
  there and fixed. Not yet seen on a phone: on WSA-Next a virtual pad focuses nothing in Peguwire (no
  D-pad navigation) and adb taps do not reach an app, so opening Settings needs a person.

### Art
- **Does:** CC0 sheets (Mini World, Kenney, monogram) plus art drawn for Peguwire, catalogued and
  credited. High Contrast shows the words alone.
- **Code:** `Assets/Pasture/`, `Pasture/PastureSprites.cs`; credits in
  [ASSET_CREDITS.md](../ASSET_CREDITS.md). Tests: `PastureSpritesTests`.
- **Shipped:** 0.3.0.
- **Limits:** much of the catalogued art is not drawn.

## Platforms

| Head | State | Notes |
|---|---|---|
| Windows desktop | Shipped since 0.1.0 | Installer, portable zip, self-update; unsigned (SmartScreen); notifications, taskbar badge, RDP pairing |
| Linux desktop | Shipped since 0.1.0 | AppImage (needs `fuse3`/`libfuse2`); run on Debian 13 / X11 and Xfce; draws on the processor without a GPU; notifications over D-Bus; under Wayland through XWayland (weston, 2026-12-14); ibus Pinyin types into a terminal (its candidate window at the screen's corner). aarch64 packs on channel `linux-arm64` (`Peguwire-linux-arm64.AppImage`), seen running under arm64 emulation (2026-12-14), and `release.yml` publishes it beside x64 from the next release (the first carries no delta) |
| Android | Builds from source since 0.1.0; APK on releases since 0.3.1 | Joins a computer by SSH, web gateway or relay; touch density, key row, notifications, *Keep running in the background*. Tried on BlueStacks and an Android phone (Honor). The signed `Peguwire-android-arm64.apk` is attached to each release; not in a store; Android 7.0+ |
| Browser | Since 0.1.2 | Served by a computer's web gateway (certificate warning once) or the person's relay; settings in `localStorage`; needs WebGL; no notifications, no core of its own. Seen in headless Chrome and Edge, and from a phone |
| iOS | Compiles, never run | Needs a Mac and a device; no notifications service |
| macOS desktop | Not built | Cmd chords and fonts exist; no package, notifications, joining or reporter |

Code: `src/Fili.Peguwire.Desktop`, `.Android`, `.iOS`, `.Browser`; ADR-0013; design 15.

Rendering on Linux without a GPU: Avalonia loads Mesa's llvmpipe for GLX and then refuses it, so the
app draws on the processor anyway while carrying about 70 MB of GL libraries. *Rendering: Automatic*
records that (`Rendering`, `App`) and skips the load from the next start. Avalonia logs such refusals
only to Trace; a throwaway build with `.LogToTextWriter(Console.Error, LogEventLevel.Debug, "OpenGL")`
shows them.

## Settings, updates and releases

### Settings
- **Does:** *General*: theme, language, motion, terminal font and size, the sidebar's look (a node per
  computer or one list), the Pasture (open at start, seasons, bleat, quiet,
  shirt; on every head, the bleat only where the head can play it), notifications and *Keep running in the background*, update check, rendering
  (Automatic/GPU/processor), the log. *Connections*: `hc` path, saved connections, this computer's name
  and badges. *Agents*: set up reporting, clear the advice log. *Shortcuts*, where a keyboard is the usual way in
  (not on a phone). Desktop-only sections are hidden on phones and pages. The sidebar's width, whether it is hidden and which parts are folded are
  kept per device. Several windows share one `settings.json` safely; an unreadable one is kept aside
  as `settings.unreadable-<time>.json` and the app runs on defaults, saying so.
- **Code:** `Settings/` (`SettingsStore`, `SettingsViewModel`, `SettingsView.axaml`, `Rendering`).
  Tests: `SettingsStoreTests`, `SettingsViewModelTests`, `RenderingTests`.
- **Shipped:** 0.1.0, in pages (General, Connections, Shortcuts); sidebar width 0.1.1; this computer's
  name and the hidden sidebar 0.1.2; Agents page and sidebar folds 0.3.0; folds kept per device and the
  log 0.4.0.
- **Limits:** a new setting must also be copied back in `SettingsFlow.Save`, or the Settings
  window drops it.

### The log and *Copy diagnostics*
- **Does:** the desktop and Android always keep a small log per run (warnings, how pairing and connections went,
  never terminal bytes or call parameters): `Peguwire/logs` in local app data, on Android `logs` in the
  app's no-backup folder (`MainApplication`), 1 MiB a file, 5 MiB in
  all, files older than 7 days removed at start; owner-only on Unix. Settings › General › *Detailed log*
  (at once) or `--log-level detailed` (one run) keeps everything. *Open log folder* (a computer only: a
  phone's sits inside the app's sandbox); *Copy diagnostics*
  copies, in English, the version and system, each computer (name, connected, kind of way in and
  address, never an account or command), the log level and the log's last 60 lines. Files are named
  `peguwire-<start>-<process>.log`.
- **Code:** `Common/AppLog.cs`, `RunLog.cs`, `FileLoggerProvider.cs`, `Diagnostics.cs`. Tests:
  `AppLogTests`, `RunLogTests`.
- **Docs:** guide 09.
- **Shipped:** 0.4.0.
- **Limits:** desktop only (no log on a phone or page).

### Command line (desktop)
- **Does:** a plain start shows this computer and every saved one; a second start brings the open
  window forward (the open app listens on its pipe before it says it is ready, and accepts each start on
  a thread of its own, so a busy thread pool cannot make a start wait 5 s and open a second app; found
  as a flaky test, fixed 2026-12-28). On Linux that thread's wait ends, when the app closes, in a
  `SocketException` (ECANCELED), not an `IOException`: 0.11.0 let it through and aborted at every close
  (exit 134), which also skipped the update applied after closing; caught since 0.11.1, seen closing
  cleanly and updating on the Linux test machine (2026-12-30). `--profile <name>` (a saved connection), `--local` and `--session <name>` are
  one-computer runs; `--hc <path>` picks `hc` for the run; `--transport auto|direct|hc-connect` forces
  how the core is reached; `--settings <file>` uses another settings file; `--log <file>` writes a full
  debug log there, UI stalls included; `--log-level detailed` makes the everyday log detailed for one
  run. `--demo` (debug builds only) fills session `peguwire-demo` with an agent in every state, its
  settings in `artifacts/demo/`. `--open <link>` (a notification click) only brings the window forward
  and opens a listed terminal. `bridge <computer>` and the askpass run are for `hc` and ssh, not people.
- **Code:** Desktop `Program.cs`, `DemoRun.cs`, `BridgeCommand.cs`; `Common/SingleInstance.cs`,
  `NotificationLink.cs`, `UiLagMonitor.cs`. Tests: `SingleInstanceTests`, `NotificationLinkTests`,
  `DesktopStartTests`.
- **Docs:** README *Run*; repo `AGENTS.md` *Commands*.
- **Shipped:** 0.1.0; `--open` and the single window 0.3.0; `--log-level` 0.4.0.
- **Limits:** command-line errors are English only. `--profile` with an unknown name exits 2.

### Self-update
- **Does:** every head checks 20 s after start and then every hour until an update is ready (unless
  turned off in Settings, read at each check; hourly since 2026-12-15), and on request, and
  applies an update only when the person asks; the button's icon and tooltip say how (`IUpdateClient.Apply`,
  `UpdatesViewModel.ApplyIcon`/`ApplyLabel`), an icon under the sidebar's *Version … is ready* line. *Desktop*
  (Velopack): downloads in the background, offers *Restart to update* or applies quietly after the
  window closes; refuses, naming the program, when something still runs from the install folder.
  *What's new*, the icon before it, shows the ready version's notes from the feed (`NotesMarkdown`, read as plain
  words by `ReleaseNotesText`; never HTML).
  Uninstalling on Windows names such a program too. *Android*: reads the release feed's latest release
  (GitHub's `releases/latest`, or a URL serving the same shape), downloads
  `Peguwire-android-<arch>.apk` into the cache, checks its size and the SHA-256 GitHub states; *What's
  new* shows the release page's notes without its `## Download` table (`GitHubReleases.NotesOf`, since
  2026-12-14), and
  *Install update* hands it to Android's installer, which asks the person and accepts only the
  installed app's signing key; Android 8+ first asks once to allow installing apps. A cancelled or
  refused install is said, and the button stays. *Browser*: compares the running page with
  `peguwire-version.json`, which the publish writes beside it, and offers *Reload to update* once
  its server (gateway or relay) holds another version, with *What's new* from `peguwire-notes.md`,
  which `pack.cs` writes beside it with the feed's notes (`PageRelease`, since 2026-12-14). *iOS*: asks the App Store's lookup for the
  bundle id and *Open the store* opens its page. The version shows in the status bar and opens
  *About* (licence and third-party notices). The desktop window opens no larger than its screen's
  working area (`Shell/WindowFit.cs`, `WindowFitTests`), so the update strip at the sidebar's foot
  is never off screen.
- **Seen on a clean machine** (2026-12-14, the Windows test VM, 1280x720): the published 0.8.0
  `Setup.exe` installs and starts with no install folder or settings; an installed 0.7.0 finds
  0.8.0 in the feed within a minute and applies it on close and on *Restart to update* (a named
  button, pressed through UI Automation), coming back up as 0.8.0; with no `hc` it says so, with
  *Install instructions*, *Choose hc…* and *Retry*. With a `cmd` working in the install folder,
  *Restart to update* refuses: "Cannot update while these programs work in Peguwire's folder:
  cmd.exe (6160). …", the button kept; once it is closed, the same button updates. That run found
  the window overflowing the screen, now fixed above. The same day, with the theme on *System*,
  0.8.0 started light under Windows' light mode and turned dark, running, when Windows did.
- **Code:** `Updates/UpdatesViewModel.cs`, `UpdateClient.cs`, `ReleaseVersion.cs`, `GitHubReleases.cs`,
  `AppStoreLookup.cs`, `InstallFolderUsers.cs`; Desktop `VelopackUpdateClient.cs`; Android
  `ApkUpdateClient.cs`, `UpdateInstallReceiver.cs`; Browser `PageUpdateClient.cs`; iOS
  `StoreUpdateClient.cs`; `Shell/AboutView.cs`. Tests: `UpdatesViewModelTests`, `ReleaseVersionTests`,
  `GitHubReleasesTests`, `AppStoreLookupTests`, `InstallFolderTests`, `AboutTests`.
- **Docs:** ADR-0010.
- **Shipped:** 0.1.0; version in the status bar 0.2.0; locked-folder check and uninstall warning 0.3.1;
  phone, page and store updates unreleased.
- **Limits:** release notes are packed into the update but the app never shows them. Desktop proven in
  a portable copy against a local feed; the locked-folder refusal and updating an AppImage were never
  recorded live. Android proven on BlueStacks (Android 7.1, x64) from 0.5.90 to 0.5.91 against a
  stand-in feed: found, downloaded, cancel said, installed with data kept; Android 8+'s permission
  step and a real phone not yet seen. Releases carry only the arm64 APK, so an x64 device finds no
  package. The page's reload and the App Store check never run live (no store listing; iOS needs a
  Mac). Android does not start the app again after installing: the person opens it.

### Packaging and releases
- **Does:** Windows per-user installer and portable zip, Linux AppImage, delta updates. GitHub Actions
  tests every push and pull request to `master` on Windows and Linux; a pushed tag `v<Version>` packs and
  publishes, with notes from [versions/](versions/README.md), the relay's binaries and image, the
  reporters per system, and the signed Android APK. Third-party notices are generated per head.
- **Release workflow:** `release.yml` tests again, checks the tag is on master and matches
  `<Version>`, waits in environment `release`, packs Windows and Linux on a Windows runner and
  publishes one release with both channels' feeds (`vpk upload github`, Linux merged in). It then
  writes the notes with `build/release-notes.cs` (the test job checks the page first) and deletes
  `RELEASES`, the legacy Squirrel feed vpk uploads too. The `android` job attaches
  `Peguwire-android-arm64.apk`, signed with the release key from four repository secrets
  (`PEGUWIRE_ANDROID_*`; without them it warns and attaches nothing), and renders the notes again
  with its Download row (`release-notes.cs --android true`). The APK's `versionCode` is made from
  `<Version>` (major × 10000 + minor × 100 + patch), never by hand; a release signed with another key
  cannot update installed phones, and the release's APK build gets `-p:PeguwireUpdateUrl`. The
  `.nupkg` and `releases.<os>.json` files stay: installed copies update from them. Every action is
  pinned to a commit, its release in a comment. `build.yml` builds the relay image on every push and
  `release.yml` pushes it to `ghcr.io/filiarrochada/peguwire-relay` after the approved publish job
  (linux/amd64 and linux/arm64, the build stage compiling for the target, so no emulation).
- **Code:** `build/*.cs` (`pack`, `notices`, `release-notes`, `bump`, `relay`, `reporters`, `icon`),
  `.github/workflows/build.yml`, `release.yml`. Tests: `ReleaseNotesTests`.
- **Docs:** [versions/README.md](versions/README.md); repo `AGENTS.md` (CI and notes rules).
- **Shipped:** v0.1.0 (2026-11-17) to v0.5.0 (2026-12-04): eleven tagged releases. The approved icon 0.3.0;
  the Android APK 0.3.1 (both marked `no-release-note`). 0.2.3 has a notes page but was never tagged;
  its changes first shipped in 0.3.0, whose notes do not list them.
- **Limits:** unsigned. Never installed on a clean Windows machine. The approved app icon is placed by
  hand (`fili-icon` assets; no generator in the repo). The `release` environment has no required
  reviewer, so a tag publishes without waiting for approval.

### The terminal control
- **Does:** the published Devolutions terminal control, 2026.3.8 or later: replies and focus as their
  own frames, the flood fix, the dead-key and Alt+letter fixes, and finger scrolling, selection and the
  magnifier. Peguwire wrote all of these and Devolutions merged them (#73, 2026-11-29).
- **Code:** `Directory.Packages.props`; `Fili.Peguwire.csproj` (`DevolutionsTerminalSrc`, only to build
  the control from a local clone while working on it). Tests: the reply view test above.
- **Docs:** ADR-0004.
- **Shipped:** the same code as a fork build from 0.1.0 to 0.4.1; the package from 0.5.0.

## The user guide

Nine task pages in [guide/](guide/README.md): install, first terminal, agents (reporting, notifications,
*Start fresh*, *Agent comparisons*, the Pasture), workspaces and panes, pairing a phone, from anywhere,
browser and Remote Desktop, shortcuts, troubleshooting. English only; pictures (dark) come from
view-test captures and date from 2026-11-26. Not linked from the app.
