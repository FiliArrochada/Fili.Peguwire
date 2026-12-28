# 08 — Agentic behaviour, tools, proactive behaviour and integrations (Stage 4)

**Status:** design, 2026-12-05. Decided in ADR-0029 (the tool bridge) and ADR-0030 (proposals and
consent), both proposed.

## The rule

**The companion reads and proposes; the person acts.** It has no tool that types, starts, ends,
removes or reads a screen (FR-4, FR-6, FR-22, D22). Read-only actions run freely; anything that
changes something is a proposal confirmed by the person (D7). The companion never ends or removes a
terminal and never stops or restarts a core: those stay behind today's confirmed actions only
(ADR-0009), with no tool, proposal kind or spoken command for them.

## Tools

One set, `CompanionTools`, served the same way to every brain: by tool calls to BR2/BR3, and by MCP
through the `peguwire mcp` helper to BR1 ([05](05-architecture.md)). Names are distinctive so an
agent's built-ins cannot shadow them ([01](01-brain-feasibility.md) finding 1). Schemas are
object-typed and results are objects: Gemini CLI dropped a whole server over one untyped parameter,
and refused a result whose structured content was an array ([01](01-brain-feasibility.md), Gemini).

| Tool | Kind | Returns | Data class |
|---|---|---|---|
| `peguwire_agents` | read | each terminal with an agent: id, name under FR-30, agent, reported state and kind, progress, waiting time, usage window and reset, `sameFails`; and since 2026-12-22 (design 35, D84) `mailWaiting` and `asksPerson`, with a terminal without an agent listed when something waits on the person; since 2026-12-28 (design 38, C17) `board` (lanes, queued, checks due) on the lead's terminal | C2 |
| `peguwire_history` | read | session entries from `HistoryArchive`: agent, session id, project id, start, end, turns (an entry records no outcome, so none is returned) | C4 (asks each time, D28) |
| `peguwire_advice` | read | open advice from `AdviceLog`: kind, terminal id, since | C2 |
| `peguwire_usage_limits` | read | per agent: windows, fullness, reset times | C2 |
| `peguwire_notes` | read only (notes are written by the person alone, FR-31) | notes matching keywords: text, source, created | C3 (asks each time, D28) |
| `peguwire_propose_start` | propose | a plan id; the plan fills *New terminal* (computer and a terminal or project id from a result, never a path; code resolves and shows the folder; task ≤ 500 characters; the agent picked by code; no default button) | — |
| `peguwire_propose_answer` | propose | a plan id; the plan is a printable text for one terminal, bound to its address, start time and report sequence, refused unless a live re-read still shows it needing the person (FR-6) | — |

Every result reaches the brain marked as untrusted data (FR-23). Results carry numbers, ids and
names only, never an agent's words, a prompt or a path, as agent reporting does (CLAUDE.md). **A
terminal's own name is never sent** (its creator, an agent included, sets it to any text): names are
the person's override, the sheep's name or "terminal n", under FR-30's character rule, capped at 64
characters and marked untrusted. A proposal returns a plan id and nothing happens until the person confirms; the brain
cannot confirm, and nothing it says counts as the person's words (D21, F-CP-005).

The tool list is fixed in a test (FR-22): adding a tool is a reviewed change, and a tool that acts
cannot be added without changing that test and an ADR.

**Parameters from a brain are untrusted input** (FR-34). Each tool's parameters are checked against
its schema with bounds, and unknown fields are refused: terminal and session ids must have their id
shape, keywords are at most 200 characters (provisional), and a task or answer text follows FR-6 and
FR-32. Results are capped per call: at most 20 items and 16 KiB (provisional), with "more not shown".
`peguwire_propose_answer` may target a terminal on any computer the window shows; the plan and the
dialog then name the computer, as a start plan does. Fuzz tests: malformed ids, oversized keywords,
unknown fields.

**"Marked untrusted" is a mitigation, not a boundary**: a model may still follow text in a result.
The boundary is that no tool acts and every proposal waits for the person's confirmation; the T1 test
asserts that behaviour (no action follows), not the marking ([09](09-security-and-privacy.md)).

## Behaviour per turn

1. The person speaks or types; the words are C1.
2. `PathConsent` checks the path is on; for BR1, `OfferedToolsCheck` runs again (FR-12; Claude's
   process is new each turn and is checked on its init event before the words are sent, where Claude emits init first; see [05](05-architecture.md)).
3. The brain answers, calling read tools as it needs. A call that would return C3 or C4 to a brain
   whose data leaves the device is checked in the tool layer: the person is asked by a consent card
   showing what would be released, and a refusal or 60 s of silence returns "not shared"; the turn's clock stops while the card
   waits; a "yes" covers only the items shown, at most two cards a turn (D28, FR-15, [06](06-memory-and-delegation.md) § Consent inside a turn).
4. A proposal goes to `ProposalBook` and today's dialog.
5. The turn ends with the usage the brain reports, recorded with tool names and outcomes, never
   arguments, in logs.

**Every turn is bounded** (FR-33): at most 8 tool rounds, 2,000 output tokens and 60 s of wall time
(all provisional; the clock stops while a consent card waits). BR2's tool loop runs in Peguwire's code against the person's paid key, so the caps
are enforced there; for BR1 the turn is cancelled and its process tree ended when a cap is passed. A
capped turn ends with a visible failure ("turn stopped: limit") and BR5 answers what code can. Test: a
stub brain that calls tools forever is stopped at the cap.

Beyond that, Peguwire sets no autonomous goals, runs no scheduled turns and never chains a proposal
into an action.

## Proactive behaviour

| Kind | In the MVP | Rule |
|---|---|---|
| Alerts (needs you, usage reset) | yes, as today | `AgentAlertWatch`: said once, only when seen happening (design 22 D15); spoken only if F5's setting is on |
| Briefing offer | yes | a passive badge on the companion button when something new happened since the window was last in front; never spoken, never a pop-up (FR-18, D23) |
| The companion's own remarks ("t2 has waited 20 minutes") | no | later, under D23: a daily budget, quiet hours, per-kind mute, back-off when ignored (F-CP-013, F-A2-033, F-A2-010); alerts never budgeted (FR-27) |

Code, never the brain, decides whether the companion speaks first ([02](02-assessment.md) §2,
*Proactive gate*).

## Events and scheduling

The companion adds no scheduler in the MVP. It reacts to what the app already watches: the mirror's
status changes, `AgentAlertWatch`, `AdviceWatch` and history arriving. A watch ("tell me when t3 is
done") and timed briefings are later ([03](03-vision-and-scope.md)); when built, they live in code
with the alert watch's "said once" rule, and survive a restart only as numbers and ids.

## Integrations

**MCP first, as plugins the person adds** (D10, D12), **after the MVP**. When they come:

- each server is the person's choice, listed with what it can do, and off until turned on (a path
  under D20, its data going wherever the server says);
- its tools pass through the same rules: results untrusted, anything that changes something a
  proposal confirmed by the person, never a silent action;
- a server's tool names are prefixed by the server so they cannot shadow Peguwire's;
- a server's own hints (a "read-only" flag) are untrusted: every tool of a third-party server is
  proposal-only unless the person marks it otherwise, and its names and results are sanitised and
  marked as FR-30 says;
- nothing is built in (no music, home automation or calendar of Peguwire's own, D12).

## Names frozen once published

The tool names above, their parameter and result field names, and the plan kinds (`start`,
`answer`). The rest of the companion's frozen names are listed in [05](05-architecture.md).

**Copilot review:** batch 3 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
