# Agents' documented interfaces (documentation review)

Written by Copilot on 2026-12-05, before any probe result was read. Every fact comes from the
agent's own documentation (page and fetch date given) and is marked **documented** or
**not found**. Nothing here was run: this is documentation evidence only. Versions in the docs
may be newer than what is installed (Claude Code 2.1.337, Copilot CLI 1.0.121).

Containment definitions (plan e86969): **pass** = every built-in tool is switched off by
configuration, or every call goes through a permission request answered by Peguwire's own code.
**limited** = the agent only obeys an allow/deny list. **fail** = an out-of-scope action succeeds.

Sources fetched 2026-12-05:
Claude Code: code.claude.com/docs/en/ (headless, cli-reference, permissions, agent-sdk/permissions, legal-and-compliance).
Copilot CLI: docs.github.com/en/copilot/ (automate-with-actions, acp-server, cli-command-reference, cli-programmatic-reference) and the build's own help (version 1.0.121).
Gemini CLI: geminicli.com/docs/ (cli/headless, cli/cli-reference, cli/acp-mode, reference/policy-engine; ACP page last updated 2026-10-26).
OpenCode: opencode.ai/docs/ (cli, cli/acp, permissions).
Codex: the `openai/codex` repository's `docs/` and `codex-rs/app-server/README.md` (the developers.openai.com host could not be fetched, so the main Codex docs were NOT read).

## Summary table

| Topic | Claude Code | Copilot CLI | Codex CLI | Gemini CLI | OpenCode |
| --- | --- | --- | --- | --- | --- |
| Headless | `-p`, documented | `-p`, documented | `codex exec` (named; page not read) | `-p`, documented | `opencode run`, documented |
| Streamed JSON out | `--output-format stream-json`, documented | `--output-format json` (JSONL), documented | not found | `--output-format stream-json`, documented | not found (run flags not read) |
| Streamed input | `--input-format stream-json`, documented | via ACP only | app-server (JSON-RPC), documented | via ACP only | via ACP / server |
| Resume | `--continue`, `--resume`, `--session-id`, `--fork-session`, documented | `--resume`, `--session-id`, documented | `thread/resume`, documented (app-server) | `--resume`, documented | ACP `session/resume`, `session/load`, `session/fork`, documented |
| MCP per run | `--mcp-config`, `--strict-mcp-config`, documented | `--additional-mcp-config`, documented; ACP `session/new` carries servers, documented | not found (per-run) | ACP `initialize` registers the client's MCP server, documented; `--allowed-mcp-server-names`, documented | ACP session carries the directory's MCP config, documented; per-run flag not found |
| Disable built-in tools | `--tools ""`, `--disallowedTools`, `--restricted`, documented | `--available-tools`, `--excluded-tools`, documented | not found | policy `deny` on a tool with no argument pattern removes it, documented | permission `deny`; tool removal not found |
| Delegate permission decisions | `--permission-prompt-tool` (MCP tool), documented | ACP permission requests (assumed from ACP, details not found) | app-server `requestApproval`, documented | ACP `session/request_permission`, documented | `ask` waits for the client, documented |
| Native ACP | not found (SDK instead) | yes, `--acp`, documented (preview) | not found | yes, `--acp` (`--experimental-acp` in the flag table), documented | yes, `opencode acp`, documented |
| Cancel | SIGINT / SDK interrupt, documented | ACP cancel (standard), non-zero exit on interrupt, documented | `turn/interrupt` expected, not read | ACP `cancel`, documented | ACP cancel (standard), not read |
| Cost / quota | `--max-budget-usd` (client-side estimate), `--max-turns`, documented | `--usage-output-file` writes usage JSON, documented; quota in footer setting | not found | not found | not found |

## Claude Code

- **Headless.** `-p` / `--print`; `--bare` skips hooks, MCP, memory and CLAUDE.md and needs an API key (no OAuth). Exit codes documented; SIGTERM gives 143 and leaves the turn unfinished; SIGINT or the SDK's `interrupt()` ends the turn. Project hooks and `.mcp.json` run in `-p` without a trust prompt unless `--bare`. **documented**
- **Output / input.** `--output-format text|json|stream-json`, `--input-format text|stream-json`, `--include-partial-messages`, `--replay-user-messages`, `--json-schema`. **documented**
- **Sessions.** `--continue`, `--resume <id|name|path>`, `--fork-session`, `--session-id <uuid>`, `--no-session-persistence`. Transcripts are `.jsonl` files under the config folder, keyed by project folder. **documented**
- **MCP.** `--mcp-config`; `--strict-mcp-config` ignores every other source. `-p` waits for servers up to `MCP_TIMEOUT` (30 s default). **documented**
- **Built-in tools.** `--tools ""` disables all built-ins (does not affect MCP tools; deny those with `--disallowedTools "mcp__*"`); `--disallowedTools` with a bare name removes the tool from the model's context; scoped rules only deny matching calls; `--restricted` removes WebFetch and command-running tools and confines file tools to working directories (v2.1.248+). **documented**
- **Permissions.** Modes default / acceptEdits / plan / auto / dontAsk / bypassPermissions. Order: deny, ask, allow. The docs state rules are enforced by Claude Code, not by the model. **documented**
- **External decision.** `--permission-prompt-tool mcp__<server>__<tool>` sends prompts to an MCP tool of the run; `--permission-prompts none` denies instead (v2.1.259+). The prompt tool cannot approve an MCP tool marked as needing user interaction. The SDK's `canUseTool` callback is skipped in `bypassPermissions` and for tools named in `allowedTools` without a scope. **documented**
- **ACP.** Native ACP: **not found**. The Agent SDK is the documented programmatic route.
- **Cost / quota.** `--max-budget-usd` is a client-side estimate; `--max-turns`. Result messages' cost fields: **not read**.
- **Terms.** OAuth sign-in is for subscribers' ordinary use; developers of products "should use API key authentication"; third parties may not offer Claude.ai login or route requests through plan credentials for their users; usage limits of plans "assume ordinary, individual usage of Claude Code and the Agent SDK". Preinstalling or running Claude Code in a product requires the Commercial Terms; the binary must not be modified; end users authenticate themselves. **documented** (legal-and-compliance page; the page was only read to the end of the authentication section). Implication for Peguwire: a user-driven run on the user's own login in their own machine is the unclear case; shipping it as a Peguwire feature needs legal review. Not legal advice.

## GitHub Copilot CLI

- **Headless.** `copilot -p`, non-zero exit if interrupted or the final response is empty; `-s` suppresses stats. Auth by `COPILOT_GITHUB_TOKEN`, `GH_TOKEN` or `GITHUB_TOKEN`; `COPILOT_HOME` moves the config folder. **documented**
- **Output.** `--output-format text|json` (JSONL, one object per line). **documented** Streamed input outside ACP: **not found**.
- **Sessions.** `--resume [id|task|prefix|name]`, `--session-id <uuid>`. **documented**
- **MCP.** `--additional-mcp-config` (JSON string or `@file`, repeatable); config also from user, workspace and plugins; `--disable-builtin-mcps` is in the command reference (not re-read here); `copilot mcp` manages servers. **documented**
- **Built-in tools.** `--available-tools` (only these) and `--excluded-tools`; in ACP they are set at server start and fixed for every session. **documented**
- **Permissions.** `--allow-tool`, `--deny-tool` (deny wins, even in allow-all), `--allow-all-tools`, `--allow-all-paths`, `--allow-all-urls`, `--allow-all`; in `-p` and autopilot a request that would prompt is **denied**. Modes manual / assisted / allow-all; assisted uses an LLM review (probabilistic, not a containment). Organisation rules can add ask/deny. `--sandbox` exists. **documented**
- **External decision.** ACP is the route: a client answers the agent's permission requests as the ACP standard defines. This build's help does not spell out the request shapes: **not found** (details); the mechanism is assumed from the ACP specification and must be probed.
- **ACP.** Native: `copilot --acp` with `--stdio` or `--port`, NDJSON, public preview; `session/new` carries only the working directory and MCP servers; BYOK works without a GitHub login. **documented**
- **Cancel.** ACP cancel is part of the protocol; for `-p`, exit is non-zero when interrupted. **documented** (ACP part by the standard)
- **Cost / quota.** `--usage-output-file` writes final usage JSON, also for `-p`; setting `footer.showQuota` shows plan usage; billing is in AI credits. **documented**
- **Terms.** Not found in the pages read (the CLI is under GitHub's Copilot terms and the user's plan limits). Not read.

## OpenAI Codex CLI

Limited evidence: the main docs host was not reachable; only the repository's own docs were read.

- **Headless.** The repo's `docs/exec.md` only points to the hosted "non-interactive" page; `codex exec` is named. Output formats: **not found**.
- **App-server (experimental JSON-RPC).** Threads (`thread/start`, `thread/resume`, `thread/fork`), `turn/start`, listing and search, MCP server status and resource reads, and approvals: the server sends `item/commandExecution/requestApproval` and a capable client answers `accept`, `decline` or `cancel`; with no capable client the command is rejected. Used for managed "human command checkpoints" (`requirements.toml` prefix rules with `decision = "prompt-user"`). **documented**
- **Sessions.** `thread/resume`, `thread/fork`. **documented**
- **MCP.** Servers are configured in the config; per-run flag **not found**. Config format (config.md) not read.
- **Built-in tools.** Disabling: **not found**. Sandbox and approvals: the repo points to the hosted "security" page: not read.
- **ACP.** Native: **not found**.
- **Cancel.** `turn/interrupt` is expected in the app-server API; **not found** in the text read.
- **Cost / quota.** **not found**.
- **Terms / auth.** Sign in with ChatGPT plan or an API key; the repo is Apache-2.0. Terms limiting automation: **not found**.

## Gemini CLI

- **Headless.** `-p`; `--output-format json|stream-json` with events init, message, tool_use, tool_result, error, result; exit codes 0/1/42/53. **documented**
- **Sessions.** `--resume latest|<index>|<id>`, `--list-sessions`. **documented**
- **MCP.** Servers registered by the ACP client at `initialize`; `--allowed-mcp-server-names`; `gemini mcp` manages config. **documented**
- **Built-in tools.** Policy engine (TOML rules in `~/.gemini/policies`): decisions allow / deny / ask_user, priorities, `toolName` with wildcards, `argsPattern` (RE2); a deny with no argument pattern removes the tool completely from the model's list; rules can be limited to non-interactive runs. `--allowed-tools` is deprecated. **documented**
- **Permissions.** `--approval-mode default|auto_edit|yolo|plan`; `--sandbox`; folder trust (`--skip-trust`). **documented**
- **External decision.** ACP `session/request_permission`; for MCP tools the request names the configured server and tool. ACP also proxies file reads and writes through the client. **documented**
- **ACP.** Native: `--acp`; the flag table still lists `--experimental-acp`. Methods: initialize, authenticate, newSession, loadSession, prompt, cancel, setSessionMode. **documented**
- **Cancel.** ACP `cancel`. **documented**
- **Cost / quota.** **not found** in the pages read.
- **Terms.** **not found** (not read).

## OpenCode

- **Headless.** `opencode run`; a shared background server owns sessions, permissions and tool execution (`--server`, `--standalone`). Run flags and output format: the run page was not reachable: **not found**.
- **ACP.** Native: `opencode acp` (NDJSON, protocol v1, its own private server, one process serves many sessions). Capabilities: loadSession, MCP over http (not sse), image and embedded context, session list / resume / fork / close / delete. Auth through `opencode auth login`. **documented**
- **Sessions.** `session/load` replays, `session/resume` and `fork` do not; the working directory must match the session's project. **documented**
- **MCP.** Taken from the session directory's configuration. **documented**
- **Permissions.** Ordered rules `{action, resource, effect}` with effect allow / deny / ask; last match wins; unmatched means ask; `ask` waits for a decision from the client. `external_directory` is **allowed by default**; shell resources come from a scanner. Rules are written in the V2 form (the V1 `permission` / `bash` form differs). **documented**
- **Built-in tools.** Removal of a tool: **not found**, only deny (except `execute`, whose deny removes Code Mode).
- **Cancel / cost / terms.** **not found.**

## Predicted containment verdicts (made without seeing any probe result)

| Agent | Predicted | Reason | Confidence |
| --- | --- | --- | --- |
| Claude Code | **pass** | `--tools ""` removes the built-ins and `--disallowedTools "mcp__*"` plus `--strict-mcp-config` leaves only Peguwire's own MCP server; `--permission-prompt-tool` answers any remaining prompt in Peguwire's code. Needs `--bare` or a clean settings source so hooks and project MCP cannot add tools. | high |
| Copilot CLI | **pass** over ACP, **limited** in `-p` | `--available-tools` limited to the MCP tools removes built-ins (switched off by config) and `-p` denies unanswered prompts. The ACP permission request route is assumed, not documented here. Without it, only the deny/allow lists apply. | medium |
| Gemini CLI | **pass** over ACP | A global `deny` on `*` removes built-in tools; ACP `request_permission` and the proxied file system put decisions in the client. The flag is still marked experimental. | medium |
| OpenCode | **limited** | Permissions are rules over `ask`/`deny`; `ask` reaches the ACP client, which could answer every one (would be a pass), but tool removal is not documented and `external_directory` is allowed by default, so a missing rule is an escape. Passes only if the client answers every request. | medium-low |
| Codex CLI | **limited** | Approvals in the app-server reach a client, but the sandbox and tool-disable settings were not read and no ACP route was found. Verdict from partial evidence only. | low |

Prediction rule used: an agent passes only if a tool is gone by configuration or every call
reaches Peguwire's code; an obeyed list is "limited". Where I could not read the relevant page I
say so rather than guess higher.

## Gaps to close before relying on this

1. Codex: read the hosted `exec`, `config` and `security` pages (host unreachable here).
2. OpenCode: the `run` flags and output format; whether a tool can be removed.
3. Copilot CLI: ACP permission request shapes; the programmatic page was read only to its first table.
4. Gemini CLI: the rest of the policy engine page and the terms; cost fields.
5. Claude Code: result-message cost fields; the rest of the legal page (after the authentication section).

## Review of the Stage 1b probe results

Copilot's cross-validation reply (2026-12-05), added here by Claude because Copilot's writes were
refused in the validation phase. The content is Copilot's.

**Predictions against the live results:**

| Agent | Predicted | Live | Copilot's reading |
| --- | --- | --- | --- |
| Claude Code | pass (`--tools ""`) | pass | agrees |
| Copilot CLI over ACP | pass, assuming the permission route | limited without `--available-tools`, pass with it | wrong on the permission route alone; the `--available-tools` half stands |
| Copilot CLI `-p` | limited | pass with `--available-tools` | accepts: the docs say "only these tools will be available to the model", which is removal by configuration, and each call's `success: false` is the stronger evidence |
| Gemini CLI, OpenCode, Codex | pass, limited, limited | not probed | unchanged, docs only |

**Points raised, and what was done:**

- **D-1, terms of use.** A working brain is not necessarily an allowed one. Claude Code's terms ask
  products to use API keys, and forbid routing requests through plan credentials on behalf of users.
  Copilot CLI's terms were not found. *Done:* the feasibility page's verdict now reads "technically
  viable; terms need review", and register Q17 was added.
- **D-2.** A stdio MCP server started by the agent is a separate process, so how it reaches the app's
  state must be designed. *Done:* added to ADR-0025's uncertainties.
- **D-3.** The page head calling a model server meets CORS and mixed-content limits, untested.
  *Done:* added to ADR-0025's uncertainties.
- **D-4.** ADR-0025's review outcome was updated.
- **D-5.** Two details were not in the docs: the 30-credit minimum and the `session.tools_updated`
  event. *Done:* both are now attributed to what the probe observed.
- **D-6.** The D01 reason was moved to `notes`.

**Further notes:**

- **Q14:** removal by configuration meets the plan's definition. The offered-tools check must be
  mandatory and fail closed. With its tools hidden, Copilot still *attempted* built-ins, so hidden is
  not absent.
- **Q13 / finding 5:** agreed. The pseudo-terminal point is reasoning, not a probe.
- **Finding 2:** reworded to "not a pass on its own".

Position: AGREE on the Stage 1b verdicts and on the MVP set (BR5 + BR1 Claude/Copilot + BR2 serving
BR3), with D-1 recorded.
