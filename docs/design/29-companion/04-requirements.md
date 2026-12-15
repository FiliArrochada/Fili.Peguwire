# 04 — Requirements and traceability (Stage 4)

**Status:** design, 2026-12-05. Each requirement has an origin (an owner decision, a merit or a
finding), the design section that meets it, and how it is verified. **Must** is the MVP; **Should**
is the MVP if it fits, else the next phase. Time targets are provisional until the first build
measures them ([03](03-vision-and-scope.md), MVP).

## Data classes

What a path can send, and when D28 asks again. Every path's consent screen names the classes it
sends.

| Class | What | Sent by | Consent |
|---|---|---|---|
| C1 the person's words | typed or recognised text of a turn | a brain path | when the path is turned on (D20) |
| C2 app state | tool results from agents, status, advice, usage: numbers, ids and names chosen under FR-30 (the person's override, the sheep's name or "terminal n"; never a name an agent set) | a brain path | named on the path's consent screen and covered by it (D30) |
| C3 notes | notes the person wrote | a brain path, only when a turn uses one | **asked each time** (D28) |
| C4 agent history | session history entries (`peguwire_history`) | a brain path, only when a turn uses it | **asked each time** (D28) |
| C5 audio | the person's voice | the cloud speech path | when that path is turned on (D25); never streamed outside a listening moment |

D28 reads "more than the person's own words"; app state (C2) is more than their words, but every
brain turn about agents needs it. The owner decided to cover C2 by the path's own consent, named
there (D30, answering Q26 in the [register](register.md)).

## Functional

| ID | Requirement | Prio | Origin | Design | Verification |
|---|---|---|---|---|---|
| FR-1 | With no brain set up, the companion answers state questions and gives the briefing from code (BR5). | Must | D3b, D3, [01](01-brain-feasibility.md) § BR5 | [05](05-architecture.md) § Components | F1/F2 acceptance with the brain removed |
| FR-2 | The briefing lists what finished, what ended and how, what waits, usage resets and open advice, in one step for any number of items. | Must | M4, T4 | [06](06-memory-and-delegation.md) § Briefing | F1 acceptance |
| FR-3 | The person can ask about agents in words and get reasons and an order. | Must | M1, T1 | [05](05-architecture.md) § Turn | F2 acceptance |
| FR-4 | A delegation is a proposal that fills *New terminal*; nothing starts before *Start*/*Confirm*. | Must | M2, D7, CLAUDE.md (typing only after a confirmation) | [06](06-memory-and-delegation.md) § Delegation | F3 acceptance; planted failure: no tool can start a terminal |
| FR-5 | Code picks the agent for a delegation from the agents' reported usage limits; the brain may only suggest. | Must | [02](02-assessment.md) §4 (M2 gap) | [06](06-memory-and-delegation.md) § Picking an agent | Unit tests on the picker; F3 |
| FR-6 | An answer to an agent is a proposal whose confirmation shows the exact suggested text and the terminal, and **types nothing**: its button gives the checked terminal keyboard focus and the person answers it there (owner, 2026-12-07, [16](16-phase3.md) § Record; where this row says Enter or typed bytes, read "the button"); it is bound to the terminal's address, start time and the agent record's report sequence, and refused at confirmation unless a live re-read (`terminal.get`, not the mirror) still shows an agent record reporting the terminal as needing the person with the same sequence; the record is a hint, so on this computer an agent process under the shell is also confirmed (`ILocalProcesses`) or Enter is refused, and on another computer the dialog says no process could be confirmed. The dialog shows the terminal live. The text is letters, marks, digits, punctuation, symbols and ordinary spaces only, normalised (NFC); no control, escape, format (zero-width, bidirectional), private-use or tag characters, no bracketed-paste end, no line break; at most 500 characters (provisional); the bytes typed equal the text shown. | Must | M3, D7, CLAUDE.md, threat T9, Stage 5 | [06](06-memory-and-delegation.md) § Delegation | F4 acceptance; tests: agent exited, target working, escape, line break, zero-width and tag character in text, forged record with no agent process |
| FR-7 | Spoken alerts are a setting, off by default; when on, an alert is spoken once, in the app's language, from a code template holding only a name chosen as FR-30 (never the core's name) and the reported kind, by each device under its notification routing, and always with a notice in the window (speech is never the only cue). | Must | M3, design 22 D15 rule "said once", CLAUDE.md (never anything an agent said) | [07](07-voice-vision-avatar.md) § Rules | F5 acceptance on a real phone (D26); canary-phrase test, the canary also in a terminal name; each spoken alert has a window notice |
| FR-8 | Spoken yes/no and fixed answers use a local constrained recogniser where one exists; free dictation only through cloud speech the person opted into; typing or buttons where neither exists. Accepted per language and head that ships. | Must | D9, D20, D25 | [07](07-voice-vision-avatar.md) § In the MVP | F6 acceptance per shipped cell |
| FR-9 | **Not in the MVP (D36):** there, every approval is the dialog's button and a typed or spoken "yes" is refused. From a later release, approvals in conversation (typed or spoken) count **only** under D33: a short answer (40 characters or fewer) to a waiting agent (`peguwire_propose_answer`) whose reported kind is not a permission or approval prompt, when exactly one proposal is pending, its read-back (the app's own words naming the terminal, the text and whether Enter follows, shown and, if speech is on, spoken) was just given, the confirmation is the next input after it, typed or recognised by a local recogniser (never cloud speech), and the dialog shows the terminal live; checked against the person's own words, bound to the plan's hash, single use, and expiring after 2 minutes (provisional); any other input, or any brain text shown, after the read-back clears it, and a plan text holding a confirmation word needs the button. The reported kind is a hint (a record can be forged): a confirmation by word also needs an agent process confirmed under the shell on this computer, so on another computer (every terminal a phone answers included) only the button confirms (D35: the phone confirms by a tap), and a record claiming a plain question never lifts the live-terminal view. Every other proposal needs the dialog's button. At most 3 proposals pending at once. | Must (button only in the MVP, D36) | D7, D21, D33, D36, F-CP-004/005 | [09](09-security-and-privacy.md) § Consent | Unit tests (ConsentGate); T7, T8 tests; a spoken "yes" does not approve a *New terminal* proposal, a permission prompt, a 41-character answer, or one confirmed after another input or by cloud speech; a word confirmation with no agent process confirmed, or for a terminal on another computer, refused |
| FR-10 | The person chooses a brain among the options their head supports; each shows its capability declaration (tools, streaming, where data goes, cost, containment, runs on). | Must | D3b, [01](01-brain-feasibility.md) § The contract | [05](05-architecture.md) § Brains | Settings view test; F7 |
| FR-11 | Each turn shows the usage its brain reports, and never an invented figure; a figure the brain calls an estimate is labelled an estimate. A BR1 subscription's companion turns are counted against a daily budget (30 turns, provisional; self-tests are counted but never blocked by it), shown beside the agents' usage. | Must | M6, [01](01-brain-feasibility.md) finding 8 | [05](05-architecture.md) § Turn | F7 acceptance |
| FR-12 | A BR1 brain is refused unless the tools it offers are exactly Peguwire's; no list means no brain. Checked at every process start (Claude: every turn is a new process, checked on its init event, which comes only after the person's words were sent (R1); until it passes the bridge answers no tool call, and a mismatch, or another version than the one self-tested, ends the tree before any is answered and records the version failed (D46); a second init is checked again) and on every tools-updated event (Copilot: a tools event at start is required; none means no brain); a mismatch ends the turn and the process tree. | Must | D14 | [05](05-architecture.md) § Lifecycles | F7 injected-tool test; a tool change injected mid-session; a Copilot start with no tools event refused |
| FR-13 | On a new agent version the app runs the containment self-test automatically (one short turn with the production flags, before any of the person's words), skippable. It passes only on **positive evidence**: a completed turn, a Peguwire read tool call seen on the pipe, the sentinel unchanged and nothing else in its folder (a tool the model asks for and was not given is answered by the agent as missing, and judged by that evidence); an error, refusal or rate limit is **interrupted**, never passed. The state is kept per agent path, file hash, version and launch profile. States: **passed** (brain used), **failed** (brain refused), **skipped**, **pending** and **interrupted**. **Only passed admits the person's words** (D46, amending D31): skipped postpones the test and never allows; pending, interrupted and failed show the typed state (FR-24) and BR5 answers. A Copilot version likewise (D34). A version change during a session ends that session at the turn's end and re-checks before the next. | Must | D29, D31, D34, D46 | [09](09-security-and-privacy.md) § Containment | One test per state; self-test against a planted open configuration goes red; a rate-limited self-test is interrupted, not passed |
| FR-14 | Every path that sends data off the device is off until the person turns it on; a local-only switch refuses all of them. | Must | D4, D20, D25 | [09](09-security-and-privacy.md) § Consent matrix | T11 test (network-blocking harness) |
| FR-15 | Consent is asked again when where a path's data goes changes, and each time a tool would return notes (C3) or agent history (C4) to a brain whose data leaves the device: checked in the tool layer mid-turn by a card showing the items to be released; a "yes" covers only those items, a "no" holds for the rest of the turn, at most two cards per turn, "not shared" if refused or unanswered in 60 s (provisional; below the agent's MCP call timeout), the turn's clock paused while the card waits; for BR2/BR3 neither the C3/C4 result nor the answer that used it rides along in a later turn's window; for BR1 the next turn starts a new agent session (D32). App state (C2) is named and covered by the path's consent (D30). | Must | D28 | [06](06-memory-and-delegation.md) § Consent inside a turn | One test per data class; refused notes call returns nothing; card items equal the result; a call for new items asks again; a third card is not shown; a canary in a released note absent from every later request; BR1's next turn carries no resume id; T11, T16 |
| FR-16 | Conversations (what the person saw; never tool arguments or results) and notes are kept on this device only: on the desktop in `companion/` (one store per device, shared by its processes under a file lock) in the local, non-roaming data folder beside (not under) the logs, user-only; on the phone in private data excluded from backup and device transfer; on the page in site storage, said to be cleared with the site's data. View, edit (notes), export (to a place the person picks, a readable copy, said so) and delete, which removes Peguwire's copy only; the app says where an agent keeps its own sessions (no forget command was found) and that a provider keeps what it received under its terms. | Must | D5, D20, [01](01-brain-feasibility.md) finding 6 | [06](06-memory-and-delegation.md) § Memory | F8 acceptance; no store file under the roaming settings folder or the logs; phone backup excludes the store |
| FR-17 | One stop (chord and button always; "stop" only while a turn or speech runs, by a local command recogniser, never cloud, never idle) cancels the turn, ends the companion's own brain process, withdraws proposals, stops speech, and touches no terminal. A request already sent to a cloud provider is not recalled; its reply is dropped. | Must | brief (emergency stop), ADR-0009, D20 | [09](09-security-and-privacy.md) § Stop | F9 acceptance; echo, no-local-engine and not-listening-when-idle tests |
| FR-18 | The briefing is offered by a passive badge, never by a spoken or popped-up remark. | Must | D23, CLAUDE.md (opening the app announces nothing) | [08](08-agentic-and-integrations.md) § Proactive | View test |
| FR-19 | Every companion string exists in English, European Portuguese, Spanish and French. | Must | D9, CLAUDE.md | all | The build fails on a missing key (existing rule) |
| FR-20 | The phone uses BR5 or BR2 directly; the page BR5. | Must | D27, ADR-0025 | [05](05-architecture.md) § Heads | Head registration tests |
| FR-21 | Person-initiated notes are found by keyword, with no embedding model, and sent to a brain only under FR-15. | Should | D5, F-A2-005, D28 | [06](06-memory-and-delegation.md) § Memory | Unit tests; T16 |
| FR-22 | The companion has no tool, proposal kind or spoken command that ends or removes a terminal, or stops or restarts a core. | Must | ADR-0009, CLAUDE.md (kill and rm only through `ITerminalActions` behind a confirmation) | [08](08-agentic-and-integrations.md) § Tools | The tool set is listed in a test; no such proposal kind can be built |
| FR-23 | Every tool result reaches a brain marked as untrusted data, never as instructions. | Must | threat T1, F-A1-015 | [09](09-security-and-privacy.md) § Untrusted data | T1 test |
| FR-24 | A brain failure is a typed state shown in words; BR5 always answers what code can; no silent switch to another brain or path. | Must | threat T4, D20, F-A1-020 | [06](06-memory-and-delegation.md) § Failover | T4 test |
| FR-25 | The tool bridge uses a random pipe name, current-user access and a secret, both new for each agent process; the helper exits when the app's pipe or the secret is missing, and holds no tools of its own. | Must | threats T5, T6; cross-review row 6 | [05](05-architecture.md), ADR-0029 | T5, T6 tests |
| FR-26 | Unpairing a phone refuses its next connection and ends its open sockets, as today. | Must | threat T13, ADR-0014, ADR-0019 | existing pairing | T13 test |
| FR-27 | The companion's own remarks, if ever added, follow D23 (budget, quiet hours, per-kind mute); alerts are never budgeted. | Should (later) | D23, threat T17 | [08](08-agentic-and-integrations.md) § Proactive | T17 test when built |
| FR-28 | A BR1 child ends with the app: a clean close or a stop ends the whole process tree everywhere; an app crash ends the whole tree on Windows (`peguwire spawn` put in a kill-on-close job before its go-ahead byte lets it start the agent, F4) and on Linux the agent and the helper (`peguwire spawn`: own process group, parent-death signal, from a long-lived thread, F3), any other descendant still in the group being ended at the next start. The child gets an allow-listed environment (never a key Peguwire holds, `SSH_ASKPASS` or `HC_*`; the person's own `ANTHROPIC_API_KEY` passes in API-key mode); its own pipe and secret per process; the MCP server over ACP's standard input (Copilot) or a per-process file in the user-only runtime folder (Claude), deleted after init, at the end and at the next start after a crash; the secret and the person's words never in arguments; the agent and the helper named by absolute path; the pipe first-instance, local, user-only, one connection, its server's identity checked by the helper before the secret is sent, tool calls answered only during a turn; the companion folder checked empty, owned and user-only before each start. | Must | B2-5, B2-12, B5-1, B5-2 (Copilot), F3, F4, Stage 5, ADR-0028, ADR-0029 | [05](05-architecture.md) § The BR1 child | the child's environment holds no key; no descendant survives a stop or a clean close; on a crash: none on Windows, agent and helper ended on Linux, the rest swept at next start; the config file is gone after init and swept after a crash; a squatting pipe gets no secret; a second connection and a call between turns are refused; a canary from a turn is in no command line |
| FR-29 | A keyed BR2/BR3 endpoint must be HTTPS; the key is never sent on a cross-host redirect; plain HTTP only without a key, with a warning; any host but loopback is a D20 path. | Must | D20, NFR-7 | [05](05-architecture.md) § BR2 and BR3 transport | HTTP with a key refused; redirect test; LAN host asks consent |
| FR-30 | Every name in a tool result or spoken text is the person's layout override, or the sheep's name the person gave, or else "terminal n"; never the core's name, which its creator (an agent included) sets. It passes the character rule (letters, marks, digits, punctuation, symbols and ordinary spaces only, normalised (NFC); no control, escape, format (zero-width, bidirectional), private-use or tag characters, no bracketed-paste end, no line break), is capped at 64 characters (provisional) and is marked untrusted. | Must | threat T1 (terminal names are set by their creator) | [06](06-memory-and-delegation.md) § Context per brain | a canary set as a terminal's name appears in no tool result and is never spoken |
| FR-31 | Only the person writes notes; the brain has no tool that writes, edits or deletes one; a note copied from a conversation is shown and editable before saving, marked *from conversation*, and returned to a brain as untrusted. | Must | D5, B2-11 (Copilot) | [06](06-memory-and-delegation.md) § Memory | a tool call cannot change notes |
| FR-32 | A delegation's plan names the computer and a terminal or project id the brain saw in a result, never a path; code resolves the folder from that computer's open terminals and shows it; the task text is at most 500 characters (provisional), passes FR-6's character rule and is shown whole; *New terminal* opens with no default button; the start command goes through `MainViewModel.CommandLine`, refusing what the shell would read as more than text; an agent that never reported or reported too long ago is "unknown". | Must | B2-10 (Copilot), CLAUDE.md | [06](06-memory-and-delegation.md) § Delegation | an id resolving to no folder refused; a path in the plan refused; Enter does not start; null command refused; stale agent shown unknown |
| FR-33 | Every turn is bounded: at most 8 tool rounds, 2,000 output tokens and 60 s wall time (provisional); passing a cap ends the turn (BR1: cancelled, process tree ended) with "turn stopped: limit", and BR5 answers. The clock stops while a consent card (FR-15) waits. | Must | threats T4, T12 (cost on the person's key or quota), B3-7 (Copilot) | [08](08-agentic-and-integrations.md) § Behaviour per turn | a stub brain looping on tools is stopped at the cap; a card answered after 50 s does not end the turn |
| FR-34 | Tool parameters from a brain are validated against each tool's schema with bounds (id shapes, keyword ≤ 200 characters, provisional), unknown fields refused; results capped at 20 items and 16 KiB (provisional); an answer to another computer's terminal names that computer in the plan and the dialog. | Must | threat T1, B3-8 (Copilot) | [08](08-agentic-and-integrations.md) § Tools | fuzz: malformed ids, oversized keywords, unknown fields |
| FR-35 | Speech output never uses another language's voice (silence and a notice instead) and never passes spoken text as a process argument; listening is push to talk with a visible indicator, short windows, the app's language, and audio never stored or logged. | Must | D9, NFR-11, B3-5 and B3-6 (Copilot) | [07](07-voice-vision-avatar.md) § Rules, § Listening | no spoken text in any process's arguments; no voice → silent with a notice; denied microphone → typing |

### BR6, the model on the device (on hold)

Written with [ADR-0032](../../adr/0032-companion-on-device-brain.md) (D68), on hold with it (D70): no model within
2.5 GB passed S1. The code meets them behind `--companion`; BR6 is offered to no one.

| ID | Requirement | Priority | Origin | Design | Verification |
|---|---|---|---|---|---|
| FR-36 | BR6's model is downloaded only on the person's button, after its name, size, licence and source are shown; it is never bundled, and Settings removes it. | Must | D53, D62, NFR-5 | [20](20-on-device-brain.md), ADR-0032 | view-model test: nothing offered before the download, offered after, gone after removal |
| FR-37 | The model is one vetted file pinned by size and SHA-256 and fetched from its publisher; a file that does not match is deleted and never run. | Must | D61, D62 | ADR-0032 § Distribution | store test: a tampered file of the right size is refused and nothing is kept |
| FR-38 | An answer is shown only if every clock time, number and known name in it traces to this turn's tool results or the person's words; otherwise the turn is `Unchecked`, nothing of it is shown and BR5 answers. | Must | D55, D56 | ADR-0032 § Fact check | fact-check tests per kind; brain test over its socket: a checked answer shown, an unchecked one withheld |
| FR-39 | The engine listens only on a socket in the companion's user-only folder, never on a port; it starts on first use and ends with the app (NFR-8); BR6 needs no path consent and works with local only on. | Must | D54, NFR-8, FR-14 | ADR-0032 § Engine | socket transport test; process check at close |
| FR-40 | BR6 is offered only on a device reporting at least 7 GiB of memory (an 8 GB device, D60) in a build that carries the engine; elsewhere Settings says why. | Must | D60, D68 | ADR-0032 § Device floor | setup test: no engine, too little memory, ready |
| FR-41 | Its model is Apache-2.0 or MIT and passed S1 in all four languages; changing it runs S1 again. | Must | D59, D61, D63 | [20](20-on-device-brain.md) § S1 | S1's report |

## Non-functional

| ID | Requirement | Target | Origin | Verification |
|---|---|---|---|---|
| NFR-1 | Briefing latency | < 500 ms on the demo core | M4, T4 (817 ms for 2 items today) | Timed in F1 |
| NFR-2 | Brain turn latency | first text ≤ 5 s, whole turn ≤ 8 s, median, and ≤ 10 s / 15 s at p90, over at least 20 turns, provisional; **each brain offered only after its own measurement meets it**; one exception, the owner's (2026-12-08): BR2, whose free-tier run missed it, is offered with a warning that answers may be slow ([19](19-phase6.md) § 6b) | [01](01-brain-feasibility.md): measured for Claude Code (2.1 s / 3.1 s) and Copilot ACP (2.2 s a turn); Gemini 6.4 s; BR2 on a free-tier key 8.1 s median, 19.9 s p90 ([19](19-phase6.md)) | Timed on the first build per brain; BR2 on a real provider when a key exists (D15) |
| NFR-3 | Stop latency | ≤ 100 ms | 01 finding 7 (10–44 ms) | F9 |
| NFR-4 | Steps | F1 1, F3 ≤ 2, F4 2, F6 2 | T1–T4 | UI Automation as in 02 §3; F6 on a real phone |
| NFR-5 | No local model needed | 0 model downloads in the MVP; after it, only BR6's opt-in download ([20](20-on-device-brain.md), D53), never bundled and never the default | D3, D53 | Package review |
| NFR-6 | Data rule | no word of the person or a brain in labels, core documents or logs; agent reporting unchanged | CLAUDE.md, [02](02-assessment.md) §5 | Canary-phrase test (T10); `AgentContractTests` unchanged |
| NFR-7 | Secrets | a BR2 key only in `ISecretStore`; never in settings, logs, arguments or core documents | ADR-0025, CLAUDE.md | T12 test |
| NFR-8 | Resource use | no brain process until first use; the brain process ends with the app (as FR-28: a crash on Linux ends the agent and the helper, the rest at next start) | ADR-0025 performance, F3, F4 | Process check on start, on close and after a forced kill of the app |
| NFR-9 | Accessibility | every companion control named; spoken output never the only cue | CLAUDE.md (icons, names) | `IconTests`, view tests (spoken tree) |
| NFR-10 | Maintenance | each BR1 agent version self-tested on the person's machine (D29); Peguwire installs and pins no agent; a new agent is a class plus its probe | ADR-0025, D29 | Code review |
| NFR-11 | Logging | counts, durations, engine and brain names, error kinds only | CLAUDE.md, Copilot's voice input | Static check; T10 |

## Traceability

Every MVP feature to its requirements, and every owner decision to where it lands.

| Feature | Requirements |
|---|---|
| F1 Briefing | FR-1, FR-2, FR-18, NFR-1 |
| F2 Ask | FR-1, FR-3, FR-11, NFR-2 (acceptance run through BR5 and through a scripted brain, asserting the answer is the brain's) |
| F3 Delegation | FR-4, FR-5, NFR-4 |
| F4 Answer | FR-6, FR-9, NFR-4 |
| F5 Spoken alerts | FR-7 |
| F6 Voice answers | FR-8, FR-9, FR-14, FR-35, NFR-4 |
| F7 Brain, usage, consent | FR-10–FR-15, NFR-7, NFR-10 |
| F8 Conversations and notes | FR-16, FR-21, NFR-6 |
| F9 Stop | FR-17, NFR-3 |

| Decision | Requirements |
|---|---|
| D3, D3b | FR-1, FR-10, NFR-5 |
| D4, D20, D25, D28 | FR-8, FR-14, FR-15 |
| D5 | FR-16, FR-21 |
| D7 | FR-4, FR-6 |
| D9 | FR-8, FR-19 |
| D12, D10 | out of the MVP ([03](03-vision-and-scope.md)) |
| D13 | [05](05-architecture.md) § Projects |
| D14, D29, D31, D34, D46 | FR-12, FR-13 |
| D30 | C2 above, FR-15 |
| D32 | FR-15 |
| D33, D35 | FR-9 |
| D17, D27 | FR-20, [05](05-architecture.md) § Heads |
| D18 | [10](10-licensing.md), [12](12-roadmap.md) § Risks |
| D21 | FR-9 |
| D22 | out of the MVP; [09](09-security-and-privacy.md) |
| D23 | FR-18 |
| D24, D8 | out of the MVP |
| D26 | FR-7, FR-8 verification |

Threats (Copilot's input, [09](09-security-and-privacy.md)) to requirements:

| Threat | Requirements |
|---|---|
| T1 injection through tool results | FR-23, FR-30, FR-31, FR-34 |
| T2 brain beyond its permissions | FR-12, FR-13 |
| T3 brain output treated as instructions | FR-4, FR-6, FR-9 |
| T4 brain unavailable or rate-limited | FR-24, FR-33 |
| T5 another process on the pipe; T6 helper without the app | FR-25 |
| T7 forged or replayed approval; T8 ambiguous "yes" | FR-9 |
| T9 text into the wrong terminal | FR-6 |
| T10 words leaking into labels, logs, documents | NFR-6, NFR-11 |
| T11 cloud path without consent; T16 history or notes beyond consent | FR-14, FR-15 |
| T12 BR2 key leak | NFR-7, FR-29, FR-33 |
| T13 lost phone | FR-26 |
| T14 terms enforced | [10](10-licensing.md); Copilot BR1 only after its terms are read ([03](03-vision-and-scope.md)) |
| T15 cloud speech retention | FR-14, consent text ([09](09-security-and-privacy.md)) |
| T17 remarks that annoy | FR-18, FR-27 |
| (no end or remove) | FR-22 |

**Copilot review:** batch 1 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
