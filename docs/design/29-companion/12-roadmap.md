# 12 — Roadmap, backlog and risks (Stage 4)

**Status:** design, 2026-12-05. A proposal: nothing here is approved until the owner's decision at
Stage 6, and the outcome it builds towards is provisional ([03](03-vision-and-scope.md)).

## Order: the riskiest part first

The part most likely to fail or force a redesign is **the tool bridge and containment**: an agent CLI
must reach Peguwire's tools through `peguwire mcp --pipe`, offer no others, run in a contained child
(FR-12, FR-28), and stay contained across versions (D29). If that cannot be met for an agent, BR1
falls back to BR5 for it, and the views built around it would be wasted. So it comes first, behind no
view at all, proven by tests and a live run against a scratch session.

| Phase | What | Proves | Gate to the next |
|---|---|---|---|
| 1 | The test tools the security tests need (a network-blocking harness, a process probe reading command lines and environments, the log-call test, the canary search; [11](11-quality.md) § Levels); `peguwire mcp --pipe` in `Fili.Peguwire.Command`; `CompanionTools` read tools on the demo core, **with `peguwire_notes` and `peguwire_history` answering only from fixtures** (no real notes or history reach a brain before consent exists); `peguwire spawn` (Linux: own group, parent-death signal; Windows: put in a job before its go-ahead byte); `Fili.Peguwire.Companion.Brain.Agent` starting Claude Code in a contained child, a process per turn, the words over standard input at once with tool calls held until the check at init passes (D46); `OfferedToolsCheck` at every start and on tools-updated; the containment self-test with positive evidence; the stop killing the tree | ADR-0028, ADR-0029; threats T2, T5, T6; S1, S6 | each test failed once on a planted bug; the self-test goes red on a planted open configuration and stays interrupted when rate-limited; no descendant survives a stop or a clean close; on an app crash none survives on Windows, and on Linux the agent and the helper end and any other descendant still in the group is ended at the next start (F3, F4) |
| 2 | `ConsentGate`, `ProposalBook`, `PathConsent` per data class, the consent card in the tool layer; proposals through today's dialogs | ADR-0030; T9, T11, T16; FR-6, FR-9, FR-15 | every conversational confirmation is refused and the button asked for (D36; D33's word path comes after the MVP); a refused notes call returns nothing; the consent card's items equal the result, **tested on fixture notes and history** (the real store comes in phase 3); a moved target or forged record is refused; **only after phase 3's store and this gate** do `peguwire_notes` and `peguwire_history` read real data. **Built 2026-12-07, gate tests green ([15](15-phase2.md)).** |
| 3 | BR5 answers and `BriefingBuilder` (F1, F2 without a brain); `CompanionStore` (F8); `CompanionView` and Settings › Companion on the desktop | ADR-0026; F1, F2, F8; NFR-4 steps | F1 in one step for any number of terminals; store location tests per head. **Built and accepted live** (2026-12-07, [16](16-phase3.md) § Record): F1 in one step at 128–216 ms; F2 through BR5, a scripted brain and Claude Code; F8; F9 by button and chord, a running Claude turn stopped in 272 ms, a pending proposal's dialog closed by the chord in 260 ms |
| 4 | Copilot CLI as a second BR1, **only after its terms are read** ([10](10-licensing.md)); `Fili.Peguwire.Companion.Brain.OpenAi` for BR3 against a local server, BR2 once a key exists (D15) | ADR-0027; NFR-2 per brain; FR-29 | each brain meets its time targets before it is offered. **Built 2026-12-07 ([17](17-phase4.md) § Record):** Copilot's terms read and ruled (D51); its containment probed live (a companion-only `COPILOT_HOME`) and its brain built and tested on a stand-in, **not offered** (unmeasured); BR3 measured on a test machine (median 1.48 s, p90 2.12 s over 20 turns) and offered; BR2 built, **not offered** (no key) |
| 5 | Voice on the desktop: spoken alerts (F5), local constrained recognition (F6), the spoken stop (F9), per language; cloud dictation as an opt-in (D25) | ADR-0031; [07](07-voice-vision-avatar.md)'s desktop cells | the desktop voice cells pass on Windows and the Linux VM. **Built 2026-12-08 ([18](18-phase5.md) § Record):** every desktop cell checked on the VMs through the app's own classes: spoken alerts and the read-back in four languages on both; en, es, fr recognition on Windows from recorded phrases (no microphone on the VMs); pt-PT and Linux recognition unavailable, said in words; the stop's local side 18–58 ms. Cloud dictation left unbuilt (owner) |
| 6 | Phone and page heads (BR5 and BR2 on the phone, with Android's voice; BR5 on the page) | [11](11-quality.md) passes per platform; F5, F6 and F9 on a real phone (D26) | the MVP gate ([11](11-quality.md) § Acceptance criteria). **Built 2026-12-08 ([19](19-phase6.md), D52):** the page passes (BR5, F1, its store in site storage, headless Chrome); the phone runs BR5 with its store in the no-backup folder (an emulator); Android's voice built and tested on stand-ins, **unverified** (no phone); BR2 not offered (no key). The MVP gate is not passed yet: the phone's rows remain (Claude Code's 20 timed turns passed) |

### Requirements by phase

Added at the owner's request (D43). Each requirement is listed under the phase whose gate first proves
it; a later phase that extends it is named after a `+`. "All" means every phase's work must keep it,
and the MVP gate in phase 6 checks it whole.

| Requirement | Priority | Phase |
|---|---|---|
| FR-1 BR5 answers and briefing with no brain | Must | 3 |
| FR-2 the briefing's contents, one step | Must | 3 |
| FR-3 asking about agents in words, reasons and an order | Must | 3 (BR5, F2) + 1 (a BR1 turn answered through the bridge, in the live run), 4 (more brains) |
| FR-4 delegation as a proposal | Must | 2 |
| FR-5 code picks the agent from usage limits | Must | 2 |
| FR-6 an answer as a bound proposal | Must | 2 |
| FR-7 spoken alerts | Must | 5 + 6 (phone) |
| FR-8 local constrained recognition | Must | 5 + 6 (phone) |
| FR-9 button only in the MVP (D36) | Must | 2 |
| FR-10 choosing a brain, with its capability declaration | Must | 3 + 4 |
| FR-11 usage shown per turn | Must | 3 + 4 |
| FR-12 the offered-tools check | Must | 1 + 4 (Copilot); at init with calls held until it passes (D46, after R1; [14](14-phase1.md)) |
| FR-13 the containment self-test | Must | 1 + 4 (Copilot, D34); its *interrupted* state (a rate limit or error) is a typed failure built in 1; only *passed* admits the person's words (D46) |
| FR-14 every off-device path off by default; the local-only switch | Must | 4 + 5 (cloud dictation) |
| FR-15 consent again on a change, and for notes and history | Must | 2 |
| FR-16 conversations and notes on this device only | Must | 3 |
| FR-17 one stop | Must | 1 (the stop ends the brain's tree, timed) + 3 (chord, button; F9's tests) + 5 (spoken "stop"; F9's tests) |
| FR-18 the briefing offered by a passive badge | Must | 3 |
| FR-19 four languages | Must | all |
| FR-20 the phone on BR5 or BR2, the page on BR5 | Must | 6 |
| FR-21 notes found by keyword | Should | 3 |
| FR-22 nothing that ends or removes a terminal or stops a core | Must | 1 (the tool-listing test: the seven names, and no schema with an ending, removing or stopping verb) + 2 (no such proposal) + 5 (no such command) |
| FR-23 tool results marked untrusted | Must | 1 (the five read tools; notes and history on fixtures only) |
| FR-24 a brain failure as a typed state | Must | 3 + 4 |
| FR-25 the pipe, its access and secret per agent process | Must | 1 |
| FR-26 unpairing refuses the phone | Must | 6 |
| FR-27 the companion's own remarks | Should (later) | not in the MVP ([Backlog](#backlog), P3) |
| FR-28 a BR1 child ends with the app | Must | 1 (Windows, and Linux after R4 put node on the test VM) |
| FR-29 HTTPS for a keyed endpoint | Must | 4 |
| FR-30 names in tool results and speech | Must | 1 (a terminal-name canary absent from every result; the 64-character cap; the character rule) + 5 (speech) |
| FR-31 only the person writes notes | Must | 1 (the tool-listing test of FR-22: no write, edit or delete tool; fixtures only) + 3 (the store) |
| FR-32 a delegation's plan names ids, never a path | Must | 2 |
| FR-33 every turn bounded | Must | 1 (a looping test double in `.Brain.Agent` stopped at the cap) |
| FR-34 tool parameters validated | Must | 1 |
| FR-35 no other language's voice; no cloud voice for spoken text | Must | 5 + 6 |
| NFR-1 briefing latency | | 3 |
| NFR-2 brain turn latency, per brain | | 4 (and phase 1's BR1 measured before it is offered) |
| NFR-3 stop latency | | 1 (a named timing test of the stop) + 3 |
| NFR-4 steps | | 2 (F3, F4), 3 (F1), 5 (F6), 6 (on the phone) |
| NFR-5 no model download | | all |
| NFR-6 no words in labels, documents or logs; reporting unchanged | | all, first tested in 1 |
| NFR-7 a BR2 key only in the secret store | | 4 |
| NFR-8 no brain process until first use; it ends with the app | | 1 (Linux half as FR-28) |
| NFR-9 accessibility | | 3 + 5 + 6 |
| NFR-10 self-test per agent version; nothing installed or pinned | | 1 + 4 (a review item, not a gate test) |
| NFR-11 logging | | all, first tested in 1 (the log-call test) |

**Phase 1's named tests** (so the gate cannot pass without them; Copilot's review, T-6):

| Test | Proves |
|---|---|
| The pipe is first-instance, local only and current-user only | FR-25, T5 |
| The helper checks the server's process id before sending the secret; a squatting pipe gets no secret | FR-25, T5 |
| A second connection, and a call between turns, are refused | FR-25 |
| A canary from a turn is in no companion process's command line (the process probe) | FR-25, T12 |
| The companion folder is checked empty, owned and user-only before each start; otherwise the start is refused | FR-28, ADR-0028 |
| A `--mcp-config` file left by a crash is swept at the next start | FR-28, ADR-0029 |
| The stop ends the tree, and its time is measured | FR-17, NFR-3 |
| A looping test double is stopped at the turn's caps | FR-33 |
| The tool listing: exactly the seven names, object schemas, no ending, removing, stopping, writing, editing or deleting tool | FR-22, FR-31 |
| A terminal-name canary is absent from every result; names are capped at 64 characters and follow the character rule | FR-30 |

## Backlog

| Priority | Item | Source |
|---|---|---|
| P0 | Tool bridge, containment, the self-test (phase 1) | D14, D29, FR-12, FR-28 |
| P0 | ConsentGate, proposals, consent in the tool layer (phase 2) | D7, D21, D28 |
| P0 | BR5, briefing, words store (phase 3) | D5, F1, F2, F8 |
| P1 | Second BR1 (Copilot), BR2, BR3 (phase 4) | D3b, D15, D20 |
| P1 | Spoken alerts, constrained recognition, the spoken stop (phase 5) | M3, F5, F6, F9 |
| P1 | Phone and page heads (phase 6) | D26, D27 |
| P2 | Cloud dictation opt-in | D25 |
| P2 | Watches ("tell me when t3 is done") | [06](06-memory-and-delegation.md) § Later |
| P2 | A coding agent on a paired computer from a phone, reading the core only | D27 |
| P3 | Facts about the person (after F-A2-003's rule and supersession) | [03](03-vision-and-scope.md) § Out of the MVP |
| P3 | The companion's own remarks under D23's budget | D23, FR-27 |
| P3 | Gemini, Codex, OpenCode as BR1, each after a probe meets the check | D14 |
| P3 | Platform on-device models (BR4), macOS and iOS heads | D3b; no Mac |

## Migration

Nothing existing changes shape. The companion adds projects
(`Fili.Peguwire.Companion`, `.Companion.Brain.Agent`, `.Companion.Brain.OpenAi`), two `peguwire`
verbs (`mcp`, `spawn`, frozen once published), views in the app, settings fields (nullable, as every setting) and a store folder of its own.
Agent reporting, `peguwire.history`, the advice log and every frozen name stay as they are
(`AgentContractTests` unchanged). A person who never turns the companion on sees a badge and
nothing else; with no brain set, BR5 answers.

## Risks

| Risk | Effect | Response |
|---|---|---|
| An agent's terms forbid automated use through a subscription (D18 records Claude's as a risk; D51 Copilot's, AUP 6 on a paid app) | BR1 for that agent withdrawn | BR2/BR3/BR5 remain; the terms are re-read before each release that offers the agent ([10](10-licensing.md)) |
| An agent CLI changes its init or tools-updated events, or adds a tool by default | the offered-tools check refuses it | the refusal is the safe outcome; the self-test and a probe per new version (D29) |
| The person's quota is spent by companion turns | agents slower for real work | usage shown per turn (FR-11); a daily turn budget for BR1 subscriptions (30, provisional; self-tests counted, never blocked); the self-test costs one short turn; a skip postpones it, and the brain waits for a pass (D46; Copilot D34) |
| The hand-written JSON-RPC loop in `peguwire mcp` (ADR-0029: no MCP library, as none is known to work under NativeAOT) has a framing bug | tool calls fail | the helper only forwards frames to the app, so the loop is small; tested in phase 1 |
| Time targets missed for a brain | that brain is not offered | measured per brain (NFR-2), misses reported |
| No local recogniser for a language or head | F6 by typing and buttons there | stated per cell in [07](07-voice-vision-avatar.md); never a cloud fallback without D25's opt-in |
| Copilot's `session.tools_updated` is undocumented and may go away | the per-event check cannot run, so Copilot as BR1 fails closed (no tools event at start, no brain) | re-verified at implementation; a Copilot start with no tools event is refused, so a version that drops it fails closed; Claude remains |
| Copilot's flags may not keep the person's own MCP servers, hooks (Peguwire's reporting hooks included) or `env` out of its child or its session state | Copilot's containment weaker than designed | probed before phase 4: the flags alone did not keep them out; a companion-only `COPILOT_HOME` did ([17](17-phase4.md) § Record), and the brain runs that way |
| Claude emits init only after reading its input (R1, phase 1) | words reach a process before its check | D46: calls held until the check, and only a version whose self-test passed gets the words; built and run live in 1c ([14](14-phase1.md)) |
| The D26 phone is not available at the gate | voice acceptance on Android unverified | F5, F6 and F9 on Android reported unverified; the phone ships typing and buttons for that build |
| The cloud recogniser's terms are unread | free dictation cannot ship | read before phase 5 ships it ([10](10-licensing.md) question 3) |
| BR2 unmeasured (no key, D15) | BR2 not offered | measured on a free-tier key on 2026-12-08 and missed the budget (the provider's queueing); offered anyway by the owner's decision, with a warning that answers may be slow ([19](19-phase6.md) § 6b); a paid key still to measure |
| The helper's pipe or secret is attacked by another local process | tools or proposals reached by it | ADR-0029's identity check, user-only pipe, a secret per agent process, one connection, calls only during a turn; T5's tests |
| Plain text at rest; the person's agent configuration; spoken confirmation from another voice | accepted residual risks | [09](09-security-and-privacy.md) § Residual risks |

## Release notes

The repo's rule holds: every change to `src/` carries its line in `docs/versions/unreleased.md` or
`no-release-note` in its commit. Companion work that no person can reach yet (behind a development
flag) carries `no-release-note`; the first line is written in the commit that makes it reachable.
What a person must know first goes under `## Before you update`: the companion's consent defaults,
the self-test's one turn of quota per agent version, and the speech opt-in.

**Copilot review:** batch 5 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
