# An agent that may be stuck: a proposal

Date: 2026-12-03. Status: **decided** (2026-12-03, design 22 D28): the owner's answers are in §6;
Q5 widens §2 to Codex and Gemini now. From design 22 §H's
*Later* row "May be stuck from repeated identical failing tool calls" (loops waste tokens; the
best-supported indicator, §D) and §E's "loop detection: identical tool calls … from `PostToolUse`
hooks".

## 1. What the evidence supports, and what it does not

- **Repetition is the one warning sign with support** (22b §5): SWE-smith (repeated action
  sequences), Liu et al.'s "cognitive deadlocks", MAST's step repetition. OpenHands' detector halts
  on *the same action with errors 3+ times* and *the same action and observation 4+ times*.
- **It depends heavily on the model**: over 25 % of one weaker model's trajectories, under 4 % of
  Claude 3.7's. So it will be rare with the agents in use here, and it must never be shown as a
  verdict.
- **Its known false positive is polling**: OpenHands issue #762, an agent waiting on a build or a
  server with the same command again and again. Polling mostly *succeeds*, so counting only
  **failures** of the same call avoids most of it.
- Not supported, and left out: session length, interruptions, context fill, edit churn (22b: weak or
  confounded).

So the rule is: **the same tool call, failing again and again, in one turn.** "May be stuck", never
"stuck".

## 2. What each agent gives

| Agent | Event for a failed call | What it carries | Here |
|---|---|---|---|
| Claude Code | `PostToolUseFailure` (fires **only** on a failure) | `tool_name`, `tool_input`, `tool_use_id`; an interrupt flag [?: check the payload live] | **Yes**, first |
| Codex | `PostToolUse` (every call) | `tool_response`; no documented failure field [?] | Later, if a failure can be read without guessing at text |
| Gemini | `AfterTool` (every call) | the tool's response [?] | Later, same condition |
| OpenCode, Copilot | plugin events / hooks | unverified | Later |

Claude's event costs nothing while calls succeed: the reporter runs only when one fails. Hooking
*every* call (Codex, Gemini) would start the reporter on every tool call; it is NativeAOT (about
7 ms), but that is a turn-long cost for a rare signal, so they wait for a reason.

## 3. Proposal

### 3.1 Count in the reporter

On `PostToolUseFailure`, the reporter makes a **key** for the call: the HMAC (the computer's
`project.salt`, as `ProjectId`) of `tool_name` and `tool_input` as received. The key never leaves
the computer and is never on the label: what a call was (a command, a path) is exactly what the
record must not hold (numbers and ids only).

It keeps, in the terminal's local record (`RecordStore`, beside the rest), the keys failed **this
turn** and their counts, cleared at `UserPromptSubmit` (a new turn) and at a new session. The label
gets one new field, added at the end of `AgentRecord`:

- **`sameFails`** (int): the highest count among this turn's keys, absent when below 2.

Interrupted calls (the person pressed Esc) do not count. Only the one adapter that knows its failure
event counts (`IAgentAdapter`); the others never write the field.

Set-up adds `PostToolUseFailure` to Claude's events (`SetupPlans.ClaudeEvents`). An existing set-up
lacks it until the person sets it up again (§6 Q4).

### 3.2 Show it in the app

`AgentReport.SameFails`; a terminal **may be stuck** while its state is *working* and
`SameFails ≥ 3` (OpenHands' "same action with errors 3+ times"). Once the turn ends or the state
leaves *working*, the cue goes (the turn is over; a new prompt resets the count).

- **Rows and pane header**: a small Material icon (`Repeat`? `SyncAlert`?) in the secondary text
  colour, as the shared-tree mark: never a state picture (pixel art is for states), never a status
  colour. Tooltip and spoken name in words: "May be stuck: the same call failed 4 times this turn."
- **Once, in the window's notice**, when seen starting (as `SharedTreeWatch`/`AgentAlertWatch`:
  opening the app on it says nothing): "*api* may be stuck: the same call failed 3 times this
  turn." With *Show* (opens the terminal).
- **Nothing is typed, interrupted or stopped** (ADR-0009, D11). Pressing Esc is the person's.

### 3.3 What it says, and does not

Says: one call failed this many times in this turn. Does not say: which call, why, or that the
agent is wrong; a model retrying a flaky test three times may be right to.

## 4. Honest limits

- Only Claude, and only sessions set up again after this ships.
- A loop of *different* failing calls (editing, then the same test failing) is not caught: the test
  call is the same key and is caught; a loop that changes its command each time is not. That is
  OpenHands' "ping-pong", which needs every call (§2) and is left out.
- A loop of calls that *succeed* (reading the same file forever) is not caught; it is the polling
  case, where the false positives live.
- The threshold 3 is a heuristic with no published validation (22b). §6 Q2 asks whether to plant
  and replay before trusting it.

## 5. Cost

Reporter: one event in Claude's adapter, the key, the per-turn counts in the record store, one
field; tests (same call counts, a different input does not, a new turn clears, an interrupt does
not count, the label never holds a key). App: `AgentReport.SameFails`, a watch like
`SharedTreeWatch`, the icon in three places, 2–3 texts in four languages, view tests with captures.
About design 26's size.

## 6. Questions for the owner

Answered 2026-12-03 (design 22 D28).

| # | Question | Proposal | Owner |
|---|---|---|---|
| Q1 | Count only **failures** of the **same call** in **one turn**? | Yes (§1): the supported signal, and it avoids most polling false positives | As proposed |
| Q2 | Threshold 3, from OpenHands, shipped as is? | Yes, as a quiet cue that says "may"; revisit with the intervention log's data later | As proposed (with Q1) |
| Q3 | A system notification when the window is out of sight? | No, like design 26: the notice and the mark. A stuck agent costs tokens, not the person's answer | As proposed: mark and notice |
| Q4 | Existing set-ups: tell the person their Claude set-up lacks the new event? | Yes, in Settings › Agents as an *Update* (the same insert-only change and its undo), never silently | As proposed |
| Q5 | Codex and Gemini now? | Not now: they need a hook on every call and a failure read from the response (§2) | **All now** |

## 7. What Q5 changes

Codex (`PostToolUse`) and Gemini (`AfterTool`) are hooked on **every** tool call. That makes two
things the riskiest part, to be proved first, live, before anything else is built:

1. **A failure must be stated by the payload, never guessed from text**: an exit code, an error
   field, a status. Each agent's event is captured live on a scratch session (the reporter's own
   test hook, logging field *names* and types only, never values) and the adapter reads only a
   field found there. An agent whose payload states no failure gets no count, and §2 says so.
2. **The cost of a hook on every call**: measured on this computer (reporter start to exit, a
   success that changes nothing must write nothing: no record write, no `hc label`). If it adds
   noticeably to a turn, the adapter is left out and the owner is told, rather than shipped slow.

Set-up adds the event to each agent's plan, and existing set-ups of all three get the *Update* (Q4).

