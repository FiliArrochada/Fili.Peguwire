# Stage 3 proposal: Claude

Written independently of Copilot's proposal, from the study's pages (`00-map`, `register` D1–D24, `01`,
`02`, `research/`) and the repo's architecture. A recommendation, not a decision.

*Kept as written in Stage 3. Where it differs from 03–12 (names sent to a brain, superseded by FR-30;
how an answer is confirmed, by D33), the later pages hold.*

## 1. Outcome

**Recommendation: build M1–M4 only**, in an order that ships the parts that need no brain first.

- **M5 (character)** is a face, not a reason to build (ff8abb's merit table). It waits until the MVP has
  passed against its baseline.
- **M6 (no new hardware or subscription)** is a constraint every MVP row must meet: each row needs no
  local model, and each brain turn shows what its brain reports. It is not a feature.
- **M7 (general help)** is limited by D12 to questions passed to the brain. It comes along with M1's
  conversation at no extra cost, so it is not a separate goal. Integrations (MCP servers the person
  adds, D10) are post-MVP.

**Why M1–M4.** The baseline (02 §3) moves the weight off "who needs me", which today takes one step
(T1), and onto three things:

- **delegation (M2):** 4 steps today, target 2
- **the phone (M3):** 4 inputs with the keyboard up, target 2 with no screen
- **catch-up (M4):** n + 1 steps, target 1 whatever n is

**M4 and half of M3 need no brain at all.** BR5 can build a briefing from history, advice and alerts
(01 § BR4 and BR5), and a spoken alert is code-made text read aloud.

**What would change my recommendation:**

- **Recommend "nothing beyond BR5" (briefing and spoken alerts only)** if either holds:
  - the MVP's delegation row cannot reach 2 steps with a median brain turn under 8 s on BR1 or BR2
  - D18's terms are enforced against the subscription route and most people have no API key
- **Recommend "all"** if people who used the MVP ask for a face (M5).

## 2. Vision, personas, use cases

**Vision.** Peguwire already shows every agent's state honestly. The companion lets the person ask
and delegate in words, and hear what matters when away from the desk. It never acts on its own: it
answers from what agents reported and proposes, and the person confirms every action in the same
dialog that shows, word for word, what will be typed.

**Personas:**

- **P1, the multi-agent developer:** 3–8 agents across repos, on one desktop and a phone.
- **P2, the away-from-desk owner:** checks in from a phone between meetings, often pt-PT.
- **P3, the cautious newcomer:** has one agent, no API key, and wants nothing sent anywhere new. Gets
  BR5 and the briefing, and is never pushed to set up a brain.

**Use cases:**

| # | Use case | Merit |
|---|---|---|
| U1 | "What happened while I was away?" A briefing, one step | M4 |
| U2 | "Which agent needs me, and why? Which first?" | M1 |
| U3 | "Fix the failing test in shop-api with whichever agent has room." A proposal, then *Confirm* | M2 |
| U4 | An agent asks a question; the phone says so aloud | M3 |
| U5 | Answer that question by voice, with a spoken read-back and "yes" | M3 |
| U6 | "Tell me when t3 is done": a one-off watch, said once | M1/M3 |
| U7 | "Stop": every companion activity cancelled at once | safety |
| U8 | "Which brain am I using, and what did that cost?" | M6 |

## 3. MVP

The baselines are from 02 §3. "Brains" lists the options a row needs. The fallback is what happens
with BR5 (no brain).

| Feature | Merit | Baseline | Target | Live acceptance test | Brains | BR5 fallback |
|---|---|---|---|---|---|---|
| **F1 Briefing** | M4 | T4: n + 1 steps (3 for 2 items; 817 ms) | **1 step for any n**; opens in < 500 ms on the demo core | On the demo core with 2 finished, 1 ended and 1 waiting: one action shows all four with the right kinds, no item duplicated, and advice still open listed | none; prose summary optional with any brain | is BR5 |
| **F2 Ask about agents** | M1 | T1: 1 step for "who"; "why/which first" has no baseline | Answered in 1 input; median brain turn ≤ 8 s (BR1 Claude measured 3.1 s, 01) | Ask "which needs me and why?" on the demo core: the answer names t2 and its reported kind; the tool log shows only read-only tools; no terminal text is read | any brain with `Tools: yes` | the *Agents by state* list with kind, opened from the companion box |
| **F3 Delegation proposal** | M2 | T2: 4 steps, 1,106 ms | **2 steps** (say it, *Confirm*), agent chosen from reported usage limits | Say U3: the *New terminal* dialog opens pre-filled (template or command, folder, task) and nothing starts before *Start*. Planted failure: a brain calling a tool that would start a terminal finds none exists | any with `Tools: yes` | *New terminal* opens with the person's words in *Task*, the agent chosen by code from usage limits |
| **F4 Answer an agent** | M1/M3 | T3: 4 inputs (3 with the keyboard up), not timed | 2 inputs on the desktop (say it, *Confirm*) | Ask to answer t2 with "use the staging config": the confirmation shows exactly that text and the terminal; nothing is typed before *Confirm*; a "yes" typed into the chat confirms only if D21's check passes | any with `Tools: yes` | the terminal opens, keyboard up |
| **F5 Spoken alerts** | M3 | T3 (no voice today) | Alert heard in the app's language, with no screen needed | On an Android phone paired to the demo, with notifications on and voice on: t2 turns blocked, and the phone says "<sheep or terminal name> needs you: question" once. A second report of the same state says nothing | none | is code; text from reported kind and the person's own names |
| **F6 Voice answer** | M3 | T3: 4 inputs | **2 inputs** (speak the answer, say "yes" to the read-back) | On the phone: the answer is read back word for word; only a "yes" in the person's own words (D21) shows the confirmation as confirmed; a cloud recogniser is used only if opted in (D20) | F4's brain, or none for a fixed answer | F5, then tap to answer |
| **F7 Brain choice and usage** | M6 | none (no brain today) | Every turn shows what its brain reports; quota and terms failures say so in words | Exhaust a free-tier quota (seen with Gemini, 01): the turn shows "quota used up" and the answer falls back to BR5's list | n/a | BR5 is the default before any setup |
| **F8 Emergency stop** | safety | none | Everything stopped in < 100 ms (01 measured 10–44 ms) | During a long BR1 turn with a proposal pending: one chord cancels the turn, ends the brain process Peguwire started (its own child, never an agent terminal), and withdraws every pending proposal | all | nothing to stop |

**Brains in the MVP:**

- **BR5:** the default.
- **BR1 Claude Code:** `-p`, `--tools ""`, strict MCP, resume. Under D18 also with a subscription.
- **BR1 Copilot CLI:** ACP, `--available-tools`.
- **BR2:** the person's key. **BR3 comes with it**, over the same OpenAI-compatible wire (01).

**Gemini is a post-MVP candidate.** It joins when an ACP probe shows Peguwire can read the tools it
offers. That probe is: start `gemini --acp`, open a session with Peguwire's MCP server, and check that
a tool list is reported and that a denied tool is absent from it (D14, 01).

## 4. Out of the MVP

- **Terminal text for a brain (D22).** Off and unbuilt. It needs its own ADR and a reason.
- **Long-term memory: facts extracted about the person.** The MVP keeps only conversations, which the
  person can view, export and delete (§7). Extracted facts need F-A2-003's rule (the companion's own
  words are never evidence about the person), supersession (F-A2-014, F-A2-015) and an editor.
- **The companion's own proactive remarks (D23).** The MVP speaks first only for alerts, which already
  have their "said once" rule, and offers the briefing when the window returns after the person was
  away. Budgets and quiet hours come with remarks.
- **Brains on a paired computer from a phone** (`hc exec`, D17). The phone uses BR5 and BR2 directly
  in the MVP. BR1 over `hc exec` needs `peguwire mcp` on that computer, which comes after.
- **Avatar (M5, D8, D24), BR4, vision of the screen, integrations (D10), Gemini, Codex and OpenCode.**
- **Voice input on Linux:** no local recogniser was found (voice-platforms).

## 5. Component design

The projects follow D13 and ADR-0025:

- **`Fili.Peguwire.Companion`** (no UI, no brain), with:
  - `IBrain`, `BrainCapabilities` (01's contract)
  - `CompanionTools`: read-only tools, plus the proposal tools `propose_new_terminal`,
    `propose_answer` and `propose_watch`. Each returns a plan id and acts on nothing.
  - `ProposalBook`: pending plans, one confirmation each, bound to the exact text shown and checked
    again before acting (F-A1-016)
  - `ConsentCheck` (D21)
  - `OfferedToolsCheck` (D14)
  - `BriefingBuilder` (BR5)
  - `ConversationStore` (§7)
  - `CompanionStop` (F8)
- **`Fili.Peguwire.Companion.Brain.ClaudeCode`** and **`.Brain.CopilotAcp`**: desktop only, since they
  start processes. They run as direct children (D17) in an empty companion folder under app data.
- **`Fili.Peguwire.Companion.Brain.OpenAiCompatible`**: every head, the browser included. It is an
  HTTP client; its key is kept in `ISecretStore`.
- **BR5:** in the core project, not a brain project.
- **Views in the app:**
  - a companion box (text and microphone) opened by a chord and from the palette
  - the briefing view
  - proposals shown in today's confirmation dialogs (*New terminal*, *Start fresh*'s text plan)
  - Settings › Companion
- **Voice:** `ISpeechOut` and `ISpeechIn` in the base, implemented per head, as `ISystemNotifications`
  is.

**How a BR1 agent reaches the tools.** 02 §2 suggested `peguwire mcp` reading state through the
core. I propose a variant: **`peguwire mcp --pipe <name>` as a thin stdio-to-pipe bridge** into the
app's in-process `CompanionTools`. The pipe is per run, current user only, with a random name. The
advantages:

- Proposals stay in the app, which owns the confirmation, and no proposal text goes into a core
  document.
- One implementation of the tools serves BR1 and BR2.

The core route remains the one for a paired computer later.

**How the work is spread over the heads:**

- **Desktop:** everything.
- **Phone:**
  - F1 from what it already mirrors
  - F5 and F6 through the platform's speech services
  - F2–F4 on BR2 only
  - confirmations on the phone itself
- **Page:** F1–F4 on BR2. Voice through the browser's speech API is unverified.

```mermaid
flowchart LR
  P[Person] -- words / voice --> Box[Companion box · ISpeechIn]
  Box --> Core[Fili.Peguwire.Companion<br/>ConsentCheck · ProposalBook · Stop]
  Core -- BrainTurn --> B{IBrain}
  B --> B5[BR5 code answers<br/>BriefingBuilder]
  B --> B1[Brain.ClaudeCode / CopilotAcp<br/>child process, empty folder]
  B --> B2[Brain.OpenAiCompatible<br/>BR2 / BR3]
  B1 -- MCP stdio --> Bridge[peguwire mcp --pipe] -- pipe --> Tools[CompanionTools]
  B2 -- tool calls --> Tools
  Tools -- read --> Mirror[(mirror · history · advice · usage)]
  Tools -- plan id --> Core
  Core -- plan, word for word --> Dlg[Confirmation dialog]
  Dlg -- confirmed --> Act[New terminal / CommandLine send]
  Check[OfferedToolsCheck] -. refuses .-> B1
```

## 6. Safety essentials

- **D14, the offered-tools check.**
  - Claude's `system/init` tool list and Copilot's `session.tools_updated` must equal Peguwire's set,
    or the brain is refused with a reason, and BR5 answers.
  - Each agent's tested version is recorded. On a new version, Peguwire offers a **containment
    self-test** before use: 01's sentinel probe in a scratch folder, one turn of the person's quota.
    It refuses the brain if the sentinel changes.
- **No tool that acts.** The tool set has no tool that types, starts, ends or reads a screen.
  Containment of the brain's own tools is D14's concern; containment of ours is that they only
  propose.
- **D21, consent in words.**
  - **The dialog always appears.** A typed or spoken "yes" can confirm only the one proposal on
    screen, and only when the person's own utterance passes a per-language confirmation list.
  - **The brain cannot confirm.** That means the transcript or typed text, never the brain's output.
    A bare "ok" in passing (AILIS's failure, 02 §5) does not count unless the proposal is on screen.
  - **Only the person releases an approval** (F-CP-005).
- **D22.** No terminal text reaches any brain in the MVP.
- **D20.** Settings › Companion lists each path that leaves the device:
  - the brain (its `DataGoes`)
  - speech in, when the platform recogniser is cloud-backed

  Each path is off until chosen. A local-only switch refuses all of them, which leaves BR5,
  BR3-on-LAN and local speech.
- **F8 stop.** A chord, a button and the spoken word "stop" in the app's language. It never ends an
  agent's terminal (ADR-0009): only the brain process Peguwire started.
- **Data rule.** Agent reporting, labels and core documents stay numbers and ids only
  (`AgentContractTests` unchanged). The person's words live only in `ConversationStore`, on this
  device.

## 7. Memory and voice

**Memory (D5), MVP scope.**

- **What is kept:** conversations, under `companion/<core id>/` beside the settings. Each turn holds
  the person's words, the answer, the tool names used and the plan ids.
- **What the person can do:** view, export and delete (one or all). Deleting also asks a BR1 agent's
  own session to be forgotten where its CLI allows, and says so where it does not (01, finding 6).
- **Context for each brain:**
  - BR2 sends a bounded recent window.
  - BR1 resumes its session id (D17).
- **No extracted facts.**

**Voice (D9, D20), per head:**

| Head | Out | In (pt-PT is the hard case) |
|---|---|---|
| Windows | WinRT/OneCore voices; pt-PT text-to-speech offered | platform recogniser; pt-PT seen only as unavailable on Server (voice-platforms); desktop unverified |
| Linux | speech-dispatcher / espeak-ng (pt available as data) | none local: MVP has no voice input |
| Android | TextToSpeech | SpeechRecognizer; often cloud-backed, so behind D20's opt-in |
| Browser | Web Speech API (unverified) | Web Speech API (cloud in most browsers; opt-in) |

**All four languages, both directions**, wherever a platform engine exists. Where one is missing, the
setting says so in words rather than failing silently.

## 8. ADR candidates

1. **The companion's words store.** The person's words are kept only in a local store, separate from
   agent reporting, which stays numbers and ids only. With export and delete (D5). This is the "limit
   of the data rule" ADR that ff8abb named first.
2. **One brain contract, declared capabilities.** `IBrain` and `BrainCapabilities`. Features degrade
   to BR5 (01). Options: BR1 per agent, BR2/BR3, BR5. BR4 later.
3. **Containment of an agent brain.** D14's offered-tools check fails closed, plus the empty folder,
   the recorded version and the self-test. Plan mode never counts (01, Gemini).
4. **Tools reach a BR1 agent through a pipe into the app** (`peguwire mcp --pipe`), not through a core
   document. Proposals stay in the app.
5. **Proposals and consent.** Propose, never act. One confirmation bound to the text shown, plus
   D21's word check for conversational approvals, and the stop.
6. **Speech per head and cloud opt-in.** `ISpeechIn` and `ISpeechOut`, D20's per-path opt-in and the
   local-only switch.

## 9. Risks

- **Terms (D18).** The owner allowed the subscription route. If Anthropic's terms are enforced
  against it, the fallback is:
  - BR1 Claude with the person's API key, or BR2
  - Copilot's terms are not found; Gemini's not checked

  Every MVP row survives on BR2 or an API-key BR1. F1, F5, F7 and F8 need no brain at all. Only
  people with neither a key nor Copilot lose F2–F4 (and F6's free answers), and keep BR5.
- **Quota.** Each tool round trip spends quota: Gemini's free tier ran out in about a dozen turns (01).
  F7 shows the cost and falls back.
- **Latency.** BR1 turns take 2–5 s (01), so slower than a button for anything a button does. F2 and F3
  must beat the baseline in steps, not in seconds.
- **Agent CLI churn.** A new version may re-add tools. D14's check and the self-test catch it at the
  next start, not silently.
- **Voice gaps.** There is no local pt-PT recogniser on Linux or on the Server image checked. M3's voice
  answer may need a cloud opt-in for pt-PT speakers.
- **Maintenance.** Voice and the companion's strings in four languages, per head.
- **Trust.** Keeping words at all changes what Peguwire stores. ADR 1 must keep the boundary obvious.

## 10. Open questions for the owner

1. **Self-test cost.** Should the containment self-test run on each new agent version at the cost of
   one turn of quota, or only on request?
2. **Phone brain.** Should the phone's brain in the MVP be BR2 only, with BR1 through a paired computer
   after the MVP?
3. **Linux voice.** Is "no voice input on Linux in the MVP" acceptable?
4. **When the briefing appears.** Should it be offered only when the window returns after a gap the
   person sets, or also at a time of day?

## 11. Claims I did not verify

- **Windows 11 desktop:** whether it offers a pt-PT recogniser (only the Server image was checked).
- **Android:** whether `SpeechRecognizer` works offline for pt-PT on a real phone (only an emulator
  without a recogniser was checked).
- **Copilot:** that `session.tools_updated` carries the full tool list. The probe counted the event and
  did not read its content.
- **Gemini:** that its ACP mode reports tools (docs only).
- **The pipe bridge:** its latency and its behaviour when the app closes mid-turn.
- **The browser's Web Speech API** from the WebAssembly head.
- **The 8 s target:** that F2's median turn stays under it on BR2 with a cloud provider. Only BR3 on CPU
  was timed.
