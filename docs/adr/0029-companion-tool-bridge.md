# 0029 — Agents reach the companion's tools through `peguwire mcp --pipe`

**Status:** proposed (2026-12-05). Built in phase 1 checkpoints 1b and 1c (uncommitted,
`docs/design/29-companion/14-phase1.md`); the owner has not accepted it. From the companion study's Stages 1b and 4
(`docs/design/29-companion/01-brain-feasibility.md`, `05-architecture.md`,
`08-agentic-and-integrations.md`); open to review until the companion's design is approved. Settles
ADR-0025's open question on how the MCP server reaches the app's state.

**Decision ID:** ADR-0029.

**Context.** A BR1 brain is a coding agent that starts its MCP servers as processes of its own, over
standard input and output. Peguwire's companion tools (`ICompanionTools`) live inside the app, which
holds the mirror, the archives and the proposals. ADR-0025 named two ways across: a small helper that
connects back to the app, or an MCP endpoint the app serves on loopback. ADR-0023 already gives agents
one command, `peguwire`, and planned MCP "later, as a wrapper".

**Problem statement.** How does an agent's MCP client reach tools that live in the app, without
opening a network port, without another local process being able to use them, and with a tool set
fixed in one place?

**Decision drivers.**

- No listening socket: a loopback port is reachable by every local process and user.
- Only this run's brain may call the tools.
- The tool set is fixed and tested (FR-22); tools read or propose, never act.
- Reuse the command agents already have (ADR-0023); no new executable to ship.

**Decision (selected approach).**

- **`peguwire mcp --pipe`**, a verb of the existing `peguwire` command (`Fili.Peguwire.Command`): a
  stdio MCP server that forwards every request over a named pipe (a Unix socket on Linux) to the app,
  and carries no tool logic of its own.
- **The pipe** has a random name per agent process (Claude Code runs one per turn) and grants the
  current user only; on Windows it is
  created first-instance only and rejects remote clients; on Linux it is a Unix socket in the
  user-only runtime folder (`$XDG_RUNTIME_DIR` or the user's cache, never the shared temporary
  folder), mode 0600. The helper checks the server's identity before sending anything
  (`GetNamedPipeServerProcessId`, or `SO_PEERCRED`, against the app's process id), so a squatter gets
  no secret. The app accepts **one** authenticated connection per agent process, messages of at most
  64 KiB (provisional), and answers tool calls **only while a turn of that process runs**; a call
  between turns is refused. The helper is named by the absolute path of the app's own copy.
- **The secret** is per agent process and lands in the helper's environment, never its arguments
  (nor do the person's words go in any process's arguments). It gets there
  through the agent: over ACP's `session/new` on standard input (Copilot, no disk), or in the `env`
  field of Claude's per-process `--mcp-config` file (F2: Claude Code 2.1.337 passes that `env` to the
  server), which sits in the user-only runtime folder and is
  deleted after the agent's init event, at the brain's end, and at the next app start after a crash.
  A left-over secret opens nothing: the pipe ends with its process.
- **The tools** are the seven in `08-agentic-and-integrations.md`, with frozen names: five read tools
  (`peguwire_agents`, `peguwire_history`, `peguwire_advice`, `peguwire_usage_limits`,
  `peguwire_notes`) and two proposal tools (`peguwire_propose_start`, `peguwire_propose_answer`) that
  return a plan id. Schemas are object-typed and results are objects (Gemini refused an array in
  Stage 2). Parameters are validated with bounds and results capped (FR-34).
- **No tool ends, removes or stops anything** (FR-22); the list is pinned by a test, and a tool that
  acts would need that test and an ADR changed.
- **Consent for notes and history** is checked in the tool layer, in the app (ADR-0030).

**Alternatives.**

1. An MCP endpoint the app serves on loopback, with a token.
2. The agent calling `peguwire` subcommands through its shell tool.
3. A separate helper executable.

**Trade-offs.** A pipe hop per tool call adds a little latency and one more failure mode (the helper
started but the app gone). In return there is no port, the access list is the current user's, and the
secret ties a connection to one run.

**Rejected approaches.**

- *A loopback endpoint*: any local process can connect; a token in a configuration file can leak.
- *Shell subcommands*: the brain's shell tool is exactly what containment removes (ADR-0028).
- *A separate helper*: another executable to build, sign and ship, where `peguwire` already ships per
  system (NativeAOT).

**Consequences.**

- `peguwire` gains an `mcp` verb; its NativeAOT build carries a small MCP framing, no SDK reflection.
- `.Brain.Agent` writes the per-process MCP configuration naming `peguwire mcp --pipe` (ADR-0028).
- The tool names, their fields, the plan kinds and the secret's environment variable are frozen once
  published (`05-architecture.md` § Names frozen).

**Security implications.** The pipe is a new trust boundary: threat T5 (another local process) is
met by the random name, the user-only access list, the server identity check, the secret, one connection per process and
calls only during a turn;
same-user malware that can read the helper's environment, or Claude's config file before it is
deleted, remains a residual risk. Tool results are untrusted data to the brain; the
boundary that matters is that no tool acts. Logs record tool names and outcomes only, never arguments
or results.

**Performance implications.** A local pipe round trip per call, well under the turn's budget (first
text ≤ 5 s). The helper starts with the agent.

**Reversibility.** Medium once published: tool names are learned by agents and models, so they are
frozen; the transport behind the helper can change freely.

**Review outcome.**

- **Copilot:** the bridge was reviewed in Stage 4 batches 2 and 3 (B2-5, B2-14, B3-8, fixed in the
  text), and this record in batch 5 (findings fixed, re-checked by Copilot in validate round 1; see the gate table in `docs/design/29-companion/00-map.md`); the Stage 5 adversarial review's findings in `docs/design/29-companion/reviews/stage5-adversarial.md`.
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- Copilot CLI's MCP configuration over ACP, re-verified at implementation.
- **A real hold has not been seen** (B-8): with Claude Code 2.1.337 every `tools/call` came after init,
  whose check had already passed, in 1b and in all of 1c's live turns. The hold (D46) is shown against
  a stand-in agent that calls before init, not against Claude Code.
- Whether Claude Code copies the MCP configuration's `env` (which carries the bridge key) into its own
  files or transcripts is still unmeasured; the key is per process and dies with it.
- Whether a phone's later BR1 through `hc exec` (D27) can use the same helper on the paired computer.
