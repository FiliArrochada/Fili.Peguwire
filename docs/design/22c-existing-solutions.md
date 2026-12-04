# Agent observability and session continuity: existing solutions

> **Status:** research (2026-11-28), a survey for design [22](22-agent-observability.md), which is
> built. Star counts, licences and versions are as of that day; nothing listed here was adopted as a
> dependency.

Survey date: 2026-11-28. Scope: tools that overlap with a planned observability and session-continuity feature in a desktop client for herdr-core (`hc`), where coding agents run in persistent terminals and report state through OSC 7501.

How the facts were gathered: GitHub API (stars, licence, last push, latest release) for the repos it answered before its unauthenticated rate limit ran out; after that, the repo pages, the projects' docs and web search. "unverified" marks anything taken from a secondary source or not visible on the primary page. Star counts are rounded and were taken on 2026-11-28.

Verdict key:
- **reuse**: use it directly.
- **optional**: optional integration (detect it, read its output, coexist with it).
- **extend**: build on it.
- **inspiration**: ideas only, no code.
- **reject**: not useful for this app.

Copyleft (GPL/AGPL), source-available (ELv2, BSL, Commons Clause) and unlicensed repos are capped at **inspiration**.

## Summary table

| Name | Category | License | Last activity | Verdict |
|---|---|---|---|---|
| Claude Code built-ins (statusline JSON, hooks, OTel, transcripts) | Data source | proprietary CLI, documented interfaces | current | **reuse**: these are the primary data sources |
| herdr (TUI), herdrdev/herdr (formerly ogulcancelik/herdr) | Agent multiplexer, sibling of hc | Apache-2.0 | active (~53k stars) | **extend**: borrow its integration model (Apache, attribution needed) |
| herdr-core (`hc`) | Runtime | Apache-2.0 | push 2026-11-27, no GitHub releases (~970 stars) | base platform |
| herdrm | macOS client for herdr | no licence shown | fork, 0 stars | **inspiration** |
| Ralph for Claude Code (frankbria/ralph-claude-code) | Autonomous loop | MIT | v0.11.5 (date unverified), ~9.7k stars | **inspiration**: circuit breaker, rate-limit detection |
| ralph-loop plugin (anthropics/claude-plugins-official) | Stop-hook loop | licence file present, type unverified | maintained by Anthropic | **optional**: detect and show the loop |
| GSD, get-shit-done (archived 2026-06-26) → open-gsd/gsd-core | Spec/context framework | MIT | gsd-core active (~11.9k stars) | **inspiration**: STATE.md handoff |
| claude-mem (thedotmack) | Memory via hooks | Apache-2.0 | v17.0.2, 2026-11-26 (~120k stars) | **optional**: coexist; never a dependency |
| ccusage | Usage/cost CLI | MIT | v20.1.2, 2026-11-25 (~19.6k stars) | **inspiration** (optional `--json` shell-out) |
| Claude-Code-Usage-Monitor | Usage TUI (Python) | MIT | v4.0.0, 2026-06-27 (~8.8k stars) | **inspiration**: P90 limits, burn rate |
| ccstatusline (sirmalloc) | Statusline | MIT | v2.2.34, 2026-11-06 (~13.7k stars) | **inspiration** and coexistence |
| claude-hud (jarrodwatts) | Statusline plugin | MIT | active (~29k stars) | **inspiration** |
| abtop (graykode) | "btop for agents" TUI | MIT | 0.5.5 (date unverified) | **inspiration**: closest feature overlap |
| CodexBar (steipete) | Usage menu bar app | MIT | active (~23k stars) | **inspiration**: quota sources |
| claude-code-otel (ColeMurray) | OTel → Prometheus/Loki/Grafana | MIT | last push 2025-06-17 | **inspiration** (dormant) |
| Claude Squad (smtg-ai) | tmux + worktree multiplexer | **AGPL-3.0** | v1.0.20, 2026-08-20 (~8.9k stars) | **inspiration** only |
| Conductor (conductor.build) | Mac parallel agents | closed source | 0.101.0 (date unverified) | **inspiration** |
| Crystal (stravu) → Nimbalyst | Desktop worktree manager | MIT / MIT | Crystal deprecated Feb 2026; Nimbalyst active (~2.1k stars) | **inspiration** |
| vibe-kanban (BloopAI) | Kanban + agents | Apache-2.0 | company shut down 2026-04-10; community-maintained | **inspiration** |
| uzi (devflowinc) | Parallel agents CLI | MIT | v0.0.2, 2025-06-03, dormant | **reject** |
| Sculptor (imbue-ai) | Parallel agents desktop | MIT | v0.50.0, 2026-11-16 | **inspiration** |
| Agent Deck (asheshgoplani) | tmux TUI session manager | MIT | v1.16.41, 2026-11-28 (~1.3k stars) | **inspiration** |
| ccmanager (kbwo) | Session/worktree TUI | MIT | active (~1.3k stars) | **inspiration** |
| cmux (manaflow-ai) | Ghostty-based macOS terminal | **GPL-3.0+** app, BSL server | v0.65.2.2, 2026-10-27 (~29k stars) | **inspiration** only |
| Superset → Paradev (ParadevAI/Paradev) | Desktop multi-agent workspace | MIT | desktop-v2.0.12, 2026-11-25 (~17k stars) | **inspiration** |
| Omnara | Now a managed-agents platform | Apache-2.0 | 2026-11-26 | **reject** (pivoted away) |
| Happy (slopus/happy) | Mobile/remote CLI wrapper + relay | MIT | cli-1.2.5, 2026-09-22 (~25k stars) | **inspiration** |
| VibeTunnel (amantus-ai) | Browser terminal forwarding | MIT | last push 2026-08-05 (~4.7k stars) | **inspiration** |
| Langfuse | LLM observability | MIT except `ee/` | v4.88.0, 2026-11-26 (~38k stars) | **optional** export target only |
| Arize Phoenix | LLM observability | **ELv2** (source-available) | v22.1.0, 2026-11-26 | **reject** as dependency |
| OpenLIT | OTel LLM observability | Apache-2.0 | 2.2.0, 2026-11-19 | **optional**: coexist with its hooks |
| Helicone | LLM proxy/gateway | Apache-2.0 | acquired by Mintlify 2026-03-03, maintenance mode | **reject** |
| AgentOps | Python agent SDK | MIT | last release 0.4.21, 2025-08-29 | **reject** |
| disler/claude-code-hooks-multi-agent-observability | Hooks → server → UI | **no licence file found** | last push 2026-02-08 (~1.6k stars) | **inspiration** only |
| Continuous-Claude v3 (parcadei) | Ledger/handoff hooks | MIT | last activity date unverified (~4k stars) | **inspiration**: handoff design |
| Basic Memory | Markdown + SQLite memory MCP | **AGPL-3.0** | v1.0.0, 2026-10-29 | **inspiration** only |
| Serena (oraios) | Coding MCP toolkit + memories | **GPL-3.0+** app (SolidLSP part MIT) | v2.1.0, 2026-10-19 | **inspiration** only |
| beads (steveyegge) | Dolt-backed issue graph for agents | MIT | active (~29k stars) | **optional**: show `bd ready` |
| Task Master | PRD → task graph | **MIT + Commons Clause** | active (~28.6k stars) | **inspiration** only |
| Backlog.md | Markdown task board | MIT | active (~7.5k stars) | **optional**: read `backlog/` |
| spec-kit (github) | Spec-driven workflow | MIT | active (~153k stars) | **optional**: detect `.specify/` |
| Agent Client Protocol (ACP) | Editor↔agent JSON-RPC | Apache-2.0 (unverified) | active | **inspiration**: doesn't fit terminal agents |

## Per-tool notes

### Data sources built into the agents (the foundation)

**Claude Code statusline JSON** (https://code.claude.com/docs/en/statusline)
- Every refresh pipes JSON on stdin to the configured `statusLine` command. Fields:
  - `context_window.used_percentage` and `remaining_percentage`
  - `context_window_size`, `total_input_tokens`, `current_usage`
  - `exceeds_200k_tokens`
  - `rate_limits.five_hour.used_percentage` and `.resets_at` (Unix seconds)
  - `rate_limits.seven_day.*`, and `rate_limits.spend_limit.*` behind a gateway
  - `session_id`, `transcript_path`, `cost`
- `rate_limits` appears only for Pro/Max/Ultra subscribers, and only after the first API response. Each window can be absent and is dropped once `resets_at` passes.
- `used_percentage` counts input tokens only (`input + cache_creation + cache_read`). It can be null early in a session and after `/compact`.
- **Constraint:** there is a single `statusLine` slot per config. If the app installs its own reporter, it must chain to a statusline the user already has (ccstatusline, claude-hud…), not replace it.

**Claude Code hooks** (https://code.claude.com/docs/en/hooks). The 33 events include:
- `SessionStart`: source `startup`/`resume`/`clear`/`compact`/`fork`.
- `PreCompact` and `PostCompact`: trigger `manual`/`auto`. `PostCompact` receives `compact_summary`. `PreCompact` stdout becomes instructions for the compaction summary.
- `Stop`: receives `stop_hook_active`, `last_assistant_message`, `background_tasks` and `session_crons`.
- `StopFailure`: matchers `rate_limit`, `authentication_failed`, `billing_error`, `server_error`, `max_output_tokens`.
- `Notification`: matchers `permission_prompt`, `idle_prompt`, `agent_needs_input`, `agent_completed`, `quota_auto_resume_fired/stale/disabled`.
- Also `PermissionRequest`, `SubagentStart`/`SubagentStop`, `TeammateIdle` and `SessionEnd`.
- Common input fields: `session_id`, `transcript_path` (written asynchronously, may lag), `cwd`.

**Important for hc:** a hook's `terminalSequence` output is limited to OSC 0/1/2/9/99/777 and BEL. Anything else, including a custom OSC 7501, makes Claude Code ignore the field. A hook therefore **cannot emit OSC 7501 through `terminalSequence`**. It would have to:
- write to the controlling terminal itself (whether hook processes can reach the pty, including on Windows, is unverified),
- talk to hc's API over its socket (how herdr's integrations do it), or
- have hc map OSC 9/777 to a state (unverified whether hc passes these through).

**Claude Code OpenTelemetry** (https://code.claude.com/docs/en/monitoring-usage)
- Enabled with `CLAUDE_CODE_ENABLE_TELEMETRY=1` plus the standard `OTEL_*` exporter variables.
- Metrics: `claude_code.session.count` (with `start_type` fresh/resume/continue), `token.usage`, `cost.usage`, `active_time.total`, and others.
- Events: `api_request`, `api_error`, `tool_result`, `user_prompt` and others. `api_request` carries `query_source="compact"` for compaction calls.
- Prompt and response text are redacted by default.
- Useful as a push channel, but to use it the app has to run an OTLP receiver.

**Claude Code transcripts** (`~/.claude/projects/<slug>/<session>.jsonl`, community-documented, not an official schema)
- A compaction is a `system` record with `subtype:"compact_boundary"` and `compactMetadata{trigger, preTokens}`. Some versions write the key in snake_case.
- The summary follows as a `user` record with `isCompactSummary:true`.
- Reports mention `.jsonl.br` (brotli-compressed) transcripts (unverified).

**Codex rollout JSONL** (community-documented)
- `event_msg` records of type `token_count` carry `info` (token totals and context window) and `rate_limits.primary`/`secondary`.
- Each window has `used_percent`, `window_minutes` (300 and 10080) and `resets_at`.
- An internal format that may change between versions.

**Codex hooks.** herdr writes `~/.codex/hooks.json` and sets `[features] hooks = true`, so Codex has a hook system. Its event list is not verified here.

### Herdr family

**herdr (TUI)**: https://github.com/herdrdev/herdr. Docs: https://herdr.dev/tui/docs/preview/integrations/ and https://herdr.dev/tui/docs/preview/add-herdr-support/. Apache-2.0, ~53k stars, Rust single binary.
- **State detection:** foreground process detection plus "screen manifests", which pattern-match the bottom of the screen. `herdr agent explain` shows which rule matched.
- **States:** working / blocked / done / idle / unknown.
- **Integrations:**
  - `herdr integration install claude` writes `~/.claude/hooks/herdr-agent-state.sh` plus `settings.json` entries on `SessionStart` (all sources). It reports **only the session id**; state still comes from the screen.
  - Codex works the same way.
  - OpenCode reports full lifecycle state.
- **Reporting protocol:**
  - `herdr pane report-agent <pane> --source --agent --state idle|working|blocked --seq --message [--agent-session-id] -- <resume argv>`
  - `pane.release_agent` on quit.
  - Resume-argv rules: the first word is a bare command on PATH, no apostrophes or control characters, at most 64 args, at most 8 KiB.
- **Plugins:** `herdr-plugin.toml` manifests with `[[events]]` such as `worktree.created`.
- **Remote:** `herdr machine add`. Only the selected machine streams full screens.

Verdict **extend**. The session-id-on-`SessionStart` hook plus a validated resume argv is exactly the continuity piece the app needs, and it is Apache, so it can be adapted with attribution. Mirror the `--seq` monotonic ordering and the resume-argv validation. Relationship to hc (from flaviocopes.com/herdr): herdr-core is the runtime behind the herdr desktop and mobile apps, and its status comes only from OSC 7501.

**herdr-core**: https://github.com/herdrdev/herdr-core. Apache-2.0.
- Draws nothing and does not guess state from screen text.
- `hc machine add` for SSH machines, `hc connect` over stdio, `hc schema` (OpenRPC), `hc events`, `hc get review`.
- No first-party Claude/Codex integration is visible in the README (unverified whether `docs/` has one; the docs URL returned 404).
- That gap is the opening: something has to translate Claude/Codex lifecycle into OSC 7501 (see the hooks note above).

**herdrm** (lcandy2, fork of missuo/herdrm): a native macOS console for herdr (not hc). No licence shown, so **inspiration** only.

No other hc-specific integrations were found.

### Loops and spec frameworks

**Ralph for Claude Code**: https://github.com/frankbria/ralph-claude-code. MIT, ~9.7k stars. A bash loop around `claude`.
- **Dual exit gate:** at least 2 heuristic completion signals AND an `EXIT_SIGNAL: true` in a `RALPH_STATUS` block.
- **Circuit breaker:** opens after 3 loops with no file changes, 5 loops with the same error, or a >70% drop in output. It moves OPEN → HALF_OPEN → CLOSED with a 30-minute cooldown, and a git commit counts as progress.
- **5-hour limit detection:** exit code 124 (timeout) is not treated as the limit; then the structured `rate_limit_event` in stream JSON; then filtered text. On a hit it waits a fixed 60 minutes rather than reading the reset time.
- **Resume:** `--resume <id>`, never `--continue`, to avoid hijacking another session.

Verdict **inspiration**: copy the heuristics, not the bash.

**ralph-loop plugin** (official): https://github.com/anthropics/claude-plugins-official/tree/main/plugins/ralph-loop.
- `/ralph-loop "<task>" --completion-promise DONE --max-iterations N`.
- A Stop hook blocks the exit and re-feeds the same prompt.
- Formerly named `ralph-wiggum` in anthropics/claude-code. Reports say it broke after a CLI security change (unverified).
- Windows needs Git Bash.

Verdict **optional**: detect a running loop (Stop hook firing with `stop_hook_active`, repeated identical prompts) and show the iteration count and "looping" state.

**GSD**: https://github.com/glittercowboy/get-shit-done (archived 2026-06-26, ~64k stars) → https://github.com/open-gsd/gsd-core (MIT, ~11.9k stars).
- Discuss/Plan/Execute/Verify/Ship phases run in fresh-context subagents.
- `STATE.md` and `CONTEXT.md` survive session boundaries.
- Earlier GSD versions had a statusline context bar and pause/resume-work commands that write a handoff file (unverified on the current repo page).

Verdict **inspiration**: a structured `STATE.md`-style handoff file.

**Continuous-Claude v3**: https://github.com/parcadei/Continuous-Claude-v3. MIT, ~4k stars.
- A continuity ledger at `thoughts/ledgers/CONTINUITY_<topic>.md` (goal, done, in progress, blockers).
- YAML handoffs in `thoughts/shared/handoffs/<session>/`.
- A `PreCompact` hook auto-writes a handoff; `SessionStart` reloads the ledger and handoff.

Verdict **inspiration**: the cleanest handoff pattern found.

**spec-kit**: https://github.com/github/spec-kit. MIT, ~153k stars.
- `/speckit-constitution`, `-specify`, `-plan`, `-tasks`; state lives in `.specify/`.

Verdict **optional**: show the current spec and task progress when `.specify/` exists.

**Task Master**: https://github.com/eyaltoledano/claude-task-master. MIT + Commons Clause (not OSI-approved).
- Stores state in `.taskmaster/`, runs as an MCP server, and calls LLM provider APIs.

Verdict **inspiration**.

**Backlog.md**: https://github.com/MrLesk/Backlog.md. MIT.
- One Markdown file with YAML front matter per task in `backlog/`, plus an MCP server and a local web board.

Verdict **optional**: read-only task count per repo.

**beads**: https://github.com/steveyegge/beads. MIT, ~29k stars.
- Dolt-backed issue graph; `.beads/issues.jsonl` is only an export.
- Agents use `bd ready`, `bd update --claim`, `bd close`, `bd prime`, `bd remember`.

Verdict **optional**: show "ready" work by shelling out to `bd ready --json` (flag unverified).

### Memory

**claude-mem**: https://github.com/thedotmack/claude-mem. Apache-2.0, ~120k stars.
- Hooks on 9 events feed a local Bun worker over HTTP.
- Storage: SQLite at `~/.claude-mem` plus Chroma.
- An "observer" agent (Claude Agent SDK, or OpenRouter/Gemini) compresses the activity.
- `SessionStart` injects an index of past observations.
- **Security:**
  - Anonymous telemetry is on by default.
  - Observations go to the chosen provider, which can be a hosted observer.
  - Cloud Sync to cmem.ai is opt-in.

Verdict **optional**: coexist and maybe detect it. Never bundle it.

**Basic Memory**: https://github.com/basicmachines-co/basic-memory. AGPL-3.0. Markdown files plus a SQLite index over MCP, with a paid cloud. Verdict **inspiration** only.

**Serena**: https://github.com/oraios/serena. The app is GPL-3.0-or-later; only `src/solidlsp` is MIT. Its memories are Markdown notes. Verdict **inspiration** only.

### Usage, context and quota monitors

**ccusage**: https://github.com/ccusage/ccusage. MIT, ~19.6k stars, v20.1.2.
- Reads local JSONL logs from about 20 agent CLIs.
- `blocks` reports the 5-hour windows; `statusline` (beta); Codex statusline over `--mcp`.
- Telemetry: one anonymous ping a day, off with `DO_NOT_TRACK=1`.

Verdict **inspiration**; optionally shell out for cost reports.

**Claude-Code-Usage-Monitor**: https://github.com/Maciek-roboblog/Claude-Code-Usage-Monitor. MIT, Python.
- 5-hour windows start at the first message.
- Burn rate from the last hour.
- "Custom plan" limits from the P90 of the last 192 hours.
- Can capture official `rate_limits` through a statusline hook (`--statusline`); an OAuth usage API mode is opt-in.

Verdict **inspiration**.

**ccstatusline**: https://github.com/sirmalloc/ccstatusline. MIT.
- Context %, with a "usable" variant.
- Infers a 1M window from a `[1m]` model label; the fallback window size is 200k.
- Resets context from `compact_boundary.postTokens` after `/compact`.
- Block timers from transcript timestamps.
- Usage/weekly widgets call Anthropic's (undocumented) usage API with the user's OAuth credentials, reading the macOS Keychain.

Verdict **inspiration**, plus coexistence through statusline chaining.

**claude-hud**: https://github.com/jarrodwatts/claude-hud. MIT, ~29k stars. Statusline stdin plus the transcript for context, rate limits with resets, active tools, subagents and todos. Verdict **inspiration**.

**abtop**: https://github.com/graykode/abtop (via docs.rs). MIT, Rust, works on Windows.
- Discovers Claude/Codex/OpenCode sessions from process state and local files (`~/.claude`, `~/.claude-*`).
- Shows context % with warnings, status and current task, subagents, rate limits (through a hook installed by `abtop --setup`) and orphan ports.
- `--json` snapshots.
- Summaries use `claude --print`, which makes its own API call.

Verdict **inspiration**: the closest feature set to the planned one.

**CodexBar**: https://github.com/steipete/CodexBar. MIT, macOS and Linux.
- Claude limits come from the OAuth API, browser cookies (opt-in) or a CLI PTY fallback.
- Codex limits come from OAuth or the local CLI.

Verdict **inspiration**. Avoid cookie and OAuth scraping in an all-rights-reserved app; prefer the documented statusline `rate_limits`.

**claude-code-otel**: https://github.com/ColeMurray/claude-code-otel. MIT, dormant since 2025-06.
- Pipeline: OTel Collector → Prometheus + Loki → Grafana dashboards for cost, tokens, tools and sessions.

Verdict **inspiration**.

### Multiplexers and orchestrators

**Claude Squad**: https://github.com/smtg-ai/claude-squad. **AGPL-3.0**.
- One tmux session plus git worktree per agent.
- Every tick it SHA-256-hashes `tmux capture-pane` output to tell "updated" from "static".
- Prompt detection uses fixed strings: Claude's "No, and tell Claude what to do differently", Gemini's "Yes, allow once", Aider's "(Y)es/(N)o".
- It auto-dismisses the trust prompt.

Verdict **inspiration** only.

**Agent Deck**: https://github.com/asheshgoplani/agent-deck. MIT.
- Bubble Tea + tmux, with "smart polling" states running / waiting / idle / error.
- Session fork, an MCP manager, a web UI and remote machines.

Verdict **inspiration**.

**ccmanager**: https://github.com/kbwo/ccmanager. MIT. A configurable detection strategy per agent (10 agents), plus status-change hooks. Verdict **inspiration**.

**cmux**: https://github.com/manaflow-ai/cmux. **GPL-3.0+** (server parts BSL 1.1), macOS only.
- Picks up OSC 9/99/777 notifications automatically.
- Agent hooks can call `cmux notify`.
- Panes that need attention get a blue ring; `cmux ssh` covers remote work.

Verdict **inspiration** only. Its OSC 9/777 idea pairs with Claude Code's `terminalSequence` allowlist.

**Paradev (formerly Superset)**: https://github.com/ParadevAI/Paradev. MIT.
- Worktree per workspace; terminals live in a background process, so they survive app restarts.
- Working/waiting badges; resumes Claude/Codex after a crash.
- Paid cloud workspaces and mobile apps.

Verdict **inspiration**: the closest commercial analogue of the persistent-terminal design.

**Conductor**: https://www.conductor.build. Closed source, Mac only, isolated workspaces per agent. Verdict **inspiration**.

**Crystal → Nimbalyst**: https://github.com/stravu/crystal (deprecated) and https://github.com/Nimbalyst/nimbalyst. Both MIT.
- Nimbalyst: worktrees, a session kanban, Windows/macOS/Linux.
- PostHog analytics (opt-out), and a sync server at sync.nimbalyst.com.

Verdict **inspiration**.

**vibe-kanban**: https://github.com/BloopAI/vibe-kanban. Apache-2.0. Bloop shut down on 2026-04-10, project features were retired in 0.1.44, and the community continues it (unverified). Verdict **inspiration**.

**Sculptor**: https://github.com/imbue-ai/sculptor. MIT, research preview. Worktrees and an optional Docker or remote container backend. Verdict **inspiration**.

**uzi**: https://github.com/devflowinc/uzi. MIT, dormant since 2025-06. Verdict **reject**.

**Omnara**: https://github.com/omnara-ai/omnara. Apache-2.0. It now hosts agents itself (Postgres event log, workers, an `omnarad` daemon on each machine) and no longer wraps a terminal Claude Code. Verdict **reject**. Its "event log is the state" resume design is a nice idea.

**Happy**: https://github.com/slopus/happy. MIT.
- `happy claude` wraps the CLI.
- An end-to-end-encrypted relay (`happy-server`, self-hostable per its Dockerfile, unverified) and a Cloudflare push worker.

Verdict **inspiration**: hc already gives remote access over SSH.

**VibeTunnel**: https://github.com/amantus-ai/vibetunnel. MIT. A `vt` wrapper forwards a terminal to the browser, with asciinema recording and active/idle from recent I/O. No Windows support. Verdict **inspiration**.

**ACP (Agent Client Protocol)**: https://agentclientprotocol.com. JSON-RPC over stdio for editor-hosted agents; Claude Code needs an adapter. It doesn't fit agents that already run in persistent terminals. Verdict **inspiration**.

### Observability platforms

**Langfuse**: https://github.com/langfuse/langfuse. MIT except `ee/`. Built on OTel, with a Claude Agent SDK integration. Self-hosting is heavy (multiple services; requirements unverified on the page). Verdict **optional**: at most, let users point Claude Code's own OTel export at it.

**Arize Phoenix**: https://github.com/Arize-ai/phoenix. **ELv2**. Web analytics are on by default. Verdict **reject** as a dependency.

**OpenLIT**: https://github.com/openlit/openlit. Apache-2.0. `openlit coding install --vendor=claude-code` installs hooks for Claude Code, Cursor, Codex and OpenCode into a ClickHouse backend. Verdict **optional**: coexist with its hooks, don't fight over settings.

**Helicone**: Mintlify acquired it on 2026-03-03 and it is now in maintenance mode. It is a proxy, which is the wrong layer for this app. Verdict **reject**.

**AgentOps**: https://github.com/AgentOps-AI/agentops. MIT Python SDK; last release 2025-08. Verdict **reject**.

**disler/claude-code-hooks-multi-agent-observability**: https://github.com/disler/claude-code-hooks-multi-agent-observability.
- 12 hook events → `send_event.py` → HTTP POST to a Bun server → SQLite (WAL) → WebSocket → Vue UI.
- Optional LLM summaries.
- No licence file was found, so no code may be reused.

Verdict **inspiration** only. Its architecture is essentially the right one.

## Techniques worth reusing

### Context %

1. **Primary source:** the statusline JSON `context_window.used_percentage`. It is input-only: `input + cache_creation_input + cache_read_input` over `context_window_size`. Treat null as "unknown" early in a session and right after `/compact`.
2. **Fallback:** read the last assistant `usage` block in `transcript_path` and apply the same formula. Window size comes from the statusline, else 1M when the model id carries `[1m]`, else 200k (as ccstatusline does).
3. **Codex:** the last `token_count` event in the rollout JSONL (`info`).
4. Show warning bands (abtop and GSD warn near the auto-compact threshold). Thresholds are a product choice; the auto-compact trigger point varies (see the `preTokens` caveat below).

### Compaction detection

- **Hooks:** `PreCompact`/`PostCompact` (trigger `manual`/`auto`) and `SessionStart` with `source=compact`.
- **Transcript:** a `compact_boundary` record with `compactMetadata.trigger`/`preTokens`, or the snake_case key variant, then an `isCompactSummary:true` record.
- **OTel:** `api_request` with `query_source="compact"`.
- **Heuristic with no integration:** context % falls sharply between two statusline ticks.
- Keep a compaction counter per session: many compactions in one session signal context thrash and suggest a fresh session plus a handoff.

### Stuck and looping detection

- **Ralph circuit breaker:**
  - N turns with no file change and no commit;
  - the same error signature repeated M times;
  - output length dropping more than 70%.
  - States are open, half-open and closed, with a cooldown.
- **Gemini CLI loop service:** about 5 identical consecutive tool calls (same name and arguments); content "chanting", where the same ~100-character chunk repeats about 10 times at short distance, ignoring code blocks. Thresholds are version-dependent and unverified.
- **Screen-hash idle:** hash the screen per tick, as Claude Squad does; "working" with an unchanged hash for more than T minutes means likely stuck. In hc the OSC 7501 state plus a time-in-state timer is cheaper.
- **Claude-specific:**
  - `Stop` with `stop_hook_active=true` repeating, i.e. a Stop-hook loop such as ralph-loop.
  - A `Notification` `idle_prompt` means waiting for input.
  - `permission_prompt` means blocked.
  - `StopFailure` means an error state carrying its reason.

### Rate limits and quota resets

- **Documented and preferred:** statusline `rate_limits.five_hour`/`seven_day` `.used_percentage` and `.resets_at`.
  - Show a countdown, and schedule "resume at reset" from `resets_at`.
  - Persist the last value per account, because it only arrives after an API response.
- **Events:**
  - `StopFailure` with matcher `rate_limit` flips the state to "rate-limited until resets_at".
  - `Notification` `quota_auto_resume_*` shows that Claude Code has its own auto-resume.
- **Codex:** `rate_limits.primary`/`secondary` (`used_percent`, `window_minutes`, `resets_at`) in the rollout JSONL.
- **Avoid:** the undocumented OAuth usage endpoint and browser-cookie scraping (ccstatusline, CodexBar). They touch credentials and break silently.
- **Heuristic fallback:** a 5-hour block starts at the first message (ccusage, Claude-Code-Usage-Monitor). Predict the limit from the burn rate of the last hour and a P90 of past blocks.

### Handoffs and session continuity

- **Session id capture:** a `SessionStart` hook on all sources reports `session_id` and `cwd` (herdr's Claude integration).
  - Resume with `claude --resume <id>`; Ralph rejects `--continue` because it may pick another session.
  - Validate the resume argv the way herdr does: bare command on PATH, no apostrophes or control characters, ≤64 args, ≤8 KiB.
  - Report with a monotonic `seq` so stale reports lose.
- **Free handoff material:**
  - `PostCompact.compact_summary`, Claude's own summary at every compaction;
  - `Stop.last_assistant_message`, the final message of each turn;
  - `PreCompact` stdout, which steers what the summary keeps.
- **Handoff file shape** (Continuous-Claude, GSD STATE.md): goal / done / in progress / blockers / next step / key files. Write it on `PreCompact`, on `SessionEnd`, or on user request. Inject it on `SessionStart` (`resume`/`compact`) as additional context.
- **Task-state sources to read, not own:** `.specify/`, `backlog/`, `.beads/` (through `bd`), `.taskmaster/`.

### Integration hygiene

- **One `statusLine` slot:** wrap and chain to the user's existing command.
- **Merge hooks into `settings.json`:** add, never overwrite, and keep an uninstall path (herdr's integration does both). Respect `CLAUDE_CONFIG_DIR` and `CODEX_HOME`.
- Report only when the hc environment variables are present, so a hook is a no-op outside hc (herdr checks `HERDR_ENV`).
- **OSC 7501 cannot come from `terminalSequence`.** Use the hc socket/CLI from the hook, or a pty-direct write (unverified), or ask hc to map OSC 9/777.
- **Windows:** hook scripts need Git Bash on PATH (the ralph-loop note). Ship hook helpers as a small native or .NET executable rather than bash.
- **Privacy:** everything above is local files and local hooks; no cloud is needed. Flag tools that ship telemetry on by default: claude-mem, ccusage (one ping a day), Phoenix, and Nimbalyst.
