# 03 — Vision, scope and MVP (Stage 4)

**Status:** design, 2026-12-05. Nothing is built or approved for building. This page consolidates the
two independent Stage 3 proposals ([proposals/](proposals/cross-review.md)) and the owner's decisions
D1–D35 ([register](register.md)). Requirements are in [04](04-requirements.md), the design in
[05](05-architecture.md)–[09](09-security-and-privacy.md).

## Recommended outcome (provisional, for the owner's decision at Stage 6)

**Build M1–M4 only** (the study's allowed outcomes: all, M1–M4 only, nothing). The verdicts are
Stage 6; this is the design's working assumption. Both proposals
reached this independently, though from shared inputs ([cross-review](proposals/cross-review.md),
*Shared framing*).

| Merit | In scope | Why |
|---|---|---|
| M1 One front door | yes, for questions beyond state | "Who needs me" is already one step (T1, [02](02-assessment.md) §3); "why" and "which first" are not answered today |
| M2 Delegation | yes | T2 takes 4 steps; a confirmed proposal takes 2 |
| M3 Hands-free | yes | T3 takes 4 inputs with the keyboard up; spoken alerts and spoken answers take 2 and no screen |
| M4 Briefings | yes | T4 takes n + 1 steps; a briefing takes 1, and needs no brain |
| M5 Character | no (later) | A face is presentation, not a reason to build; the sheep stay the face (D8, D24) |
| M6 No new hardware or subscription | a constraint, not a feature | No row needs a local model; each turn shows what its brain reports. Not claimed under the D18 fallback (BR2 or an API key costs money) |
| M7 General help | by-product | Questions pass to the brain (D12); integrations only as MCP servers the person adds, after the MVP (D10) |

**What would change it** (from both proposals):

- Recommend **BR5 only** (briefing, spoken alerts, code answers) if the first build cannot reach its
  delegation target in 2 steps with a brain turn under the provisional targets, or if D18's terms are
  enforced and most people have neither an API key nor another agent.
- Recommend **all** if people using the MVP ask for a face.

## Vision

Peguwire already shows every agent's state honestly, from what agents report. The companion lets the
person **ask and delegate in words, and hear what matters when away from the desk**. It answers from
those reports, proposes, and never acts: every action is shown word for word in today's
confirmation dialog, and runs only when the person confirms. In the MVP that is always the dialog's
button (D36). From a later release, a spoken or typed "yes" may stand in
for the dialog's button **only** for a short answer (40 characters or fewer) to a waiting agent's
question that is not a permission or approval prompt, with exactly one proposal pending, given right
after its read-back, typed or recognised on the device, with the terminal shown live (D21, D33);
anything else needs the button. The
companion can never end or remove a terminal, nor stop a core. With no brain set up it still answers
from code (BR5).

## Personas

| # | Persona | Uses |
|---|---|---|
| P1 | **Multi-agent developer**: several agents across repos, one desktop and a phone | T1, T2, T4 |
| P2 | **The same person away from the desk**, often speaking European Portuguese | T3 |
| P3 | **A newcomer with no coding-agent subscription and no key** (D2, a product for others) | BR5, or BR2/BR3 later; never pushed to set up a brain |

## Use cases

| # | Use case | Merit |
|---|---|---|
| U1 | "What happened while I was away?" A briefing in one step, with or without a brain | M4 |
| U2 | "Which agent needs me first, and why?" | M1 |
| U3 | "Fix the failing test in shop-api with whichever agent has room." A proposal, then *Confirm* | M2 |
| U4 | An agent asks a question; the phone says so aloud | M3 |
| U5 | Answer it: a spoken yes/no or a fixed answer, read back, then confirmed | M3 |
| U6 | A note the person writes ("shop-api tests need the db up"), listed, edited, exported, deleted | D5 |
| U7 | "Which brain am I using, what does it send where, and what did that cost?" | M6, D20 |
| U8 | Stop everything the companion is doing, at once | safety |

**A design mock-up** of U1–U5 and U8 on the desktop and a phone:
[mockups/companion-mockup.mp4](mockups/companion-mockup.mp4) (52 s, no sound; 2026-12-07). It is a
drawing, not the built app: its names, agents and numbers are invented, and the view it shows comes in
phase 3 ([12](12-roadmap.md)).

## MVP

Baselines are from [02](02-assessment.md) §3 (demo core, Windows, three runs, median). Targets on
time are **provisional** until the first build measures them ([cross-review](proposals/cross-review.md)
row 10): turn times were measured for Claude Code (2.1 s to first text, 3.1 s a turn) and Copilot
CLI over ACP (2.2 s a turn) only; BR2 against a real provider is unmeasured (D15). Each brain is
offered only after its own measurement meets the target (NFR-2). Every voice row is accepted per
language and head that ships it, on a real phone for Android (D26). "Brains" names the options a feature needs; the fallback is what BR5 does.

| # | Feature | Merit | Baseline | Target | Live acceptance test | Brains | BR5 fallback |
|---|---|---|---|---|---|---|---|
| F1 | **Briefing**: finished, ended and how, waiting, usage resets, open advice | M4 | T4: n + 1 steps (3 for 2 items), 817 ms | 1 step for any n; shown in < 500 ms on the demo core | Demo core with 2 finished, 1 ended, 1 waiting: one action lists all four with the right kinds, no duplicate, every id matching the history archive and advice log | none; prose optional with any brain | is BR5 |
| F2 | **Ask about agents**: reasons and an order ("which first?") | M1 | T1: 1 step for "who"; "why/which first": no baseline | 1 question; first text ≤ 5 s, turn ≤ 8 s (BR1 Claude measured 2.1 s / 3.1 s, [01](01-brain-feasibility.md)) | Ask "which first, and why?": the reply names the needs-you agent waiting longest and its reported kind; only read-only tools in the tool log; run through a scripted brain too, asserting the answer shown is the brain's (not BR5's); the same order from BR5 with the brain removed | any with tools | the ordered list, no prose |
| F3 | **Delegation proposal** filling *New terminal*; code picks the agent from reported usage limits | M2 | T2: 4 steps, 1,106 ms | ≤ 2 steps (say it, *Confirm*) | UI Automation as in the baseline: count steps; the dialog shows the plan word for word; *Cancel* starts nothing; a terminal exists only after *Start* in the dialog; a typed or spoken "yes" does **not** approve it | any with tools | *New terminal* opens with the person's words in *Task* and the agent chosen by code |
| F4 | **Answer an agent** through a confirmed send | M1, M3 | T3: 4 inputs (3 with the keyboard up), not timed | 2 inputs on the desktop (say it, *Confirm*) | Ask to answer t2 with a given text: the confirmation shows exactly that text and terminal; nothing is typed before *Confirm*; the dialog shows t2 live; a typed "yes" confirms only under D33 (short answer, not a permission prompt, right after the read-back), never for a permission prompt; a moved or ended target, or a forged record with no agent process, is refused | any with tools | the terminal opens, keyboard up |
| F5 | **Spoken alerts**, from code templates (a name under FR-30: the person's override, the sheep's name or "terminal n", never the core's name; and the reported kind; never an agent's words), always with a window notice too; a setting, **off by default**; spoken by each device under its notification routing (only while its window is not in front) | M3 | T3, no voice today | heard in the app's language, once, no screen needed | On a real phone (D26) paired to the demo, spoken alerts on: t2 turns blocked, the phone says "<name> needs you: question" once; the same state again says nothing; a canary phrase in an agent's message or set as a terminal's name is never spoken; with the desktop in front, the desktop says nothing aloud and shows the notice | none | is code |
| F6 | **Voice answers**: spoken yes/no and fixed answers by a local constrained recogniser where one exists; free dictation only through cloud speech the person opted into (D25); typing or buttons on a head with neither | M3 | T3: 4 inputs | 2 inputs (speak, then "yes" on the desktop or a tap on the phone) | On the real phone, per shipped language: the answer is read back and confirmed by a tap (a phone's terminals are on another computer, where no agent process can be confirmed, D35); on the desktop only a confirmation word from the person's own speech, recognised on the device, right after the read-back, confirms (D21, D33); cloud speech never confirms; with cloud speech off, free dictation reads as unavailable, never used silently; pt-PT's cloud route shows its consent first | F4's brain for free answers; none for fixed ones | F5, then tap to answer |
| F7 | **Brain choice, usage and consent**: BR5 by default; capability declaration shown; consent per path (D20, D28); offered-tools check (D14) and the version self-test (D29), whose states are passed, failed, skipped or pending (D31 for Claude Code; Copilot only after a passed self-test, D34) ([09](09-security-and-privacy.md)) | M6, safety | none | every turn shows what its brain reports; quota and terms failures said in words; an extra offered tool refuses the brain before its first turn | Inject an extra tool into a scratch configuration: the start is refused with the reason; exhaust a free quota: "quota used up" and BR5 answers; a new agent version runs the self-test once; one test per self-test state | all | BR5 is the state before any setup |
| F8 | **Conversations and notes** (D5): notes written only by the person; kept on this device (desktop: local, non-roaming, user-only; phone: excluded from backup; page: site storage), viewed, edited (notes), exported, deleted | D5 | none | delete-all leaves nothing in the store's folder | Create a conversation and two notes, export, delete all: the folder is empty; no store file appears under the roaming settings folder or the logs; the phone's backup excludes the store; the app says where the agent keeps its own sessions (no forget command was found) and that a provider keeps what it received | none | the same |
| F9 | **Emergency stop**: chord and button always; "stop" heard only while a turn or speech is running, and only by a local command recogniser (no cloud, never when idle) | safety | none | local side stopped in ≤ 100 ms (01 measured 10–44 ms); a request already sent to a cloud provider cannot be recalled, only its reply dropped | During a long BR1 turn with a proposal pending: the chord cancels the turn, ends the companion's own brain process (never a person's terminal), withdraws every proposal, stops speech; no terminal changes; the app's own speech does not trigger "stop" | all | nothing to stop |

**Brains in the MVP** ([01](01-brain-feasibility.md) § Recommended MVP set, D17, D27):

- **BR5** everywhere, the default.
- **BR1** on the desktop only: Claude Code (a process per turn, `-p`, `--tools ""`, strict MCP,
  resume except after a release of notes or history, D32; on a subscription too, D18) and Copilot CLI (ACP, `--available-tools`). **Copilot CLI ships only after
  its terms are read** ([10](10-licensing.md), threat T14): they were not found in Stage 1b.
- **BR2** (with BR3 over the same wire) on the desktop and the phone. On the page, BR5 only until a
  probe shows a page can reach a model server (ADR-0025, *Outstanding uncertainties*).

**Heads** (D27), by brain rather than by head alone:

| Head | With BR5 only | With BR2 (or BR3) | With BR1 |
|---|---|---|---|
| Desktop | F1, F5, F7, F8, F9; F2 as the ordered list; F3 and F4 as code's fallbacks | F1–F9 | F1–F9 |
| Phone | F1, F5, F7, F8, F9; F2 as the ordered list; F4 as "open the terminal" | F1–F3, F5–F9; F4 confirmed by the dialog's button (its terminals are on another computer, where no agent process can be confirmed; D35) | not in the MVP (D27) |
| Page | F1, F8, F9 | not in the MVP | not in the MVP |

## Out of the MVP

- **A coding agent on a paired computer from a phone** (`hc exec`, D17): after the MVP (D27). No
  proposal text goes into a core document.
- **Gemini, Codex, OpenCode.** Gemini joins when an ACP probe shows Peguwire can read the tools it
  offers ([01](01-brain-feasibility.md), D14); the others are not qualified.
- **BR4**, the platform's own model: desk-checked only.
- **Terminal text for a brain** (D22): needs an ADR of its own and a reason first.
- **Facts extracted about the person**: only notes the person writes (F8).
- **The companion's own proactive remarks** (D23): the briefing is offered by a passive badge, not a
  remark.
- **A watch** ("tell me when t3 is done"): it keeps state; designed later.
- **Avatar** beyond the existing sheep (M5, D8, D24), **vision of the screen**, **integrations**
  (D10, D12).
- **New advice rules** (an action loop, done with no passing check, [02](02-assessment.md) §4): they
  belong to the advice log, not the companion.

## Our own ideas

Ideas the study produced rather than found in a reference. **None is validated**; each is tested by
its MVP row.

1. **A brain-free first slice.** F1, F5 and the BR5 answers ship value with no brain, no quota and no
   new data path (both proposals).
2. **The containment self-test** (D29): the sentinel probe from [01](01-brain-feasibility.md), run by
   the app on a new agent version (Claude's proposal).
3. **The offered-tools check as a hard gate** with an injected-tool acceptance test (Copilot's
   proposal, D14).
4. **The usage-limit picker**: code, not the brain, picks the agent for a delegation from the
   reported usage limits; the brain may only suggest ([02](02-assessment.md) §4).
5. **Proposals bound to the terminal's identity** (address and start time, as a sheep's id is
   derived), so an answer never lands in a terminal that replaced the one shown (Copilot's threat
   T9, [09](09-security-and-privacy.md)).

## Features recommended from the references

From [02](02-assessment.md) §6 and the [catalogue](research/feature-catalogue.csv), concepts only
where marked; each lands in an MVP row or a later phase ([12](12-roadmap.md)).

| Idea | Catalogue | Where |
|---|---|---|
| An approval bound to exactly what was shown, checked again before acting | F-A1-016 | F3, F4, [09](09-security-and-privacy.md) |
| Only the person releases an approval; consent checked against their words | F-CP-005, F-CP-004 (documented only) | F4, F6, D21 |
| Actions the model starts treated as riskier; taint not washed out by a summary | F-A1-014, F-A1-015 | [09](09-security-and-privacy.md) |
| Providers declared, errors that say "not configured / unavailable / failed" | F-A1-006, F-A1-020 | F7 |
| Memory the person can read, correct and erase; the companion's words never evidence | F-A2-030, F-A2-031, F-A2-003 | F8, [06](06-memory-and-delegation.md) |
| Keyword recall with no embedding model | F-A2-005 | F8 |
| Delegation as ask, status, answer, stop | F-CP-003 | F2–F4, F9 |
| A local-only switch refusing every cloud path | F-CP-016 (reversed default) | F7, D20 |
| Proactive speech decided by code, with a budget and per-kind mute | F-CP-013, F-A2-033 (YuriOS), F-A2-009 | later (D23) |

**Copilot review:** batch 1 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
