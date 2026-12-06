# 13 — Verdicts and recommendation (Stage 6)

**Status:** Stage 6 of the study, 2026-12-05. Two independent verdicts, a joint gate table and the
consolidated recommendation. The owner decided every item in *What needs the owner's approval* on
2026-12-05 (D36–D45); each decision is cited there. Approving the design means implementation may be **planned**, as its own
collaboration; no production code follows from this page alone.

The verdicts are kept whole, unedited, beside this page:

- [Claude's verdict](verdicts/verdict-claude.md) (deliverable 21). Claude wrote most of the package, so
  this grades its own work. It was fixed, with its SHA-256 recorded, before Copilot was asked for its
  verdict.
- [Copilot's verdict](verdicts/verdict-copilot.md) (deliverable 22). Written from the package alone,
  with paths and structure only; it lists what it read in full and what it sampled.

## Summary

The study asked whether Peguwire should grow an AI companion, and what kind (deliverable 1). It read
25 reference applications (10 in depth) into a 145-row feature catalogue, baselined today's app on four
tasks (three timed, one counted from code), probed which agents can safely serve as a brain, and wrote a design (03–12, ADRs 0025–0031) that
a three-reviewer adversarial pass then attacked (68 findings, all fixed or decided).

**Both verdicts recommend the same outcome: build M1–M4 only.**

- M1, asking about agents in words.
- M2, delegating by proposal.
- M3, hands-free alerts and answers.
- M4, a briefing on return.

The face (M5) and general help (M7) are not built.

The design keeps the app's founding rule: the companion **proposes and never acts**. Every change is
shown word for word and runs only on the person's confirmation.

The gate, by both verdicts:

- **Met:** 9 of the brief's 11 items. Two of them (items 3 and 11) are met "as far as the review
  could find", one (item 2) on Stage 2 evidence and one (item 5) as design, unproven as code.
- **Partly met:** 2 items, the MVP's feasibility (BR2 unmeasured, phone voice untested, pt-PT
  recognition unconfirmed, Copilot's terms unread), and the traceability of milestones (no table puts
  each requirement in a phase).
- **Changed in the merge:** item 7 (dependencies understood) from Claude's "partly" to Copilot's
  "met", and item 9 (milestones traceable) from Claude's "met" to Copilot's "partly". Each reason is in
  the table.

The largest risk is the owner's own: D18, using a coding agent on a subscription whose terms may not
allow it.

## Joint gate table

Both original judgements are kept; a changed state gives its reason. "Stage 2 evidence" means a page
written and cross-validated in Stage 2 and not re-read since.

| # | Item | Claude | Copilot | Agreed | Reason for the agreed state, and the gap |
|---|---|---|---|---|---|
| 1 | Research is evidence-based | met for what is relied on; rest on Stage 2 evidence | met, with limits | **met**, with limits | Both. Limits: code read, never run; Copilot's own rows outside the cross-checked references, the emulator result and the timings were not verified by Copilot ([02](02-assessment.md) §7; Claude's verdict says "by Claude", which is corrected here); six of the ten deep reads show no `crosscheck-*` file (Copilot's inference from file names, not checked). Claude's step 1 re-read the 16 cited rows and the gap rows ([verdict](verdicts/verdict-claude.md)) |
| 2 | Existing functionality is accounted for | met on Stage 2 evidence | met | **met on Stage 2 evidence** | [02](02-assessment.md) §1–2 describe 0.5.0 and were not re-read in Stages 4–6; the baseline is one machine ([02](02-assessment.md) §3). Closed by the phase 1 planning re-reading the code |
| 3 | Requirements are coherent | met as far as the review could find | met after Stage 5 | **met as far as the review could find** | Claude's narrower label is kept, as neither verdict re-read every requirement against every other. Many numbers are provisional; FR-6 and FR-9 are long compound rules (a complexity risk). The map's stale state line that Copilot found is fixed in this stage |
| 4 | Significant architectural decisions are documented | met | met, as far as read | **met** | ADR-0025–0031 and the register D1–D35. Copilot read the ADR status lines only; Claude read the bodies |
| 5 | Security and privacy are integrated | met, residual risks stated | met as design, unproven as code | **met as design** | Proven only in phase 1 ([12](12-roadmap.md)): Claude's init order, Copilot's flags, ancestor instruction files and node on Linux are still to verify. Stage 5's round-2 fixes had no further fresh-reviewer pass |
| 6 | The MVP is feasible | partly | partly | **partly** | BR2 unmeasured (D15); phone voice needs the D26 phone; pt-PT recognition unconfirmed ([07](07-voice-vision-avatar.md)); Copilot BR1 waits on its terms (D34, [10](10-licensing.md)); the MVP is large for M1–M4. Closed by phases 4–6, the owner (a BR2 key), and the release option below |
| 7 | Dependencies are understood | partly | met | **met** | Changed from Claude's "partly": the item asks whether dependencies are *understood*, and they are, each named in [10](10-licensing.md) with what is unread. Unresolved terms (Copilot CLI, any cloud recogniser, D18) are risks for the owner, listed below |
| 8 | Acceptance criteria are testable | met | met | **met** | T1's model-behaviour sample is a reported rate by design; the thresholds are provisional |
| 9 | Implementation milestones are traceable | met | partly | **partly** | Changed from Claude's "met": [12](12-roadmap.md) maps phases to ADRs and threats, and [04](04-requirements.md) maps features, decisions and threats to requirements, but no table maps each Must requirement to its phase. The owner asked for the table now (D43); it is in [12](12-roadmap.md) § Requirements by phase, written after both verdicts and not reviewed by Copilot |
| 10 | Material disagreements are resolved or escalated | met | met | **met** | X1–X4 settled; Q13–Q29 answered (D14–D35). This stage's one new disagreement is register Q30, answered by the owner as D36 |
| 11 | No important assumptions remain hidden | met as far as the review could find | met as far as the review could find | **met as far as the review could find** | Both searched stated risks and uncertainties; the assumptions they found under-stated are named under *Assumptions made explicit* below |

## Recommendation

Deliverable 23. Each heading answers one point of the brief's §17.

### What we should build

**M1–M4 only**: the MVP F1–F9 of [03](03-vision-and-scope.md), on the brains:

- **BR5:** code answers, everywhere and by default.
- **BR1 Claude Code:** on the desktop, contained as ADR-0028 sets out.
- **BR2/BR3:** an OpenAI-compatible endpoint, on the desktop and the phone (D27).

**Copilot CLI as BR1** only once its terms are read and its self-test has passed (D34).

### Why

The four merits each beat a baseline ([02](02-assessment.md) §3: three tasks timed, T3 counted from code):

- delegation goes from 4 steps to 2;
- a catch-up goes from n + 1 steps to 1;
- an answer from the phone goes from 4 inputs with the keyboard up to 2;
- "why" and "which first" get an answer, where today there is none.

"Who needs me" is already one step, so M1 is the weakest of the four (both verdicts).

**Nothing** would discard a brain-free slice that costs no quota, adds no data path and needs no
terms. **All** adds a face and general help, against D8, D24 and D12.

### What makes it better than the reference applications

This is judged against the 145 catalogue rows from 25 references (list:
[references.csv](research/references.csv); rows:
[feature-catalogue.csv](research/feature-catalogue.csv)). Some references act on a person's behalf
loosely, as the catalogue records:

- an approval by a chat reply that matches a short word list (F-A1-004);
- an MCP tool executor with no approval (F-CP-054);
- unauthenticated sockets (F-CP-058);
- a Herdr plugin that sends prompts and keys to panes and reads them (F-CP-025, documented only).

Others are careful: an approval bound to a canonical scope and verified before it runs (F-A1-016),
and one only the desktop host can give, over a per-connection nonce (F-CP-037). The design takes the
careful side and answers each loose one:

- proposals bound to exactly what was shown and to the terminal's identity, confirmed by the person
  ([09](09-security-and-privacy.md), ADR-0030);
- a tool bridge with a per-process secret on a user-only pipe (ADR-0029);
- agents' own reports rather than their screens (ADR-0007, ADR-0023), and no terminal text given to a
  brain (D22).

### Which capabilities provide genuine differentiation

Each of these is **"none found among the 145 rows from 25 references"**. How it was searched: Claude
read the catalogue's rows in step 1 of this stage, as [its verdict](verdicts/verdict-claude.md) records, looking for
each; that is a reading, not an exhaustive search, and Copilot did not check these four claims.

- **The containment gate for an agent used as a brain:** an exact check of the tools it offers at
  every start, and a self-test on each new version (ADR-0028, D14, D29). The nearest rows isolate the
  agent's home folder and instruct it not to act (F-A1-007), or ask the person to accept a statement
  (F-CP-008); none checks what the agent offers.
- **Picking the agent for a task from its reported usage limits**, by code, not the brain (FR-5).
- **A briefing of what agents did while the person was away, with no brain** (F1, BR5). The nearest
  rows are YUI's Herdr plugin watching panes for done and blocked and signalling each change as it
  happens (F-CP-025, F-CP-027: documented only, concepts only); neither sums up an absence.
- **A confirmation bound to the terminal's identity** (address, start time, report sequence), re-read
  live, with the agent process confirmed (FR-6). Bound approvals exist, terminal approval included
  (F-A1-016, F-CP-037); the binding to address, start time and report sequence is the part not found.

**Not differentiation**, because the references have them:

- using a coding agent as the brain (F-A1-007, AILIS; F-CP-024, YUI, concepts only);
- watching and answering Herdr panes (F-CP-025, YUI's plugin).

### Which architectural foundations are essential

In the order [12](12-roadmap.md) builds them:

1. The containment of an agent used as a brain (ADR-0028).
2. The tool bridge (ADR-0029).
3. Proposals and consent (ADR-0030).
4. The words store, kept apart from agent reporting (ADR-0026).
5. The brain contract with BR5 as the floor (ADR-0027).
6. The companion's own projects (ADR-0025).

The app's existing rules hold throughout: nothing ends a terminal (ADR-0009), and agent reporting is
unchanged (`AgentContractTests`).

### Which features should be postponed

- A typed or spoken "yes" for a short answer (D33), after the MVP (D36).
- Free cloud dictation (P2).
- Watches ("tell me when t3 is done").
- A coding agent on a paired computer from the phone (D27).
- Gemini, Codex and OpenCode, each after a probe passes.
- BR4.
- macOS and iOS.
- The companion's own remarks under D23's budget.
- Facts about the person, after their rules exist ([12](12-roadmap.md) § Backlog).

### Which features should not be implemented

- Anything that ends or removes a terminal or stops a core (FR-22).
- Terminal or screen text given to a brain (D22).
- A face beyond the sheep: no Live2D or VRM (D8, D24).
- Built-in integrations (D10, D12).
- A local model download (D3).
- A spoken or typed "yes" for a *New terminal* proposal or a permission prompt (D33).
- A cloud recogniser that confirms anything (D33).
- A phone confirming by word (D35).

### Which technical decisions remain uncertain

- Whether Claude Code emits its init event before it reads its input ([05](05-architecture.md)).
- Whether it loads instruction files from the companion folder's ancestors ([05](05-architecture.md)).
- Copilot's flags and its tools-updated event ([12](12-roadmap.md) § Risks).
- Node as the runtime on Linux, against F3's Python test.
- The agents' MCP call timeouts, against the consent card's 60 s.
- BR2's latency against a real provider (D15).
- pt-PT recognition on a desktop and on a phone ([07](07-voice-vision-avatar.md)).
- Which cloud recogniser, and its terms ([10](10-licensing.md)).
- Every provisional number: the caps, budgets, lengths and timeouts in [04](04-requirements.md).

### Assumptions made explicit

Assumptions both verdicts found under-stated in the package:

- **The companion's value rests on agents reporting.** With no agent set up in Settings › Agents,
  BR5 has little to say.
- **Nothing yet shows anyone but the owner wants this.** The merits rest on step counts and
  persona reasoning (P1, P2 in [03](03-vision-and-scope.md)), though D2 aims at others.
- **The baseline is one Windows machine** with a Debug build on the demo core.
- **The verdicts are less independent than the plan's wording** (Copilot's risk 6). Claude wrote the
  package and grades it here; Stage 5 reduced that, but one of its re-check rounds was by Copilot
  alone.
- **Agent CLIs keep their flags and events stable.** The self-test and the tools check catch a
  change; they do not prevent one.

### Release option (both verdicts)

[12](12-roadmap.md) builds the riskiest part first, and should keep doing so. But the brain-free slice
(F1 briefing, F5 spoken alerts, BR5 answers) needs no containment and could **ship** on its own, if
phases 1–2 fail or take long. Whether to allow that is approval 6.

## What needs the owner's approval

Each item was decided separately by the owner, as the register records; this page approves nothing by itself.

1. **The outcome:** M1–M4 only. **Decided: D37.**
2. **The MVP:** F1–F9 as [03](03-vision-and-scope.md) defines them, with the heads by brain. **Decided: D38.**
3. **The brain set:**
   - BR5 everywhere;
   - BR1 Claude Code on the desktop;
   - BR2/BR3 on the desktop and the phone;
   - Copilot BR1 held until its terms are read and its self-test passes (D34).

   **Decided: D39.**
4. **D18's risk, confirmed again** for BR1 on a subscription, with [10](10-licensing.md)'s terms as
   read on 2026-12-05. **Decided: D40.**
5. **What approval means:** implementation may be **planned**. Phase 1 (the riskiest part:
   containment and the tool bridge) becomes its own collaboration with its own plan for approval. **Decided: D41.**
6. **The release option:** may the brain-free slice ship before any brain does? **Decided: D42** (yes).
7. **Q30, from Copilot's verdict:** a button only for answers in the MVP, holding D33's word
   confirmation for later ([register](register.md)). **Decided: D36** (the button only in the MVP).
8. **The requirement-to-phase table:** add it now, or leave it to the phase 1 planning. **Decided: D43** (added: [12](12-roadmap.md) § Requirements by phase).
9. **Spending decisions the design cannot make:**
   - a BR2 provider key, to measure BR2 (D15);
   - reading Copilot's terms and a cloud recogniser's terms ([10](10-licensing.md));
   - the real phone's availability for the acceptance runs (D26).

   **Decided: D44** (the owner provides each when a phase needs it).
10. **Staging the outcome (Copilot's point):** whether to confirm M1–M4 again at each phase gate, so a
    phase that fails can narrow it. **Decided: D45** (yes).
