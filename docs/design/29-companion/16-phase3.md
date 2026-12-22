# 16 — Companion phase 3: plan

**Status:** approved by the owner 2026-12-07 with every recommended choice under *Decisions for the
owner* (the panel, Ctrl+Shift+K and Ctrl+Shift+., Claude Code offered once its self-test passed, 2 + 6
real turns, behind a development flag); no D-number given. Scope: [12](12-roadmap.md) row 3,
ADR-0026; F1, F2, F8 (and F9's chord and button); FR-1, FR-2, FR-3 (BR5), FR-10 and FR-11 (their
phase 3 part), FR-16, FR-17 (chord, button), FR-18, FR-21, FR-24; NFR-1, NFR-3, NFR-4 (F1), NFR-9.
Phase 1's and 2's way of working holds ([14](14-phase1.md), [15](15-phase2.md)): the riskiest part
first, every test red once on a planted bug, nothing committed.

## What phases 1 and 2 left

- The Claude Code brain (`ClaudeCodeBrain`, the bridge, containment, the self-test) runs only from
  tests and the live harness: there is no brain contract (`IBrain`), no turn runner, and nothing in
  the app starts a turn.
- `ICompanionData` has only test fakes; the app has no implementation over the mirror, the history
  archive and the advice log, and notes come from fixtures.
- Proposals reach today's dialogs, but nothing in the app makes one.
- A confirmed answer has never been typed into a real agent ([09](09-security-and-privacy.md) §
  Residual risks found in phase 2).

## Riskiest part first

1. **Typing into a real Claude Code prompt (the phase 2 carry-over).** If Claude reads text that
   arrives in one burst as a paste, the Enter after it may land inside the pasted text rather than
   submit it, and the answer path must change (one write per character, or Enter after a pause). A
   scratch harness types into a scratch terminal running an interactive Claude Code, exactly as the
   pane does (the text as one DATA write, then Enter as a separate write), first at its idle prompt,
   then into a question it asked. **At most 2 real turns**, counted. If it fails, the pane's path is
   changed and proven before anything else is built.
2. **One store shared by several processes.** The desktop runs one process per core, and all of them
   write `companion/` (FR-16) under a file lock, as `settings.json` is shared. Proven first by a test
   that runs two real processes appending to the store at once: nothing lost, nothing torn.

## Checkpoints

### 3a — BR5 and the briefing, no view

- **The brain contract** in `Fili.Peguwire.Companion`: `IBrain` (`TurnAsync(words, tools, turn)`
  → a stream of `BrainEvent`: text, tool used, ended with reported usage or a typed failure),
  `BrainCapabilities` (tools, streaming, where data goes, cost, containment, runs on: FR-10's
  declaration). `ClaudeCodeBrain` gets an adapter to it in `.Brain.Agent`; the desktop head
  registers it, so the base app never references `.Brain.Agent`.
- **`CompanionData`** (the app): `ICompanionData` over the mirror of every computer, the history
  archive, the advice log and the store's notes, with names chosen under FR-30. Notes and history
  stop being fixtures only here, and still pass the phase 2 consent gate.
- **`BriefingBuilder`** (FR-2): finished since the window was last in front, ended and how, waiting
  (longest first), usage resets, open advice; one list, no duplicates, ids matching the archive and
  the advice log. Timed on the demo core (NFR-1, < 500 ms).
- **BR5 answers** (FR-1, FR-3 as BR5): a fixed set of questions answered from code (who needs me
  and why, in order; what finished; stuck or start-fresh advice; usage and resets; the briefing),
  chosen by buttons and by a small keyword match on typed words in the app's four languages. An
  unknown question gets the list of what BR5 can answer, never a guess.
- **The turn runner** (`CompanionTurns`): one turn at a time, through `PathConsent`, the
  `TurnClock`, the brain, then the store; a brain failure is a typed state in words and BR5 answers
  (FR-24); no silent switch to another brain.
- **`CompanionStop`** (FR-17): cancels the turn, ends the brain's tree (phase 1's stop), withdraws
  every proposal, touches no terminal; timed (NFR-3, ≤ 100 ms).

### 3b — The store (F8)

- **`CompanionStore`** (ADR-0026): conversations (what the person saw: words, answer text, brain
  kind, tool names and outcomes, plan ids, reported usage; never tool arguments or results) and notes
  (written only by the person, with source and time). On the desktop `companion/` in the local,
  non-roaming data folder (outside the install since D76), user-only, one store per device under a file lock.
- Notes: add, edit, delete, keyword search with no embedding model (FR-21); a note copied from a
  conversation is shown and editable first and keeps its *from conversation* mark (FR-31).
- Export (one readable file to a place the person picks, said to be a readable copy) and delete one
  or all; the view says where an agent keeps its own sessions and that a provider keeps what it
  received.
- Phones and the page keep their stores in phase 6; their location tests are written then.

### 3c — CompanionView and Settings › Companion (desktop)

- **`CompanionView`**: the conversation (plain text only, no links or images fetched; since D97 bold, italics, code and lists shown, still never a link), the briefing,
  notes, the consent card (phase 2's `IConsentCard`, shown for real), each turn's reported usage
  (FR-11: never an invented figure, an estimate labelled so) and the stop button.
- **The briefing badge** (FR-18): a passive mark on the companion's button when something new
  happened since the window was last in front; never spoken, never a pop-up.
- **Settings › Companion**: the brain (BR5, or Claude Code once its self-test passed), its capability
  declaration (FR-10), the path's consent (D20, D30) with what it sends and where, the local-only
  switch (FR-14), and the store's place, export and delete.
- **Chords**: open the companion, and the stop (FR-17; chord and button always work).
- Every string in four languages; every control named (NFR-9); the spoken tree checked.
- Live acceptance on the demo core with UI Automation as in 02 §3: **F1** in one step for any number
  of items (NFR-4), timed; **F8** (two notes and a conversation, export, delete all, the folder
  empty, no store file under the roaming settings or the logs); **F2** through BR5 and through a
  scripted brain; F9's chord and button with a proposal pending.

## Gate (12 row 3) and the tests that prove it

| Gate | Tests |
|---|---|
| F1 in one step for any number of terminals | the briefing's sections, order and ids on fixtures; one step on the demo core by UI Automation, < 500 ms |
| Store location tests per head | the desktop's folder: local, non-roaming, outside the install (D76), never under the settings or the logs, user-only; two processes writing at once lose nothing |
| Also | every BR5 question answered and an unknown one listed; a brain failure shown as a typed state and BR5 answering; the stop withdraws proposals, ends the brain and touches no terminal; no tool argument or result in the store; a tool call cannot change notes; the badge appears only after a change since the window was last in front; the consent card's view shows exactly the items |

Each test fails once on a planted bug before it counts; no planted bug stays.

## Not in this phase

Copilot, BR2 and BR3 (phase 4); speech (phase 5); the phone and the page, their stores and their
location tests (phase 6); D33's word path.

## Record

### Spike 1: typing into a real Claude Code prompt (2026-12-07)

Claude Code 2.1.337 in a scratch core (`p3spike`), an interactive session in a scratch folder, typed
into by a scratch harness that attaches as the pane does and writes DATA. **3 real turns, one over the
budget of 2** (see the last finding); the core's own agent record for that terminal said 3 turns too.

| What was typed | What happened |
|---|---|
| 44 characters, then Enter as a separate write at once | submitted, answered |
| 121 characters, then Enter as a separate write at once | **the Enter was swallowed**: the text stayed in the input box, nothing submitted |
| the same Enter alone, 1.5 s later | submitted |
| "blue", then Enter, into Claude's own question menu (`AskUserQuestion`, red highlighted) | **"blue" was ignored and Enter chose red**, the highlighted option |
| "2", then Enter, into Claude's folder-trust menu ("No, exit" highlighted) | "2" ignored, Enter chose "No, exit" |
| a raw `ESC [ B` (Down), then Enter, into the trust menu | moved the selection, Enter chose it (a key probe confirmed the terminal layer delivers text, Enter and Down unchanged) |

**What it means:**

1. **A long burst swallows the Enter that follows it.** Claude reads a fast burst as a paste. The
   pane types the text and presses Enter right after, so a long answer would sit unsent.
2. **Typed text cannot answer Claude's prompts at all, and Enter answers whatever is highlighted.**
   Every Claude prompt that waits for the person (a question, a permission, the trust check) is a
   menu: keys move the highlight, typed text is ignored, Enter takes the highlighted option. Phase
   2's answer path (text, then Enter) would therefore confirm the highlighted option whatever the
   dialog showed; on a permission prompt that is usually *Yes*. **Phase 2's answer path is unsafe for
   Claude Code and must not ship as built.** [09](09-security-and-privacy.md) records it.
3. **The budget overrun:** a probe meant to stay local (an unknown slash command, answered by Claude
   without a model call) had its leading `/` turned into a Windows path by Git Bash's argument
   conversion, so it reached the model as a message: one turn more than approved. The probe's later
   steps landed in Claude's rewind menu, so the delay at which a long burst's Enter is taken was not
   measured (one of 50, 200 or 600 ms submitted; which is unknown). Harness arguments that start with
   `/` need `MSYS_NO_PATHCONV=1`.

### Decision: show, never type (owner, 2026-12-07)

Asked after spike 1, the owner chose **show, never type** (no D-number given). An answer proposal
types nothing and presses no key: its dialog shows the suggested answer word for word, and its button
(*Answer in the terminal*) uses the plan once (`ConsentGate`, button only), reads the terminal again
live and checks it (`AnswerCheck`), then gives its pane keyboard focus (`MainViewModel.GoAnswerAsync`,
which returns null once focused, else why not). The person answers in the terminal themselves, so
whatever menu the agent shows is theirs to move through. Built that way:

- `AnswerPlan` lost `Enter`, and the canonical form lost `"enter"` (nothing was published);
  `AnswerCheck.Bytes`, `TerminalSession.TypeConfirmed` and `TerminalPaneViewModel.PressEnter` are gone.
- The tool's description (`peguwire_propose_answer`) says nothing is ever typed for the person.
- Strings: `Companion_AnswerEnter` removed, `Companion_AnswerType` became `Companion_AnswerGo`, the
  rest reworded, in all four languages.
- F4 (answering) keeps two inputs, the suggestion and the person's own keys; phase 2's checks stay, to
  say whether the terminal still waits.
- Tests, each red once on a planted bug and then restored: the focus test (`FocusPane` dropped), the
  refusal tests (every refusal said as *not shown*), the canonical-form test (`"enter"` written back).
  Unit 1806 (1 skipped) and view 85 green; the view test of the typed Enter was removed with
  `PressEnter`.

### Riskiest part 2: one store, several processes

Proven before the store was used: two real processes (`StubAgent store`) and the test process append
to one store at once; every entry is there and every file parses (`CompanionStoreTests`).

### 3a, 3b, 3c as built (2026-12-07)

- **3a:** `IBrain`, `BrainCapabilities`, `BrainFailure`, `BrainAnswer`; `ClaudeCodeBrainAdapter` in
  `.Brain.Agent`; `CompanionTurns` (one turn at a time, BR5 answering on a failure, never after a stop);
  `BriefingBuilder` and `Briefing.NewCount`; `AppCompanionData`; `Br5Brain`.
- **3b:** `CompanionStore` (`notes.json`, `conversations/<id>.json`, a `.lock` held only for file
  work, writes through a temporary file); the desktop's folder is `CompanionSetup.DesktopRoot`,
  made user-only by the head, no companion when it cannot be.
- **3c:** `CompanionView` (docked at the right, a drawer over a scrim when compact), the badge on the
  title bar's button, the chords, and the companion's settings in the panel's own *Settings*
  section.

**Deviations from the plan, recorded here:**

1. The companion's settings live in the panel, not in the Settings window, while it is behind the
   development flag. The Settings window lists the companion's chords only where the companion is on.
   (Moved on 2026-12-16: they are the Settings window's *Companion* page, shown only where the companion is on;
   the panel keeps a button that opens it. They still act at once, not on Save.)
2. Claude Code is listed only after a self-test the person starts (*Test Claude Code*: one real turn
   of fixed words over tools that read nothing). It is not run on its own at start.
3. `IBrain` returns one answer per turn, not a stream (`Streams = false`). The panel shows the answer
   when the turn ends.
4. BR5 matches typed words in the app's current language only. The buttons always work.
5. **A scripted brain in debug builds** (`--companion-script <file>`), added so F2's acceptance through a
   scripted brain could run live, as [04](04-requirements.md) asks; it reads no tool and sends nothing.
6. **The stop reaches dialogs** (found live: a proposal's dialog, a window of its own, took the chord and
   the button out of reach, against FR-17): every dialog the main view opens takes the stop chord
   (`ChordDialogHost`), and an answer's dialog closes itself when its plan is withdrawn
   (`AnswerConfirmation.WhenWithdrawn`).

### Tests (each red once on a planted bug, then restored)

| Test | Planted bug |
|---|---|
| `CompanionStoreTests` (7) | among others, accent folding dropped (red only once a test searched with an accent the note lacks); the desktop folder in the roaming folder, then under the logs |
| `CompanionTurnsTests`, `BriefingTests`, `Br5LanguageTests` | path check dropped; the stop withdrawing nothing; a containment end not mapped; said sessions counted again; prefix match made exact; the briefing button's words given the usage label (red in all four languages) |
| `CompanionViewModelTests` (7) | badge on any count; a timed-out card read as *share*; the stop not reaching the runner; a copied line's mark lost; the path kept with no classes; delete all keeping the lines; no usage said as nothing |
| `ChordMapTests` (companion chords) | the Settings filter dropped |
| `ViewTests` companion panel (3 themes) | a list's name dropped; the docked pane shown when compact; `MainViewModel.Companion` not notifying |
| `ViewTests` stop chord inside a dialog window | the dialog host not wrapped with the chord |
| `MainViewModelTests` answer hears its own withdrawal | any withdrawal heard as its own; disposing not unsubscribing (a third plant, no once-guard, stayed green: a plan is withdrawn once, so the guard was removed) |
| `CompanionViewModelTests` scripted brain | not chosen when selected; its lines cycled instead of the last repeated; not listed |
| `CompanionViewModelTests` brains on open | the refresh on open dropped (Claude Code offered after start was missing until then, found live) |

The view test found four unnamed lists and the scroll bar's page buttons in High Contrast; all are now
named or left out, as elsewhere in the app. Unit 1854 (1 skipped) and view 89 green; the solution builds.
The fixes after the independent review (below) added their own tests.

### Live acceptance on the demo core (UI Automation, 2026-12-07)

The demo in a debug build with `--companion`; driver by automation ids, recording ids, counts and
timings only. Real Claude Code turns used: **5** (the self-test twice, as its record went with the test store; one question; one stopped question; one proposal), with spike 1's 3: **all 8 of the phase's turns**.

| Check | Result |
|---|---|
| F1: one step (the briefing button) | answer shown in **128–216 ms** over four runs (click posted as a mouse would; each figure includes about 80 ms of the driver's own polling). A fifth posted click was lost and timed out. UI Automation's *Invoke* on an asynchronous command returns only after its own 2 s timeout, so it cannot time what a person sees. |
| F2 through BR5 | every question button answered; the first two buttons' words, typed, gave the same answers; unknown words gave the list of questions |
| F9 | idle: the stop button and Ctrl+Shift+. each add the *stopped* line. **During a Claude Code turn** (3 s in): Ctrl+Shift+. brought the panel back to idle in **272 ms** as the driver saw it, and no Claude Code process started during the run was left (1 real turn) |
| F8 | two notes and a conversation; export to a picked file (18,877 bytes, notes and every conversation under its own heading); delete all: the panel empty, the store folder left with its empty `.lock` only, no store file under the roaming settings or the logs. The save dialog's *Save* refuses automation's *Invoke*; a posted `BM_CLICK` presses it. |
| Claude Code self-test | started by *Test Claude Code*: passed in 7.8 s (1 real turn), then offered in the brain list |
| F2 through Claude Code | the path turned on for it; one question answered in 5.9 s, the line marked *Claude Code* with its reported usage (1 real turn) |
| F2 through a scripted brain | the demo with `--companion-script <file>` (debug builds only: `ScriptedBrain`, the file's lines in order, nothing sent anywhere), the scripted brain chosen in the panel: two typed questions, each answer shown under the scripted brain's name and **equal to the script's line word for word** |
| F9 with a proposal pending | Claude Code was asked to propose answering the waiting terminal: its dialog opened in a window of its own in 6.3 s; **Ctrl+Shift+. pressed in that dialog** withdrew the plan and closed it in **260 ms**, and the panel went idle (1 real turn, after the self-test again: 2) |

### Independent review (2026-12-07)

A reviewer given only the diff and the repo's rules (not this record) read phases 2 and 3 for correctness.
Of its ten findings, seven were fixed, each with a test that was red once on a planted bug; none needed a
real Claude Code turn, and the live acceptance above predates them.

| Finding | Fix | Test (planted bug) |
|---|---|---|
| A start refused at its button left the companion's command in New terminal, with Enter now starting: a second press ran it as the person's own | a refused plan takes its command with it | `MainViewModelTests` refused start (the clearing dropped) |
| New terminal never closed when its plan was stopped or ran out of time; and a plan's time running out closed no dialog at all (expiry was only seen when the book was next used) | the book withdraws a plan when its time is up, on a timer; New terminal listens as the answer's dialog does. A press after that finds no plan (*unknown*, no longer *expired*) | `ProposalTests` expiry (the timer not armed); `MainViewModelTests` start closed by the stop or time (the listener not passed) |
| A plan proposed just as the stop landed could outlive it, and a dialog posted before the stop still opened | the tool adds nothing once its turn is cancelled and withdraws a plan added as the stop lands; a posted dialog for a plan no longer pending opens nothing | `ProposalTests` (each check dropped in turn); `MainViewModelTests` (the pending check dropped) |
| A damaged `notes.json` stopped the app at start with `--companion` (only `IOException` was caught; bad JSON throws otherwise) | the store reports a file it cannot read as `StoreUnreadableException` (an `IOException`), never writes over it, and the panel says so (`Companion_StoreUnreadable`, four languages); delete all clears it | `CompanionStoreTests`, `CompanionViewModelTests` (the JSON case dropped; the message always *busy*) |
| A brain that threw left the panel on *thinking* with no answer and no record; a self-test that threw left *testing* | a throwing brain is a brain error, recorded, with BR5's answer beside it; a throwing self-test has not passed | `CompanionTurnsTests`, `CompanionViewModelTests` (each catch narrowed) |
| Claude Code's turn ran on its own 60 s clock, so its consent cards paused that one while the turn's 3-minute limit kept running; that limit running out was then shown as *stopped*, with no BR5 answer | Claude Code runs on the turn's own clock; a brain's *stopped* when only the limit ran out is *timed out* | `CompanionTurnsTests` (the mapping inverted). Passing the clock to the agent's run is not unit-tested: it needs a real agent process |
| Settings saved in a run without `--companion` dropped the companion's own chords, and let another action take them | the hidden chords are kept as stored and still count as taken | `ChordMapTests` (each part dropped) |

Not changed, with why:

- **Store work on the UI thread can wait up to 10 s** for another process's lock. A write holds it for
  milliseconds; recorded as a residual risk in 09.
- **"Anthropic (Claude Code)" and "USD" are not translated.** They are names, as in every language. A card
  shown after the person switched brains mid-turn names the turn's destination as stored.
- **The self-test runs by itself before a new Claude Code version takes words.** That is phase 1's rule
  (`RunsBeforeUse`: pending or interrupted), and the test releases nothing; a version is only *offered*
  in the panel once a test the person started passed.

Unit 1862 (1 skipped) and view 89 green after the fixes.

## Decisions for the owner

1. **Where the companion shows:** a panel at the right of the main window, a drawer on a narrow view
   (recommended: no second window, as the Pasture rule keeps one), or a window of its own.
2. **Chords:** open the companion with **Ctrl+Shift+K** and stop with **Ctrl+Shift+.**
   (recommended: both free today; Ctrl+Shift+Esc would open Windows' Task Manager).
3. **Claude Code as a brain in Settings in this phase:** offered once its self-test passed
   (recommended: phase 1 built and contained it), or BR5 only until phase 4.
4. **Real Claude Code turns for this phase:** 2 for the typing spike and 6 for the live acceptance
   with Claude as the brain (recommended), each counted and reported.
5. **Reachable by people, or behind a development flag:** keep the companion behind a flag
   (`--companion`, debug and development builds) until the MVP gate, so no release note yet
   (recommended), or reachable from this phase with its first release note.
