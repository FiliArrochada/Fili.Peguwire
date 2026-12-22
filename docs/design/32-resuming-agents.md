# 32. Resuming agents on Start again

**Status:** partly built (2026-12-12, released in 0.7.0): the resume table (`AgentSessions`) with 21 agents,
all but Claude and Copilot resumed live through *Start again*, and the button disabled with its
reason when there is no resumable id. Not built: Amp, Auggie, Codebuff, Warp Oz, Crush and Aider
(§5; what is left is in [plan.md](../plan.md)).

*Start again* runs an ended terminal's agent again. Until 2026-12-11 only a Claude came back to its
conversation; every other agent started a new session. That day Copilot joined it. This page holds
what is known about every terminal coding agent on the market, and how each could be resumed. The
evidence marks follow design 22: **[V]** seen in the agent's own `--help` or source, **[D]** its
documentation, **[?]** not confirmed. What each agent's hooks offer beyond resuming (events, payloads,
state reports) is in [22a](22a-agent-capabilities.md).

## 1. How resuming works today

1. The agent's reporter (`peguwire report`, design 22) puts the session id on the terminal's label
   (`AgentRecord.Session`), taken from its hook payload by the agent's `IAgentAdapter.Session`.
2. `MainViewModel.RememberPrograms` records what runs in each terminal in the layout document
   (`programs`). When the agent reported a session that its command line can resume
   (`ReportedConversation`), the command is recorded as resuming it (`ClaudeSessions.Resuming`).
3. *Start again* types or runs the recorded command (`StartAgainCoreAsync`).

So an agent resumes only if three things hold:

- its hooks report a session id;
- Peguwire knows the agent's resume syntax;
- Peguwire knows its starting-prompt flag, so the prompt it was started with is dropped rather than
  sent into the resumed session a second time.

Today `ReportedConversation` accepts `claude` and `copilot`, the id must be a GUID, and the resume is
always `--resume <id>` at the end of the command.

## 2. Every agent

Checked 2026-12-11. All of them are installed on the Linux test machine; the versions are those seen
there.

| Agent (command, version) | Adapter in Peguwire | Session id in its hooks | Resume by id | Continue last | Starting prompt | Id shape |
|---|---|---|---|---|---|---|
| Claude Code (`claude` 2.1.332) | yes | `session_id` [V] | `--resume <id>`, `-r` [V] | `--continue`, `-c` [V] | lone word after the program [V] | GUID |
| Copilot CLI (`copilot` 1.0.124) | yes | `sessionId` [V] | `--resume <id>`, `-r`, `--resume=<id>` [V] | `--continue` (no `-c`) [V] | `-i`, `--interactive <prompt>` [V] | GUID [V] |
| Gemini CLI (`gemini` 0.71.1, 0.73.0) | yes | `session_id` [V] | `--resume <uuid>` [V, live]; help names only `latest` or an index | `--resume latest` [V] | `-i`, `--prompt-interactive` [V]; positional `query` [V] | GUID |
| Codex (`codex` 0.172.0) | yes | `session_id`, or `thread-id` from `notify`, the same id [V, live] | `codex resume <id>`, a **subcommand**; options may follow it [V, live] | `codex resume --last` [V] | positional; `codex resume <id> [PROMPT]` [V] | GUID [V] |
| OpenCode (`opencode` 1.19.6) | yes (plugin) | `properties.sessionID` [V] | `--session <id>`, `-s` [V] | `--continue`, `-c` [V] | `--prompt` [V] | `ses_` + 12 hex + 14 letters and digits [V, live] |
| Qwen Code (`qwen` 0.29.0) | yes (hooks) | `session_id` [V, live] | `--resume <id>`, `-r` [V, live] | `--continue`, `-c` [V] | `-i`, `--prompt-interactive` [V]; positional is one-shot [V] | GUID [V, live] |
| Cursor CLI (`cursor-agent` 2026.12.10) | yes (hooks) | `session_id`, also `conversation_id`, in `~/.cursor/hooks.json` [V, live] | `--resume <chatId>` [V, live] | `--continue`, or `agent resume` [V] | positional `prompt…` [V] | GUID [V, live] |
| Hermes Agent (`hermes` 1.0.2) | yes (hooks, through its shared gateway) | `session_id` [V, live] | `--resume <id\|title\|latest>` [V, live], `-r` [D] | `--continue`, `-c` [D] | `chat -q <prompt>` [D] | `local-<64 hex>` [V] |
| Reasonix (`reasonix` 2.61.0) | yes (hooks) | `sessionId` [V, live] | `--resume <id\|path\|title>`, `-r` [V, live] | `--continue`, `-c` [D] | positional [?] | `<yyyymmdd>-<hhmmss>.<ns>-<model>` [V, live] |
| Antigravity CLI (`agy` 1.5.29) | yes (hooks) | `conversationId` [V, live] | `--conversation <id>`, `--resume`, `-r` [V, live] | `--continue`, `-c` [D] | `-i`, `--prompt-interactive` [D] | lower-case GUID [V, live] |
| Kiro CLI (`kiro-cli` 3.10.2) | yes (hooks) | `session_id` in V3 hook files, `~/.kiro/hooks/*.json` [V, live] | `kiro-cli chat --resume-id <id>` [V, live] | `kiro-cli chat --resume` [D] | [?] | `sess_` + dashed UUID [V, live] |
| Amp (`amp`) | no | plugin API [?] | `amp threads continue <T-id>` [D] | [?] | [?] | `T-…` [D] |
| Droid (`droid` 1.32.2) | yes (hooks) | `session_id` [V, live] | `--resume <id>`, `-r` [V, live] | `-r` [D] | [?] | GUID [V, live] |
| Cline CLI (`cline` 3.0.76) | yes (hooks, through its shared hub) | `sessionContext.rootSessionId`, hooks in `~/.cline/hooks` [V, live] | `--id <id>` [V, live] | `/history` in a session [D] | [?] | `<13 digits>_<5 letters and digits>` [V, live] |
| Kilo CLI (`kilo` 7.8.40) | yes (OpenCode's plugin) | `properties.sessionID` [V, live] | `--session <id>`, `-s` [V, live] | `--continue`, `-c` [D] | `--prompt` [D] | OpenCode's `ses_…` [V, live] |
| Goose (`goose` 1.63.0) | yes (a plugin's hooks) | `session_id` in a plugin's `hooks/hooks.json` [V, live] | `goose session --resume --session-id <id>` [V, live]; `--session-id` alone is refused [V] | `goose session --resume` [D] | [?] | `<yyyyMMdd>_<n>` [V, live] |
| Crush (`crush` 1.0.0) | no | hooks in `crush.json`, Claude-compatible [D] | `-s <id>` [D] | `-C` [D] | [?] | [?] |
| Pi (`pi` 1.9.1) | yes (extension) | `ctx.sessionManager.getSessionId()` in an extension, `~/.pi/agent/extensions/*.js` [V, live] | `--session <id>` [V, live] | `-c` [D] | [?] | dashed UUID (v7) [V, live] |
| Kimi Code (`kimi` 2.10.0) | yes (hooks) | `session_id` [V, live] | `--session <id>`, `-S` [V, live]; `kimi -r <id>` is what it prints at exit [V] | `-C` [D] | `-p` is one-shot [V] | `session_<uuid>` [V, live] |
| Grok Build (`grok` 2.0.15) | yes (hooks) | `session_id`, also `sessionId` and `GROK_SESSION_ID` [V, live] | `--resume <id>` [V, live] | `-c` [D] | [?] | GUID [V, live] |
| Mistral Vibe (`vibe` 3.2.3) | yes (hooks) | `session_id` [V, live] | `--resume <id>` [V, live] | `-c` [D] | [?] | GUID [V, live] |
| Junie CLI (`junie` 26.12.1) | yes (hooks) | `session_id` in `~/.junie/config.json` hooks [V, live] | `--session-id <id>` [V, live] | `--resume` [D] | positional `<task>` [D] | `session-<yyMMdd>-<HHmmss>-<4>` [V, live] |
| Auggie (`auggie` 1.2.3) | no | hooks [D] | `-r <id>` [D] | `-c` [D] | [?] | [?] |
| OpenHands CLI (`openhands` 1.16.0) | yes (hooks) | `session_id` in `~/.openhands/hooks.json` hooks [V, live] | `--resume <id>` [V, live] | `--resume --last` [D] | `-t`, `--task` [D] | dashed UUID [V, live] |
| Codebuff (`codebuff` 1.0.689) | no | [?] | [?] | [?] | [?] | [?] |
| Warp Oz (`oz` 0.2026.12.09) | no | none: its settings schema has no hooks [V] | `oz agent run --conversation <id>` (a cloud conversation) [V] | [?] | `-p`, `--prompt`, required: every run is one task, no interactive session [V] | GUID run id [V, live] |
| Aider (`aider` 0.86.2) | no | none, only `--notifications-command` [V] | no sessions | `--restore-chat-history` [V] | `--message` | none |

No longer offered or maintained, so left out:

- **Amazon Q Developer CLI** became Kiro CLI.
- **iFlow CLI** shut down in April 2026.
- **Roo Code** shut down in May 2026.
- **Continue CLI** is read-only.
- **Plandex** stalled after its cloud closed.
- **Reasonix** has had no maintainer since 2026-11-12. It stays in the table because it still works.

**Gemini CLI** stopped taking free Google-account sign-ins on 2026-06-18 (Google moved consumer use
to Antigravity CLI), but a free-tier API key still works (live, 2026-12-11): slow, and it falls back
to another model when busy. Gemini updates itself in the background (0.71.1 became 0.73.0 during the
checks), so its version on a person's machine moves on its own.

Notes on rows:

- **Hermes** asks the person to approve each hook once (or `hooks_auto_accept: true`), so its set-up
  must say so. Its hooks' output is read (`pre_llm_call` adds it to the turn), which the reporter's
  silence already covers.
- **Reasonix** sends planner and subagent sessions as `<id>:<role>`: the adapter keeps only a plain id,
  or a subagent's session would be recorded as the one to resume. It also runs Claude's
  `.claude/settings.json` hooks, so Peguwire's `report claude` hooks fire inside a Reasonix session
  and would label it as Claude, with a 32-hex id that `Guid.TryParse` accepts.
- **Hooks with an id field, per one review of their sources** [D?, not yet checked by us]: Kimi,
  Crush, Droid and Mistral Vibe `session_id` (Vibe sends a subagent's under `parent_session_id`, and
  has a session only after the first message); Auggie `conversation_id`; Grok `sessionId`, also
  `GROK_SESSION_ID`; Cline `taskId`; OpenHands hooks in `~/.openhands/hooks.json`. OpenCode's ids
  match `^ses_[0-9a-f]{12}[0-9A-Za-z]{14}$` in its source, Kilo's too.

## 3. Proposed shape

Replace the hard-coded `claude`/`copilot` checks with one table: `ClaudeSessions` becomes
`AgentSessions`, with one row per agent. A row holds:

- the reporting agent's name, as on its label, and the program names that run it, matched as whole
  names: a substring match would miss `pi` and `oz` (today's three-letter minimum) and take a program
  named `code` for `claude-code`;
- what a valid id looks like: an anchored pattern per agent, a GUID only in its dashed form
  (`Guid.TryParseExact(id, "D")`, as `TryParse` also takes braces, 32 bare hex digits and spaces), or
  a strict pattern for one that is not (OpenCode's `ses_…`, Hermes' timestamp form). The id ends up in
  a command line, so it is never trusted loosely and never starts with `-`. It is checked by the
  reporter and again by the app, with one validator in `Fili.Peguwire.Agents`;
- where the resume goes: a flag at the end (`--resume <id>`, `--session <id>`), a subcommand right
  after the program (`codex resume <id>`), or a command of its own (`amp threads continue <id>`,
  `kiro-cli chat --resume-id <id>`, `goose session --resume --session-id <id>`). Only an id is ever
  resumed: never a title, path, index, `latest` or a bare `--resume`, which opens a picker;
- the arguments that choose a session, which give way to the resume (`--resume`, `-r`, `--continue`,
  `-c`, `--session`, `-s`, `--resume=…`, Codex's `resume [<id>|--last]`), **per agent**: the same
  letter means different things to different agents;
- the starting-prompt argument, which is dropped (`-i <prompt>`, `--prompt <text>`, a lone word).

`ResumedIn`, `Resuming`, `ReportedConversation` and `StartFresh.FreshArgv` all read the table, and
each row gets theory tests. Adding an agent is then one row and its tests, beside the adapter it
needs anyway.

## 4. Bugs found on the way

**Fixed on 2026-12-12** by the table (`Fili.Peguwire.Agents/AgentSessions.cs`, `Fili.Peguwire.Agents/SessionIds.cs`,
unreleased): Codex's `-c`, OpenCode's `-s`, Claude's `--session-id`, the doubled starting prompt, the
loose GUID, the leading `-`, `--resume=<id>` and Copilot behind a wrapper. Still open: `pi` and `oz` too
short for `AgentProgram`, and the copied `peguwire.agent` label.

- **Codex's `-c` is `--config key=value`** [V], not continue. `StartFresh.FreshArgv` drops every
  `-c`, so `codex -c model="o3"` becomes `codex model="o3"`, and Codex takes the value as a prompt.
- **OpenCode's `--session <id>`/`-s` is not dropped by `FreshArgv`**, so *Start fresh* on an OpenCode
  started with `-s` would carry the old session into the fresh one.
- **Claude's `--session-id <id>` is not dropped by `FreshArgv`** either.
- **`FreshArgv` keeps a starting prompt** the agent was started with and adds the handoff prompt
  after it, so the fresh agent gets two.
- **The Codex `-c` bug can drop a safety setting**: `-c approval_policy=…` loses its flag and the
  value is typed as a prompt.
- **`ResumedIn` misses `--resume=<id>`**, which `Resuming` handles.
- **`Guid.TryParse` is loose** (checked 2026-12-11): it takes `{…}`, `(…)`, 32 bare hex digits and
  surrounding spaces. **`Reporter.Id` allows a leading `-`**, and `@`, `/` and `:`.
- **`AgentProgram` needs a name of at least three letters**, so `pi` and `oz` are never recorded.
- ***Start again* copies the old `peguwire.agent` label onto the new terminal** (`AgainOptions` keeps
  every label but the seen one), so a check that looks at the label alone sees a resume that may not
  have happened. Judge a resume by a newly reported id.
- **`Resuming` knows Copilot only by `argv[0]`**: `npx`, `node` and other wrappers miss it.

## 5. What is still missing

Found on 2026-12-11 by five independent reviews (architecture, agents' command lines, tests,
security, product), each checked against the code where it named it.

**Live checks on the test machine, per agent, before its row is built** (riskiest part first):

- a real hook payload, captured by a hook that only writes stdin to a file: the id field and a real
  id;
- its `--help` for session and prompt flags (every [?] in §2);
- the acceptance run: start sessions A and B in one folder, end A, *Start again*; A's history shows
  before anything is typed, the starting prompt is not sent again, and a new hook call reports A's id;
- whether `/clear`, `/new` and `/resume` inside the agent report the new id;
- when the first id arrives. OpenCode's start event and Hermes' first event carry none, so until one
  does the terminal still carries the previous session's id: the check that keeps Claude from that
  (`_claudeSeen`) must cover every agent.

**Checked live on 2026-12-11** (the acceptance run above, sessions A and B in one folder, each told a
different word; A resumed, its history on screen before anything was typed, and asked for its word):

- **Codex** passes. `codex resume <id> --model … -c …` works; the id is a dashed UUID (v7); `notify`'s
  `thread-id` is the session id. `/new` reports a new id with its first turn, not before.
- **OpenCode** passes. `opencode --model … --session <id>` works; its plugin events carry
  `properties.sessionID`. Opening a resumed session sends no event with the id: it comes with the
  next turn, so until then the terminal carries whatever was there before. `/new` reports the new id
  with its first message. A project's first plugin installs its packages on first start, and the
  screen stays blank meanwhile.
- **Gemini** passes, on 0.73.0. `gemini --resume <uuid>` works; `SessionStart` fires at once on
  resume with the resumed id, and `/clear` fires `SessionStart` at once with a new one.

**Checked live through *Start again* in the app on 2026-12-12** (a Linux build on the test machine,
scratch core, reporting set up in Settings › Agents and removed after; each agent told a word, its
terminal ended, *Start again* pressed, then asked for the word): **Codex, OpenCode and Gemini pass**.
Each came back with its history on screen and named its word. The run found and fixed two bugs:

- **Gemini installed by npm was not recorded with its resume.** Linux shows it running as
  `node …/bin/gemini` (npm's bin link), and its row knew only the `gemini-cli` folder. Every row's
  `Scripts` now also lists its bin name (Claude, Gemini and Qwen gained theirs).
- ***Start again* typed into the restarted agent.** The core names the terminal's program `gemini`,
  the recorded one is `node …/bin/gemini`, so `RunsItself` (argv[0] names only) said no: Peguwire
  started `gemini` again and typed the recorded line into it. Gemini dropped the line that time.
  `RunsItself` now also holds when both command lines run the same agent (`AgentSessions.Of`).

Seen as well, and fixed the same day:

- **Gemini saves a session only after a successful turn.** A Gemini that reported its id but never
  finished a turn (quit at once, or its first turn hit the free tier's limit) has no session on disk,
  so *Start again* failed with `Invalid session identifier` and exit 42. A Gemini session now counts
  only once its report carries a model or context used (`ReportedConversation`).
- **The copied `peguwire.agent` label** (§4) showed: the restarted Codex read *Done* with the old
  report until its first turn. *Start again* no longer copies that label (`AgainOptions`).
- **Codex was recorded by its vendored binary's path**
  (`…/@openai/codex-linux-x64/vendor/…/bin/codex resume <id> …`), the process the core sees, which
  changes with every update. An agent that is the terminal's own program is now recorded by the
  command the terminal was started with (`AgentProgram`).
- **A session reported since replaces the one the command line named** (`codex resume A`, then `/new`
  in it): the recorded line resumed A.

**Twelve more agents, checked live through *Start again* in the app on 2026-12-12** (Kiro CLI, Pi,
Junie, Goose and OpenHands after the seven below, the same way) (same run: set up
in Settings › Agents, a word each, terminals ended, *Start again*, the word asked for; reporting
removed after, every file back as it was): **Kilo, Qwen Code, Droid, Grok Build, Kimi Code, Mistral
Vibe and Cursor CLI pass.** Their hooks were captured first, each by a hook that only writes its input
to a file:

| Agent | Hooks | Id | Resumed by |
|---|---|---|---|
| Kilo | OpenCode's plugin, unchanged (`~/.config/kilo/plugin/`) | `ses_…`, as OpenCode's | `kilo --session <id>` |
| Qwen Code | Claude's shape, `~/.qwen/settings.json`; `Stop` carries `input_tokens` and `context_limit` | dashed UUID | `qwen --resume <id>` |
| Droid | Claude's shape, `~/.factory/settings.json` | dashed UUID | `droid --resume <id>` |
| Grok Build | Claude's shape in a file of its own, `~/.grok/hooks/peguwire.json` | dashed UUID | `grok --resume <id>` |
| Kimi Code | `[[hooks]]` tables (`event`, `command`) in `~/.kimi-code/config.toml`; usage as `inputOther` + cache | `session_` + dashed UUID | `kimi --session <id>` |
| Mistral Vibe | `[[hooks]]` tables (`name`, `type`, `match`, `command`), `~/.vibe/hooks.toml`; its own event names | dashed UUID | `vibe --resume <id>` |
| Cursor CLI | `~/.cursor/hooks.json`, `{"version": 1, "hooks": …}`, camelCase events | dashed UUID | `cursor-agent --resume <id>` |
| Pi | an extension, `~/.pi/agent/extensions/peguwire.js`, passing `session_start`, `agent_start`, `agent_settled` (the run's real end) and `session_compact` in Claude's names, with the model and `ctx.getContextUsage()` | dashed UUID (v7) | `pi --session <id>` (its provider had no balance, so the check saw the old conversation back, not an answer) |
| Kiro CLI | `~/.kiro/hooks/peguwire.json`, `{"version": "v1", "hooks": [{name, trigger, action}]}`; `PermissionRequest` for a permission, `PostToolUse` back to working; `SessionStart` fires only with the first prompt; no token counts | `sess_` + dashed UUID | `kiro-cli chat --resume-id <id>` (`chat` kept: `AgentRow.Subcommand`) |
| Goose | a plugin of Peguwire's own, `~/.agents/plugins/peguwire/`: `hooks/hooks.json` in Claude's shape (`SessionStart`, `UserPromptSubmit`, `Stop`) and the manifest `.goose-plugin/plugin.json` beside it, both written whole and marked as Peguwire's (the manifest in its `description`), both shown before set-up and deleted by *Remove* (`SetupPlans.Companion`); stdin names the event `event`, the reporter takes it from its command line. Its provider key comes from the environment, so the scratch core was started with it | `<yyyyMMdd>_<count>` | `goose session --resume --session-id <id>` (`AgentRow.ResumeFlag`; `session` put back when started as `goose` alone) |
| OpenHands CLI | Claude's shape, `~/.openhands/hooks.json` (inserted; an entry with no `matcher` matches every tool); only `SessionStart`, `UserPromptSubmit` and `Stop`, as the file forbids any name or member it does not know; stdin names the event `event_type`. For the check it ran on the test machine's free Gemini key from a scratch settings folder (`OPENHANDS_PERSISTENCE_DIR`, `--override-with-envs`): its own settings ask for prompt caching and send a `metadata` body, which Gemini's free tier refuses; its hooks file is read from `~/.openhands` regardless | dashed UUID | `openhands --resume <id>` (runs as `python …/bin/openhands`, a script) |
| Junie | Claude's shape in its own `~/.junie/config.json` (its user config, inserted into); `SessionStart`, `UserPromptSubmit`, `PostToolUse`, `PermissionRequest`, `Stop` (not in its chat mode), `StopFailure` with Claude's `error` names (a turn the provider failed: done, rate limit dated); no compaction event, no token counts. Run with a free Google key of the test machine's own | `session-<yyMMdd>-<HHmmss>-<4 letters and digits>` | `junie --session-id <id>` (`--resume` not needed; it runs as `bash ~/.local/bin/junie`, a script) |

What the run found, fixed in it:

- **Grok runs other agents' hooks too**: Claude's (`~/.claude/settings.json`) and Cursor's, with
  `GROK_HOOK_EVENT` set. A report under any other agent's name while that is set is dropped, or a Grok
  would be labelled Claude.
- **Kimi renames its process `kimi-code`, and Qwen runs as `node …/bin/qwen` in a thread called
  `MainThread`**: neither is a command. The terminal's own command is recorded instead, also when the
  agent is that very process.
- **Cursor runs its hooks with no terminal of their own** (each in a session of its own), so the
  reporter's OSC 7501 had nowhere to go and the terminal showed no state. On Linux the reporter now
  writes to the controlling terminal of its nearest ancestor that has one (`/proc/<pid>/stat`'s
  `tty_nr`, at most four processes up). Cursor's own process is not dumpable, so its file
  descriptors cannot be read, and **the core names no foreground for it**: the terminal's own command
  and folder are recorded then.
- **Pi's two-letter name was never recorded** (`AgentProgram` needed three letters, §4). A short name
  now counts when it is a known agent's, matched whole, and never inside a script's path.
- **An agent run as a script lost its script** when started again or fresh with nothing after it
  (`node …/bin/pi`): the lone positional-prompt rule took the script path for a prompt. The words that
  run the agent (program, or interpreter and script) are now kept as they are (`AgentSessions.Head`).
- **Cursor CLI is becoming Grok Build.** Cursor 2026.12.10 says so on start and, once run, points
  `cursor-agent` and `agent` at Grok's `agent-host`; a terminal started as `cursor-agent` is then a
  Grok, and is recorded as one from its report (`grok --resume <id>`). Peguwire follows whichever
  agent reports.

**Open per agent:**

- **Hermes:** shell hooks are a `hooks:` map in `~/.hermes/config.yaml` (event → list of `command`,
  `timeout`), JSON on stdin with `hook_event_name`, `session_id` and `extra`; events include
  `on_session_start`, `pre_llm_call`, `post_llm_call`, `on_session_end`. Each `(event, command)` pair
  needs consent once: a prompt in the terminal, `--accept-hooks`, or the allowlist
  `~/.hermes/shell-hooks-allowlist.json` (`{"approvals": [{event, command, …}]}`), which Peguwire must
  never write for the person (§6). Its `pre_llm_call` hook must print nothing.
  **Captured live 2026-12-12 (1.0.2, free Gemini key):** each turn fires `pre_llm_call`,
  `post_api_request` (`extra.usage.input_tokens`, `extra.context_length`, `extra.model`),
  `post_llm_call` and `on_session_end` (once per turn, `extra.completed`/`interrupted`; the session goes
  on). `hermes --resume local-<64 hex>` recalled the word, and Hermes prints that command at exit.
  A first start asks, in the terminal, to allow each new hook, showing its command.
  **A hook does not run in its terminal.** The CLI hands every session to one shared gateway daemon
  (`hermes gateway run --idle-exit`, started by the first CLI and reused by every later one), and the
  gateway runs the hooks with its own environment and folder (the payload's `cwd` is the gateway's).
  So `HC_TERMINAL_ID` and `HC_SESSION` are those of whichever terminal started the gateway: before the
  fix below, a Hermes in a second terminal reported onto the first one's. The client's environment
  reaches only the session's tool subprocesses; a plugin reading it through Hermes' internal
  `agent.session_client_env` would need internal API and an edit inside `terminal:`, so not done.
  **Built (2026-12-12): the reporter finds the terminal** (`IAgentAdapter.Shared`, `ClientTerminals`):
  it ignores `HC_TERMINAL_ID`, lists the core's live terminals (`hc ls`), and labels the one whose
  foreground (`hc get`) runs `hermes`; with none or two, nothing is labelled. Hermes writes OSC 7501
  itself, so the reporter writes none for it. Set-up appends a `hooks:` map to `config.yaml` and
  Remove gives the file back with Hermes' own later edits kept. **Checked live 2026-12-12** (free
  Gemini key, `swtest2`): one Hermes labelled its own terminal; with a second running, neither label
  moved; with the gateway's starting terminal ended, the other Hermes was still labelled through it;
  *Start again* ran `hermes --provider gemini --model … --resume local-<hex>` and it named its word.
  **Limits:** two Hermes at once in a core report nothing until one ends, and a gateway started from
  another core looks only in that core (`HC_SESSION` is its own).
  Also tried (2026-12-12), and no way either: the CLI's lease in `~/.hermes/runtime/active_sessions.json`
  names the CLI's own pid, which would lead to its terminal, but under the CLI's own session id
  (`20261212_135819_c539ef`), which `--resume` does not find ("Session not found"); the hooks carry
  only the gateway's `local-…` id (`session_id`, `extra.task_id`, `extra.turn_id`), and the database
  holds no row linking the two. The link lives only in the gateway's memory.
- **Reasonix** (built 2026-12-12, checked live with 2.61.0 on a free Gemini key through Google's
  OpenAI-compatible endpoint, a `[[providers]]` entry in `~/.reasonix/config.toml`: it is not
  DeepSeek-only). Hooks are `~/.reasonix/settings.json` (`%APPDATA%\reasonix` on Windows), each event a
  list of `{command, timeout}`; its gating hooks' own timeout (5 s) is below the reporter's
  `HookDeadline` (6 s), so each of Peguwire's sets `timeout` 10000 (`SetupPlans.ReasonixTimeoutMs`) and
  `UserPromptSubmit` is subscribed too. Live: `SessionStart` (`source`, `startup` on a resume as well),
  `UserPromptSubmit` and `Stop` (with `turn`), `SessionEnd` (`reason`); JSON carries `sessionId`, `cwd`,
  and its words (`prompt`, `lastAssistantText`), never read. No model or token counts. The id is
  `20261212-150158.198893509-gemini-3.5-flash-lite` (start time, then the model), not 32 hex digits;
  a planner's or subagent's `<id>:<role>` is ignored whole (`HookDialect.Reasonix`). Every hook it
  runs has `REASONIX_AGENT_CHILD=1`, and it runs Claude's `.claude/settings.json` hooks too, so the
  reporter drops any other agent's call made under that variable (as with Grok's). A hook runs in the
  agent's own terminal. *Start again* ran `reasonix --resume <id>` and it named its word.
- **Cline** (captured live 2026-12-12, `cline` 3.0.76): hooks are executables named after their event
  in `~/.cline/hooks/` (`TaskStart`, also `TaskStart.sh`; `TaskStart.peguwire` is not run). Each turn
  fires `TaskStart` (`hookName` `agent_start`) and `TaskComplete` (`agent_end`, with
  `turn.status`); `UserPromptSubmit` did not fire. JSON on stdin carries `taskId`
  (`conv_<ms>_<7 chars>`, one per run) and `sessionContext.rootSessionId` (`<13 digits>_<5 chars>`).
  `cline --id <rootSessionId>` resumes (named its word); `--id <taskId>` says `Unknown session`, and a
  resumed run keeps the `rootSessionId`. `TaskComplete` carries `turn.status` (`completed`); no
  token counts. Set-up writes `TaskComplete` as the main file and `TaskStart` as the companion, both
  scripts of Peguwire's own (`chmod 755`, refused on Windows). **A hook does not run in its terminal,
  as with Hermes:** the `cline` in a terminal is a client of a hub daemon (`.cline --cline-hub-daemon`)
  that the first Cline starts and every later one reuses, and the hub runs the hooks with its own
  environment (live, a Cline in `swtest2` t1v once reported onto `capt` t17, whose Cline had started
  the hub). **Built the same way as Hermes**, narrowed by the payload's `workspaceInfo.rootPath`: the
  terminal is the one whose foreground runs `cline` in that folder, and its state goes to that
  foreground's pts. **Checked live 2026-12-12:** two Clines in two folders, the hub started by the
  second, each turn labelled its own terminal; *Start again* ran `cline --id <rootSessionId>` and it
  named its word. **Limit:** two Clines in one folder report nothing while both run.
- **Crush:** offers only a `PreToolUse` hook (it sets `CRUSH_SESSION_ID`): no turn end to report.
- **Goose:** hooks come only from a plugin folder; hooks inline in `plugin.json`, or a `plugin.json`
  at the folder's root, are not read (both tried). Done with a second owned file (the table above).
  Goose has no flag for a first prompt in an interactive session, so a template's task cannot be
  given to it yet (its row says positional, which Goose would refuse).
- **Antigravity CLI** (built 2026-12-12, checked live with 1.5.29). Its Google sign-in refused the test
  account ("not eligible"), but a free Gemini API key works: `--settings '{"modelProvider":"gemini"}'`
  (for that session only, never saved) and a Flash model (`--model "Gemini 3.6 Flash (Low)"`; the
  default Gemini 3.1 Pro has no free quota). Global hooks are `~/.gemini/config/hooks.json`, an object
  of *named* hooks, each an object of events; `SessionStart`, `PreInvocation` (before every model call,
  `invocationNum` 0 first), `PostInvocation` and `Stop` list handlers `{type, command, timeout}`
  (seconds) directly, tool events through a `matcher`. Payloads carry `conversationId`,
  `rootConversationId` (a sub-conversation's differs: ignored), `modelName`, `lastUserInput` (never
  read), and `Stop` its `terminationReason` and `fullyIdle`. A hook's output is read as JSON; empty
  output is logged and passed over ("fail open"), so the reporter's silence costs nothing. Hooks run
  in the agent's own terminal with `ANTIGRAVITY_CONVERSATION_ID`, and `SessionStart` does not fire on a
  resume. Antigravity writes OSC 7501 itself (`app=antigravity`), so the reporter writes none, and it
  reports under that name, not its command `agy`: the app now takes a program its row names as the
  agent too (`MainViewModel.AgentProgram`). Set-up inserts a named hook `peguwire` (each handler
  `timeout` 10 s, above `HookDeadline`) and refuses a file whose `peguwire` is someone else's. It
  prints `agy --conversation=<id>` at exit; *Start again* ran `agy … --conversation <id>` and it named
  its word. A first run asks, in its terminal, to accept its terms (with data sharing unticked by
  default) and to trust the folder.
- **Warp Oz** (looked at 2026-12-12, `oz` 0.2026.12.09): not built. `oz agent run` takes a required
  `--prompt` and ends with the task, so there is no interactive session for *Start again* to bring
  back, and Warp's settings schema has no hooks for the reporter. The test account's free AI usage was
  already spent ("You're out of AI usage"), so no turn ran. Warp lists keys of one's own
  (`third_party_api_keys`), not tried. Out of scope unless Oz gains hooks and an interactive mode.
- **No payload fields known yet:** Amp, Codebuff.
- **No starting-prompt flag known yet:** most rows without an adapter.
- **Fixtures** for tests are real payloads and command lines with personal fields removed (Cursor's
  `user_email`, `transcript_path`, Reasonix's `lastAssistantText`).
- **Tests** to add beside `MainViewModelTests`, `AgentProgramTests`, `StartFreshTests` and
  `SetupPlansTests`: each row's id pattern (good and hostile ids), its resume shape, what it drops,
  and set-up for every new adapter.
- **Docs** when it ships: release note, guide pages 02 and 09, built.md.

## 6. Decisions (owner, 2026-12-11)

- **Every agent here is in scope, Reasonix included.** It is unmaintained, so its hook format will
  not change under us.
- **No resumable id: *Start again* does not start a new session.** For an agent with no recorded id
  the button is disabled and its tooltip says why; pressing it where one is offered anyway shows a
  message that the session cannot be resumed. A program that is not an agent starts again as today.
  Built (`MainViewModel.ResumesNothing`, `NotResumable`): an agent is a terminal that reported, or one
  with a command recorded, which only a reporting agent gets; checked live 2026-12-12 on an ended
  Hermes terminal (greyed out, tooltip) beside an OpenHands one (offered).
  Never fall back to `--continue`: with two sessions in one folder it opens the wrong one.
- **Free accounts only.** An agent with a free tier is checked live; one without ships on unit tests
  and recorded payloads, marked as not checked live, until a free way exists.
- **An agent whose resume is its own command is in scope** (Amp, Kiro, Goose): *Start again* types
  that command, shown word for word as today.
- **The resume command is built when the agent reports its session** (`RememberPrograms`, as today),
  not when *Start again* is pressed: it needs no new layout fields, so older viewers on the same core
  keep working. Sessions recorded before an upgrade do not resume.
- **Hermes:** Peguwire never approves its hooks for the person (`--accept-hooks`,
  `HERMES_ACCEPT_HOOKS`, `hooks_auto_accept`, `fail_closed` stay untouched). Settings › Agents reads
  `~/.hermes/shell-hooks-allowlist.json` through the core and says when the reporter's hooks are not
  approved yet, and how to approve them; until they are, *Start again* is disabled as above.
