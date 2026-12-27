# Peguwire and agents

How Peguwire relates to the coding agents that run in its terminals: what it learns from them, what it
does with them, and what it never does. This page is the map; each section links to where the detail
lives. What is built is [built.md](built.md#agents), whatever this page or a design says.

## 1. What an agent is to Peguwire

An agent is any terminal whose program reports its state. Peguwire never reads the screen to guess.
It learns about an agent through three channels, each with its own rule:

| Channel | Who writes it | What it carries | Rule |
|---|---|---|---|
| **OSC 7501** state | the agent itself (Claude Code, Codex, Copilot CLI, Hermes), or the reporter for one that writes none (Gemini CLI, OpenCode) | needs you, working, done, idle; a percentage | Status comes only from what the program reported ([ADR-0007](adr/README.md)) |
| **Label `peguwire.agent`** (`AgentRecord`) | the reporter, `peguwire report`, run by the agent's hooks | numbers and ids only: session, model, context, tokens, cost, limits, compactions, failed calls | Never a prompt, message, title or path; a hook call prints nothing and exits 0 within 6 s |
| **Core document `peguwire.history`** | the reporter only | one entry per session: turns, tokens, cost, sizes, models, a hashed project id | The app never writes it; it copies entries into its own archive |

The terminal's own process (`ILocalProcesses`) says which program runs, so *Start again* knows what to
run. It is never a source of state.

Agents report through hooks Peguwire adds to their settings (*Settings › Agents*): insert-only, shown
line by line and confirmed first, and given back byte for byte by *Remove*
([design 22](design/22-agent-observability.md), built.md *Set up reporting*).

## 2. An agent's life in Peguwire

| Stage | What Peguwire does | Where |
|---|---|---|
| **Start** | *New terminal* › *Agent* starts any of the 21 agents in a folder, on any computer, with its options and, for 15, a first task; the line it runs is shown first. Saved templates (agent, options, instructions) are kept on every computer ([design 33](design/33-agent-templates.md)). Herdr Core's templates, which fail on Windows, are dropped. A companion (development builds) can fill the dialog with a proposal | built.md *New terminal*; design 29 |
| **Report** | Hooks run the reporter at session start, turn start and end, compaction, failures | built.md *The `peguwire report` reporter* |
| **Watch** | State everywhere (sidebar, pane title, status bar, every paired device, a sheep on the Pasture); context bar; *Agent details*; usage-limit warnings; alerts and system notifications | guide 03; built.md *Context…*, *Alerts…* |
| **Advise** | *Start fresh* offer when it pays back; *may be stuck*; two agents in one working tree; the advice log of what followed; *Agent comparisons* | designs 25–28 |
| **Act, when the person confirms** | *Start fresh with handoff*: the agent writes a handoff, a fresh one reads it; end and remove behind a confirmation | built.md *Start fresh*, *End, remove, Start again* |
| **Come back** | *Start again* runs an ended terminal's agent again, resuming its session where the agent reports one | [design 32](design/32-resuming-agents.md) |

## 3. What Peguwire never does with an agent

- **Never types into an agent's prompt**, and never presses a key there: Claude Code's prompts are
  menus whose Enter takes the highlighted option. What it types into a shell (*Start again*, *Start
  fresh*) is shown word for word in a confirmation first, and a line a shell would read as more than
  text is refused.
- **Never ends an agent on its own** (ADR-0009). The two exceptions are written in the confirmation:
  *Start fresh* ends the old agent once the fresh one is up, and *Start again* removes the ended record
  it replaced.
- **Never keeps what an agent said.** Numbers and ids only, in labels, history, the advice log and logs.
  It never reads a handoff file, only checks that it exists.
- **Never rewrites an agent's settings.** It inserts, and refuses a file that would need rewriting.
- **Never approves an agent's hooks for the person** (Codex and Hermes ask once themselves).

## 4. What each agent gets

The five agents with a reporter adapter, as of 0.6.0 (the full table of what each reports is in
built.md *What each agent reports*):

| | Claude Code | Codex | Gemini CLI | Copilot CLI | OpenCode |
|---|---|---|---|---|---|
| Set up from Settings › Agents | yes | yes (Codex asks to trust the hooks) | yes | yes | yes (a plugin) |
| State from | itself | itself | its hooks | itself | plugin events |
| Context, tokens, cost | yes | context, tokens | context used | context used, premium requests | yes |
| Usage limits | 5 h, 7 d | primary, secondary | no | no | no |
| *May be stuck* | yes | no | tool errors only | no | no |
| *Start fresh* | yes | yes | yes | yes | yes |
| *Start again* resumes the session | yes | yes (unreleased) | yes (unreleased) | yes | yes (unreleased) |
| A first task on the command line | lone word | positional | `-i` | `-i` | `--prompt` |

Sixteen more are set up from Settings › Agents and resume on *Start again* (unreleased, each checked
live): **Kilo CLI** (OpenCode's plugin, reporting what OpenCode does), **Pi** (an extension), and
**Qwen Code, Droid, Grok Build, Kimi Code, Mistral Vibe, Cursor CLI, Kiro CLI, Junie, Goose, OpenHands CLI, Hermes Agent, Cline, Reasonix and Antigravity CLI** through their hooks: state, model, and
context used where the agent says it (not Droid's, Grok's, Kiro's, Junie's, Goose's, OpenHands', Cline's, Reasonix's or Antigravity's). Cursor CLI is turning into Grok Build: once it has
switched, `cursor-agent` starts Grok, and Peguwire follows whichever agent reports.

Hermes Agent and Cline run their hooks in one background process that serves every terminal (Hermes'
gateway, Cline's hub), so the reporter finds the terminal by what runs in it: the one terminal of
that core running the agent (for Cline, in the folder the call names). Two Hermes at once in a core,
or two Clines in one folder, report nothing until one ends. Hermes asks once, in its terminal, to
allow each of Peguwire's hooks; Peguwire never allows them for you.

Every other agent on the market (Amp, Auggie, Codebuff, Oz, Crush and more) has no adapter
yet: it shows only the state it reports itself, and *Start again* runs it fresh. Design 32
§2 holds what is known about each one's hooks, session ids and flags, and §6 the owner's decisions on
which come next.

## 5. One table per agent, used everywhere

Several features need to know an agent's command line: *Start again* (how to resume, what to drop),
*Start fresh* (what to drop, how to give the first prompt), agent templates (how to give the task) and
the companion's proposals. One table, `Fili.Peguwire.Agents/AgentSessions.cs` (design 32 §3, built), has a row per agent:
names it runs under, its session id's exact shape, where the resume goes, the arguments that choose a
session and the starting-prompt argument. Each feature reads that row instead of its own copy, so
adding an agent is one row and its tests, beside the reporter adapter it needs anyway.

## 6. Where the rest is

| Page | What it covers |
|---|---|
| [guide 03](guide/03-agents.md) | The user's view: states, set-up, details, limits, notifications, *Start fresh*, comparisons |
| [design 21](design/21-agent-control.md) | Agents driving Peguwire (`peguwire` verbs, a skill); proposed, not built |
| [design 22](design/22-agent-observability.md), [22a](design/22a-agent-capabilities.md)–[22d](design/22d-implementation-review.md) | Observability: what each agent can tell, the research, the review |
| [design 25](design/25-agents-window.md)–[28](design/28-advice-log.md) | Agent comparisons, shared trees, *may be stuck*, the advice log |
| [design 29](design/29-companion/00-map.md) | The companion study |
| [design 32](design/32-resuming-agents.md) | Resuming every agent on *Start again* |
| [design 33](design/33-agent-templates.md) | Starting an agent from a template |
| [design 35](design/35-lead-agent.md) | A lead agent that coordinates other agents (proposal) |
| [design 36](design/36-agents-start-again.md) | *Start again* for agents and after a restart (proposal) |
| [design 37](design/37-lead-agent-gaps.md) | What the lead still lacks: waking, a board, leases, the person's queue (proposal) |
