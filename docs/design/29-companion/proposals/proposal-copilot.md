# Stage 3 proposal: Copilot

I read `00-map.md`, `register.md`, `01`, `02`, `voice-platforms.md`, ADR-0025 and ADR-0023, and the headings of `21-agent-control.md`. I did not read `docs/design/04`, `15`, `22` and `28` or the other ADRs in full; where I use their content, I take it from `02` §1–2 and the ADRs I read. I ran nothing.

## 1. Outcome

**Recommended: M1–M4 only.** The merits are named in `02` §4 (M1 front door, M2 delegation, M3 hands-free, M4 briefings). M5 stays a presentation choice (the Pasture, D8 and D24). M6 is a constraint, not a feature, and D18 and D20 qualify it (see §9). M7 comes free as questions passed to the brain (D12) and is not a target.

Why not "all":
- `02` §3 shows M1 is already one step (T1, 296 ms), so it gains only on questions today's lists cannot answer ("why", "which first").
- M5 and M7 need nothing beyond the brain and the sheep.

Why not "nothing":
- Three baselines leave real room. T2 takes 4 steps (2 with a proposal). T4 takes n+1 steps (1 with a briefing). T3 takes 4 inputs on a small screen with no voice at all (`02` §3 and §4).
- BR5 gives part of this with no model (`01` § *BR4 and BR5*).

**What would change my recommendation:**
- No real phone available to test M3 → M1, M2 and M4 only, with spoken output as an extra.
- The offered-tools check cannot be met for Claude or Copilot on a new version → BR1 leaves the MVP, BR2 becomes the main brain.
- Anthropic enforces its terms against D18's use → see §9.
- Owner rejects any cloud voice path → pt-PT voice input stays unavailable (§7).

## 2. Vision, personas, use cases

**Vision.** Peguwire already shows what agents report. The companion is a conversation inside the same window, on the phone or at the desk, that answers from those reports and from the person's own brain. It proposes work for the person to confirm and never acts by itself. With no brain it still answers from code (BR5). It never ends a program, never reads a screen by default, and carries no new data into labels, logs or the reporter.

**Personas.**
- **P1. Desk developer** running several agents (T1, T2, T4).
- **P2. The same person away**, answering an agent from a phone (T3).
- **P3. A user with no coding-agent subscription** (D2, "a product for others"): BR5, or BR2/BR3 with their own key or server.

**Use cases.**

| # | Use case | Merit |
|---|---|---|
| U1 | "Which agent needs me first, and why?" | M1 |
| U2 | "Fix the failing test in the shop repo with whichever agent has room." The companion proposes, the person confirms. | M2 |
| U3 | A spoken alert on the phone, then a spoken "yes", checked against the person's own words | M3 |
| U4 | "What happened while I was away?", a briefing | M4 |
| U5 | The same briefing as a code-only list, no brain | M4 |
| U6 | An open question passed to the brain ("what does exit code 137 mean?") | M7, by-product |
| U7 | A person-initiated note ("remember: shop-api tests need the db up"), listed, edited, exported, deleted | D5 |
| U8 | Stop everything the companion is doing, at once | safety |

## 3. MVP

Staging. **MVP-a** is the desktop. **MVP-b** is the phone and page, reaching a brain through a paired computer.

| # | Feature | Merit | Baseline | Measurable target | Live acceptance test | Brains it needs | BR5 fallback |
|---|---|---|---|---|---|---|---|
| F1 | Conversation pane: state questions answered with reasons and an order | M1 | T1: 1 step for "who needs me"; "why" and "which first": no baseline | "Which first?" answered in one question turn, ordered by time waiting. First text ≤ 5 s on BR1 (`01`: 2.1 s measured). | Demo core, one agent per state. Ask "which first?". The reply names the needs-you agent that has waited longest. Repeat with the brain removed: BR5 gives the same list. | BR5 for state; BR1 or BR2 for prose | The ordered list, no prose |
| F2 | Delegation proposal that fills *New terminal*, confirmed in the existing dialog | M2 | T2: 4 steps, 1,106 ms median | ≤ 2 steps (type the request, *Confirm*), versus 4 | Drive with UI Automation as the baseline did. Count the steps. The dialog shows the typed plan word for word. *Cancel* starts nothing. A terminal exists only after *Confirm*. | BR1 or BR2 with tools | No proposal; the *New terminal* dialog stays as it is |
| F3 | Briefing: finished, ended, waiting, usage resets, open advice | M4 | T4: n+1 steps (3 for 2 items), 817 ms | 1 step for any n. Every id in it matches the history archive and advice log. | Demo core with 2 finished and 1 ended. One step shows all three. Compare with the *Concluded* list, the tree and *Agent comparisons*. | BR5 for the list; a brain only for prose | The list itself |
| F4 | Spoken alert read-out and a word-checked spoken "yes" (MVP-b) | M3 | T3: 4 inputs, **never timed** (`02` §3) | ≤ 2 inputs, no screen | **Real phone only.** An alert is read out. The person says "yes". The read-back is spoken first. The action runs once. An emulator is not accepted (`02` §3). | Any brain for the answer; speech is not a brain | Text and dialog, as today |
| F5 | Brain choice with capability declaration, consent per path, containment check, BR5 as the defined state | D3b, D14, D20 | no baseline | No brain set → F1 and F3 work with no error. An injected extra tool → the brain is refused before its first turn. | Add a tool to a scratch MCP config. The check refuses the start and says why. Remove the brain: BR5 answers. | all | n/a |
| F6 | Emergency stop, and notes (D5) | safety, D5 | no baseline | Stop in ≤ 1 s (`01` finding 7 measured 10–44 ms to cancel). Notes can be listed, edited, exported and deleted. | Start a turn, press stop: the process tree ends, pending proposals and approvals are cleared, the terminals are untouched. Notes: delete-all leaves nothing in the folder. | n/a | n/a |

**Brains in the MVP.** BR5 and BR1 (Claude Code, `-p` per turn with `--tools ""`, and Copilot CLI over ACP with `--available-tools`). BR2 and BR3, as one OpenAI-compatible option (`01` § *Recommended MVP set*).

**Gemini is post-MVP.** It joins only when this probe passes: run `gemini --acp`, start a session with the fake server, and read the tool list from the ACP session or its update events. Pass if the list holds only Peguwire's tools. If ACP does not expose it, Gemini stays out. `01` § *Containment* says `-p` cannot show offered tools, so D14 is not met there.

## 4. Out of the MVP

- **Gemini, Codex, OpenCode.** Gemini fails the offered-tools check until the ACP probe above passes, and its free tier is 20 requests a day (`01`). The other two are unqualified (`01`).
- **BR4.** Desk-checked only, and pt-PT support is unconfirmed (`01` § *BR4 and BR5*).
- **Terminal text to a brain** (D22). The MVP has no tool that reads it. An ADR must precede any.
- **Proactive remarks** (D23's gate). The briefing is on request only.
- **Automatic memory and learning.** Notes are person-initiated only.
- **Cloud voice.** See §7.
- **Avatar beyond the existing sheep** (D24).
- **Integrations.** Only MCP servers the person adds (D12).
- **The page head's BR2.** CORS and mixed content are untested (ADR-0025 uncertainties).
- **New advice rules** (loop, done-without-check; `02` §4). They belong to the advice log, not the companion.

## 5. Component design

**Projects (D13, ADR-0025, unchanged).**
- `Fili.Peguwire.Companion`: `IBrain` and its records, `ICompanionTools`, BR5 answers, the offered-tools check, `ConsentGate`, conversation and notes contracts. No UI, no brain. It references `Fili.Peguwire.Agents` and `Fili.Peguwire.Translations`.
- `.Brain.Agent` (desktop only): the Claude `-p` adapter, an ACP client, process control.
- `.Brain.OpenAi` (every head): the HTTP client and tool loop.
- Views stay in `src/Fili.Peguwire`: `CompanionView`, its settings, and a proposal's plan through the existing confirmation.

**The tool bridge** (ADR-0025's open question). The agent starts a stdio MCP server of its own, so it cannot call the app. I propose the existing `peguwire` command gains an `mcp` mode (as `02` §2 suggests; ADR-0023 says "MCP later, as a wrapper"):
- **Desktop brain.** The helper connects back to the app over a user-only named pipe (Unix socket on Linux). A random per-session secret arrives through the helper's environment. There is no TCP port. The app answers read tools from its own state, which includes the on-device `AdviceLog` and `HistoryArchive`. Those live beside the settings, not in the core.
- **Brain on a paired computer.** No app is reachable, so the helper reads the core only (labels and the `peguwire.history` document). A proposal is written to a short-lived core document, `peguwire.proposals`. It holds the plan the person will see and is deleted on confirm or dismiss. Like `peguwire.asks` (design 21 §5), it is plain text and never logged. This is a new kind of data, so it needs an ADR (§8).
- **Schema.** Tool schemas are object-typed, with distinctive names (`peguwire_agents`, per finding 1). Gemini drops a whole server on one bad schema (`01`).

**MCP tools (read-only or propose; none acts).**

| Tool | Kind |
|---|---|
| `peguwire_agents`, `peguwire_status`, `peguwire_history`, `peguwire_advice`, `peguwire_usage_limits`, `peguwire_notes` | read, numbers and ids only (notes are the person's own words) |
| `peguwire_propose_start` | returns a `Plan`. The app shows it; only the person's *Confirm* runs it. |

No tool kills, removes or types into a terminal. `ITerminalActions` (kill, rm) stays unreachable from the companion, as the first CLAUDE.md rule requires.

**Which head runs what (D17).**

| Head | Runs | Reaches |
|---|---|---|
| Desktop | BR5; BR1 as a direct child (session id and resume); BR2/BR3 | A brain on a paired computer through `hc exec` per turn, whole answers |
| Phone | BR5; BR2/BR3 directly | BR1 on a paired computer through `hc exec` (the core connection it already has) |
| Page | BR5 | BR1 on a paired computer through the same path. BR2 is untested here. |

**Mermaid.**

```mermaid
flowchart LR
  subgraph App[Peguwire app]
    View[CompanionView<br/>settings · proposal dialog]
    Core[Fili.Peguwire.Companion<br/>IBrain · tools · BR5 · ConsentGate · check]
    Speech[ISpeech per head]
    Store[(Notes and conversation<br/>own store, own folder)]
  end
  View --> Core
  Core --> Store
  View --> Speech
  Core --> Agent[.Brain.Agent<br/>desktop only]
  Core --> OpenAi[.Brain.OpenAi<br/>every head]
  Agent -- child process --> CLI[Claude Code / Copilot CLI<br/>no built-in tools, empty folder]
  CLI -- MCP stdio --> Helper[peguwire mcp helper]
  Helper -- user-only pipe + secret --> Core
  Helper -- core reads --> HC[(Herdr Core)]
  Agent -- hc exec per turn --> Remote[Brain on a paired computer]
  Remote --> Helper2[peguwire mcp helper there] --> HC
  OpenAi -- HTTPS --> Endpoint[Person's key or server]
```

## 6. Safety essentials

- **D14, the offered-tools check, fails closed.** At every start, read the offered tools. Claude emits `system/init`; Copilot emits `session.tools_updated`, seen in the probe but undocumented, so it is re-verified at implementation (`01`). Accept only Peguwire's tools; no list means no brain. Run in an empty companion folder. Pin the tested versions. An untested version may run only if the check passes, and the app says it is untested. That keeps the check, not the version list, as the enforcement.
- **D21, word-checked consent.** `ConsentGate` is a pure function of the plan and the person's own input. It accepts an approval only if it:
  - came through the person's input channel, never the brain's text;
  - came after the plan was shown, with a read-back;
  - matches an explicit confirm word in the app's language (four lists);
  - is bound to the plan's hash, used once, and expires in minutes.

  Ambiguity ("ok", "sure") re-asks. The dialog stays. A spoken approval is allowed only where the plan is short. The enforcement in F-CP-004 is `documented` only (register Q20), so ours is built and tested here.
- **D22.** No terminal-text tool exists in the MVP.
- **D20.** Cloud is off by default per path. Each brain's `DataGoes` field (`01`) is shown at consent. A local-only switch refuses every path whose declaration names a provider. BR1 Claude and Copilot send data to their vendors, so under that switch only BR5 and a local BR3 remain.
- **Emergency stop.** An app chord (`ChordMap`, Ctrl or Alt) and a visible button. It cancels the turn, ends the companion's own child process, clears proposals and pending approvals, and stops speech. It cannot reach terminals, so it respects ADR-0009.

## 7. Memory and voice

**Memory (D5).** The MVP keeps the person's conversation and explicit notes in a store of its own beside the settings, never in labels, documents or logs, and the reporter's formats stay untouched. Each note records its source (conversation and time). The person can list, edit, export and delete-all. The brain gets notes by keyword search, with no embedding model (F-A2-005, via `02` §6). BR1's own history grows in the agent's folder (`01` finding 6), and the person is told where.

**Voice (D9, D20).**
- **Output.** An `ISpeech` platform service per head, as notifications are, using local voices only. pt-PT output is covered by Windows (Helia), Linux (espeak-ng, one package), macOS and iOS (`voice-platforms.md` summary). Android and a Windows Server install are unverified.
- **Input.** On-device recognisers only (Windows local constraints, Android on-device, Edge's `processLocally`). Where none exists, voice input reads as unavailable, never silently cloud (`voice-platforms.md` § *Cloud paths against Peguwire's data rules*).
- **pt-PT.** There is no confirmed local default recogniser for pt-PT on any head. D9 asks for it, and D20 allows it only as a cloud opt-in. I recommend the MVP does not ship a cloud recogniser, and the owner decides (Q-C).

## 8. ADR candidates

Numbers to be assigned at Stage 4; ADR-0025 stands.

| Title | Decision | Why |
|---|---|---|
| The companion's store of the person's words | A separate store, never in labels, documents or logs; reporter untouched | 02 §5: words break the numbers-and-ids rule; ADR-0025 plans it |
| A brain is contained by removal, checked at every start | The D14 rule, fail closed, empty folder, version stamps | `01` findings 2–3: permission routing alone is limited; hidden is not absent |
| How a brain's tools reach Peguwire | `peguwire mcp` helper, local pipe plus secret on the desktop, core-only reads plus `peguwire.proposals` on a paired computer | ADR-0025 leaves it open; a core document of words is new data |
| Approval in conversation | `ConsentGate` and the read-back | D21; AILIS's failure (`02` §5) |
| Terminal text to a brain | Not decided now; required before any such tool (D22) | `02` §5 untrusted text |
| Speech and the cloud paths | Local-first platform services, per-path cloud opt-in, local-only switch (D9, D20) | `voice-platforms.md` summary |

## 9. Risks

- **D18's terms (`01` § *Terms of use*).** The owner decided to allow it. If enforced against this use:
  - **Survives on a person's own API key for Claude Code**, which `01` says is clearly within the terms, or on BR2: F1–F3, F5 and F6 unchanged. Conversation state moves to Peguwire under BR2.
  - **F4 survives**: voice does not depend on the brain.
  - **M6 does not survive**: cost becomes money. Do not claim "no new subscription".
  - BR1 Copilot is unaffected by the Anthropic terms, but `01` found Copilot's terms were not found.
- **Gemini free tier.** 20 requests a day, and each tool round trip is a request (`01`). It is not a default brain. A quota error is shown as such and falls back to BR5.
- **Hidden is not absent.** Copilot still attempted hidden tools (`01`). The check mitigates it.
- **M3 unmeasured.** T3 was never timed on a real phone (`02` §3).
- **Shared inputs.** I reviewed `01` and `02`, so my framing may overlap with Claude's.
- **Quota and cost.** A brain spends the person's quota; show only what it reports (`01` finding 8).

## 10. Open questions for the owner

- **Q-A.** May the paired-computer path keep a plan as plain text in a short-lived core document (`peguwire.proposals`), or must proposals travel another way?
- **Q-B.** Is a real phone available for F4's acceptance? Without one, M3 ships as spoken output only.
- **Q-C.** Does D9's pt-PT voice input justify a cloud recogniser in the MVP, or does it wait?
- **Q-D.** D4 says "consent per task" and D20 says "per path". Which does the MVP use: once per brain path, or per conversation?

## 11. Claims I did not verify

- Everything above is from reading, not running.
- That a NativeAOT `peguwire` helper can host MCP over stdio on every desktop OS. A hand-written JSON-RPC loop is likely small, but I did not test it.
- That Copilot's `session.tools_updated` and Claude's `system/init` remain stable and complete across versions.
- That `hc exec` reaches a paired computer's helper with the needed environment.
- That named pipes with a secret are accepted by each agent's sandbox.
- Any Android or Windows Server voice behaviour on a real device.
- T1–T4 timings are quoted from `02`; I did not rerun them.
- F-CP-004's enforcement code, and every catalogue row, beyond what `02` quotes.
- Copilot CLI's and Gemini's terms.
