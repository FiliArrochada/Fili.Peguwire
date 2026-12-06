# 02 — Peguwire as it stands, the gaps, and the baseline (Stages 2 and 2b)

**Status:** study result, 2026-12-05. It describes Peguwire 0.5.0 (`master`) as built, what a
companion would keep, extend or add, and how long today's app takes on the four merit tasks. Nothing
here is approved for building.

Sources: [`built.md`](../../built.md), [`plan.md`](../../plan.md), the ADRs, design
[04](../04-final-architecture.md), [21](../21-agent-control.md) and 22, and the code under `src/`.

## 1. Current state

Peguwire is a viewer for Herdr Core. It **calls no language model**, keeps **no conversation or
memory**, and has **no voice**. What it knows about agents comes from their own reports, never from
reading their screens.

```mermaid
flowchart LR
  subgraph Agents[Agents in Herdr Core terminals]
    A1[Claude / Codex / Gemini / Copilot / OpenCode] -- hooks --> R[peguwire report<br/>numbers and ids only]
  end
  R -- label peguwire.agent --> Core[(Herdr Core<br/>terminals, labels, documents)]
  R -- document peguwire.history --> Core
  subgraph App[Peguwire app · every head]
    Mirror[Terminal mirror<br/>status, labels] --> Views[Sidebar · Agents by state · panes · Pasture]
    Mirror --> Watch[AgentAlertWatch · AdviceWatch]
    Watch --> Notify[Notices · system notifications · badge]
    Hist[HistoryArchive · AdviceLog<br/>on this device] --> Compare[Agent comparisons]
    Fresh[Start fresh · New terminal<br/>confirm, then type] --> Core
  end
  Core --> Mirror
  Core --> Hist
  Phone[Phone / page head] -- pairing: SSH · web · relay · RDP --> Core
```

**Ground rules that bind any companion:**

- The app never ends a program on its own (ADR-0009).
- Status comes only from what programs report (ADR-0007).
- Agent reporting carries numbers and ids only: never a prompt, message, title or path.
- The app types into an agent only after a confirmation that shows, word for word, what it will type.
- Terminal bytes and call parameters are never logged.
- Every user-facing string exists in four languages.

## 2. What a companion keeps, extends, refactors, replaces or adds

| Component (today) | Verdict | Why, for the companion | ADR |
|---|---|---|---|
| Agent reporting: the `peguwire report` reporter, `AgentRecord` label | **keep** | The companion's read-only tools and BR5's code answers read these as they are. Its rule (numbers and ids only) is unchanged. | 0007, 0023 |
| Session history: `peguwire.history`, `HistoryArchive` | **keep** | "What finished overnight?" is answered from it, with no brain. | none (design 22 D14) |
| Advice: `AdviceWatch`, `AdviceLog`, *may be stuck*, *shared tree*, *start fresh* | **keep**, a source | Briefings (M4) list advice that is still open. Two new advice rules came from the references (see §4). | none (designs 26–28) |
| Alerts: `AgentAlertWatch`, system notifications, badge | **extend** | A spoken alert on a phone (M3), and a briefing's place among alerts. Its "said once, only when seen happening" rule stays. | none (design 22 D15) |
| Confirmation that shows the text: `StartFresh` `Plan`, `MainViewModel.CommandLine` | **extend** | Every proposal tool's plan goes through this confirmation. The plan is bound to exactly what was shown, and checked again just before acting (references: Lumi, AILIS). | 0009; none for the confirmation (design 22 D11, D19) |
| *New terminal* with a template and a task | **keep**, the delegation path | A delegation proposal fills this dialog's fields; the person confirms with *Start*. Today the demo core has no templates, so delegating means typing a command (baseline T2). | none |
| The `peguwire` console program (reporter today; layout verbs, `--skill` and `peguwire mcp` planned) | **extend** | It already reaches the core without the app. A `peguwire mcp` mode could serve the companion's read-only tools to a BR1 agent. That answers ADR-0025's open question of how the brain's MCP server reaches Peguwire's state: through the core, with no channel into the app. | 0023 (MCP "later, as a wrapper") |
| Core document `peguwire.asks` (planned for *flag*) | **extend** the plan | A proposal could be a record there, shown by every viewer with *Show* and *Dismiss*, and confirmed in the app. Its note is "plain text, untranslated, and never logged". | 0023, design 21 §5 |
| Pairing and transports | **keep** | A phone or page uses a brain on a paired computer, or BR2 directly. | 0014, 0019 |
| Secret store (`DesktopSecretStores`, Keystore, Keychain) | **keep** | It holds a BR2 key (as the pairing keys today). Never settings or logs. | 0019 (the store's use) |
| Translations (`IMessages`, four languages) | **extend** | Every companion string, and voice in the same four languages (D9). | none |
| The Pasture | **keep**, optional face | A sheep as the companion's face (D8), with no new art beyond CC0 sheets. | 0021, 0024 |
| Settings (`AppSettings`, `SettingsStore`) | **extend** | The brain choice, the role map, voice on/off, quiet hours. Each a nullable `init` property, as today. | none |
| **Language model calls** | **introduce** | `Fili.Peguwire.Companion` and its brain projects (proposed). | 0025 (proposed) |
| **Conversation and memory store** | **introduce** | Local and sourced, with an editor, export and delete (D5). It holds the person's words, which agent reporting never may, so its limits need an ADR of its own. | needed (the next ADR) |
| **Voice: speech in and out** | **introduce** | A platform service per head behind one interface, as notifications are ([research/voice-platforms.md](research/voice-platforms.md)). | needed |
| **Proactive gate** | **introduce** | Code, not the model, decides whether the companion speaks first: quiet hours, a daily cap, dismissed topics, back-off when ignored (references: YuriOS, N.E.K.O, CapriCore). | needed |
| Nothing | **replace / deprecate** | No existing part needs replacing. The companion is added beside the app, in its own projects. | — |

## 3. The baseline (Stage 2b)

**Method.**

- **A step** is one deliberate input: a click or tap, a key chord, or one typed field.
- **Steps are the main measure.** Times come from a UI Automation driver that makes each input and
  waits for the screen state it leads to. They measure the app, not a person reading the screen, so
  they are supporting numbers.
- **Each task ran three times.** The table gives the median; run 1 was cold (the first after start).
- **Machine and data:** Windows 11, a Debug build of 0.5.0, the demo core (`peguwire-demo`) with one
  agent in each state, the interface in European Portuguese. Driver and logs are in scratch, outside
  the repo.

| Task (merit) | Today's path | Steps | Median of 3 (cold run) | What the companion could change |
|---|---|---|---|---|
| **T1 Find the agent that needs you** (M1) | The title already says "1 needs action", and *Agents by state* lists it first. One click opens it (or Ctrl+Shift+N, *Next needing you*). | **1** | 296 ms (296 ms: the cold run was the median; runs 296, 309, 200) | Almost nothing for this question: today's answer is one step. Only richer questions gain ("why is it blocked?", "which of them first?"). |
| **T2 Delegate a task** (M2) | *New terminal* → *Command* → type the agent's command with the task → *Start*. The folder was already filled; choosing a repo is one more step. With a template, *Template* + *Task* replace *Command*. | **4** (5 with a folder) | 1,106 ms (1,649 ms) | "Fix the failing test in shop-api with whichever agent has room" → a proposal → *Confirm*: **2 steps**, with the agent chosen from reported usage limits. |
| **T3 Answer an alert from the phone** (M3) | Tap the notification (it opens the terminal it names) → tap the terminal if the keyboard is not already up (inferred, not checked in code) → type the answer → Enter. Accepting the agent's default choice skips typing. The key row has Esc, Tab, Shift+Tab, Ctrl, Alt and arrows but no Enter, so the keyboard is always needed. A locked phone adds unlocking. | **4**, or 3 if the keyboard is already up (one less to accept the default) | not measured (see below) | A spoken alert, a spoken answer, and a spoken "yes" to its read-back before it is typed: 2 inputs, no screen. |
| **T4 Catch up after a day away** (M4) | Open what finished (*Concluded* list), open what ended (the tree), open *Agent comparisons*. One step per item, plus reading each screen. | **3** for 2 items (n + 1) | 817 ms (1,243 ms) | A briefing, one step whatever n is: what finished, what ended and how, what waits, usage resets, open advice. BR5 can give it as a list with no brain. |

**T3 deviates from the method.** Its steps are counted from the code (`AndroidNotifications`,
`MainViewModel.OpenNotifiedAsync`, the key row in `MainView.axaml`), not timed. The phone was an
Android emulator (BlueStacks, Android 7.1) paired to the demo through a local relay. The pairing code
was seen to reach the app (its pairing dialog showed it filled in), but the emulator took no
synthetic tap (neither `adb input tap` nor touch events), so *Pair* could not be pressed. The phone
never paired, so the notification path itself was **not** exercised. Timing T3 needs a real phone,
or a person at the emulator, which would time the person rather than the app.

**What the baseline says.**

- **M1, "one front door", is mostly built.** Peguwire already answers "who needs me" in one step.
  A companion adds value only for questions today's lists cannot answer. That moves M1's weight
  onto M2 and M4.
- **M3 is where steps are dearest.** Four inputs on a small screen, with the keyboard up, while away
  from the desk. Voice is the only merit whose gain is not a step count but whether a screen is needed
  at all.
- **M2 and M4 scale.** Delegation saves 2–3 steps per task, plus picking the agent. A catch-up saves
  n steps for n items, plus the reading, which is where most of a person's time goes and which
  automation cannot time.

## 4. Gaps per merit

| Merit | What exists | Gap | ADR |
|---|---|---|---|
| **M1** One front door | Title count, *Agents by state*, *Next needing you*, notifications, badge | Questions beyond state: why, what next, which first. No conversation. | 0007 |
| **M2** Delegation | *New terminal* with templates and a task; *Start fresh*'s confirmation | Nothing proposes; nothing picks an agent by its usage limits; no templates by default. | 0009; none |
| **M3** Hands-free, away from the desk | Phone head, pairing, notifications that open the terminal | **No voice at all.** Answering means typing on a phone. | 0014, 0019; voice: none |
| **M4** Briefings | History, advice log, comparisons, alerts | **No digest of what happened while away**; outcomes (tests passed, commits) are not recorded (`plan.md`). | none |
| **M5** Character | The Pasture, sheep as logical agents | A face for the companion is a presentation choice, not a gap. | 0021, 0024 |
| **M6** No new hardware or subscription | Agents' usage and cost reported | Depends on whether a subscription may drive the companion (register Q17). | 0025 (proposed) |
| **M7** General help | Nothing | Every question goes to the brain. Integrations come only as MCP servers the person adds (D12). | none |

**Two advice rules the references suggest** (A1's reading of Lumi and CapriCore, concepts only for
CapriCore). Both fit the existing advice log:

- **A loop with no progress:** the same action keeps giving the same output.
- **Done without a passing check:** an agent says it is done, but no check passed since its last
  edit.

## 5. Risks to the existing app

- **The data rule.** A companion that keeps words could leak them into labels, logs or documents that
  today hold numbers only. The memory store must be a separate store with its own ADR, and the
  reporter and its formats must stay untouched (tests pin them: `AgentContractTests`).
- **Typing without a confirmation.** A proposal tool that typed would break the rule the whole app is
  built on. The references show how it goes wrong: AILIS approves a pending action on any short chat
  reply such as "ok". A companion's text must never answer an agent's own permission prompt unless
  it is shown as an approval.
- **Untrusted text.** A brain that reads an agent's screen can be steered by what it reads. Screen
  text stays off by default (ff8abb), and anything built from it is marked untrusted and always
  confirmed.
- **Quota and cost.** A brain spends the person's quota; each turn shows what its brain reports
  (01, finding 8).

## 6. Best of the references

The strongest ideas in [the catalogue](research/feature-catalogue.csv) (145 rows from 25
references; 113 rows are `verified-code`, meaning the code was read), grouped by what Peguwire would use them for. Each is cited by its
row; a row marked *concepts only* comes from a copyleft, non-commercial or unlicensed reference,
so only the idea, described in our own words, may be used.

- **One place that decides every tool call, denying by default.** A central evaluator of call
  class × permission profile × approval mode (F-A1-001, F-A1-002, AILIS), a pure decision function
  that names the rule it applied (F-A1-013, Lumi) and an append-only log of decisions (F-A1-018).
  Peguwire's equivalent is narrow: the companion's tools are read-only or propose a plan.
- **An approval bound to exactly what was shown.** Canonicalise, decide, bind, verify again,
  execute (F-A1-016, Lumi); approvals tied to one connection by a nonce and used once (F-CP-037,
  AIRI, whose policy F-CP-036 is a model only without its `never` mode, which turns every approval
  off, terminal commands included); a minimum delay before *Accept* can be pressed (F-A1-024,
  CapriCore, *concepts only*). This extends Peguwire's confirmation that shows the text word for word.
- **Only the person releases an approval, never the model** (F-CP-005, OpenAmika): the clearest
  form of the rule AILIS broke (§5). For approvals given in conversation, typed or spoken, the
  consent is checked against the person's own words (F-CP-004; register Q20).
- **Actions the model starts are treated as riskier than the person's.** Escalation by actor
  (F-A1-014) and taint that a summary cannot wash out (F-A1-015), both Lumi: text read from a
  screen stays marked untrusted through every step built from it.
- **Proactive speech decided by code, biased to silence.** A cheap gate, then a scored one with
  quiet hours (F-A2-033, YuriOS); a reason code for every silent turn (F-A2-009, N.E.K.O);
  back-off when ignored (F-A2-010); a daily budget and per-kind mute (F-CP-013, Mana).
- **Memory the person can read, correct and erase.** Plain files as the truth with the index as a
  cache that can be rebuilt (F-A2-030), a forget ledger and "where did this come from"
  (F-A2-031), both YuriOS; the companion's own words never count as evidence about the person
  (F-A2-003, N.E.K.O); facts superseded rather than overwritten, each with its source
  (F-A2-014, F-A2-015, desktop-kanojo); keyword recall with no embedding model (F-A2-005).
- **Providers declared, not guessed.** A capability table and per-provider key profiles
  (F-A1-006, AILIS); errors that say "not configured", "unavailable" or "failed" (F-A1-020, Lumi).
  This matches the brain contract's capability declaration in [01](01-brain-feasibility.md).
- **Guards for anything that touches the desktop.** Windows never read or typed into (password
  managers, private browsing, sign-in screens) and dangerous key combinations (F-CP-014, F-CP-022,
  Mana), and a local-only switch that refuses every connection beyond the LAN (F-CP-016, Mana; off
  by default there, which Peguwire would reverse).
- **Rules for watching Herdr panes, from YUI's Herdr plugin** (F-CP-025 to F-CP-027, *concepts
  only*): terminal output handed to a model is labelled untrusted and capped at 32 KiB, and each
  pane's signals carry one event id (per the plugin's README; its code was not read). Peguwire's agent reports never read screens; these rules apply
  if a brain ever does (register Q21).
- **Delegation as four tools.** Ask, status, answer, stop (F-CP-003, OpenAmika), which maps onto
  Peguwire's *New terminal*, agent reports, answering a prompt and the confirmed *End*.
- **Two checks for the advice log** (§4): an action loop with no progress (F-A1-010, AILIS) and
  "done" with no passing check since the last edit (F-A1-009, AILIS).

## 7. Cross-validation

Copilot reviewed this stage in two rounds (text only). Round 1 found 15 defects: corrected rows whose
evidence cells still held the old text, two garbled characters, an overstated Windows speech claim
(one catalogue on one image, stated as fact), a register recommendation that contradicted the
catalogue (Q20), and missing cross-references. All were fixed. Round 2 agreed, with one more fix
(Q20 now says F-CP-004 is documented only). Copilot did not re-read every fix in round 2 and said so.
Its own rows outside the cross-checked references, the emulator result and the timings were not
verified by it.
