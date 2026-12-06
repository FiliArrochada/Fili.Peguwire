# 0025 — The companion lives in projects of its own, one per brain

**Status:** proposed (2026-12-05). Nothing is built. Decided in principle by the owner (D13 in
`docs/design/29-companion/register.md`); its shape below comes from the companion study's Stage 1b,
and is open to review until the companion's design is approved.

**Decision ID:** ADR-0025.

**Context.** The owner wants an AI companion inside Peguwire (D1), whose brain is the person's choice
among several options behind one contract (D3b): their coding agent (BR1), their own API key (BR2),
a model server they run (BR3), the platform's model (BR4), or none (BR5). Stage 1b
(`docs/design/29-companion/01-brain-feasibility.md`) found the options differ a great deal underneath:

- BR1 starts an agent's process, hosts an MCP server for it, and speaks either per-turn JSON (Claude
  Code) or the Agent Client Protocol (Copilot CLI).
- BR2 and BR3 speak one HTTP wire.
- BR4 needs a different platform API on each OS.
- BR5 needs no brain at all.

The owner asked that this code stay organised: "make sure this in a new project for better code
organizatoin", then "the companion's code goes in its own projects (Fili.Peguwire.Companion plus one
Fili.Peguwire.Companion.Brain.<Kind> per brain option, views only in the app, an ADR for the split)".

**Problem statement.** Where does companion code go, so that one brain's dependencies (processes, an
MCP server, an HTTP client, a platform SDK) never reach a head that cannot run it, and the rest of the
app sees one contract rather than five shapes?

**Decision drivers.**

- One contract, so features never depend on which brain is chosen (01, § The contract).
- A head carries only what it can run: a phone or a page never carries process-starting code (the
  same rule as ADR-0019).
- Containment must be checkable in one place per brain (01, § Containment).
- Peguwire's existing rules stay untouched: agent reporting's "numbers and ids only", typing only
  after a confirmation, the app never ending a program.

**Decision (selected approach).**

- **`Fili.Peguwire.Companion`, no UI and no brain**: the brain contract (`IBrain`, `BrainTurn`,
  `BrainEvent`, `BrainCapabilities`), Peguwire's companion tools (`ICompanionTools`: read-only tools
  and proposal tools that return a plan), the code-only answers (BR5), conversation and memory
  contracts, and the check that a brain offers only Peguwire's tools. It references
  `Fili.Peguwire.Agents` (the reporting formats it reads) and `Fili.Peguwire.Translations`, never the
  app, so it carries no Avalonia.
- **One project per brain kind, `Fili.Peguwire.Companion.Brain.<Kind>`**, each referencing only
  `Fili.Peguwire.Companion`:
  - `.Brain.Agent` (BR1): the Claude Code adapter (`-p`, resume), the ACP client (Copilot CLI, later
    Gemini CLI), and the stdio MCP server that serves `ICompanionTools` to the agent. It starts
    processes, so like a `.Host` transport it is **desktop only**.
    *Superseded in part by ADR-0029 (2026-12-05): the stdio MCP server is `peguwire mcp --pipe` in
    `Fili.Peguwire.Command`, which only forwards to the app; `.Brain.Agent` starts and contains the
    agent, writes its per-process MCP configuration and serves the app's end of the pipe (ADR-0028).*
  - `.Brain.OpenAi` (BR2 and BR3): the OpenAI-compatible chat-completions client and its tool loop.
    It is plain HTTP and runs on every head. One project serves both options: they differ only in
    address, key and what the capability declaration says about where data goes.
  - `.Brain.Platform` (BR4), later: its per-OS parts follow the heads as platform services do today,
    decided when BR4 is designed.
  - BR5 has no project. It is the core's own code answers, and the defined state when no brain is
    set up.
- **Views stay in the app** (`src/Fili.Peguwire`): the companion's pane, its settings and the
  confirmation of a proposal, which reuses today's dialog that shows the plan word for word.
- **Heads register the brains they can run**, as they register pairing methods: the desktop
  registers all of them; a phone and the page register `.Brain.OpenAi`, and reach a BR1 brain on a
  paired computer.
  *Superseded in part by D27 (2026-12-05): in the MVP the phone uses BR5 or BR2 directly and the
  page BR5; a BR1 brain on a paired computer from a phone comes after the MVP.*
- Every companion project goes in the solution's own `companion` folder.

**Alternatives.**

1. All companion code inside the app project.
2. One `Fili.Peguwire.Companion` project holding every brain.
3. A project per agent (`.Brain.Claude`, `.Brain.Copilot`, …) rather than per option.
4. A separate repo or process for the companion.

**Trade-offs.** More projects mean more references to keep straight, and more for the solution to
build. In return, each head's dependency list shows exactly which brains it can run, and one brain's
package (the MCP SDK, an ACP client) cannot leak into the page or the phones. Per option rather than
per agent keeps the count small: the ACP client is shared by every ACP agent, and Claude's adapter is
one class beside it.

**Rejected approaches.**

- *Inside the app*: the app would carry process and MCP code onto phones and the page, and nothing
  would stop a view from reaching around the contract.
- *One companion project with every brain*: the same leak, one level down.
- *A project per agent*: three or more near-identical projects around one ACP client.
- *A separate repo or process*: the owner chose inside Peguwire (D1).

**Consequences.**

- The app references `Fili.Peguwire.Companion` and the brains its heads register; nothing in a
  brain project references the app.
- Adding an agent to BR1 is a class in `.Brain.Agent` plus its containment probe, never a new
  project.
- The core's check that a brain offers only Peguwire's tools runs for every brain, whatever its kind.
- The release's notices (`build/notices.cs`) pick up the brain projects' packages per head, as today.

**Security implications.**

- Containment lives where the brain does. `.Brain.Agent` passes the flags that remove an agent's
  built-in tools (`--tools ""` for Claude Code, `--available-tools` for Copilot CLI), runs it in an
  empty companion folder, and checks the tools it says it offers before the first turn. The core
  refuses a brain that offers anything else, and fails closed: no list, no brain.
- Proposal tools never act: a plan goes to the app's confirmation, which runs it.
- A BR2 key lives only in the platform's secret store, never in settings or logs.
- The companion's memory and conversation content are a new kind of data for Peguwire. Their limits
  need an ADR of their own (planned as the next one), and agent reporting's rule is unchanged.

**Performance implications.** None at run time beyond the brain itself: project boundaries cost
nothing once built. A brain process (BR1) starts on first use, not with the app. Stage 1b measured
0.4 s to start Copilot's ACP server, and 1.4 s for a new session.

**Reversibility.** High until something ships: merging projects back is mechanical. After a release,
the projects themselves can still move. What cannot is any name written to the person's settings
(a brain's kind), which will be a string chosen by each brain project and frozen once published, as
transport kinds are.

**Review outcome.**

- **Copilot, 2026-12-05: accepted**, with three points, all now recorded here: the MCP server's
  process, the page head's limits, and the fail-closed tool check.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- ~~Where a BR1 brain runs~~ (register, Q13). *Answered 2026-12-05 by D17: a direct child process on
  the desktop; the conversation survives the app in the agent's own session store (session id and
  resume), the process does not (ADR-0028).*
- ~~Whether an agent's own tool removal counts as containment~~ (register, Q14). *Answered by D14,
  with the offered-tools check and a per-version self-test (D29); see ADR-0028.*
- How a phone reaches a BR1 brain on a paired computer: `hc exec` per turn gives whole answers only.
  *After the MVP (D27); the phone uses BR5 or BR2 directly.*
- How BR4's platform parts split across heads.
- ~~How the MCP server reaches the app's state.~~ *Decided in ADR-0029: `peguwire mcp --pipe`, a
  verb of the existing command, forwarding over a user-only pipe with a secret, both per agent process.*
- **`.Brain.OpenAi` in the page head.** A browser page calling a model server meets cross-origin
  (CORS) and mixed-content limits. That is untested; the page may need the brain on a paired
  computer instead.
- ~~Whether the terms allow BR1 on a person's subscription~~ (register, Q17). *Answered by D18 for
  Claude Code, the quoted terms kept as a risk; Copilot CLI only after its terms are read.*
