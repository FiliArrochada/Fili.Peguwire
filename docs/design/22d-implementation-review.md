# Agent observability: review of the implementation

> **Status:** review, findings open (2026-12-04): six. Its steps 1–6 were built on 2026-12-02 (see
> design 22 §L, rows "22d step …") and shipped in 0.4.0. Open: #5, #6 and outcomes (§2), in
> [plan.md](../plan.md#agents), and #14, #23 ([open bugs](../plan.md#agents-1)); #25 fixed 2026-12-14. The verdict
> below is as of the review.

Review date: 2026-12-02, at commit `8887242`. Scope: what design 22 built (steps 1–5, MVP+1, D21),
read against the owner's goal since D21: **per session, tell when a session would be cheaper started
fresh, to lower token consumption**, and later show whether it was (MVP+2, D12).

How it was done: five read-only reviews, each from one point of view (a heavy agent user who pays for
tokens; the engineer who owns the hook reporter; a security and privacy reviewer; a notifications
engineer; the analyst designing the *Agents* window). Their main claims were then checked in the
code. **[V]** checked in the code; **[I]** inferred (timing, pricing, an agent's behaviour not seen
here).

Verdict: the parts work, but the feature does not yet meet its goal. The cue cannot say reliably
when a fresh start saves tokens, and nothing recorded can show afterwards whether it did.

## 1. The fresh-start signal

| # | Flaw | Where | |
|---|---|---|---|
| 1 | Only Claude ever gets a measured fresh size: only Claude's adapter sets `fromStart`, which `firstCtx` needs, so every other agent shows the unmeasured cue, with no number and no check that it saves anything | `ClaudeAdapter.cs:77`, `History.cs:127` | [V] |
| 2 | "Tokens per request" counts cache reads in full (`ctx.used` = input + cache write + cache read); cache reads are billed at about a tenth, and a fresh start loses the warm cache, so the saving shown is larger than the bill's | `ClaudeAdapter.cs:28-31`, `AgentTexts.cs` | code [V], pricing [I] |
| 3 | No break-even: the cue shows from 50% or after any compaction, and hides only when fresh ≥ now (101k against 100k still shows). The handoff's own cost (a full-context turn to write it, the fresh agent re-reading it, a cold cache) is not counted. After one compaction it stays for the session. A share of the window means 100k on 200k and 500k on 1M | `AgentTexts.cs:42-44` | [V] |
| 4 | The fresh size is skewed: `firstCtx` is taken after the whole first turn, and a handoff-started session's first turn already does work ("read this and continue"), so each *Start fresh* raises the median. The median also mixes folders (instruction files), models and one-turn questions | `History.cs:127`, `FreshSizes.cs:54-67`, `StartFresh.cs` | [V] |
| 5 | Idle time is not used: past the prompt cache's lifetime the next request re-writes the whole prefix, the moment a fresh start costs least | `AgentTexts.FreshCue` | [I] |
| 6 | The pace forecast averages since the window opened: fine for 5 h, poor for 7 d (nights and idle days) | `AgentTexts.cs:158-167` | [V] |

## 2. What the history records (blocks MVP+2)

| MVP+2 question | Answerable now? | Missing |
|---|---|---|
| Did starting fresh save tokens? | **No** | Nothing links a fresh session to the one it replaced: *Start fresh* sets no `parent`, label or origin |
| Tokens per request, now against fresh | Claude only | `firstCtx` needs `fromStart`; only first and last context kept |
| Cheapest agent | No | Cost only from Claude and OpenCode; Gemini and Copilot record no token totals |
| Cheapest model | Weak | `model` is last-wins (`History.cs:122`) |
| Cheapest workflow | No | Not recorded, not yet defined |
| Per account | No | No account id; limits kept only as hit counts |
| Outcomes (tests, commits) | No | No repository or commit ids |
| Duration | Misleading | `start` is the first turn's end (`History.cs:119`) |

| # | Flaw | Where | |
|---|---|---|---|
| 7 | The archive keeps whichever entry ended later, whole: a session rebuilt after rotation (turns from 0, no `firstCtx`) overwrites the fuller archived one | `HistoryArchive.cs:176` | [V] |
| 8 | Copilot's last turn counts twice (`agentStop` and `sessionEnd` are both turn ends, both delivered by set-up), and `History.Apply` adds one per call | `CopilotAdapter.cs:15`, `History.cs:129` | [V] |
| 9 | Claude's `Stop` fires again when another Stop hook blocks (`stop_hook_active`), counting another turn | `ClaudeAdapter.cs` | [I] |
| 10 | Totals mean different things per agent: Claude has no cache split, Codex's context includes output | `ClaudeAdapter.cs:41`, `CodexAdapter.cs:35` | [V] |

## 3. The reporter

| # | Flaw | Where | |
|---|---|---|---|
| 11 | The record's lock gives up after 0.5 s and writes unlocked; `hc label` (up to 5 s) runs while it is held; the record is written in place, so a reader may see half a file and start from nothing (turns, compactions, `fromStart`, `turnStartCost` reset). A status line and a `Stop` arrive together often | `SystemOutlets.cs:55-88`, `Reporter.cs:44-67` | [V] |
| 12 | An unknown agent or missing verb exits 2 with usage on stderr: for Claude and Gemini, a blocking error shown to the model. Breaks "a hook always exits 0 and prints nothing" | `Program.cs:32-35` | [V] |
| 13 | No time limit on reading stdin, on the wrapped status line command, or on the report after `--statusline-tee`; a status line child that hangs holds the wrapper | `Program.cs` | [V] |
| 14 | Without `HC_SESSION` (but with `HC_TERMINAL_ID`) the reporter labels and writes history on the default core. By design (2026-12-14): a default-core terminal has no `HC_SESSION` (Â§6) | `SystemOutlets.cs`, `Program.cs:62` | [V] |
| 15 | A failed `hc label` stores nothing, so that call's counters are lost; the next `Stop` then reads `turns == 1` and records a second turn's context as fresh | `Reporter.cs:64-66` | [V] |

## 4. Security and privacy

| # | Flaw | Where | |
|---|---|---|---|
| 16 | The *Start fresh* confirmation shows a description, never the text it will type, the command line, or the read prompt (D11 says it shows what it types). The command comes from core document `peguwire`, which any core client may edit (one that can already start terminals with `hc run`, so the gain is visibility, not a new hole) | `MainView.axaml.cs:1474`, `MainViewModel.cs:1534` | [V] |
| 17 | `CommandLine` for cmd quotes without escaping: an argument holding `"` then `& …` runs a command | `MainViewModel.cs:1518` | [V] |
| 18 | On Linux the reporter's records live in `/tmp/peguwire-report`, shared by every user: another can read, plant records or symlinks | `SystemOutlets.cs:53` | [V] |
| 19 | Set-up backs up whole settings files (which can hold API keys) and never prunes; on Unix they may land group-readable. Whole files it owns are written without checking they are unchanged since read | `AgentSetupService.cs:186-196` | [I] |
| 20 | Session and model strings are copied with no shape or length check (only Copilot's id is checked) | adapters | [V] |

Held as promised: a notification link only opens a listed terminal; the single-instance pipe is the
current user's; no send uses `force`; the handoff check reads no text and logs no path.

## 5. Notifications

| # | Flaw | Where | |
|---|---|---|---|
| 21 | A notification is never withdrawn (no cancel in `ISystemNotifications`): one answered elsewhere stays | `ISystemNotifications.cs` | [V] |
| 22 | Several alerts at one look share key `peguwire`, so the next combined one replaces an earlier one still unanswered | `AgentAlerts.cs:114` | [V] |
| 23 | A hidden phone that loses its connection waits for the person (ADR-0011) while *Keep running* says it is connected; what came to need the person meanwhile is not announced on return. First half fixed 2026-12-14 (`KeepRunningNotice`: the notice says the line is lost); the second is as designed | `ResumeReconnect.cs`, `AgentAlerts.cs:61-62` | [I] |
| 24 | One failure turns system notifications off until restart (Linux, Windows) while Settings still shows them on | `LinuxNotifications.cs:85-88`, `WindowsNotifications.cs:100-103` | [V] |
| 25 | Coming to the front sets hidden off at once but posts `WindowActive`: looks in between may notify while on screen | `App.axaml.cs:118-123` | [I]; fixed 2026-12-14: `AlertDesk` counts the window in front from `Hidden` turning false until it hears so (`AgentAlertTests`) |

Held: Android 14+ special-use foreground service declared and started with its type; notification ids
never clash with the service's.

## 6. Next steps

Steps 1 and 2 were built on 2026-12-02 (design 22 §L, row "22d steps 1–2"), except skipping a call
without `HC_SESSION` (§3 #14), left as it was: whether a default-core terminal sets the variable was
not documented. Settled 2026-12-14: a terminal on the default core has `HC_TERMINAL_ID` and no
`HC_SESSION` (seen in a Claude Code session running in one, whose reporter record is `default-t52`).
So writing to the default core without it is right, and skipping would lose every default-core report:
#14 is closed as by design. Repository and commit ids (§2) wait for the owner's decision on outcomes.

1. **History fields first** (history accrues only from the day a field exists; additions only, nothing
   renamed): `origin` and `from` (the session a fresh start replaced), `baseCtx` (context at the
   session's first request: the fresh size), `ctxSum`, cache read and write, real start, active
   time, turns per model. *Start fresh* passes the old session to the new terminal.
2. **Reporter fixes**: lock taken longer and never written without, label outside it, written
   through a temporary file; turn ends counted once; exit 0 and silence on every path; time limits;
   nothing without `HC_SESSION`; a per-user record folder; archive merged field by field.
3. **An honest cue** (built 2026-12-02, design 22 §L row "22d step 3"): fresh size from `baseCtx`
   (never mixed with `firstCtx`); cache reads weighted; shown only when it pays back within
   `FreshSizes.PaysBackWithin` (20) requests. Not done: by folder (the history keeps no paths, D7)
   and by model (the window's size differs by model, not the fresh size); handoff starts are kept,
   as `baseCtx` is taken before the handoff's work. `fromStart` comes from each agent's own start
   event (`source`): seen live for Claude only.
4. **Safety** (built 2026-12-02, design 22 §L row "22d step 4"): the confirmation shows what it
   types, from the same plan the run follows; a command a shell would read as more than text is
   refused, never escaped by guess (cmd: `"`, `%`, `!`; any shell: control characters), and
   PowerShell's typographic quotes are doubled; backups private on Unix and the newest three kept.
   A whole file setup owns (OpenCode's plugin, Copilot's hooks) goes through the same checked edit
   since (§4 #19's second half, built the same day), and one missing or empty when read is read
   again first. Limit: `file.edit` finds the text read anywhere in the file, so text only added
   around it is kept beside the new content rather than refused.
5. **Notifications** (built 2026-12-02, design 22 §L row "22d step 5"): one per alert, keyed by
   terminal and kind; withdrawn once the terminal is seen answered; tried again
   `RetryGate.Wait` (5 min) after a failure. Not done: §5 #23 (a hidden phone's lost connection
   while *Keep running* says connected) and #25 (looks between coming to the front and
   `WindowActive`), both inferred, not seen.
6. **Owner's decisions before MVP+2** (decided 2026-12-02, design 22 D23–D25): an installed
   reporter is refreshed silently (built); a workflow is a project, recorded as an id per folder
   (built: `project`); the window shows measured comparisons only. Then the *Agents* window on the
   new fields.
