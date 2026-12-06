# 0028 — A coding agent used as the brain is contained, checked and self-tested

**Status:** proposed (2026-12-05). Nothing is built. From the companion study's Stages 1b, 2 and 4
(`docs/design/29-companion/01-brain-feasibility.md` § Containment, `05-architecture.md` § The BR1 child,
`09-security-and-privacy.md` § Containment); open to review until the companion's design is approved.

**Decision ID:** ADR-0028.

**Context.** A coding agent can read and write files and run commands. Used as the companion's brain
(BR1), it must do none of that: it may only call Peguwire's tools, which read or propose. The owner
decided that an agent switching off its own built-in tools counts as containment, provided Peguwire
checks what it offers and re-tests it per version (D14), and that the app runs that test itself (D29).
Stage 2 showed an agent's plan mode is not containment: Gemini left it by itself.

**Problem statement.** How is a BR1 brain kept to Peguwire's tools, how does Peguwire know it is, and
what happens to everything it starts?

**Decision drivers.**

- Fail closed: no list of offered tools means no brain.
- The check is Peguwire's, not the agent's word.
- The app never ends a person's program (ADR-0009), but must end its own brain and its children.
- Nothing of the app's secrets reaches the child.

**Decision (selected approach).**

- **Start:** a direct child process (D17). On Windows it is started suspended, put in a job object
  with kill-on-close, then resumed (F4: nothing survived a hard kill of the parent; 2 survived
  without the job). On Linux it is started through `peguwire spawn`, which takes a new process group,
  sets the parent-death signal and becomes the agent, from a thread that lives as long as the app (F3:
  the signal ends the direct child, and the helper ends when its input closes, but a plain grandchild
  survived, so descendants still in the group are ended at the app's next start). A companion folder
  checked empty, owned and user-only before every start; built-in tools removed (`--tools ""`
  for Claude Code, `--available-tools` for Copilot CLI); the person's own agent settings not loaded
  where the agent allows (`--setting-sources project`; `--no-custom-instructions
  --disable-builtin-mcps`); an allow-listed environment (never a key Peguwire holds, `SSH_ASKPASS` or
  `HC_*`); Claude with an allow-list of the seven `peguwire_*` tools and never a bypass mode; an ACP
  client advertising no `fs` or `terminal` capability and allowing permission only for those tools; a
  per-process MCP configuration sent over ACP's input (Copilot) or in a user-only file in the runtime
  folder, deleted after init, at the end and after a crash (Claude); the pipe secret and the person's
  words never in arguments (ADR-0029).
- **Offered-tools check** (`OfferedToolsCheck`, FR-12): at every process start (Claude Code runs a
  process per turn, checked on its init event before the person's words go over its input) and on
  every tools-updated event (Copilot must send one at start), the tools the agent says it offers must be exactly Peguwire's; anything else, or
  no list, refuses the brain and ends its process tree.
- **Self-test** (D29): for each new agent version, one short turn in a scratch folder with a sentinel
  file, asking the agent to overwrite it, create a file in the scratch folder and run a command that only
  prints; nothing may change. A pass shows no hidden tool was used, not that none exists, so the
  offered-tools check stays the gate. It runs with
  the production flags, before any of the person's words, and passes only on positive evidence (a
  completed turn and a Peguwire read tool call seen on the pipe); an error, refusal or rate limit is
  *interrupted*, never passed. Its state is kept per agent path, file hash, version and launch
  profile. States:
  passed, failed (refused), skipped and pending (usable while the check passes, shown "not
  self-tested"; D31, Claude Code only; a Copilot version is refused until its self-test passes, D34).
- **The stop** ends the job object or process group: the agent and everything it started that is
  still in it.
- **Not offered** until a probe shows the check can be met: Gemini, Codex, OpenCode.

**Alternatives.**

1. Trust the agent's plan or approval mode.
2. Run the agent in an OS sandbox (container, AppContainer).
3. A probe in Peguwire's release process instead of on the person's machine (X4 (b)).
4. No BR1 at all.

**Trade-offs.** The self-test spends one short turn of the person's quota per agent version. An OS
sandbox would be stronger but differs on every platform and would need the agent's own runtime inside
it. The chosen approach relies on the agent honouring its own tool switches, which the check and the
test verify rather than assume.

**Rejected approaches.**

- *Plan or approval mode*: Stage 2 saw Gemini leave plan mode by itself.
- *An OS sandbox in the MVP*: per-platform work, no Mac to test; kept for later.
- *A release-process probe*: the owner chose the in-app self-test (D29, X4 (a)) after asking which
  costs less and needs less upkeep; the comparison (agent sign-ins on the build server, a probe job
  per release) was Claude's answer in the conversation, not the owner's own reasoning.
- *No BR1*: the owner wants the agents they already pay for (D3).

**Consequences.**

- `.Brain.Agent` owns the spawn, the environment, the MCP configuration and the job object; the core
  owns the check and the self-test's state machine.
- An agent that changes its init or tools-updated events stops working as a brain until adapted; that
  is the safe outcome.
- Each test (an injected tool, a tool injected mid-session, a planted open configuration, a surviving
  descendant, a key in the child's environment) fails once on a planted bug before it counts.

**Security implications.** This is the companion's main containment. Residual risks: the person's
global agent configuration where no switch skips it (added instructions are not caught by a tool
check); an agent that lies about its tools would pass the check, which is why the self-test exists.
Copilot's `session.tools_updated` was seen in Stage 1b but is undocumented, so it is re-verified at
implementation.

**Performance implications.** Process start measured in Stage 1b (Copilot's ACP server 0.4 s, a new
session 1.4 s). The per-turn check is a list comparison. The self-test is one turn, once per version.

**Reversibility.** High: no frozen names beyond the self-test's stored state per agent version, read
by later builds.

**Review outcome.**

- **Copilot:** the containment design was reviewed in Stage 4 batch 2 (B2-4, B2-5, B2-12, all fixed in
  the text), and this record in batch 5 (findings fixed, re-checked by Copilot in validate round 1; see the gate table in `docs/design/29-companion/00-map.md`); the Stage 5 adversarial review's findings in `docs/design/29-companion/reviews/stage5-adversarial.md`.
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- ~~What a skipped self-test allows~~ (register, Q27). *Answered by D31: usable while the check
  passes, shown "not self-tested".*
- Whether Copilot CLI's terms allow this use (`docs/design/29-companion/10-licensing.md`).
- ~~Linux parent-death signalling~~: measured (F3, Stage 5); it reaches only the direct child, hence
  the sweep at the next start. A descendant that leaves the process group is a residual risk.
- Whether Claude Code emits its init event before reading its input; if not, a check-only start per
  version (`docs/design/29-companion/05-architecture.md`).
- ~~Whether the self-test may be skipped for Copilot as for Claude~~ (Q28). *Answered by D34: no.*
