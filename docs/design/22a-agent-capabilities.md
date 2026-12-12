# Terminal coding agents: observability capability matrix

> **Status:** research (2026-11-28), evidence for design [22](22-agent-observability.md), which is
> built. The cells are as researched then; what Peguwire reads from each agent today is in
> [built.md](../built.md#what-each-agent-reports). Adapters not built (Qwen Code, Antigravity, Cursor,
> Aider) are in [plan.md](../plan.md#agents). Hermes and Reasonix were added on 2026-12-11 for design
> [32](32-resuming-agents.md), which lists every agent's resume.

Research date: 2026-11-28. Purpose: what a desktop app (Peguwire) that watches agents running inside
Herdr Core (`hc`) terminals can learn about each agent, and at what cost (passive, launch-time, or
user config change).

Tags: **[D]** documented (source linked in the per-agent notes), **[V]** verified on this machine,
**[I]** inferred (from docs of a neighbouring feature, secondary sources or general behaviour),
**[?]** unknown / not found. Nothing below is from memory alone; where only secondary sources were
found the cell says [I].

Machine check (2026-11-28) [V]: Claude Code `2.1.332` installed; `hc 0.1.21`; Copilot CLI **not**
installed (only the VS Code `copilot` shim, which says so), though `~/.copilot/session-state/<uuid>/`
and `~/.copilot/session-store.db` exist; Codex, Gemini, OpenCode, Cursor, Aider not installed. GitHub
API was rate-limited, so release versions come from release pages/changelogs.

**Correction from a live probe (2026-11-28, Linux test machine, not signed in):** Copilot CLI
1.0.117 and Qwen Code 0.29.0 **do emit OSC 7501** (`app` `copilot` / `qwen-code`; Qwen reported
`blocked` with kind `auth` at sign-in). The "OSC 7501 [?]" cells below for those agents are
superseded. Codex 0.172.0, Gemini 0.71.1, OpenCode 1.19.6, Cursor 2026.11.22 and Aider 0.86.2
reported nothing before sign-in.

**Second correction (2026-11-29, signed in):** **Codex 0.172.0 emits OSC 7501** (`app=codex`:
working, `blocked`/`permission`, done) [V]. Its rollout files are plain JSONL (not zstd), and their
`token_count` events carry `model_context_window` and `rate_limits.primary`
(`used_percent`, `resets_at`, `window_minutes`) [V]. Codex hooks must be trusted in its own UI and run
without a controlling terminal; `notify` runs with one. Gemini 0.71.1 and OpenCode 1.19.6 still emit
no 7501 when signed in [V]. Details: design 22 §C, *VM verification*.

## 1. Matrix

Questions: 1 telemetry available · 2 how collected · 3 observe an already-running TUI · 4 special launch
needed · 5 context-window % · 6 token usage · 7 account limits + reset · 8 compaction events ·
9 operational state (working/blocked/permission/idle; OSC 7501 / OSC 9/777; Notification/Stop hook) ·
10 programmatic resume · 11 fresh session w/ structured context · 12 safe interruption · 13 remote
feasibility · 14 user config change needed · 15 undocumented/unstable reliance.

| Q | Claude Code | Codex CLI | Gemini CLI | Copilot CLI | OpenCode | Cursor CLI | Aider |
|---|---|---|---|---|---|---|---|
| 1 | Rich [D] | Rich [D] | Rich [D] | Rich [D] | Rich (server API) [D] | Medium [D] | Poor [D] |
| 2 | hooks (34 events), status-line cmd, OTel metrics+logs(+traces beta), stream-json (`-p`), transcript JSONL, OSC 7501, OSC 9;4 [D] | hooks (14 events), `notify` cmd, OTel logs+metrics, `exec --json`, `app-server` JSON-RPC, rollout JSONL [D] | hooks (11 events), OTel (+ GenAI semconv metrics), session files, ACP [D] | hooks (14 events), OTel (GenAI semconv), `--output-format json`, ACP, session-state dir [D][V dir] | shared local server: HTTP API + `/api/event` stream, plugins, ACP [D] | hooks (`~/.cursor/hooks.json`), `statusLine` cmd, `stream-json`, ACP [D] | analytics log file, chat-history markdown, `--notifications-command` [D] |
| 3 | Partly: transcript file tail [I]; hooks/status line only if configured before launch [D]; OSC 7501 passive [D][V obs.] | Partly: rollout tail [I]; app-server only if TUI was started with `--remote` [D] | Partly: session-file tail [I] | Partly: session-state tail [I] | **Yes** in v2: TUI is a client of a shared per-user server; any paired client can list/subscribe [D] | Partly: transcript path via hooks [D] | Only by tailing history files [I] |
| 4 | No for OSC/transcripts; OTel env must be set at launch [D] | No for rollouts; `--remote ws://` for app-server [D] | OTel via settings/env at launch [D] | OTel env at launch [D] | No (default shared server) [D] | No [I] | `--analytics-log`/`--notifications-command` at launch [D] |
| 5 | Yes: status line `context_window.used_percentage`, `context_window_size`, `current_usage` [D] | TUI item only [I]; app-server `thread/tokenUsage/updated` [D]; % not named in docs [?] | Footer only [I]; `chat_compression` tokens_before/after [D] | `/context` [D]; status-line item [I] | `session.usage.updated` [D]; window size field [?] | status-line `context_window.*` [I]; `preCompact` input has context usage [D] | No [?] |
| 6 | Yes: status line, OTel `claude_code.token.usage`, `api_request` event, transcript [D] | OTel `codex.api_request`/`sse_event` [D]; `PostModelRequest.token_usage` hook [D]; app-server [D] | OTel `gemini_cli.token.usage`, `gen_ai.client.token.usage` [D]; session files record tokens [D] | `/usage` [D]; OTel `gen_ai.usage.*` [D] | `session.usage.updated` [D] | stream-json per-turn tokens [D] | No [?] |
| 7 | Yes: `rate_limits.five_hour/seven_day.used_percentage` + `resets_at` (epoch s), subscribers only, since 2.1.80 [D] | app-server `account/rateLimits/read` + `account/rateLimits/updated` [D]; rollout `token_count` events carry limits [I]; `/status` [I] | No [?] | `footer.showQuota` [D]; `/usage` AI credits [D]; reset time [?] | `/api/experimental/usage/limits` (OpenCode Go/Console budgets) [D] | `/usage` included-usage meters [D]; programmatic [?] | No |
| 8 | `PreCompact` (1.0.48), `PostCompact` (2.1.76), `SessionStart` source=`compact`; matcher manual/auto [D] | `PreCompact`/`PostCompact` hooks; app-server `contextCompaction` item [D] | `PreCompress` hook (trigger auto/manual); OTel `gemini_cli.chat_compression` [D] | `preCompact` hook (notify-only) [D]; post [?] | `session.compaction.started/ended/failed` events [D] | `preCompact` hook (observe-only) [D] | No (history summarisation is silent) [I] |
| 9 | **OSC 7501** working/waiting/done (2.1.295+) [D][V obs.]; OSC 9;4 progress [D]; hooks `Notification` (`permission_prompt`, `idle_prompt`, ...), `Stop`, `PermissionRequest` [D] | OSC 9 or BEL on `agent-turn-complete`/`approval-requested` (TUI setting) [D]; hooks `Stop`, `PermissionRequest`, `Interrupt` [D]; app-server `thread/status/changed` [D]; OSC 7501 [?] | `Notification` hook (`ToolPermission`), `AfterAgent` [D]; OSC [?] | hooks `notification` (incl. `agent_idle`), `permissionRequest`, `agentStop` [D]; OSC [?] | `session.status`, `session.idle`, `permission.asked` [D] | `stop` hook (completed/aborted/error) [D]; desktop notify when done/blocked (Apr 2026) [D]; mechanism [?] | Bell / notification command when reply ready [D]; no blocked state [I] |
| 10 | `--resume <id>`, `-c/--continue`, `--fork-session`; JSONL at `<config>/projects/<cwd-slug>/<id>.jsonl` [D][V] | `codex resume [id] / --last`, `codex exec resume`; `~/.codex/sessions/` rollouts [D/I path] | `--resume [latest|n|uuid]`, `--list-sessions`; `~/.gemini/tmp/<hash>/chats/` [D] | `--resume`, `--continue`; `~/.copilot/session-state/` [D][V dir] | `--session`/`--continue` [?] in v2 docs; HTTP `POST /api/session/{id}/prompt` [D] | `--resume [chatId]`, `--continue`, `ls` [D]; storage path [?] | `--restore-chat-history` only (no ids) [D] |
| 11 | prompt arg, `-p`, `CLAUDE.md`, `--append-system-prompt` [D/I] | prompt arg, `AGENTS.md` [D/I] | `-p`/`-i`, `GEMINI.md` [I] | `-p`, `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md` [D] | `run "<prompt>"`, `AGENTS.md` [D/I] | prompt arg, `-p`, rules/`AGENTS.md` [I] | `-m/--message`, `--read CONVENTIONS.md` [D] |
| 12 | Ctrl+C interrupts running op; 2nd press on empty prompt exits; Esc stops [D] | Esc interrupts [I]; hook `Interrupt` [D]; app-server `turn/interrupt` [D] | Ctrl+C cancels request, quits on empty input; Esc dismisses [D] | Esc twice interrupts turn; Ctrl+C cancel, twice exits [D] | `POST /api/session/{id}/interrupt` [D] | Esc/Ctrl+C cancel [D partial] | Ctrl+C interrupts reply [I] |
| 13 | Fine; transcripts, hooks, status-line script all on that machine; OTel needs reachable collector [D/I] | Fine; app-server ws is loopback by default, unauthenticated if exposed [D] | Fine; OTel default `localhost:4317` [D] | Fine [I] | Server is per-user on that machine; reachable only via pairing/port [D/I] | Fine [I] | Fine [I] |
| 14 | None for OSC 7501; status line/hooks/OTel need settings [D] | None for OSC 9 (default `auto`); `notify`/hooks/otel need `config.toml` [D] | hooks/telemetry in `settings.json` [D] | hooks files / env [D] | None (v2 default); pairing for auth [D] | `hooks.json`, `cli-config.json` [D/I] | flags/`.aider.conf.yml` [D] |
| 15 | Transcript JSONL format undocumented [I]; OSC 7501 spec not public [?] | Rollout format undocumented, may be `.jsonl.zst` [I]; app-server ws "experimental and unsupported" [D] | Gemini CLI superseded by Antigravity CLI for free/Google One users (2026-06) [D] | ACP "public preview" [D] | Experimental endpoints (`/api/experimental/*`); v1->v2 API break [D] | statusLine schema undocumented [I]; `acp` "hidden" [D] | Markdown history scraping [I] |

Minor agents (brief):

| Agent | Key signals | Notes |
|---|---|---|
| Amp | `--execute --stream-json` (Claude-Code-compatible schema), `amp threads continue` [D] | Hooks/OTel [?]; ACP adapter third-party [I] |
| Goose | OTel via standard `OTEL_*` env [I, secondary mirrors]; `goose session -r` [I]; ACP [D list] | |
| Qwen Code | Status-line **command** (`/statusline`) [D]; OTel (`qwen-code.*` events) [D]; hooks reference exists [D link]; ACP [D list] | Gemini CLI fork; behaviour likely parallels Gemini [I] |
| Crush | Hooks widened in v0.99.0 (session, turn, permission, compaction) [D release notes, secondary]; `crush serve` client/server [I] | OTel/ACP [?] |
| pi | `--mode json` (JSONL events), `--mode rpc` (stdin/stdout), sessions `~/.pi/agent/sessions/` JSONL, `/compact` auto+manual [D]; ACP [D list] | Extensions can customise compaction [D] |
| Kiro CLI | Hooks (V3: `SessionStart`, `UserPromptSubmit`, `PreToolUse`, `PostToolUse`, `Stop`; `PreCompact`/`PostCompact` since 3.1.0) in `.kiro/hooks/`, `~/.kiro/hooks/` [D]; ACP [D list] | 2.x vs V3 config formats differ |
| Factory Droid | Hooks in `~/.factory/settings.json` (or `hooks.json`): `Notification`, `Stop`, `SubagentStop`, `UserPromptSubmit`, `PreCompact`, `SessionStart`, `SessionEnd`, tool hooks [D] | Claude-Code-shaped; ACP [D list] |
| Antigravity CLI (`agy`) | Successor to Gemini CLI (Google I/O 2026); keeps hooks (same JSON), skills, subagents, plugins [D blog] | ACP/OTel [?] |

## 2. Per-agent notes

### Claude Code (verified 2.1.332, latest per changelog 2.1.332)
Sources: <https://code.claude.com/docs/en/statusline>, <https://code.claude.com/docs/en/hooks>,
<https://code.claude.com/docs/en/monitoring-usage>, <https://code.claude.com/docs/en/interactive-mode>,
<https://github.com/anthropics/claude-code/blob/main/CHANGELOG.md> (downloaded and searched locally).

- **Status line stdin JSON** [D]: `model.id/display_name`, `cwd`, `workspace.{current_dir,project_dir,added_dirs,git_worktree,repo.*}`,
  `cost.{total_cost_usd,total_duration_ms,total_api_duration_ms,total_lines_added,total_lines_removed}`,
  `context_window.{total_input_tokens,total_output_tokens,context_window_size,used_percentage,remaining_percentage,current_usage}`,
  `exceeds_200k_tokens`, `fast_mode`, `effort.level`, `thinking.enabled`,
  `rate_limits.{five_hour,seven_day}.{used_percentage,resets_at}` (epoch seconds), `rate_limits.spend_limit.*` (gateway, 2.1.251+; USD fields 2.1.284+),
  `prompt_cache` (2.1.251+), `session_id`, `session_name`, `prompt_id`, `transcript_path`, `version`, `output_style.name`, `vim.mode`, `agent.name`, `pr.*`.
  - `used_percentage` = input + cache_creation + cache_read tokens of the last call / window; may be `null` early; `current_usage` null after `/compact` until next call.
  - `rate_limits` only for claude.ai Pro/Max/Ultra (or gateway with spend limit), only after first API response; each window may be absent; dropped once `resets_at` passes.
  - Status line re-runs on events, on `refreshInterval` (opt-in, min 1 s), and when a `resets_at` passes.
  - **Versions** (changelog): `current_usage` added **2.0.70**; `used_percentage`/`remaining_percentage` **2.1.6**; `rate_limits` (5 h / 7 d, `used_percentage`, `resets_at`) **2.1.80**; fix for cumulative-vs-current counts 2.1.132; stale post-reset % fix 2.1.243.
- **Hooks** [D]: 34 events: `SessionStart, Setup, UserPromptSubmit, UserPromptExpansion, PreSkillShellCommand, PreToolUse, PermissionRequest, PermissionDenied, PostToolUse, PostToolUseFailure, PostToolBatch, Notification, MessageDisplay, SubagentStart, SubagentStop, TaskCreated, TaskCompleted, Stop, StopFailure, TeammateIdle, InstructionsLoaded, ConfigChange, CwdChanged, DirectoryAdded, FileChanged, WorktreeCreate, WorktreeRemove, PreCompact, PostCompact, PreModelSwitch, PostModelSwitch, Elicitation, ElicitationResult, SessionEnd`.
  - Common stdin: `session_id, prompt_id, transcript_path, cwd, scratchpad_dir (2.1.257+), permission_mode, effort.level, hook_event_name`, plus `agent_id/agent_type` in subagents, `tool_name/tool_input/tool_use_id` on tool events.
  - `Notification` matcher `notification_type`: `permission_prompt, idle_prompt, auth_success, auth_storage_failure, elicitation_dialog, elicitation_url_dialog, elicitation_complete, elicitation_response, agent_needs_input, agent_completed, quota_auto_resume_fired, quota_auto_resume_stale, quota_auto_resume_disabled, plugin_notification`.
  - `PreCompact`/`PostCompact` matcher `manual|auto`; PreCompact can block (exit 2 / `decision:block`, 2.1.105). `SessionStart` source `startup|resume|clear|compact|fork`. `Stop` has `last_assistant_message`; `StopFailure` matchers `rate_limit, authentication_failed, billing_error, server_error, unknown`.
  - Versions: PreCompact 1.0.48, SessionEnd 1.0.85, Notification matchers 2.0.37, PostCompact 2.1.76.
- **OpenTelemetry** [D]: `CLAUDE_CODE_ENABLE_TELEMETRY=1`, `OTEL_METRICS_EXPORTER`, `OTEL_LOGS_EXPORTER`, `OTEL_EXPORTER_OTLP_PROTOCOL/ENDPOINT/HEADERS`; read **at startup**; project settings cannot enable it. Metrics: `claude_code.session.count, token.usage (type input/output/cacheRead/cacheCreation), cost.usage, active_time.total, lines_of_code.count, commit.count, pull_request.count, code_edit_tool.decision`. Events: `claude_code.user_prompt, assistant_response, tool_result, tool_decision, api_request (tokens, cost), api_error, api_refusal, safety_event, ...`; `session.id` on all. Beta traces carry GenAI semconv attributes (`gen_ai.conversation.id` etc.). No context-%, rate-limit or compaction metric found in OTel [?].
- **Operational state**: OSC 7501 "Program Status Protocol" added **2.1.295** ("terminals that implement it can show whether Claude Code is working, waiting on you, or done"); improved 2.1.326 (background tasks listed; trust prompt reported as waiting). OSC 9;4 progress bar (setting since 2.0.56). Herdr Core reports it as `Terminal.Status` (the HerdrNet package exposes it) [V obs. by user].
- **Resume**: `--resume <id>`, `-c/--continue`, `--fork-session`, `--from-pr`; background sessions: `claude agents`, `claude attach <name>`, `claude logs <name>` [D changelog, CLI help V]. Transcripts: `<CLAUDE_CONFIG_DIR or ~/.claude>/projects/<cwd-slug>/<session>.jsonl` [V on this machine; format not a public contract].
- **Interrupt**: Ctrl+C interrupts a running operation; on empty idle prompt first press clears, second exits; Ctrl+D double-press exits [D].
- **Remote**: Remote Control (`--remote-control`) exists but is Anthropic-cloud mediated [D]; not needed for a terminal watcher.

### OpenAI Codex CLI (latest stable 0.172.0, 2026-11-24)
Sources: <https://github.com/openai/codex/releases>, <https://learn.chatgpt.com/docs/hooks>,
<https://learn.chatgpt.com/docs/app-server>, <https://learn.chatgpt.com/docs/config-file/config-advanced>
(developers.openai.com/codex/* now 308-redirects there), <https://developers.openai.com/codex/cli/reference>.

- **Hooks** [D], enabled by default (`[features] hooks=false` disables; `codex_hooks` deprecated alias), in `~/.codex/hooks.json`, `.codex/hooks.json` (trusted projects), `[hooks]` in `config.toml`, system/managed; must be trusted via `/hooks`. Events: `SessionStart, SessionEnd, SubagentStart, PreToolUse, PermissionRequest, PostToolUse, PreModelRequest, PostModelRequest, PreCompact, PostCompact, UserPromptSubmit, SubagentStop, Stop, Interrupt`. Common stdin: `session_id, transcript_path, cwd, hook_event_name, model`; `PostModelRequest` adds `token_usage`; `PreCompact/PostCompact` add `trigger` manual|auto. No Notification event; `PermissionRequest` covers "waiting on approval".
- **notify** [D]: `notify = ["cmd", ...]`, one JSON arg, only `agent-turn-complete` (`type, thread-id, turn-id, cwd, input-messages, last-assistant-message`).
- **TUI notifications** [D]: `tui.notifications` (e.g. `agent-turn-complete`, `approval-requested`), `tui.notification_method = auto|osc9|bel` (auto prefers OSC 9), `tui.notification_condition = unfocused|always`. Default condition is unfocused, so a multiplexer pane may or may not count as focused [I].
- **OTel** [D]: `[otel] exporter = none|otlp-http|otlp-grpc`, `log_user_prompt`, `environment`; events `codex.conversation_starts, codex.api_request, codex.sse_event, codex.user_prompt, codex.agent_response, codex.tool_decision, codex.tool_result, ...`; metrics incl. `.duration_ms` histograms.
- **app-server** [D]: `codex app-server` (stdio JSONL JSON-RPC; `--listen ws://...` experimental/unsupported; unix socket). `codex --remote ws://...` runs the TUI against it. Methods `thread/start|resume|fork|read|list`, `turn/start|steer|interrupt`, `thread/compact/start`; notifications `turn/started|completed`, `item/*`, `thread/status/changed`, `thread/tokenUsage/updated`; `account/rateLimits/read` + `account/rateLimits/updated`; `account/usage/read`; compaction as `contextCompaction` item (old `thread/compacted` deprecated); approvals `item/permissions/requestApproval`. No documented way to attach to a TUI that was not started with `--remote` [D absence].
- **Sessions** [I secondary]: rollouts under `~/.codex/sessions/` by date (possibly `.jsonl.zst`); `token_count` events include rate-limit snapshots (used by third-party tools such as abtop). `codex resume [--last]`, `codex exec resume <id>|--last [--all]` [D]. `codex exec --json` JSONL events `thread.started, turn.started, turn.completed, turn.failed, item.*` [D].
- **Status line**: built-in items picked with `/statusline` (`tui.status_line`); custom command status lines only "exposed in /experimental" in 0.172.0 [D release note]; item names vary by version [I].

### Gemini CLI (and Antigravity CLI)
Sources: <https://geminicli.com/docs/hooks/>, <https://geminicli.com/docs/hooks/reference/>,
<https://geminicli.com/docs/cli/telemetry/>, <https://geminicli.com/docs/cli/session-management/>,
<https://geminicli.com/docs/cli/acp-mode/>, <https://geminicli.com/docs/reference/keyboard-shortcuts>,
<https://developers.googleblog.com/an-important-update-transitioning-gemini-cli-to-antigravity-cli/>.

- **Status**: Google moved Gemini CLI users to **Antigravity CLI (`agy`)**; docs say Gemini CLI was replaced for unpaid and Google One users on 2026-06-18; it remains usable with paid API keys. Antigravity keeps hooks (same JSON), skills, subagents, plugins; ACP/OTel for `agy` not found [?].
- **Hooks** [D]: `SessionStart, SessionEnd, BeforeAgent, AfterAgent, BeforeModel, AfterModel, BeforeToolSelection, BeforeTool, AfterTool, PreCompress, Notification` in `settings.json` (project/user/system/extensions). Stdin `session_id, transcript_path, cwd, hook_event_name, timestamp`; `Notification` type `ToolPermission`; `PreCompress.trigger` auto|manual; `AfterAgent` has `prompt_response`.
- **Telemetry** [D]: `telemetry.{enabled,target,otlpEndpoint,otlpProtocol,outfile,logPrompts}` or `GEMINI_TELEMETRY_*` env. Metrics `gemini_cli.token.usage`, `gemini_cli.chat_compression`, `gemini_cli.api.request.*`, `gen_ai.client.token.usage`, `gen_ai.client.operation.duration`; log events `gemini_cli.api_response`, `gemini_cli.chat_compression (tokens_before, tokens_after)`, `gemini_cli.hook_call`, ...
- **Sessions** [D]: auto-saved in `~/.gemini/tmp/<project_hash>/chats/` with token usage; `gemini --resume [latest|index|uuid]`, `--list-sessions`, `/resume`, `/resume save <tag>`.
- **ACP** [D]: `gemini --acp` (stdio JSON-RPC); Gemini CLI was ACP's first reference implementation (Zed, 2025-08).
- **Interrupt** [D]: Ctrl+C cancels current request or quits on empty input; Esc dismisses/cancels focus.
- Quota/limits and context % programmatic surface not found [?].

### GitHub Copilot CLI
Sources: <https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-hooks-reference>,
<https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference>,
<https://docs.github.com/en/copilot/reference/enterprise-administrators/opentelemetry-reference>,
<https://docs.github.com/en/copilot/reference/copilot-cli-reference/acp-server>,
<https://github.blog/changelog/2026-01-28-acp-support-in-copilot-cli-is-now-in-public-preview/>.

- **Hooks** [D]: `sessionStart, sessionEnd, userPromptSubmitted, userPromptTransformed, preToolUse, postToolUse, postToolUseFailure, permissionRequest (CLI only), agentStop, subagentStart, subagentStop, errorOccurred, preCompact, notification (CLI only)`; PascalCase VS Code aliases accepted. Idle = notification type `agent_idle`. `preCompact` has `trigger` manual|auto and `transcriptPath`, notify-only. Locations: `.github/hooks/*.json`, `~/.copilot/hooks/*.json`, inline in `~/.copilot/settings.json`, **and `.claude/settings.json`** in the repo, policy dirs, plugins.
- **OTel** [D]: `COPILOT_OTEL_ENABLED`, `COPILOT_OTEL_EXPORTER_TYPE`, `COPILOT_OTEL_FILE_EXPORTER_PATH` (JSON lines to a file), `COPILOT_OTEL_CAPTURE_CONTENT`, or standard `OTEL_EXPORTER_OTLP_*`. Follows GenAI semconv (`gen_ai.usage.input_tokens`, `gen_ai.usage.cache_read.input_tokens`, `gen_ai.conversation.id`, ...) plus `github.copilot.cost`, `github.copilot.nano_aiu`, `github.copilot.turn_count`.
- **CLI** [D]: `--resume`, `--continue`, `-p`, `--output-format json` (JSONL), `--acp` (stdio or TCP), `/compact`, `/context`, `/usage` (per-model tokens, AI credits), `/statusline`/`/footer` (item picker), `copilot config footer.showQuota`. Esc twice interrupts a turn; Ctrl+C cancels, twice exits. Instructions: `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`, `~/.copilot/copilot-instructions.md`.
- **On disk** [V]: `~/.copilot/session-state/<uuid>/` (contains `inuse.<pid>.lock` while a session is live), `~/.copilot/session-store.db`, `~/.copilot/logs/process-*.log`. The lock-file-with-PID is a cheap liveness signal [I].

### OpenCode
Sources: <https://opencode.ai/docs/cli/>, <https://opencode.ai/docs/server/> (OpenAPI 3.1 at `/docs/openapi.json`),
<https://opencode.ai/docs/plugins/>, <https://opencode.ai/docs/cli/acp/>, v1 docs under <https://opencode.ai/v1/docs/>.

- **v2 architecture** [D]: "By default, OpenCode discovers or starts one shared background server for your user account. Every local OpenCode client connects to that server, which owns sessions, configuration, integrations, permissions, and tool execution." `--standalone` = private server, `--server <url>` = specific server; `opencode service set disabled true` turns the shared service off.
- **API** [D]: `GET /api/session`, `GET /api/session/active`, `POST /api/session/{id}/prompt|interrupt|fork|compact`, `POST /api/experimental/session/{id}/wait` (until idle), `GET /api/experimental/session/{id}/log?follow=true`, `GET /api/event` (volatile stream) with types `session.status, session.idle, session.usage.updated, session.step.*, session.compaction.started|delta|ended|failed, permission.asked|replied, ...`; `GET /api/experimental/usage/limits`. Auth by pairing (`POST /api/pair`, `/auth/connect/{code}`).
- **ACP** [D]: `opencode acp` (client spawns it; stdio NDJSON, ACP v1).
- This is the only major agent where an external process can observe and drive a session that a human is using in the TUI, without launching the TUI specially [D]. Caveat: v1 and v2 APIs differ; `experimental` paths may change.

### Cursor CLI (`agent`, formerly `cursor-agent`; latest seen v2026.11.19)
Sources: <https://cursor.com/docs/cli/changelog>, <https://cursor.com/docs/cli/reference/parameters>,
<https://cursor.com/docs/cli/reference/output-format>, <https://cursor.com/docs/cli/acp>, <https://cursor.com/docs/hooks>,
forum report on statusLine: <https://forum.cursor.com/t/cursor-cli-custom-statusline-replaces-native-footer-and-cannot-preserve-auto-review-state/166364>.

- `--resume [chatId]`, `--continue`, `ls`, `resume`, `-p --output-format text|json|stream-json` (per-turn token totals since Feb 2026), `acp` (hidden; stdio JSON-RPC) [D].
- Hooks (`~/.cursor/hooks.json`, `.cursor/hooks.json`): `sessionStart, sessionEnd, preToolUse, postToolUse, ..., beforeSubmitPrompt, preCompact (observe-only; includes context usage), stop (status completed|aborted|error), afterAgentResponse, ...`; common input includes `conversation_id`, `transcript_path` **and `user_email`** (do not log it). Docs do not state which hooks fire in the CLI [?].
- `statusLine` command (Apr 2026) [D changelog]; config in `~/.cursor/cli-config.json` and a Claude-Code-like `context_window` payload [I secondary]; replaces native footer [I forum].
- "Get notified when a turn finishes or the agent is blocked on you" (Apr 2026) [D]; mechanism (OSC 9/777/bell) [?]. `/usage` included-usage meters (v2026.07.13) [D]; `/context` (v2026.06.09) [D].

### Aider
Source: <https://aider.chat/docs/config/options.html>.
`--notifications` (bell when reply ready) / `--notifications-command`; `--chat-history-file` (`.aider.chat.history.md`), `--input-history-file`, `--llm-history-file`, `--restore-chat-history`; `--analytics-log <file>`; `-m/--message`, `--message-file`, `--load`, `--read`. No hooks, OTel, JSON output, session ids or limits found [?]. The weakest candidate for structured observation.

### Hermes Agent (Nous Research; 1.0.2, tag v2026.9.24; added 2026-12-11)
Sources: the repo at github.com/NousResearch/hermes-agent (main, 2026-12-11):
`apps/docs/content/en/user-guide/features/hooks.md`, `user-guide/cli.mdx`, `user-guide/sessions.mdx`,
`user-guide/configuration.mdx`, `reference/cli-commands.md`, `hermes_cli/terminal_notify.py`,
`ui-tui/src/lib/programStatus.ts`.

- **Shell hooks** [D]: a `hooks:` block in `~/.hermes/config.yaml`, `event: [{matcher, command, timeout,
  fail_closed}]`, run in the CLI, TUI, desktop app and gateway. Three other systems (Python plugin
  hooks, gateway `HOOK.yaml`, signed HTTP webhooks) need nothing an outside tool can use.
- **Approval** [D]: each event and command pair is approved once, in
  `~/.hermes/shell-hooks-allowlist.json`. `--accept-hooks`, `HERMES_ACCEPT_HOOKS=1` or
  `hooks_auto_accept: true` approve up front. The gateway never asks, so it skips any hook not yet
  approved.
- **Events** [D]:
  - session: `on_session_start` (first turn only), `on_session_open` (`reason` create or resume),
    `on_session_finalize`;
  - turn: `pre_llm_call` (turn starts), `post_llm_call` (successful turns only), `on_session_end`
    (every turn's end, `completed`/`interrupted`);
  - blocked: `pre_approval_request`, `post_approval_response`, `on_human_input_request`/`_resolved`;
  - compaction: `post_compaction`.
- **Payload** [D]: JSON on stdin, `{"hook_event_name", "tool_name", "tool_input", "session_id", "cwd",
  "profile", "extra"}`; the hook runs with the agent's `HERMES_HOME`.
- **Output** [D]: stdout is parsed as JSON. `pre_llm_call` may return `{"context": …}`, which goes
  into the turn, and `pre_tool_call` may block or change a call.
- **Timing** [D]: timeout 60 s by default, at most 300. A hook fails open (errors and timeouts are
  logged, the agent goes on). The agent waits for each hook up to its timeout [I].
- **Sessions** [D]: ids like `20260225_143052_a1b2c3`, in SQLite `~/.hermes/state.db` with the model,
  input and output tokens, times and the parent id. Cost: only `hermes insights` estimates and
  `sessions prune --max-cost` [I].
- **Resume** [D]: `--resume <id|title|latest>`/`-r`, `--continue [name]`/`-c`; `hermes chat -q "…"`
  seeds an interactive session.
- **OSC 7501** [D, source]: emits it on its own, on by default (`display.program_status: true`):
  `state=idle|working|done|blocked|error`, `app=hermes`, `kind=permission|question|auth`, `msg`
  base64, and `state=clear` on exit; no session id. Also OSC 7577 (a resume command, needs
  `OSC7577_TOKEN`), OSC 9 and OSC 777 (Warp's, carrying `session_id`).
- Install: `curl -fsSL https://hermes-agent.nousresearch.com/install.sh | bash`; it takes about 3 GB.

### Reasonix (DeepSeek; 2.61.0; added 2026-12-11)
Sources: the repo at github.com/esengine/DeepSeek-Reasonix (main-v2, 2026-11-02):
`internal/hook/hook.go`, `internal/hook/runner.go`, `internal/session/store.go`, `docs/CLI.md`,
`docs/CONFIG_PATHS.md`, `docs/GUIDE.md`, `docs/USAGE_CATALOG.md`, `reasonix.example.toml`.
**Unmaintained since 2026-11-12** (its README); 2.61.0 is the last release.

- **Shell hooks** [D, source]: `settings.json` in `~/.reasonix` and `<project>/.reasonix`,
  `{"hooks": {"Stop": [{"match", "command", "timeout" (ms), "env"}]}}`. Claude's
  `.claude/settings.json` hooks are imported too. `reasonix hook list --json` lists them.
- **Events** [source]: `SessionStart` (new, resumed or `/new`), `UserPromptSubmit`, `Stop`,
  `StopFailure`, `PermissionRequest`, `Notification` (an approval waiting), `PreCompact`,
  `SessionEnd`; also `PreToolUse`, `PostToolUse`, `PostToolUseFailure`, `PostLLMCall`,
  `SubagentStop`.
- **Payload** [source]: JSON on stdin, `{"event", "sessionId", "cwd", "lastAssistantText", "turn", …}`:
  `sessionId` in camelCase, `session_id` for imported Claude hooks. Planner and subagent sessions
  arrive as `<id>:<role>`.
- **Output** [D]: exit 2 blocks, only on `PreToolUse` and `UserPromptSubmit`. Stdout is shown to the
  person; on `SessionStart` it goes into the next turn, on `PreCompact` into the summary, on
  `PostLLMCall` it replaces the stored reasoning.
- **Timing** [source]: hooks run synchronously; 5 s timeout on gating events, 30 s on the rest.
- **Sessions** [D]: under `~/.reasonix/sessions/`; new ids are 32 hex characters [I, from
  `randomID`]. Usage is in daily JSONL statistics and `<cache>/usage-catalog/v1.sqlite`, by model and
  provider; whether the session files hold it too [?].
- **Resume** [D]: `--resume <id|path|title>`/`-r` (bare: a picker), `--continue`/`-c`, `--copy` (a
  writable copy). The starting prompt is positional [I]; one-shot is `reasonix run`.
- **OSC 7501**: none found; only OSC 11 and OSC 1337 [source].
- Install: `npm i -g reasonix`.

### Minor agents
- **Amp**: <https://ampcode.com/docs/cli/streaming-json> — `--execute --stream-json` (Claude Code compatible), `--stream-json-input`, `amp threads continue`.
- **Goose**: OTel via standard env (secondary: <https://mintlify.com/block/goose/advanced/telemetry>), `goose session -r` (secondary). In ACP list.
- **Qwen Code**: <https://qwenlm.github.io/qwen-code-docs/en/users/features/status-line/> (command status line, 5 s timeout), <https://qwenlm.github.io/qwen-code-docs/en/developers/development/telemetry/>, hooks reference <https://qwenlm.github.io/qwen-code-docs/1.x/en/users/hooks-reference/>.
- **Crush**: v0.99.0 release notes (via <https://newreleases.io/project/github/charmbracelet/crush/release/v0.99.0>) — hooks for sessions, turns, permissions, compaction "lined up with Claude Code".
- **pi**: <https://unpkg.com/@earendil-works/pi-coding-agent@0.83.0/README.md> — `--mode json|rpc`, sessions `~/.pi/agent/sessions/`.
- **Kiro CLI**: <https://kiro.dev/docs/cli/v3/hooks>, <https://kiro.dev/docs/hooks/types/> — V3 hooks, PreCompact/PostCompact since 3.1.0.
- **Factory Droid**: <https://docs.factory.ai/reference/hooks-reference> — Claude-Code-shaped hooks incl. Notification, Stop, PreCompact.

## 3. ACP and OpenTelemetry

**ACP** (<https://agentclientprotocol.com>):
- Transport: stdio is the only defined transport, and "the client launches the agent as a subprocess" (<https://agentclientprotocol.com/protocol/transports>); Streamable HTTP remote transport is still an RFD. Some agents add their own (Copilot `--acp` TCP mode).
- **Attaching to an existing interactive TUI session: not supported** [D by absence]. The spec, transports page and overview describe only client-spawned agents; the ACP process is a separate, headless instance, not the TUI the human is typing in. `session/load` (capability `loadSession`) and the now-stable `session/list` can reopen a *stored* session in the ACP process, not share a live one [D].
- Useful stable pieces: `usage_update` session notification (context `used` + `size`, optional cost) stabilised 2026-06-05 (<https://agentclientprotocol.com/announcements/session-usage-stabilized>); compaction notifications `compaction_update`/`compaction_summary_chunk` in Preview (<https://agentclientprotocol.com/rfds/session-compaction>); quotas/limits only a draft RFD (PR #2316).
- Implementers (list at <https://agentclientprotocol.com/get-started/agents>, 52 entries) include Claude Agent (adapter), Codex CLI, Cursor, Factory Droid, Gemini CLI, GitHub Copilot, Goose, Kiro CLI, OpenCode, Pi, Qwen Code, Mistral Vibe, Kimi CLI, Junie, OpenHands, Cline. Aider, Amp (native) and Crush are not listed.

**OpenTelemetry GenAI semantic conventions**:
- Status **Development** (not stable) for all `gen_ai.*` spans, metrics, events and agent spans; the conventions moved to a separate repo, `open-telemetry/semantic-conventions-genai`, in mid-2026 (core semconv v1.42.0), which had no release yet (<https://github.com/open-telemetry/semantic-conventions-genai>, <https://opentelemetry.io/docs/specs/semconv/gen-ai/>; secondary analyses dated July–August 2026).
- Adoption: Copilot CLI (`gen_ai.usage.*`), Gemini CLI (`gen_ai.client.token.usage`, `gen_ai.client.operation.duration`), Claude Code (GenAI attributes on beta trace spans). Codex and Claude Code metrics use their own namespaces. Treat attribute names as unstable; key on vendor names where they exist.
- Every agent needs OTel enabled at **launch** (env or settings), and an OTLP receiver. A desktop app could run a local OTLP/HTTP receiver, but it gets data only from agents the user configured to send there.

## 4. What this means for a terminal-watching app

**Passive (works on a TUI the user started any way, no config change):**
- **Claude Code**: OSC 7501 status (working / waiting on you / done) straight through `hc` — the only agent confirmed to emit it; OSC 9;4 progress too. Transcript JSONL path is predictable (`<config>/projects/<slug>/<id>.jsonl`) and can be tailed for tokens and compaction markers, but the format is undocumented.
- **Codex**: OSC 9 (or BEL) on turn-complete / approval-requested, but by default only when "unfocused", and the content is a plain notification, not a state machine. Rollout files under `~/.codex/sessions/` (tailable; include token and rate-limit snapshots per secondary sources; undocumented, maybe zstd).
- **Gemini / Copilot / pi**: session files on disk (Gemini `~/.gemini/tmp/<hash>/chats/`, Copilot `~/.copilot/session-state/<uuid>/` with a PID lock file, pi `~/.pi/agent/sessions/`). Mapping a terminal to a session file needs the cwd and process start time, which is inference.
- **OpenCode v2**: the strongest passive source: the shared per-user server exposes sessions, `session.status/idle`, `permission.asked`, `session.usage.updated` and compaction events over HTTP to any paired client. Needs one pairing step, not a launch change.
- **Aider / Cursor**: bell or desktop notification at most.

**Needs a user config change (once, persistent), still no special launch:**
- **Hooks** give the best cross-agent state model: Claude Code, Codex, Copilot, Gemini, Cursor, Kiro, Droid, Crush and Qwen all have SessionStart / Stop / PreCompact-style events, and most have a permission or notification event. A single tiny hook command that writes JSON to a local socket or file, keyed by `session_id` + `cwd` (+ the `hc` terminal id from an env var inherited from the pane), would give working/permission/idle/compaction for most agents. Copilot even reads `.claude/settings.json` hooks.
- **Status-line command** (Claude Code, Cursor, Qwen Code): the *only* documented source of context-window % for Claude Code, and of 5 h / 7 d limits with `resets_at`. Requires `statusLine` in settings; must keep printing the user's own status line (wrap, don't replace).
- **Codex `notify`** / `tui.notification_condition = "always"`: makes turn-complete reliable.

**Needs launch-time integration (env vars or a different launch command):**
- **OTel** for every agent (Claude Code, Codex, Gemini, Copilot, Goose, Qwen): tokens and cost, plus Codex/Claude API-level events; not context % or limits for most. Env must be present when the agent starts, so Peguwire would have to set it in the pane environment it creates via `hc`.
- **Codex app-server** with `codex --remote` (the only route to `thread/tokenUsage/updated` and `account/rateLimits/updated` live), **ACP** (headless, separate process; not the TUI), and `-p/--print` stream-json modes. These replace the human-facing TUI rather than observing it, so they suit "Peguwire-launched agents", not "watch what the user is running".

**Limits and reset times** are available programmatically only from Claude Code (status line, subscribers only), Codex (app-server, or rollout snapshots [I]), OpenCode (its own Go/Console budgets) and partially Copilot/Cursor (UI only). Gemini, Aider: none found.

**Remote machines**: every mechanism above is local to the machine running the agent (transcripts, hook commands, status-line script, OpenCode server on loopback, OTel exporter targets). Over a remote `hc`, OSC 7501 / OSC 9 arrive through the terminal stream for free; everything else needs a helper or the hook to forward to the watching app (e.g. writing to a file the multiplexer can relay, or an OTLP endpoint reachable from that host).

**Instability to plan for**: transcript/rollout formats are undocumented; OSC 7501 has no public spec beyond the Claude Code changelog (none found by web search); Codex ws transport and OpenCode `/api/experimental/*` are explicitly unstable; GenAI semconv is Development; Gemini CLI is being superseded by Antigravity CLI; Cursor's statusLine schema is undocumented.
