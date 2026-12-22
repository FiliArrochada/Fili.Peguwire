# 05 — Architecture (Stage 4)

**Status:** design, 2026-12-05. Nothing is built. It fits Peguwire's existing shape (base library,
heads, transports; `CLAUDE.md`, `docs/design/15`) and ADR-0025's project split, and is decided in
the ADRs it names (0026–0031, proposed).

## Context

```mermaid
flowchart LR
  Person((Person)) -- words, voice, confirmations --> App
  subgraph App[Peguwire app · desktop / phone / page]
    Companion[Companion<br/>Fili.Peguwire.Companion]
  end
  Companion -- read: status, labels, history --> Core[(Herdr Core)]
  Companion -- confirmed plans only --> Core
  Companion -- BrainTurn --> BR1[BR1 coding agent<br/>child process, desktop]
  Companion -- HTTPS with a key · HTTP only keyless, warned --> BR2[BR2/BR3 model endpoint<br/>person's key or server]
  Companion -- opt-in audio --> Cloud[Cloud speech<br/>D25, opt-in]
  BR1 -- vendor's own traffic --> Vendor[Agent vendor]
  Agents[Coding agents in terminals] -- reports: numbers and ids --> Core
```

The companion reads what Peguwire already reads. It writes to the core only through today's
confirmed actions (*New terminal*, whose command goes through `MainViewModel.CommandLine`, and a
confirmed answer typed into an agent), never through a tool.

## Projects

Per ADR-0025 (D13), in the solution's `companion` folder:

| Project | Holds | Runs on | References |
|---|---|---|---|
| `Fili.Peguwire.Companion` | brain contract (`IBrain`, `BrainTurn`, `BrainEvent`, `BrainCapabilities`), `CompanionTools` (read and proposal tools), `ProposalBook`, `ConsentGate`, `PathConsent`, `OfferedToolsCheck`, `ContainmentSelfTest` (the probe's logic), `BriefingBuilder` and BR5 answers, `CompanionStore` (conversations, notes), `CompanionStop` | every head | `Fili.Peguwire.Agents`, `Fili.Peguwire.Translations` |
| `Fili.Peguwire.Companion.Brain.Agent` | BR1: the Claude Code `-p` adapter, the ACP client (Copilot CLI), process control, the pipe server for the tool bridge | desktop only (starts processes) | the companion |
| `Fili.Peguwire.Companion.Brain.OpenAi` | BR2/BR3: the OpenAI-compatible client and tool loop | desktop; phone for BR2 (D27); page later | the companion |
| `Fili.Peguwire.Command` (existing `peguwire`) | gains `peguwire mcp --pipe <name>`: a stdio MCP server that relays to the app's pipe, holding no tools of its own (a hand-written JSON-RPC loop, tested in phase 1); and `peguwire spawn` on Linux (own process group, parent-death signal, then the agent) | desktop | unchanged references (NativeAOT) |
| `src/Fili.Peguwire` (the app) | views: `CompanionView`, the briefing, Settings › Companion, proposals through today's confirmation dialogs; `ISpeechIn`/`ISpeechOut` interfaces | every head | the companion |
| heads | speech services per platform; brain registration | per head | as today |

BR5 has no project (ADR-0025). BR4 (`.Brain.Platform`) is later.

## Components

```mermaid
flowchart TB
  subgraph App[src/Fili.Peguwire]
    View[CompanionView · Briefing · Settings › Companion]
    Dlg[Today's confirmation dialogs<br/>New terminal · send plan]
    Speech[ISpeechIn / ISpeechOut<br/>per head]
  end
  subgraph Comp[Fili.Peguwire.Companion]
    Turns[Turn runner]
    Tools[CompanionTools<br/>read · propose]
    Book[ProposalBook]
    Gate[ConsentGate D21]
    Paths[PathConsent D20 D28]
    Check[OfferedToolsCheck D14<br/>ContainmentSelfTest D29]
    Brief[BriefingBuilder · BR5]
    Store[(CompanionStore<br/>conversations · notes)]
    Stop[CompanionStop]
  end
  subgraph Agent[.Brain.Agent · desktop]
    Claude[Claude -p adapter]
    Acp[ACP client]
    Pipe[Pipe server]
  end
  OpenAi[.Brain.OpenAi]
  Helper[peguwire mcp --pipe]
  View --> Turns
  Speech --> Turns
  Turns --> Paths --> OpenAi
  Turns --> Agent
  Check -. refuses .-> Agent
  Claude & Acp -- spawn --> CLI[agent CLI · empty folder]
  CLI -- MCP stdio --> Helper -- pipe + secret --> Pipe --> Tools
  OpenAi -- tool calls --> Tools
  Tools -- read --> Mirror[(mirror · HistoryArchive · AdviceLog · usage)]
  Tools -- plan --> Book
  Book --> Dlg
  Gate --> Book
  Turns --> Store
  Brief --> Mirror
  Stop --> Turns & Agent & Book & Speech
```

## Brains

Each brain declares its capabilities ([01](01-brain-feasibility.md) § The contract) and the
features degrade to BR5 where one is missing.

| Option | Project | Heads | Tools | Streaming | Data goes | Cost | Containment | State |
|---|---|---|---|---|---|---|---|---|
| BR5 | core | all | n/a | instant | this device | none | built in | n/a |
| BR1 Claude Code | `.Brain.Agent` | desktop | MCP via the helper | tokens | Anthropic | quota (subscription, D18) or money (API key) | removed (`--tools ""`), checked (D14, D29) | brain (session id) |
| BR1 Copilot CLI | `.Brain.Agent` | desktop | MCP via the helper | tokens (ACP) | GitHub | premium requests | removed (`--available-tools`), checked | brain |
| BR2 | `.Brain.OpenAi` | desktop, phone | tool calls | tokens | the named provider | money | built in | Peguwire |
| BR3 | `.Brain.OpenAi` | desktop (the phone not in the MVP, D27) | tool calls | tokens | this device (loopback) or the person's server, a path under D20 when on another host | none | built in | Peguwire |

A brain's kind is a string written into settings, frozen once published (ADR-0025, *Reversibility*).

## Heads

| Head | Brains (D17, D27) | Speech | Notes |
|---|---|---|---|
| Desktop | BR5, BR1 (a child process per turn for Claude Code, per conversation for Copilot, ended with the app; the conversation survives in the agent's own session store, D17), BR2/BR3 | Windows, Linux engines ([07](07-voice-vision-avatar.md)) | everything |
| Phone | BR5 or BR2 directly (D27) | Android engines; cloud speech by opt-in (D25) | confirmations on the phone; F5, F6 |
| Page | BR5 | none in the MVP | BR2 after a probe (ADR-0025) |

## Lifecycles

**One agent process.** Claude Code runs **one process per turn** (`-p --resume <session id>`), so
everything below happens every turn; Copilot runs one ACP process per conversation. Each agent
process gets **its own pipe and secret**, made when it starts and gone when it ends.

```mermaid
sequenceDiagram
  participant C as Companion
  participant A as .Brain.Agent
  participant X as Agent CLI
  C->>A: start (kind)
  A->>A: read the version (claude --version); the self-test state for this agent's path, hash, version and launch profile
  alt version not yet passed (D46)
    A->>A: the self-test first (D29): one turn of its fixed words, the same start as below
    A-->>C: passed → go on · failed, interrupted, skipped, pending → the typed state (FR-24), BR5 answers, the words never go
  end
  A->>A: check the companion folder is empty, ours and user-only (else refuse)
  A->>A: new pipe + secret; MCP config (ACP input, or a user-only file deleted after init)
  A->>X: peguwire spawn, by full path (Windows: into a kill-on-close job, then its go-ahead byte;<br/>Linux: own process group, parent-death signal),<br/>allow-listed environment, built-ins removed, MCP = peguwire mcp --pipe
  alt spawn fails (missing, signed out)
    A-->>C: typed failure (FR-24), BR5 answers
  end
  C->>X: Claude: the person's words over standard input at once (init comes only after them, R1)
  X-->>A: version, offered tools (Claude system/init · Copilot session.tools_updated)
  Note over A,X: the bridge answers no tool call until this check passes (D46)
  alt tools ≠ Peguwire's set, no list, or another version than tested
    A-->>C: end the process tree before any call is answered; a Claude version is recorded failed (D14, D46), BR5 answers
  else
    A-->>C: checked: held calls are answered
  end
  Note over C,X: checked again on a second init and every tools-updated event;<br/>a mismatch ends the turn and the process tree
```

**The person's words never go in arguments.** Claude gets the turn over standard input
(`--input-format stream-json`), at once, because Claude Code emits init only after its first input
(R1, phase 1); Copilot gets it in ACP's `session/prompt`. So the check runs at init, after the words
(D46): until it passes the bridge holds every tool call, and a mismatch ends the tree before any is
answered. The words have reached the agent and its provider by then, which is why only a version whose
self-test passed gets them: the self-test's fixed words are what meets a new version's init first. A
canary phrase from a turn is searched for in every companion process's command line (T12's probe).

**The BR1 child.**

- **Windows:** the app starts its own `peguwire spawn`, puts it in a job object with kill-on-close,
  then writes one go-ahead byte to its standard input; `spawn` starts the agent only after that byte
  (and nothing if its input ends first), so no descendant starts outside the job. This replaces a
  `CREATE_SUSPENDED` start, which .NET's `Process` cannot make (phase 1, checkpoint 1c). A hard kill
  of the app ends every descendant (F4: 0 survivors; 2 without the job; live with Claude Code in 1c: a
  stop, a clean close and a hard kill mid-turn each left 0).
- **Linux:** started through `peguwire spawn` (the existing NativeAOT command), which puts itself in
  a new process group (`setsid`), sets the parent-death signal and then becomes the agent (`exec`).
  The app starts it from a dedicated thread that lives as long as the app, because the parent-death
  signal fires when the *thread* that started the child ends. A stop ends the whole group. **An app
  crash ends the agent and the helper, not necessarily everything else**: F3 showed the signal reaches
  only the direct child; the helper ends on its own because its standard input closes; any other
  descendant is ended at the app's next start only if it is still in the recorded process group,
  started no earlier than the agent, and carries the run marker the app put in the agent's environment
  (`PEGUWIRE_COMPANION_RUN`, a random id, not a secret); a reused group id with no marker is left
  alone (ADR-0009; tested against a reused id). A descendant that left the group is a residual risk ([09](09-security-and-privacy.md)). F3 used
  python as the runtime; node was verified in phase 1 (R4), and checkpoint 1c showed the claim with
  the product's own code on the test VM: after a hard kill of the app the agent and the helper ended,
  another descendant survived, and the next start's sweep ended it.
- **Environment:** an **allow-list** (the system's path, home and locale, and the variables the agent
  needs to find its own configuration), plus one variable the app adds, the run marker
  `PEGUWIRE_COMPANION_RUN` (a random id, not a secret, used only by the sweep below). The agent's own environment holds no pipe secret (it reaches
  only the helper), never a key Peguwire holds, `SSH_ASKPASS`, `HC_*` or anything else of the app's.
  If the person chose an API key for Claude Code rather than a subscription, their own
  `ANTHROPIC_API_KEY` passes the allow-list from their environment; Peguwire never stores it.
- **The MCP server and the secret** reach the helper per agent, never in a process's arguments:
  - *Copilot over ACP:* the server, with its `env` (pipe name, secret), goes in `session/new` over
    standard input. Whether Copilot writes that `env` into its own session state is verified before
    phase 4.
  - *Claude Code:* `--mcp-config` with `--strict-mcp-config` reads a per-process file whose server
    entry carries the secret in its `env` field, which Claude passes to the helper (F2, Claude Code
    2.1.337). The file sits in the user-only runtime folder (`$XDG_RUNTIME_DIR` or the user's cache on
    Linux, never the shared temporary folder; local app data on Windows), mode 0600 or a
    current-user-only access list, deleted after init, when the process ends, and at the next start
    for any a crash left. That the agent's own environment lacks the secret holds by construction
    (it is never put there), not by a measurement; whether Claude copies the config's `env` into its
    own files or transcripts is unverified and checked at implementation.
- **The helper** is named by the absolute path of the app's own copy of `peguwire`, never looked up
  on `PATH`.
- **The agent's own settings:** the companion folder is checked before every start (empty, owned by
  the person, user-only) and the start refused otherwise (a planted settings file or instruction file
  would otherwise load; R2 did not see an ancestor's `CLAUDE.md` load, without proving it cannot, so
  `CLAUDE.md`, `CLAUDE.local.md`, `.claude/CLAUDE.md` or `.claude/rules` in any ancestor refuse the start
  the same way, the home folder's own `.claude` excepted, where the person's user memory lives and
  `--setting-sources project` keeps it out, R2b); Claude runs with no settings source beyond that empty folder; Copilot with
  `--no-custom-instructions --disable-builtin-mcps`. Whether the person's own MCP servers or hooks
  (including the Copilot hooks Peguwire's *Set up reporting* writes) still load in Copilot's child is
  probed before phase 4. What a person's global configuration can still do is a residual risk.
- **Agent-side permissions:** Claude gets an explicit allow-list of the seven `peguwire_*` tools and
  is never run in a bypass or skip-permissions mode. The ACP client advertises **no `fs` and no
  `terminal` capability**, and answers `session/request_permission` with *allow* only for the seven
  `peguwire_*` tools; any other request ends the brain (tests for both).

**The pipe.** On Windows the first instance only (`FILE_FLAG_FIRST_PIPE_INSTANCE`), remote clients
rejected, current user only; the helper checks the server's process id
(`GetNamedPipeServerProcessId`) against the app's, passed beside the secret, before it sends the
secret. On Linux a Unix socket in the user-only runtime folder, mode 0600, the helper checking the
peer (`SO_PEERCRED`). The app accepts **one** authenticated connection per agent process, messages of
at most 64 KiB (provisional), and **answers tool calls only while a turn of that process is running**;
a call between turns, or a proposal made outside a turn, is refused. Tests: a squatting pipe gets no
secret; a second connection with the right secret is refused; a call between turns is refused; the
socket's folder and mode are checked.

**A turn:** the person's words (typed, or recognised speech) → `PathConsent` (is this path on) →
`IBrain.TurnAsync` → read tools answer; a C3 or C4 result to a brain whose data leaves the device
first asks the person in the tool layer and returns "not shared" if refused (D28,
[06](06-memory-and-delegation.md) § Consent inside a turn); after such a release, the next BR1 turn
starts a new agent session (D32) → text deltas shown **as plain text** (since D97 with bold, italics, code and lists; no Markdown images, no remote
fetches, no automatic links; addresses shown in full; test: an image-address canary in a brain's answer
makes no outbound call under the network-blocking harness) → `TurnEnded` with the usage the brain reports →
`CompanionStore` keeps what the person saw (words, answer, tool names and outcomes, plan ids), never
tool arguments or results.

**A proposal:** a tool (`peguwire_propose_start`, `peguwire_propose_answer`) returns a plan id →
`ProposalBook` keeps the plan bound to the exact text and target → today's dialog shows it word for
word, with no default button. **An answer's dialog also shows the target terminal live**, as the app
already draws it (read by the app for the person, never given to a brain, D22), says the agent
"reports itself as <agent>", and whether an agent process was confirmed under the shell
(`ILocalProcesses`, this computer only) → the person confirms with the dialog's button, or for a short
answer only, a confirmation D33 allows (FR-9) → the target is re-checked **live** (`terminal.get`,
not the mirror: address, start time, report sequence, still needing the person; a start: computer
and folder) → today's action runs it. Expired, replayed or mismatched → refused. An answer is never
typed (owner, 2026-12-07, [16](16-phase3.md) § Record): its button gives the checked terminal keyboard
focus and the person answers it there; a start's command goes through `CommandLine`.

**The stop:** chord, button, or "stop" heard while a turn or speech runs → cancel the turn, end the
agent process Peguwire started (its job object or process group, by handle, never by name), withdraw
every proposal, stop speech. No terminal is touched (ADR-0009).

**BR2 and BR3 transport.** An endpoint that gets a key must be HTTPS. **No redirect is followed** for
a model endpoint (a 307 would resend the words and tool results to another host). A plain-HTTP
endpoint is allowed only without a key, with a visible warning. "This device" is judged on the
resolved socket address at connect, not the host name; even then a BR3 on loopback is named on its
consent screen as "a server reached on this computer, which may forward elsewhere" (the study's own
BR3 ran through an SSH port forward), and notes and history ask before reaching it like any other
path. Any other host, the person's LAN included, is a path under D20. Tests: HTTP with a key
(refused), a redirect (not followed), a LAN host (consent asked), a name resolving to loopback then
elsewhere (judged by address).

## Trust boundaries

```mermaid
flowchart LR
  subgraph Device[This device · trusted: the app's code]
    App[App + Companion]
    Store[(CompanionStore)]
    Secret[(ISecretStore: BR2 key)]
  end
  subgraph Local[Same user, less trusted]
    Helper[peguwire mcp helper]
    CLI[Agent CLI process]
  end
  subgraph Remote[Outside the device]
    Vendor[Agent vendor]
    Provider[BR2 provider / BR3 server]
    Speech[Cloud speech]
    Core[(Herdr Core, maybe paired)]
  end
  App <-- pipe + secret --> Helper
  Helper <-- stdio --> CLI
  CLI -- B1 --> Vendor
  App -- B2 consent per path --> Provider
  App -- B3 opt-in --> Speech
  App <-- B4 existing transports --> Core
```

- **B1** the agent's own traffic: governed by D14, D18, D29, D31, D32; data goes where `DataGoes` says.
- **B2, B3** cloud paths: off until turned on (D20, D25), consent asked again per D28.
- **The pipe:** current user only, random name, a secret per agent process, answering only during a
  turn ([09](09-security-and-privacy.md)).
- **Tool results to a brain are untrusted data**, and nothing a brain says acts without a
  confirmation ([09](09-security-and-privacy.md)).

## Names frozen once published

| Name | What | Why frozen |
|---|---|---|
| `peguwire_agents`, `peguwire_history`, `peguwire_advice`, `peguwire_usage_limits`, `peguwire_notes`, `peguwire_propose_start`, `peguwire_propose_answer` | MCP and tool-call names ([08](08-agentic-and-integrations.md)) | agents and BR2 models learn them; distinct names beat built-ins ([01](01-brain-feasibility.md) finding 1) |
| brain kind strings (`agent.claude`, `agent.copilot`, `openai`) | settings | an older or newer build must read them (ADR-0025) |
| the settings properties of Settings › Companion | settings | `AppSettings` rule: nullable, never renamed |
| `companion/` | the store's folder, under the app's local (non-roaming) data folder, one per device; conversations name the cores they touched | moving it orphans the person's data |
| the store's file fields (conversation, turn, note, source, created) and the consent record fields (path, data goes, granted at) | on disk | export and older builds read them |
| `peguwire mcp` and its `--pipe` option, `peguwire spawn` | command line in the per-process MCP configuration | an older helper must keep working with a newer app during an update |
| the proposal tools' argument and result schemas, the plan id and plan hash formats | tool calls, `ConsentGate` | models and agents learn them; an approval binds to the hash |
| `PEGUWIRE_COMPANION_BRIDGE`, the environment variable that carries the pipe's key, and its form `1.<app process id>.<secret, base64url>` (the leading `1` is the form's version) | the helper's environment, set in the per-process MCP configuration | the helper and the app must agree across versions |

The pipe's name and the secret's value are per agent process and not frozen.

**Copilot review:** batch 2 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
