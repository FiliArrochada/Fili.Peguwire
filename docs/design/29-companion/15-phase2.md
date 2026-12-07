# 15 — Companion phase 2: plan and record

**Status:** built 2026-12-07, gate tests green, not committed. The owner approved the plan below
(2026-12-07) with both recommended answers to *Decisions for the owner*; no D-number was given, so
the register is unchanged. What was built and found is in [Record](#record) at the end.

Scope: [12](12-roadmap.md) row 2,
ADR-0030; FR-4, FR-5, FR-6, FR-9, FR-15, FR-32; threats T9, T11, T16. Phase 1's way of working
([14](14-phase1.md)) holds: the riskiest part first, every test red once on a planted bug, nothing
committed.

## What phase 1 left

- The tools exist; the two proposal tools refuse every call (`CompanionTools.ProposalRefusal`).
- Notes and history answer from fixtures, and consent is only "`ICompanionData` returns null". That
  null is asked *before* the items are chosen, so no card could show what will be returned.
- The turn limit is a fixed `CancelAfter(TurnLimit)`, so it cannot pause while a card waits (FR-33).
- `ClaudeCodeRun.SweepLeftovers` runs at each turn's start, never at the app's start. The app and
  the desktop head do not reference the companion at all yet.

## Riskiest part first: a tool call held for a minute

The consent card holds a `peguwire_notes`/`peguwire_history` call open while the person reads, for up
to 60 s. If Claude Code (or the helper, or the bridge) gives up on an MCP call sooner, or retries it,
the card's design changes: a shorter timeout, or an answer of "ask again". So this is proven first:

1. **Unit:** the bridge answers a call held 70 s by a fake card (fake time), and the turn does not end
   because the turn's clock is paused.
2. **Live, scratch only:** a scratch harness (as phase 1's live run) gives a real Claude Code turn a
   `peguwire_notes` that waits 75 s before answering, on fixtures. It records whether the answer
   arrives, and when Claude gives up if it does. **At most 2 real turns**, counted. The card timeout
   is then set below what was measured (06 § Consent inside a turn), and the number is written in this
   page.

## Steps

1. **`TurnClock`** (`Companion/Turns`): a pausable deadline over `TimeProvider`, replacing
   `CancelAfter(TurnLimit)` in `ClaudeCodeRun` and `BridgeOptions`. Test: a card answered after 50 s
   does not end the turn; without the pause it does.
2. **Consent in the tool layer** (`Companion/Consent`):
   - `ICompanionData.NotesAsync`/`HistoryAsync` return the data, never null; consent moves out of the
     data source.
   - `CompanionTools` chooses and caps the items first, then asks `TurnConsent`. Only then does it
     write the result, from the very items the card showed.
   - `TurnConsent` (one per turn) holds: what a card released (by item hash); a refusal per data
     class, kept for the rest of the turn; and the card count. A further card past the second is
     not shown, and the call gets "not shared".
   - `IConsentCard.AskAsync(request)` answers with release, refuse or silence. Silence comes after
     60 s, or less if the spike says so. The clock is paused while it waits.
   - `PathConsent` asks only when the brain's data leaves the device: a path is off until turned on,
     names its destination and data classes, and is asked again when the destination changes. It is
     in memory in this phase; Settings › Companion keeps it in phase 3.
   - A turn that released something marks it, and the next BR1 turn carries no resume id (D32).
   - The card's *view* is built with `CompanionView` in phase 3; here a test card answers it.
3. **`ProposalBook`** (`Companion/Proposals`):
   - Plans are either `StartPlan` (computer, resolved folder, agent picked, task, command line) or
     `AnswerPlan` (computer, address, start time, `Seq`, text, Enter or not).
   - Each plan gets an id (128 random bits) and a SHA-256 hash of its canonical form; both formats
     are written down here, frozen once published.
   - Plans live in memory only: at most 3 pending, each expiring after 2 minutes, each used once,
     and all withdrawn by the stop.
4. **`ConsentGate`, as the MVP has it (D36):** only the dialog's button, holding the plan's hash,
   confirms. A typed or spoken word is always refused, and the button is asked for. That includes a
   short answer to a plain question; D33's word path comes after the MVP and is not built.
5. **The proposal tools:**
   - Arguments are checked against FR-6's character rule, 500 characters and FR-34's id shapes. A
     path anywhere in a plan is refused.
   - *Start* (FR-4, FR-5, FR-32):
     - The folder is resolved from that computer's open terminals, through a new
       `ICompanionData.FolderOf`. An id that resolves to no folder is refused.
     - `AgentPicker` picks the agent from the reported usage limits; the brain's suggestion is taken
       only when it qualifies. An agent that never reported, or reported too long ago, is "unknown".
       With none available, the plan names the earliest reset.
     - The command goes through `MainViewModel.CommandLine`'s rule, and null refuses.
   - *Answer* (FR-6): the plan is bound to the address, the start time and `Seq`, and only to a
     terminal that needs the person now.
   - The tool returns the plan id and "waiting for the person". Nothing is started or typed by the
     tool.
6. **Today's dialogs** (app, desktop; the plans arrive through an `IProposalSink` the app
   implements):
   - **Start:**
     - *New terminal* opens filled in from the plan, showing the folder and the whole task text,
       **with no default button**, so Enter does not start it.
     - The task can be edited before *Start*. An edit makes it the person's own action, not the
       plan's.
   - **Answer:** a confirmation through `MainView.Dialogs` that shows the text word for word, the
     terminal, whether Enter follows, and "reports itself as <agent>". At confirmation:
     - a live `terminal.get` (never the mirror) must still show the record needing the person, with
       the same `Seq`;
     - on this computer, `ILocalProcesses` must find an agent process under the shell, or Enter is
       refused;
     - on another computer, the dialog says no process could be confirmed.
     - The bytes typed equal the text shown, and the send is never forced.
   - **The live view:** before the confirmation opens, the target pane is brought on screen in the
     main window (`Show`/`ShowLoose`), which stays visible beside the desktop's dialog window.
   - Strings are in all four languages.
7. **The sweep at the app's start:** the desktop head registers a hosted service that runs
   `SweepLeftovers` on the companion's run folder, once and off the UI thread. It is tested with a
   leftover configuration file and a planted process record.
8. **Records:** this page becomes phase 2's record, as 14 is phase 1's. The roadmap row, 09's
   residual risks and the register are updated only with what was done or decided. Nothing a person
   using Peguwire would notice ships yet, so `no-release-note`.

## Gate (12 row 2) and the tests that prove it

| Gate | Tests |
|---|---|
| Every conversational confirmation refused, the button asked for (D36) | `ConsentGate`: typed and spoken "yes", a short answer to a plain question, a permission prompt, a *New terminal* plan; only the button with the right hash confirms, once |
| A refused notes call returns nothing | refused, silent and third-card calls: the result holds no item and no canary from the fixtures |
| The card's items equal the result | notes and history fixtures: the items shown equal the items returned, byte for byte; a call for new items asks again; a "yes" covers only what it showed |
| A moved target or forged record refused | answer refused when: the agent exited, the target is working, the `Seq` changed, the start time differs (address reused), a record with no agent process under the shell (Enter refused), the plan expired, the plan was used, the hash was changed |
| Also | the text rule (escape, line break, zero-width, tag, bracketed-paste end, 501 characters); a path in a start plan; an id with no folder; null command line; Enter does not start *New terminal*; the picker's rules; a fourth pending plan refused; the stop withdraws plans; the next BR1 turn after a release has no resume id |

Each test fails once on a planted bug before it counts; no planted bug stays.

## Not in this phase

Real notes and history (phase 3's store, then this gate); `CompanionView` and the card's view (phase
3); D33's word path (after the MVP); phones and the page (phase 6).

## Decisions for the owner

1. **The live view of the target during an answer:** bring the pane on screen behind the desktop's
   dialog window (recommended: no second attach, which would resize the terminal), or a read-only
   copy of the screen refreshed in the dialog.
2. **Copilot review:** the plan drops it with the skill, to save tokens. One text review of the
   finished diff can be asked for at the end.

## Record

### The riskiest part: a held tool call

Proven first, through the real Claude Code 2.1.337 on scratch (the freshly published NativeAOT
helper, phase 1's self-test book), **2 real turns, the whole budget**:

| Turn | `peguwire_notes` held | Answered | Calls | Retries |
|---|---|---|---|---|
| 1 | 75 s | yes, the answer used | 1 | 0 |
| 2 | 240 s | yes, the answer used | 1 | 0 |

Claude Code neither gave up on nor repeated a call held four times the card's limit, so the 60 s card
stands (`TurnConsent.CardLimit`). The unit test `ACallHeldSeventySecondsByACardIsAnsweredAndTheTurnGoesOn`
holds a call 70 s on fake time with the turn's clock paused.

### What was built

- **`TurnClock`** (`Companion/Turns`): a pausable turn deadline over `TimeProvider`, used by
  `ClaudeCodeRun` and the bridge in place of a fixed limit. `CompanionTurn` carries it and the turn's
  `IReleaseGate`; a turn given no gate lets nothing leave (`ReleaseGates.NothingLeaves`).
- **Consent** (`Companion/Consent`): `TurnConsent` (at most 2 cards a turn; a no or silence holds for
  that class for the rest of the turn; items already released reuse their release; the clock pauses
  while a card waits), `PathConsent` (off until turned on, asked again when the destination changes,
  `LocalOnly` refusing every path). `CompanionTools` caps the items first, then asks with exactly those
  items, then writes the result from them.
- **Proposals** (`Companion/Proposals`): `StartPlan`/`AnswerPlan`, the canonical form below,
  `ProposalBook`, `ConsentGate`, `AgentPicker` (FR-5) and `AnswerCheck`. The proposal tools now make
  plans and answer with the plan id and "waiting for the person".
- **Today's dialogs** (the base app; every head): `MainViewModel.UseProposals(book, gate)`, set by
  `App` from two singletons `AddPeguwire` registers, in place of the planned `IProposalSink`
  (`ProposalBook.Added` is that seam already).
  - A start plan opens *New terminal* filled in (`NewTerminalViewModel.Propose`): the note, the task
    whole, `StartButton.IsDefault` false. *Start* confirms through the gate only if the request is
    still the plan; changed, it runs as the person's own and the plan is withdrawn unused. *Cancel*
    withdraws it.
  - An answer plan brings its terminal on screen (`OpenAsync`, the live view), then `MainView` asks
    through `Confirm`: the text word for word as a literal, "reports itself as", Enter, the
    terminal-is-shown line and, for another computer, that no process could be confirmed. Cancel is
    the default. At the button: the gate (used once), a live `terminal.get`
    (`ITerminalActions.GetLiveAsync`), `AnswerCheck.Verify` with `MainViewModel.AgentProcessRuns` on
    this computer, then the typing. Each refusal is said in the window.
  - `MainViewModel.WithdrawProposals` is the stop's call; the stop's control comes in phase 3.
- **The sweep at the app's start:** `CompanionFolders.Run` (local app data on Windows,
  `$XDG_RUNTIME_DIR` or `~/.cache` elsewhere) and `CompanionSweep`, a hosted service in the desktop
  head that sweeps it once, off the UI thread, and makes nothing when the folder is missing.
- Strings in all four languages (`Companion_*`).

### A decision made while building: an answer is typed through the pane

Herdr Core's `terminal.send` refuses a program that is blocked unless forced, and forcing is never
allowed (a program asking something is the person's to answer). An answer is exactly that case, so it
is typed through the shown pane as the person's own keys: `TerminalSession.TypeConfirmed` queues the
text as DATA in the same queue as typing, and `TerminalPaneViewModel.PressEnter` presses Enter through
the control, which encodes it for the program's input mode, as the touch key row does. That is why the
pane must be on screen and live; otherwise nothing is typed (`Companion_AnswerNotShown`).
`AnswerCheck.Bytes` remains the definition of what is typed (text, then CR). Not run against a real
agent yet: [09](09-security-and-privacy.md) § Residual risks found in phase 2.

**Superseded in phase 3** ([16](16-phase3.md) § Record): typed text cannot answer Claude Code's
prompts, which are menus whose Enter takes the highlighted option, so the owner chose *show, never
type*. Nothing is typed now; the button gives the checked terminal keyboard focus, and the pieces named
above are gone.

### Formats, frozen once published

- Plan id: 16 random bytes, lowercase hex.
- Plan hash: SHA-256, lowercase hex, of the canonical JSON, version 1: these fields in this order, no
  whitespace, strings as `Utf8JsonWriter` escapes them by default (`ProposalPlan.Canonical` is the
  definition):
  - start: `{"v":1,"kind":"start","computer":…,"folder":…,"agent":…,"task":…,"command":…}`
  - answer: `{"v":1,"kind":"answer","computer":…,"address":…,"started":…,"seq":…,"agent":…,"text":…}`
    (what the agent is blocked on is not part of it: nothing shown depends on it). Phase 2 had an
    `"enter"` field last; phase 3 removed it before anything was published.

### Tests

All in `tst/Fili.Peguwire.UnitTests` unless named; each failed once on a planted bug, and no plant was
left (the tree rebuilt with `--no-incremental` after every restore).

| Area | Tests | Planted bugs that turned them red |
|---|---|---|
| Turn clock, consent, paths (`ConsentTests`) | clock pause and expiry; release, refusal, silence; class kept refused; items reused; the card cap; the card's items equal the result on fixture notes and history; a refused call returns nothing; paths off, changed destination, `LocalOnly`; no resume id after a release (D32) | clock never expires; pause off; a refusal returning true; allowed class ignored; empty and reuse checks off; destination ignored; `--continue` added; the cap raised; the refused class forgotten; the card shown `Take(1)`; `LeavesDevice` ignored; `NothingLeaves` returning true |
| Proposals (`ProposalTests`) | the gate refuses typed and spoken words and asks for the button; expiry, used once, a changed hash; 3 pending; the canonical form; the picker's order and rules; every `AnswerCheck` verdict; the tools' refusals (text rule, ids, unknown fields, no folder, shell rule, ambiguous or not-blocked terminal) | the gate accepting words; expiry ignored; the plan not removed on use; `MaxPending + 1`; canonical `v` 2; the picker reversed; the rate limit ignored; start, seq, blocked, agent or process checks skipped; Enter dropped; the text, id, length and unknown-field checks off; NFC, empty and shell checks off; folder fallback; answer matching widened |
| Bridge (`BridgeTests`) | a call held 70 s by a card is answered and the turn goes on | the clock not paused |
| Startup sweep (`StartupSweepTests`) | a leftover configuration goes, a live run's stays; no folder, nothing made; the run folder is the user's | the sweep skipped; the folder made; the run folder under the temporary folder |
| Today's dialogs (`MainViewModelTests`, in `Shell/MainViewModelProposalTests.cs`) | a start fills *New terminal* with no default button and only *Start* confirms it, once; a changed start runs as the person's own, the plan withdrawn unused; an expired start runs nothing and says so; *Cancel* withdraws, a plan for a computer not here is withdrawn unseen; an answer shows its terminal and its text word for word; a forged record with no agent process types nothing; a moved target, a record that moved on and a gone terminal type nothing; an answer passing every check is typed only through a live pane, and its button works once | `StartsOnEnter` always true; a changed request confirmed; the expiry answer ignored; *Cancel* not withdrawing; any computer taken; the terminal not opened; the Enter line inverted; the remote line inverted; the process check skipped; the reporting app's name counted as a process; the start time and the record taken from the plan; a gone terminal read as live; the used-once check removed; a pane that cannot type reported as typed |
| Views (`ViewTests`) | a proposed *New terminal* shows the task whole and Enter does not start it; Enter pressed for a confirmed answer reaches the program as typed CR, not a reply | `IsDefault` bound to `True`; Tab pressed for Enter |

Full runs on clean code: unit tests 1806 (1 skipped, as before), view tests 86, the solution built with
every head.

### Not done in this phase

- No real turn typed an answer into a real agent (budget spent on the spike).
- The consent card's view and the stop's control (phase 3), as planned.
- The register: no D-number, as the owner made no new decision beyond approving this plan.
