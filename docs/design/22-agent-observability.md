# 22 — Agent observability and session continuity

> **Status:** built (2026-12-04). MVP steps 1–5, MVP+1 (lineage, *Start fresh*), the D21 cue, the 22d
> review's steps 1–6 and MVP+2 (designs 25–28) are built: 0.3.0 shipped the reporter, set-up,
> context and limits, notifications, history, lineage and *Start fresh*; 0.4.0 the 22d fixes, history
> fields and reporter refresh; the next release adds the Agents window, shared tree, *may be stuck*,
> the advice log and *Update…*. Built differently from the text: nothing happens at `PreCompact`
> (D19); the fresh agent gets its first prompt on its command line, not typed by `SendAsync`; §J's
> quota strip became status-bar warnings and its flyout a dialog (D21 step 4); §F's "history not
> supported" became D14. §A is Peguwire as it was on 2026-11-28. Open items, including Qwen Code,
> are in [plan.md](../plan.md#agents).

## As built

- **Reporter** `src/Fili.Peguwire.Command` (assembly `peguwire`, NativeAOT): `peguwire report <agent>
  [<event>]` from each agent's hooks (and Claude's status line), one adapter per agent (Claude Code,
  Codex, Gemini CLI, Copilot CLI, OpenCode); label `peguwire.agent`; history in core document
  `peguwire.history` (`Reporting/History.cs`). Formats in `src/Fili.Peguwire.Agents` (`AgentRecord`,
  `HistoryDocument`, `ProjectId`). Built per system by `build/reporters.cs`.
- **Set up reporting** (Settings › Agents): `AgentSetup/` (`SetupPlans`, `AgentSetupService`,
  `ReporterRefresh`, `AgentSetupViewModel`), insertions only, *Remove* and *Update…*.
- **In the app:** `Terminals/AgentReport.cs` and `AgentTexts.cs` (context bar, pane header line,
  *Agent details*, usage warnings); `Terminals/AgentAlerts.cs` and `AlertDesk.cs` (alerts and system
  notifications, with the desktop and Android heads' services); `Terminals/StartFresh.cs` and
  `Sessions/FreshSizes.cs` (*Start fresh* and its cue); `Terminals/TerminalLineage.cs`;
  `Sessions/HistoryArchive.cs` (the local archive).
- **After the MVP:** the *Agents* window (design 25), the shared working tree (26), *may be stuck*
  (27), the advice log (28).
- What each agent reports, area by area, is in [built.md](../built.md#agents).

Evidence lives beside this file:

- [22a — agent capability matrix](22a-agent-capabilities.md) (Claude Code, Codex, Gemini, Copilot,
  OpenCode, Cursor, Aider and eight minor agents; every cell tagged documented / verified / inferred / unknown)
- [22b — research evidence](22b-research-evidence.md) (~40 sources, graded by type, with a "not found" list)
- [22c — existing solutions](22c-existing-solutions.md) (~45 tools, licence and verdict for each)

Tags used here: **[V]** verified on this machine on 2026-11-28, **[D]** documented (source in 22a–c),
**[I]** inferred, **[A]** assumption.

The brief asked for the original specification's requirements, thresholds and phases to be
classified one by one (§F). Only the discovery instructions reached this session, so §F works from
what the brief itself implies (an *Agent Observability page*, context-utilisation thresholds for
restarts, recovery, productivity measurement). §G Q1 asks for the rest.

---

## A. The existing application

What matters for this work (full picture: `04-final-architecture.md`, the repo's `CLAUDE.md`):

| Area | What exists | Reuse |
|---|---|---|
| Stack | Avalonia 12, net10.0, CommunityToolkit.Mvvm, MS DI/Hosting, HerdrNet; desktop, Android, iOS, browser heads | — |
| Data model | `TerminalMirror` (HerdrNet) fed by `events.subscribe`; one `Machine` per computer; view models sync once per UI turn | **Yes**: any new per-terminal fact arrives through the same mirror |
| Agent status | Only OSC 7501 (ADR-0007): `TerminalDisplayRules` maps to NoStatus / Idle / Done / Working / NeedsYou / Ended; `turn` vs `herdr.seen` gives unread (ADR-0017) | **Yes**: the observability facts sit beside it, never replace it |
| Agent surfaces | Sidebar *agents* section grouped by need (`AgentsViewModel`), state pixel art everywhere, pane header word, *Next needing you*, the Pasture window (ambient), taskbar badge (`IAppBadge`, Windows) | **Yes**: the place to show context, quota and attention reasons |
| Notifications | In-window notices with a history of 20 (`ShowNotice`, `RecentNotices`); taskbar badge. **No OS toast, no tray** [V] | Extend if desktop notifications are wanted (§G) |
| Continuity | *Start again* (ended terminal → same command, same folder); `WorkspaceDocument.Programs` records each reporting agent's command; Claude's conversation id read from `sessions\<pid>.json` and recorded as `--resume <id>` (`ClaudeSessions`, `ILocalProcesses`) | **Yes**: the resume half of "fresh vs resumed" already exists |
| Persistence | Core documents (`peguwire`, shared by every viewer, ≤1 MiB, versioned), labels, local `settings.json` | Core documents/labels for shared state; nothing new |
| Remote | Every computer in one window (ADR-0015), pairing over SSH / gateway / relay / RDP; phones and pages view only | Telemetry carried by the core reaches all of these with no extra work |
| Background | None: the app is a viewer; the core owns the processes (ADR-0003) | See §I: the core already persists the latest state |
| Agent control | Proposed, not built: console program `peguwire` + `peguwire --skill`, `peguwire bridge` (design 21, ADR-0023). Since then: the desktop's own `bridge` shipped in 0.2.2; the verbs and `--skill` are still not built | **Yes**: the reporter in §I is a subcommand of the same program |
| Diagnostics | File logger, never terminal bytes or parameters; `UiLagMonitor` | Same rules apply to telemetry (no prompts, no notes logged) |
| Tests | xUnit on Microsoft.Testing.Platform: 331 unit, view tests on the headless platform, live runs on scratch sessions and a Linux VM | Same; telemetry tests use scripted 7501 reports as today |
| Constraints | ADR-0009 (the app never ends a program unasked), ADR-0018 (nothing in the main window without a purpose), owner's Pasture cut list (no leaderboards, no "answer time", no stat leaves the device) | Bound the scope in §F/§L |

## B. Herdr Core capabilities (hc 0.1.21 installed; schema 0.1.22 vendored in HerdrNet)

| Capability | Status | Notes |
|---|---|---|
| Program-reported status | **[V]** | OSC 7501 root record: `state` (idle/working/done/blocked/error), `kind` (permission/question/auth), `msg`, `title`, `progress`, `app`; `turn` rises when state leaves working |
| **Extra named records** | **[V] experiment 1–2** | `ESC ] 7501 ; id=<name>:state=…:msg=<base64> BEL` lands in `Terminal.records[<name>]` without touching the root status. `msg` carried a JSON object intact. `progress` is dropped unless working/blocked |
| Record from a captured child | **[V] Windows, experiment 3** | A child whose stdout is captured can still publish a record by writing to `CONOUT$` (on Unix `/dev/tty` [I]) |
| Record from Claude's own hooks | **[V] fails on Windows, spike S1** | Claude 2.1.332 runs hooks and the status line on a console of their own: `CONOUT$` opens, but nothing reaches the core |
| **Label from Claude's own hooks** | **[V] works, spike S1** | Hooks and the status line inherit `HC_TERMINAL_ID` and `HC_SESSION`; `hc label $HC_TERMINAL_ID peguwire.<x>=<base64 JSON>` takes ~20 ms and arrives as a `labels` event. Carried context 6 %, 5-hour limit 11 % with its reset time, and the session id. Labels outlive the program, so the app ignores them on an ended terminal and checks the session id |
| **Label from other agents' hooks, Linux** | **[V] works, 2026-11-29** | Codex hooks and `notify`, Gemini hooks and an OpenCode plugin all set labels (exit 0) |
| Record (`/dev/tty`) from hooks, Linux | **[V] depends on the agent** | Works from Gemini hooks, Codex `notify` and an OpenCode plugin (in process); fails from Codex hooks (no controlling terminal), as Claude's do on Windows. Labels are the one route that works everywhere |
| Claude Code emits 7501 natively | **[V]** | `app: claude-code`, no hooks configured; added in 2.1.295 [D] |
| Context, tokens, quotas | **Not in Herdr** | Nothing in the schema; must come from the agent (§C) |
| Lifecycle events | **[D][V]** | `events.subscribe`: created, lost, restarted, finished, removed, status, turn, title, labels, size, doc; `missed` + snapshot on overflow |
| Labels | **[D]** | Free-form `key=value`, evented, persisted by the core. Fallback transport if records cannot be written (S1) |
| Core documents | **[D][V in app]** | Opaque JSON ≤1 MiB, versioned, evented by name/prefix; already used for the layout |
| Parent/child | **[D]** | `parent`, `notify`, `wait --children`: lineage of agents started through `hc run` comes for free |
| Process facts | **[D][V]** | `foreground` (name, argv, cwd, pid); on Windows always the shell (0.1.21) |
| Remote | **[D][V]** | `machine.*`, `hc connect` over any carrier; `file.read`/`machine.exec --on` can read a remote file (e.g. a transcript) without a helper |
| Persistence/recovery | **[D]** | Terminals outlive clients; `server.restart` adopts programs; `keep` |
| Notifications | **[D]** | Parent notes only (agent→agent); nothing for people |
| Custom events / extensibility | **[D]** | No plugin system in hc; records, labels and documents are the extension points |
| Monitoring while the client is closed | **[I]** | The core keeps each terminal's latest records and labels; a viewer that opens later sees the current state, not the history |

**Integration opportunity:** custom agent telemetry needs no new transport. A tiny reporter run by
the agent's own hooks writes a named 7501 record; the core stores it, every viewer (desktop, phone,
page, another computer) receives it through the subscription it already has, and it disappears with
the program.

## C. Agent capability matrix (summary of 22a)

| | Claude Code | Codex | Gemini / Antigravity | Copilot CLI | OpenCode | Cursor | Aider |
|---|---|---|---|---|---|---|---|
| State without config | **OSC 7501** [V] | **OSC 7501** [V] (working, blocked/permission, done) | none [V] | **OSC 7501** [V] (working, blocked/permission) | none [V]; a plugin can write it [V] | — | bell |
| Context % | status line [D][V] | rollout `token_count`: `model_context_window` + last usage [V] | footer / compression events | `/context` | screen only [V]; session tokens in plugin events [V] | status line [I] | — |
| Tokens | status line, OTel, transcript | `PostModelRequest.token_usage` hook [V], rollout [V] | OTel; session files | `events.jsonl` usage records: tokens, cost, AI credits, lines changed [V] | plugin events (`session.updated`: tokens, cost) [V] | stream-json | — |
| Quota + reset time | status line, subscribers [D][V] | rollout `rate_limits.primary`: `used_percent`, `resets_at`, `window_minutes` [V] | — | UI only | own budgets | UI only | — |
| Compaction events | `PreCompact`/`PostCompact` hooks [D] | hooks, app-server | `PreCompress` hook | `preCompact` hook | server events | `preCompact` hook | — |
| Resume by id | `--resume <id>` [V] | `codex resume <id>` | `--resume` | `--resume` | `--session` [?] | `--resume` | — |
| Attach to a running TUI | status line/hooks only if configured before launch | app-server only with `--remote` | — | — | **yes** (shared server) | — | — |
| Config change needed | none for 7501; settings for status line/hooks | `config.toml` | `settings.json` | hook files | pairing | `hooks.json` | flags |

**VM probe (2026-11-28, Linux test machine, no agent signed in):** each agent started in a scratch
core's terminal. **Copilot CLI 1.0.117 and Qwen Code 0.29.0 report OSC 7501 on their own** [V]
(Copilot `idle`; Qwen `blocked`, kind `auth`, at its sign-in screen), which no documentation found
said. Claude 2.1.332 had not reported yet on its first-run screen (it does once set up [V on Windows]).
Codex 0.172.0, Gemini CLI 0.71.1, OpenCode 1.19.6, Cursor 2026.11.22 and Aider 0.86.2 reported
nothing before sign-in. Installed per user under the VM's home
(Node 24 in `~/.local/node`), no system packages.

**VM verification (2026-11-29, signed in by the owner):** one short task per agent in scratch core
`pw-verify` (a shell command, then one needing approval), sampling `hc get` every 1.5 s. Test
config only on the command line (`codex -c`) or in the scratch folder (`.gemini/settings.json`,
`.opencode/plugin/`, `opencode.json`); a reporter that logs field names and numbers only.

- **Codex 0.172.0 reports 7501 itself** (`app=codex`): working → done, and `blocked`/`permission` at an
  approval [V]. Hooks need the person's trust inside Codex (*Hooks need review*), which Codex records
  as hashes in its `config.toml`: the opt-in happens in the agent, as D9 wants. `SessionStart`,
  `PostModelRequest` (tokens per request), `Stop` and `notify` ran and set labels. Every hook gets
  `transcript_path`: the rollout JSONL's `token_count` events carry `model_context_window` and
  `rate_limits` (`used_percent`, `resets_at`), so context % and quota come from there [V]. A Codex
  started before sign-in keeps a background `codex app-server` that still thinks it is signed out
  (restarted by hand).
- **OpenCode 1.19.6 reports nothing itself**, and by default runs shell commands without asking. A
  plugin in `.opencode/plugin/` receives `session.status` (busy/idle), `permission.asked`,
  `session.idle`, `session.compacted`, `session.updated` (tokens, cost); writing 7501 to `/dev/tty`
  from it gave working → `blocked`/`permission` in the core, and labels worked [V]. Context window
  size is not in the events seen [?].
- **Gemini CLI 0.71.1 reports nothing itself**, even while retrying. Project hooks
  (`SessionStart`, `BeforeAgent`, `PreCompress`) ran with a terminal: a 7501 record and a label both
  arrived [V]. Its model answered 503 *high demand* throughout (Google's side), so no completed turn
  was seen. Later (step 1): `PreCompress` (trigger `auto`) fires at the start of **every** turn,
  between `BeforeAgent` and `AfterAgent`, so it is no compaction signal [V]. Once the VM's keyring
  worked, Gemini asked for its API key again (it had kept it in its own file while there was none).
- **Copilot CLI 1.0.117 reports 7501 itself** (`app=copilot`): working → `blocked`/`permission` [V].
  Project hooks (`.github/hooks/*.json`) ran with a terminal and set labels: `sessionStart`,
  `userPromptSubmitted`, `preToolUse`, `permissionRequest`, `Notification`, `sessionEnd`; no tokens
  in them. `~/.copilot/session-state/<id>/events.jsonl` has `session.usage_record` per call (input,
  output, cache, reasoning tokens; cost; AI credits) and `session.shutdown` (premium requests, lines
  added/removed, per-model totals) [V]; no context window size or quota reset found. Sign-in needs
  an unlocked secret service: the VM's desktop logs in without a password, so its login keyring
  stayed locked until replaced by an empty-password one (test VM only).
- **Qwen Code**: signed in to OpenRouter, but its configured free model is withdrawn (404); untested
  past it.
- **Claude on Linux**: not signed in on the VM (not chosen); the label route is proven on Linux with
  the others, Claude's on Windows.

Findings that shape the design:

1. **Claude, Codex, Copilot and Qwen report 7501 on their own** [V]; Gemini and OpenCode need a
   hook or plugin for state. **Context % and quota resets come locally from Claude's status line
   and Codex's rollout file** [V]; the others give tokens, not the window or limits [D/V].
2. **Hooks are the common denominator** (Claude, Codex, Copilot, Gemini/Antigravity, Cursor, Kiro,
   Droid, Crush, Qwen): one config change, no special launch, session start/stop/compaction/permission
   events.
3. **ACP cannot attach to a session the person is typing in** (stdio, client-spawned, headless) [D].
   It suits agents Peguwire would launch and drive itself, which is not this product.
4. **OpenTelemetry needs launch-time environment and a collector**, and the GenAI conventions are still
   *Development* [D]. It gives tokens and cost, rarely context % or quotas.
5. Claude hooks cannot emit 7501 through their documented `terminalSequence` output (only OSC
   0/1/2/9/99/777) [D]: the reporter must write to the console device (S1) or use `hc`.

## D. Research findings (summary of 22b)

- **No evidence-based context-% restart threshold exists.** Degradation with length is real and
  monotone in every benchmark (Lost in the Middle, RULER, NoLiMa, Chroma's context-rot report, Du et al.
  2025), but it is a function of **absolute tokens, model and task**, not of % of the window, and no
  study links context fill to coding-agent outcomes. A threshold such as "restart at 70 %" would be
  invented. *Implication:* show context as a fact; never trigger on it alone.
- **Compaction is lossy but not clearly worse than restarting.** Probe-based scores of 3.35–3.70/5
  (Factory), Anthropic calls compaction the "least intelligent point"; yet newer models are trained to
  work across compactions, and Anthropic dropped resets for Opus 4.5. No controlled fresh-vs-compact
  comparison for coding agents was found. *Implication:* compaction count is a soft cue for "consider a
  handoff", not a verdict.
- **Structured handoffs help long work** (Anthropic's long-running harness: progress file, feature
  list, init step) — vendor demonstrations, not controlled studies.
- **The best-supported warning sign is repetition:** the same failing action or error again and again
  (SWE-smith, MAST, OpenHands' stuck detector). It is strongly model-dependent and has false positives
  on legitimate polling.
- **Weak or misleading signals:** permission-request frequency (no support), raw session length
  (confounded by difficulty), user interruptions (experienced users interrupt *more*), and the agent's
  own "done" (premature victory is documented).
- **Measuring productivity is hard:** METR's RCT found experienced developers 19 % slower while
  believing they were 20 % faster. Self-report is not an outcome.

## E. Existing solutions (summary of 22c)

None is worth taking as a dependency. Copyleft or unlicensed tools (Claude Squad AGPL, cmux GPL,
Basic Memory AGPL, Serena GPL, Phoenix ELv2, disler's hooks dashboard with no licence, Task Master's
Commons Clause) are inspiration at most. Worth borrowing as ideas, written fresh:

| Idea | From | Use here |
|---|---|---|
| A `SessionStart` hook that reports the session id, with a validated resume argv | herdr TUI (Apache-2.0) | Strengthens *Start again*'s `--resume`, remote computers included |
| Monotonic sequence in reports so a stale one loses | herdr TUI | Reporter record carries `seq` |
| Chain the single status-line slot instead of replacing it | ccstatusline and others | Integration wraps the person's own status line (this machine has one) |
| Circuit breaker: no file change, same error repeated, output collapsing | Ralph loop | Later: "may be stuck" rule |
| Loop detection: identical tool calls, repeated chunks | Gemini CLI, OpenHands | Later: from `PostToolUse` hooks |
| Handoff written at `PreCompact` | Continuous-Claude | MVP+1: handoff file before compaction |
| Burn rate to predict quota exhaustion | Claude usage monitors | Later: "at this pace, limit at 15:40" |

## F. Requirements assessment

| Requirement (as implied by the brief) | Classification | Why |
|---|---|---|
| Know which agent needs attention | **Confirmed — largely exists** | 7501 states, unread, *Next needing you*, badge, Pasture. Gap: no OS notification, no "why" beyond the state |
| Context utilisation per agent | **Partially supported** | Claude only, through its status line (config change). Others: later, per agent |
| Restart recommendation at a context threshold | **Recommended modification** | No evidence for a threshold (§D). Show facts plus explained cues; no % trigger |
| Token consumption / cost | **Partially supported** | Claude status line has cost; per-agent otherwise. Show, do not rank |
| Account usage limits and resets | **Partially supported** | Claude subscribers [D][V]; Codex through app-server only. High value: "rate-limited until 15:00" |
| Compaction events and count | **Confirmed (Claude, with hooks)** | `PreCompact`/`PostCompact`/`SessionStart source=compact` |
| Measure reasoning degradation | **Technically unsupported** | No validated mechanism; never claimed |
| Agent-state inference from screen text | **Rejected** | ADR-0007; herdr TUI does it, Herdr Core and Peguwire deliberately do not |
| Monitoring existing sessions | **Partially supported** | 7501 yes; richer data only for sessions started after the integration is installed |
| Launch agents through a special integration (ACP, app-server) | **Recommended for a later phase, if ever** | Replaces the TUI the person uses |
| Monitoring while the client is closed | **Supported for current state, not history** | The core keeps the latest records; history needs a running writer (§I) |
| Remote machines | **Supported** | Records travel through the core; the reporter runs where the agent runs |
| Automatic restart / recovery | **Requires clarification; recommended later** | ADR-0009: the app never ends a program unasked. A confirmed *Start fresh* action fits; automatic does not |
| Cross-provider handover | **Later** | A handoff file is provider-neutral; launching another agent with it is a template |
| Productivity analytics, agent/model comparison | **Requires clarification** | Conflicts with the owner's Pasture rules (no leaderboards, no "answer time"); evidence says outcomes need tests/commits, not counts |
| An *Agent Observability page* | **Recommended modification** | ADR-0018: the sidebar, pane header and Pasture already are the agent views; add detail where the agent is, plus an optional window (§J) |
| Sensitive data | **Newly identified** | Never store prompts, messages, `compact_summary` or Cursor's `user_email`; telemetry is numbers and ids only |
| Not breaking the person's own status line | **Newly identified** | This machine already has one (`statusline.ps1`); the integration must chain it |
| Opt-in integration with undo | **Newly identified** | Writing an agent's settings is the person's decision; shown diff, backup, *Remove* |
| Stale telemetry | **Newly identified** | A record from a dead program must not show; records clear on exit, labels do not |

## G. Clarification questions

Asked in chat on 2026-11-28; answers are recorded in §M when given.

1. **The original specification.** Only the discovery instructions arrived. Is there a separate spec
   (page layout, thresholds, phases) to assess item by item?
2. **Which agents matter now?** Recommended: Claude Code fully first (only one installed, richest
   data), Codex second through hooks. Affects every phase after the MVP.
3. **May Peguwire add to an agent's own settings** (Claude: chain the status line, add hooks), with
   consent, a shown change, a backup and *Remove*? Without it the MVP is 7501 alone, which already
   exists. Recommended: yes, opt-in per computer.
4. **Desktop notifications** for "needs you" and "limit reset": wanted, and on phones too? The app has
   none today. Recommended: yes on the desktop, off by default when the window has focus.
5. **Restarts:** passive facts only, a confirmed *Start fresh with handoff* action, or automatic?
   Recommended: the confirmed action (ADR-0009), never automatic.
6. **Productivity analytics and comparisons:** in scope? Recommended: not in the MVP; a local,
   opt-in intervention log first (§9 of the brief), and no comparisons until it has data.
7. **History while the app is closed:** is "current state when you open it" enough, or must history
   be kept with no viewer running? Recommended: current state now; history later in a core document.

## H. Proposed enhancements (beyond the brief)

| Enhancement | Problem | Value / evidence | Complexity | Phase |
|---|---|---|---|---|
| Reporter as `peguwire report` in the ADR-0023 console program | Telemetry needs a writer per agent | One shipped program for control, bridge and telemetry | S | MVP |
| Quota strip with reset countdown | "Why did it stop?" when a 5-hour limit hits | High: a stopped agent with a known resume time | S | MVP |
| "Rate-limited until HH:MM" state with a notice at reset | Agents idle silently until someone looks | `StopFailure` matcher `rate_limit` [D] | S | MVP |
| Session id from `SessionStart` for remote computers | *Start again* reads Claude's id only on this computer | Same id everywhere through the record | S | MVP |
| Handoff file at `PreCompact` | Context lost in compaction | Anthropic harness pattern [vendor] | M | MVP+1 |
| *Start fresh with handoff* (confirmed) | Restart without losing the thread | Evidence favours briefs over long histories, weakly | M | MVP+1 |
| Lineage view from `parent` | Which agent started which | Free from hc | S | MVP+1 |
| Conflicting agents: two live agents in the same repo and branch | Silent edit collisions | `cwd` + `git` on that machine; no study, clear harm | M | **Built** as design 26 (D27): a shared working tree |
| "May be stuck" from repeated identical failing tool calls | Loops waste tokens | Best-supported indicator (§D) | M | **Built** as design 27 (D28) |
| Burn-rate quota forecast | Plan before the limit | Monitors do it; arithmetic only | S | **Built** with step 4 (`AgentTexts.FullAt`) |
| Local intervention log | Lets the app test its own advice | Brief §9; 22b §(c) | M | **Built** as design 28 (D29) |
| Codex and OpenCode adapters | Other agents | 22a | M each | **Built** (with Gemini and Copilot) |

## I. Architecture

| | A. Extend client only | B. Client + service | C. Herdr-native | D. ACP/OTel first | **E. Hybrid (recommended)** |
|---|---|---|---|---|---|
| Fits today's design | Good | Adds a daemon | **Best**: same mirror, same core | Poor: replaces the TUI | **Best** |
| Telemetry | Only what the app can read (local files) | Same, always on | What agents report | Rich, but only for launched agents | Agents report through hooks into the core |
| Remote computers | Local files only (or `file.read --on`) | Service per computer | **Free** | Collector per computer | **Free** |
| Client closed | Nothing | Yes | Latest state kept | Collector | Latest state kept |
| Phones and pages | No | No | **Yes** | No | **Yes** |
| New infrastructure | None | Service, install, updates | None | Collector, launch wrappers | One reporter command |
| Provider churn | Parsers break | Parsers break | Hook formats change | Spec in flux | Adapter per agent, small |

**Recommendation: E, which is C plus a thin per-agent adapter.**

```text
agent hook / status line ──► peguwire report <agent> (reads stdin JSON, keeps numbers only)
                                   │ label peguwire.agent=<base64 JSON> through hc (S1: the console route fails in Claude's hooks)
                                   ▼
                           Herdr Core (keeps latest per terminal, evented)
                                   │ events.subscribe (already open)
                     ┌─────────────┼──────────────┐
                  desktop        phone          another computer's viewer
```

- **Record shape** (`peguwire.agent`, msg = JSON, frozen once published): `v`, `seq`, `agent`, `session`,
  `model`, `ctx` {`used`, `size`, `pct`}, `compactions`, `lastCompact`, `limits` {`5h`, `7d`: `pct`,
  `resetsAt`}, `rateLimitedUntil`, `cost`. Numbers and ids only.
- **Adapters** turn one agent's hook or status-line JSON into that shape; Claude first. The Claude
  status-line adapter runs the person's own status line and prints its output unchanged.
- **The app** reads label `peguwire.agent` in the mirror, with the same "status only from reports"
  rule: no label means no data, never zero; an ended terminal's label is ignored; a Claude's reported session is what
  *Start again* resumes when the processes here do not say (D22).
- **Rejected:** a background service (the core already persists the latest state), an OTLP collector
  (launch-time setup, no context %), ACP (cannot watch a TUI), transcript parsing (undocumented format;
  kept as a fallback reader only if S1 fails everywhere).

## J. User experience

No new page in the MVP: the agent views exist and ADR-0018 asks every element to earn its place.

- **Agent row (sidebar):** a thin context bar under the name when a record exists; tooltip with
  tokens, compactions and model. Rate-limited agents show their reset time in place of the age.
- **Pane header:** beside the state word, context % and compaction count; click opens the detail.
- **Agent detail flyout** (from row ⋮ or the header): session id, model, context, compactions with times,
  limits with reset times, why it needs attention, actions (*Start again*, later *Start fresh with
  handoff*).
- **Quota strip:** one line at the sidebar's foot per account seen (5 h and 7 d, reset time). It appears
  only when a record carries limits.
- **Attention reasons:** each cue states its evidence ("compacted 3 times in 40 min", "rate-limited
  until 15:00"), never a score.
- **Notifications (if Q4 yes):** OS notification for needs-you and limit reset; aggregated, snoozable,
  silent while the window has focus.
- **Pasture:** hover shows context and the reset time; no new pictures.
- **Later:** an *Agents* window (like the Pasture) for a table of every agent across computers, if the
  sidebar proves too small.

(As built: *Agent details* is a dialog, not a flyout; there is no quota strip, only status-bar
warnings near or at a limit (D21 step 4); notifications are one per alert and withdrawn when
answered (22d step 5); the *Agents* window compares sessions (design 25).)

## K. Risks

| Risk | Mitigation |
|---|---|
| A hook process has no terminal, so no record | Confirmed (Claude on Windows, Codex on Linux); labels through `hc label $HC_TERMINAL_ID` proven on both systems instead |
| Agents' own files change shape (Codex rollout JSONL is undocumented) | Read only the last `token_count`; unknown shape → no data; versioned adapter |
| An agent runs commands unasked (OpenCode's default) | Not ours to change; the plugin reports what happens |
| `hc` not on the hook's PATH (remote Linux non-interactive) | Reporter uses HerdrNet directly (the console program), not the `hc` CLI |
| Breaking the person's status line or hooks | Chain, never replace; backup; *Remove*; diff shown before writing |
| Status line runs often (every update) | Reporter writes only on change, rate-limited; measured cost per call |
| Undocumented fields change (Claude status-line JSON) | Versioned adapter; unknown shape → no record, never a wrong number |
| Stale data from a dead program | Records clear on exit [D]; label fallback dated and checked against `pid` |
| Sensitive content leaks into telemetry | Whitelist of numeric fields; tests that reject any free text |
| False "needs attention" cues | Explained cues only; no thresholds without data; dismissible |
| Scope creep into analytics | MVP excludes comparisons; owner's Pasture rules apply |

## L. MVP and roadmap

Riskiest part first (workspace rule): **can the agents' own hooks publish something that reaches
the app?** Answered: yes, through labels, on Windows (Claude) and Linux (Codex, Gemini, OpenCode).
Revised for D10 (several agents), D12 (comparisons), D14 (history document), D15 (notifications).

| Step | What | Acceptance |
|---|---|---|
| S1 spike | Hooks → reporter → core | **Done** [V]: labels everywhere; records only where the hook has a terminal |
| S2 spike | Reporter cost per Claude status-line call; the person's status line printed unchanged | **Done** [V] 2026-11-29: a C# wrapper starts the person's status line first, builds the record and runs `hc label` while it runs, then prints the child's bytes. Windows, the owner's PowerShell status line (median 354 ms alone): **NativeAOT +7 ms**, framework-dependent +45 ms (runtime start); `hc label` alone 11 ms, hidden behind the child. Output byte-identical to the child's in 20/20 runs and to a direct run (clock line aside). So the reporter ships **NativeAOT** |
| 1 **built** 2026-11-29 | `src/Fili.Peguwire.Command` (assembly `peguwire`, NativeAOT, 3 MB on win-x64, no trim/AOT warnings with HerdrNet). 47 unit tests, each seen red on a planted bug. Live: Claude on Windows (status line wrapped, output unchanged; context, tokens, cost, 5h/7d limits), Codex, Copilot, OpenCode on the Linux VM (OpenCode working → blocked/permission → done through the reporter). Found live: Gemini's `PreCompress` fires every turn, so Gemini compactions are not counted; OpenCode's plugin must pass only `OpenCodeAdapter.Events` (hundreds of others held OpenCode up). Open: **packaging** (release packs Linux on a Windows runner, and NativeAOT cannot cross-compile to Linux: a Linux job, or framework-dependent on Linux) | |
| 1 (plan) | `peguwire report <agent>` in the console program (ADR-0023), record v1, adapters **Claude** (status line + hooks), **Codex** (hooks + last rollout `token_count`), **Gemini** (hooks), **OpenCode** (a plugin file Peguwire writes, which also writes 7501 for state), **Copilot** (hooks + last `events.jsonl` usage). Qwen once verified past sign-in | Unit tests per adapter on recorded JSON, each red on a planted bug; live on the VM |
| 2 **built** 2026-11-29 | `Terminals/AgentReport` reads the label (version 1 only; an ended terminal's, a bad share or a wrong type is ignored, never zero); `AgentTexts` says it. Agent row: a 3 px context bar, the facts in its tooltip and spoken name. Pane header: "context 42% · compacted 2 times", a click opens **Agent details** (a dialog, not a flyout, so phones get it too; also in the row menu when the agent reports). Usage-limits line at the foot of *Agents*, one per agent from its newest report (the core names no account), reset times in its tooltip and spoken name. 28 texts in four languages. 31 unit tests and 1 view test; 22 + 7 planted bugs each turned a test red. The view test found that a TextBlock is heard as its text whatever name it has: the limits line is named on its border instead. Live: the `peguwire` command wrote records onto the demo core (two Claude, one Gemini) and the core holds them as written. Dropped by D22 (2026-11-30): ignoring a record whose session differs from the recorded program's; the reported session is recorded for *Start again* instead | |
| 2 (plan) | App reads the record: row bar, header, flyout, quota strip; four languages; accessibility names | View tests; live on the demo core with scripted records |
| S3 spike | Can a settings change through a core come back byte for byte? | **Done** [V] 2026-11-29: `file.read`/`write`/`edit` through hc 0.1.21 on Windows and Linux kept BOM, CRLF, tabs, Unicode and a missing final newline; an edit back gave the bytes exactly (19/19 each); an edit whose text is not there fails and leaves the file; a non-UTF-8 file is refused (`not_text`); a written file arrives on Linux as mode 664 (`chmod` through `machine.exec`) and keeps its mode when rewritten |
| 3 **built** 2026-11-29 | `AgentSetup/`: `SetupPlans` plans each agent's change **as insertions only** into its user-wide settings (Claude `settings.json` hooks, and the person's own status line chained by a pipe: `peguwire report claude --statusline-tee \| { their command }`, a new reporter mode; Gemini `settings.json` hooks; Codex `[[hooks.Event]]` tables appended to `config.toml`; OpenCode a plugin file and Copilot `~/.copilot/hooks/peguwire.json`, both written whole and deleted on Remove). Each hook passes its event's name, which also makes each inserted piece unique, so **Remove** deletes exactly those pieces. A file in another shape is refused (the person sets it up by hand); a piece changed since makes Remove refuse and name the backup. `AgentSetupService` finds a computer's places from its shell (agents' own overrides: `CLAUDE_CONFIG_DIR`, `CODEX_HOME`, `COPILOT_HOME`, XDG), copies the reporter there (D18), backs the file up, writes with the whole file as read as the edit's "old" (a file changed after it was shown is not overwritten) and records the undo **on that computer**, so Remove works from any viewer. Settings › Agents lists every computer's agents; *Set up…* shows the change line by line first. Release: a `reporters` job per system; `build/reporters.cs`. 26 texts in four languages. Tests: 61 plan, 22 service, 7 view-model unit tests, 2 for the new reporter mode, 1 view test; every one red on a planted bug (41 plants; the first run of the harness tested nothing, an xunit v3 filter AND, and was redone). **Live** [V]: on the Linux test machine, in a scratch home with copies of the real settings, all five set up through a real core and removed: Claude, Codex and Gemini files back byte for byte (a CRLF/tab file included), both own files deleted, no records left; the set-up `config.toml` loaded by Codex itself. Found live: Codex keeps its hook trust in `[hooks.state."…"]` tables, which the first conflict rule refused; now only `hooks` inline or one of our events as a plain table or key is refused. OpenCode, with the plugin the app wrote, reported working → blocked/permission → done with model, tokens and context. The wrapped status line printed byte for byte what the person's own does, through `sh` on Linux and Git Bash on Windows | Round trip leaves settings byte-identical: **met** |
| 3 (plan) | *Set up reporting* (Settings › Agents, per computer, per agent; D9): shows the change, backs up, writes, *Remove*. Codex then asks the person to trust the hooks itself | Round trip leaves settings byte-identical |
| 4 **built** 2026-11-29 | **Rate-limited:** `AgentReport.RateLimitedUntil` is the reset of the fullest usage window resetting after the stop (the later of equally full ones), only from the agent's own numbers; the row shows "until 15:00" in place of its age, in its tooltip and spoken name, until that time passes; the details say "since 13:50, until 15:00". **Alerts:** `AgentAlertWatch` says a terminal that came to need the person and a reset whose time passed, once each and only when seen happening (a terminal first seen needing you, or a stop first seen after its reset, says nothing); `Route` puts a reset in the window's notice, and everything into one system notification while the window is not in front and notifications are on. Checked at every refresh and on the window's 20 s timer. **Notifications** (`ISystemNotifications`, D15): Windows through WinRT called as COM (the head is plain `net10.0`; app id `FiliArrochada.Peguwire` registered under HKCU at the first notification, a tag per terminal so a newer one replaces it), Linux through `org.freedesktop.Notifications` (Tmds.DBus.Protocol, already brought by Avalonia), Android a channel (`agents`), the Android 13 permission asked at start, and `KeepRunningService`, a special-use foreground service with its own ongoing notice (channel `background`). Off by default on a computer, on on a phone; Settings › General › *Notifications*, and *Keep running in the background* where the head can. A phone's front and background come from `IActivatableLifetime`; a desktop window opened without the focus counts as not in front. 14 texts in four languages. **Riskiest part first:** a toast from a plain `net10.0` process with no shortcut, proved in a spike (Windows accepted it and recorded it under the registered id). Tests: 18 unit tests; 24 planted bugs each turned one red (of 25 planted, one found dead code, removed; one first found a test that could not fail, strengthened; the reset logic's three were planted again after the live fix). **Live** [V]: Windows on the demo core with scratch settings: a reset fired 17 s after its time as a notice while the window was in front, nothing sent; with the window behind another, a reset and a permission request were one toast, recorded by Windows for `FiliArrochada.Peguwire`. Found live: the watch's first look ran before the terminals arrived, so a reset already past was announced; now only a stop seen before its reset is (a test reproduces it). Linux test machine (Xfce, after installing `xfce4-notifyd`: the minimal desktop had no notification service): both alerts reached `Notify` with the right words (seen with `dbus-monitor`), shown on screen. **Not yet:** Android on a device (none attached); iOS and the browser have no system notifications (alerts in the window only, while open); clicking a desktop notification does not bring the window forward (Windows: it does since 2026-11-30, through link `filiarrochada-peguwire:` started as a plain start, proved live with a test link; Linux through the `default` action and `ActionInvoked`, live 2026-11-30 on the test machine: on Xfce a click on the notification's body only dismisses it, and the action shows as a button labelled "Peguwire", which brings the minimised window back with the focus). Since 2026-11-30 a click also opens the terminal the notification names (owner: "it didn't select the terminal"): the first one needing you it lists (all of them came to need you at the same look), none for a reset alone (`AgentAlertWatch.Route`'s `Open`). It travels as `NotificationLink` (`filiarrochada-peguwire:open/<computer key/address, escaped>`): on Windows the toast's link starts the app with `--open "%1"`, taken only when that is the whole command line (a quote in a link from a web page could add arguments), and `SingleInstance` passes it to the running app (`show <link>`); on Linux the process keeps each notification id's terminal; on Android the tap's intent carries it as data, which Avalonia hands the app as an activation. `MainViewModel.OpenNotifiedAsync` picks only among the rows shown. Live 2026-11-30 on Windows (the dev build as the person's app) on the Linux test machine (Xfce's button) and on an Android phone (Honor, out of sight, the tap): each opened that terminal in the pane | Live with a scripted record: **met** on Windows and Linux; Android on a device: **open** |
| 4 (plan) | Rate-limited state and reset notice; desktop notifications **opt-in**, phone **opt-out** with *Keep running in the background* (Android foreground service; iOS only while open) (D15) | Live with a scripted record; Android on a device |
| 5 **built** 2026-11-29 | **The reporter** keeps one entry per agent session (agent and session id) in core document `peguwire.history` (`History`, `HistoryEntry`: model, start and end, turns, tokens, cost, premium, compactions, limit hits; numbers and ids only; unknown fields kept), updated at **each turn's end** rather than at the session's end, which most agents' set-up hooks do not deliver (and a crash then loses at most a turn): Claude `Stop`/`StopFailure`, Codex `Stop` or notify's `agent-turn-complete`, Gemini `AfterAgent`, Copilot `agentStop`/`sessionEnd`, OpenCode `session.idle` (`IAgentAdapter.TurnEnds`; a test checks set-up delivers one for every agent). `hc` has no document command, so the reporter reaches the core itself (`HerdrConnection.ConnectAsync` on the inherited `HC_SESSION`), reads, updates and writes with the version read, again on a conflict (five tries, three seconds at most); a session without an id is not kept. Over **768 KiB** (the core refuses over 1 MiB) the sessions that ended longest ago go, never the one written. **The app** (`Sessions/HistoryArchive`) copies every entry each computer's document shows, at connection and at every change, into `history/<core id>.json` beside the settings (merged by agent and session, the later end winning; written under an exclusive open, as several windows share the folder; a file it cannot read is kept aside), so rotation loses nothing this device saw (D14); a page keeps none. **Riskiest part first:** a document written by the NativeAOT reporter from a terminal, over a connection of its own: no trim or AOT warnings, the reporter now 6.3 MB on win-x64 (was 3). Tests: 19 for the history and the reporter, 11 for the archive; 21 planted bugs each turned one red. **Live** [V] on a scratch core: one turn's end wrote its entry; ten agents' turns ending within 34 ms gave ten entries in ten writes, none lost; the document survived a core restart (`hc server stop`, `start`); filled to 823 KB (6000 sessions were refused by the core, over 1 MiB), one turn's end brought it to 786,313 bytes, under the budget, dropping the 204 oldest; the app archived all 4297 sessions under the core's id, and after the document rotated again it still held the dropped ones (4502 against the document's 4297). Not yet: anything that shows the history (MVP+2) | Survives with no viewer running: **met**; rotation tested: **met** |
| 5 (plan) | Session history: the reporter appends a compact summary per session (agent, model, duration, tokens, compactions, limit hits; numbers only) to core document `peguwire.history`, rotated under 1 MiB; the app archives older entries locally (D14) | Survives with no viewer running; rotation tested |
| MVP+1 lineage **built** 2026-11-29 | `Terminals/TerminalLineage` reads the core's `parent` (a bare address, on the child's own machine: `vm/t2`'s `t1` is `vm/t1`, never this computer's `t1`) and nothing else; a parent the list does not hold is not named. `TerminalListViewModel` gives every row "started by lead" / "started tests, lint" by the titles shown (a name given in Peguwire, which arrives after the sync, is followed), in the row's tooltip and spoken name. Two texts in four languages. 7 tests; 6 planted bugs each turned its test red, and the seventh found a real bug first (the bare `t1` matched this computer's). Spike [V] on scratch core `pw-lineage`: `hc run` from inside t1 gave t2 `"parent":"t1"` (and `die_with_parent`). Not done: lambs in the Pasture (design 23's renderer); reading the rows live through UI Automation was refused in auto mode, so the owner looks by eye | Owner's review |
| S4 spike (handoff) | Can Peguwire get a running agent to write its handoff, know when it has, and check the file without reading it? | **Done** [V] 2026-11-29, Claude Code 2.1.332 on Windows, scratch core and folder: `terminal.send` (HerdrNet `SendAsync`, `wait: true`) pasted the request into Claude's prompt and submitted it; the reply came back when the turn ended (`reason: status`, `status: done`, turn +1), 9 s each time. **The agent may decline**: a session with nothing done said so and wrote nothing, so success is the file being there afterwards, never the turn's end. `file.read` past the end tells existence with no text: `invalid_params` ("the file has 61 lines") when it exists, `not_found` when not, so D19 holds. Found: `send`'s `if` takes only `idle` or `working` (an agent after a turn says `done`: check the state ourselves, not working and not blocked); `send` waits for a draft the person is typing; a new folder first asks Claude's trust question (blocked), which `send` must not answer (no `force`). Claude's own docs: no agent turn at `PreCompact` (D19) | |
| MVP+1 start fresh **built** 2026-11-29 | `Terminals/StartFresh` (the flow, pure but for `ITerminalActions`) and three core calls on `ITerminalActions` with default bodies: `SendAndWaitAsync` (`terminal.send` with `wait`, never `force`, waiting again through one-minute check-ins for up to 15 min), `WaitNotWorkingAsync`, `FileExistsAsync` (S4's read past the end; logs the answer's kind, never the path). Offered in the row menu for a live, reporting agent that is neither working nor needing the person; *Start fresh with handoff…* confirms first, naming the file it will ask for (D11). The new terminal is the old one's program in the agent's folder, in its workspace, on its machine, with no name and no other label (its sheep, pin and reports stay with the old one); a typed agent is typed again without `--resume`/`-r`/`--resume=`/`--continue`/`-c` or Codex's `resume`. The read request goes in only once the fresh agent says idle or done: one asking something first (a folder's trust) is left to the person. 13 texts in four languages, the two typed into the agent among them. Tests: 23 (12 facts, 11 rows); 17 planted bugs each turned one red. **Live** [V] on the scratch core through the app's own `CoreTerminalActions` (a file app): a Claude typed into PowerShell, after one small task, wrote its handoff, the file check said so (and false for a missing file), a fresh Claude started in a new terminal, read the handoff and asked the one open question it named; 12 s in all; the old terminal untouched. Not done: the menu seen by eye; Codex, Gemini, OpenCode and Copilot on the VM | Owner's review |
| D21 step 1 **built** 2026-11-30 | The reporter's record gains `turns` (each agent's turn ends, counted by `Reporter` for all), `turnStartCost` and `turnCost` (Claude: the session's cost at `UserPromptSubmit`, and the cost since, settling at the turn's end; a cost that went back says nothing) and `fromStart` (Claude's `SessionStart` from `startup` or `clear` before any turn: a resumed session is not fresh). A history entry gains `firstCtx` (context after the first turn of a session seen from its start: the measured "fresh" size; none otherwise, rather than a long session passed off as fresh), `lastCtx` and `lastTurnCost`. `ctx.used` already is what each request re-reads (input + cache read + cache write of the last request). Tests: 12; 10 planted bugs each turned one red (a `??=` that could never matter became `=`). **Live** [V] on a scratch core with Claude Code 2.1.332 wired as *Set up reporting* wires it (hooks and status line through the dev reporter): after start `fromStart: true, turns: 0, cost: 0`; turn 1 `turns: 1, turnCost: $0.164, ctx 51.5k` (the fresh size of this setup); turn 2 `turnStartCost: $0.164, turnCost: $0.046, ctx 52.4k`. Codex, Gemini, OpenCode, Copilot: turns counted, no turn cost yet (Codex reports no cost; per-turn tokens next) | Owner's review |
| D21 step 2 **built** 2026-11-30 | The app reads `turns` and `turnCost` (`AgentReport.Turns`, `TurnCost`; a cost below zero is none). `AgentTexts.TurnLine`: "each turn re-reads 84k tokens · last turn US$0.09", from `ctx.used` and `turnCost`, each part only when reported and above zero (a turn just begun has cost 0 and is left out, not shown as free). It sits in the pane header between context and compactions, in the row's tooltip, and as *Agent details*' row *Turns* ("3 · each turn re-reads …"; the count alone for an agent with no numbers). Not in the row's spoken name, which stays short. The longer line pushed the pane's title out of a half-width pane, so the header now places the title first and gives the line what is left, cut with an ellipsis (seen in the view tests' capture; the details say it whole). Texts in four languages; the demo's agents report turns, and Claude's a turn cost. Tests: 9 new cases and the changed expectations; 9 planted bugs each turned one red. Suite 1071 green | Owner's review |
| D21 step 3 **built** 2026-11-30 | The cue to start fresh. **Fresh size** (`Sessions/FreshSizes`): per core and agent, the median `firstCtx` of its 5 latest sessions that have one (one odd start does not decide it; per core because each computer loads its own instructions and tools into every agent); `HistoryArchive` sets it from the whole archive on every copy, also when the core's document is empty, and `TerminalListViewModel` gives each row its own (`SetFreshSize`), again when sizes change. **When** (`AgentTexts.FreshCue`): from context 50% (the owner's yellow band) or after a compaction, only while *Start fresh* is offered (between turns, D11), and with a measured size only when it is smaller than the context now. **What**: a header button before the state word, the warning colour, "↻ ≈ 51.5k" (unmeasured: "start fresh"); its tooltip and accessible name explain: "Start fresh with handoff: every turn re-reads 171k tokens now; a fresh session of this agent here began at about 51.5k tokens." A click opens the same confirmation as the row menu: an explained offer, nothing typed before the person says yes. The demo writes five past Claude sessions to its core, so *build-watch* (171k, 85%) offers "↻ ≈ 51.5k". Tests: 15 unit cases and a view test (drawn, named, the title still whole, the click asks); 14 planted bugs each turned one red. **Live** on the demo core: the archive kept the 5 sessions (median 51.5k), no errors logged. Suite 1086 green | Owner's review |
| D21 step 4 **built** 2026-11-30, for the owner to see and decide | Owner: the sidebar's usage line was clutter, "too much space occupied". Two reviews (a dense-tools designer, a heavy agent user) agreed: account usage matters only near a limit, and the line repeated *Agent details* and the rows' "until 15:00". So the line is gone (with `QuotaLine`, its records and texts), and the status bar shows `UsageWarning` chips only while needed (`AgentTexts.UsageWarning`): one per agent, from its newest report, when a window not yet reset is at 80% or more (its fullest: "claude 5h 86% · 1h0m left", warning colour, a warning glyph) or the agent stopped on a limit ("codex limited · until 15:00", error colour, a stop glyph). Tooltip and name: every window with its reset, then the sessions of that agent offering a fresh start, most re-read first (the heavy user's link to D21). A click opens that agent's details. Every window keeps its bar there. Left for later, from the reviews: a pace forecast ("full ≈ 15:40 at this pace") as a second trigger, and the reset notice naming the sessions to start fresh; never a saving claimed as a share of the account (no agent reports how re-reads count). Tests: 9 unit cases and a view test; 14 planted bugs each turned one red (two stayed green at first and got cases). Suite green | Owner deciding |
| D21 wording, 2026-11-30 | "each turn re-reads 84k tokens" undersold it: the context goes with every request to the model, and a turn makes one per tool call. Owner: "apply it". The header says **"84k tokens per request · last turn US$0.09"**; *Agent details* has a row *Each request*, "sends the whole conversation again: 84k tokens", and *Turns* keeps the count and the last turn's cost; the fresh cue's tooltip and the usage warning say "every request sends …". The cost stays per turn (prompt to answer). Four languages; one planted bug (the row dropped) turned two tests red. Suite 1092 green | Owner, 2026-11-30 |
| MVP+1 Start fresh on the VM, 2026-11-30 | *Start fresh* tried live on the Linux test VM's scratch core through the app's own `AgentSetupService` (reporting set up and removed again, each file back as it was) and `StartFresh.RunAsync`, with the reporter built there in Docker. **Codex** passes. **OpenCode** passes after two fixes: its plugin now reports `peguwire.start` as it loads (`OpenCodeAdapter.Started`, state idle), as no event of OpenCode's own says it is up; and a request typed at once after that was lost (measured: at once lost, 2 s later taken). **Copilot** passes after the design change below; it also stopped mid-handoff to ask permission (`mkdir`), and the wait took that stop for the turn's end and said no file was written: a turn stopped on a question is now not over (`CoreTerminalActions.TurnOver`), and the person's answer lets it go on. **Design change**: Copilot says it is idle while asking whether to trust the folder, and the read request typed then had its Enter answer that question (a rule broken: never answer a program's question). The fresh agent now gets the read request as its **first prompt on its command line** (`StartFresh.WithFirstPrompt`: `claude …`, `codex …`, `copilot -i`, `gemini -i`, `qwen -i`, `opencode --prompt`), so it asks its own questions first and reads once answered; nothing is typed into the agent. Another program keeps wait, settle (`ReadySettle`, 3 s), type. **Bug found and fixed** in *Start again* and *Start fresh*: a terminal whose own program is the agent (`hc run codex`; a Linux core names the agent itself) had the agent typed into itself (`MainViewModel.RunsItself`: started as recorded, nothing typed). **Gemini** passes too (later that day, its key saved by the owner in `~/.gemini/.env`; the default model answered 503 overloaded, so it ran with `-m gemini-3.5-flash-lite`): it asked permission mid-handoff, the wait went on through it, and the fresh one, started with `-i`, read the handoff. Tests: 24 new cases, 13 planted bugs each turned one red. Suite 1116 green | Owner's review |
| Step 4 on an Android phone, 2026-11-30 | Honor BVL-N49, Android 17, joined to a scratch core through a loopback web gateway over `adb reverse` (the pairing as a person does it, with the link handed over by adb). Notifications on by default, *Keep running* starts its foreground service. **No alert ever came while out of sight**, for three reasons, each fixed: (1) out of sight, Avalonia runs no work posted to its UI thread (any priority; its own activation events too, so 'hidden' was set only on return): the alert check moved to `AlertDesk` (one watch under a lock, for the window and `HiddenAlerts`, which follows every computer's mirror on its own thread and a 30 s timer while hidden), told of visibility by Android's activity lifecycle (`IAppVisibility`, `AndroidAppVisibility`); (2) without a battery exemption the connection went silent: turning *Keep running* on now asks Android once (`ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS`, permission declared beside its use); (3) Honor's own freezer froze the process anyway (`cgroup.freeze` 1 while Android said foreground service, not frozen) until *App launch* was set to manual with *Run in background*: no app can set that, so the setting's note now names it. Also fixed: back in front, a line counted as lost (the freeze taken for silence) waited for *Reconnect*: `ResumeReconnect` dials again on return and for a loss noticed within 20 s after (ADR-0011: coming back is the request); and an empty band above the top bar: the safe area came while the window's scale was still 1 (141 pixels taken as 141 units), and is now applied again when the scale changes. **Live** with the real build: an agent coming to need the person while Peguwire was on the home screen gave a system notification ('agent-i — requer ação · permission') within seconds; back in front after a 130 s freeze it reconnected 0.15 s later with no tap; the top bar sits under the clock. Tests: 10 new cases, 7 planted bugs each turned one red (the Android head's lifecycle, battery prompt and the inset fix were checked live only). Suite 1126 green | Owner's review |
| Looked by eye, then the step-4 ideas, 2026-11-30 | **Seen** on the desktop demo (Portuguese): the header "contexto 86 % · 171k tokens por pedido · último turno 0,09 USD · compactado 2 vezes · ↻ do zero ≈ 51,5k" fits, the cue opens the confirmation with Cancel focused, the row menu ends with *Recomeçar com passagem de testemunho…*, the status bar says "⚠ codex 7 d 97 % · faltam 1 d 23 h" in the warning colour (red only when stopped on a limit). Owner: make the two tweaks and build both ideas. **Confirmation**: above the body, the saving the cue offered (`AgentTexts.FreshSaving`, "Every request now sends 171k tokens; fresh, about 51.5k."), only while the cue is due and both sizes are known; the window's own title is the short *Start fresh* (an overlay keeps the question, its card's heading); every dialog window lost minimise (a minimised modal hid while blocking its owner) and a fitted one maximise. **Pace forecast** (`AgentTexts.FullAt`): a window's average pace since it opened (its share at the report's time over the time since reset − length) carried to 100%; only from 50%, only when that comes before its reset, never a time already passed (a report that old shows an agent no longer spending). A second trigger for the status-bar warning below 80% ("claude 5h 75% · full ≈ 15:00"), and a sentence in every warning's tooltip while a window fills at this pace. From one report, no history. **Reset notice**: "usage limit reset at 15:00; starting fresh would cut what each request sends: docs, api", the same agent's sessions offering the cue, the largest first (`AlertSubject.OffersFresh`, from the row; the phone's out-of-sight watch has no rows and names none). 4 texts in four languages. Tests: 5 new (13 cases), 2 updated (a 79% window with 2h left now forecasts); 7 planted bugs each turned one red. Suite 1136 green. Not tested automatically: the dialog window's buttons and title. **Wording, 2026-11-30 (owner)**: the cue is the icon and the number alone, "↻ ≈ 51.5k", in every language (its tooltip and name say it in words); the confirmation's line and the tooltip end "numa nova sessão, cerca de 51,5k" (English "fresh, about 51.5k"), the conditional rather than a past tense. | Owner to see |
| 22d steps 1–2 **built** 2026-12-02 | From the review (`22d-implementation-review.md`). **History fields** (additions only): the record and entry gain `origin` (a session start's own `source`, or `handoff`) and `from` (`<agent>:<session>` a fresh start replaced), `began`, `baseCtx` (the first request's context of a session seen from its start, the fresh size the cue should use instead of `firstCtx`, which holds the first turn's work), `ctx.cacheRead`; the entry also `ctxSum`/`ctxTurns`, `active` (prompt to turn end, where the agent says its prompt: not Codex) and `models` (turns per model). *Start fresh* sets `PEGUWIRE_FROM` on the new terminal through `terminal.run`'s `env`. **Riskiest part first:** that `env` adds to the core's environment rather than replacing it, and reaches a program started from that terminal's shell: proved on a scratch core (PATH, `HC_TERMINAL_ID`, `HC_SESSION` kept; a child process saw it). **Reporter fixes:** the record written whole through a temporary file under a lock held only for file work (2 s wait, then nothing written, never unlocked); the label after, under its own lock, always the newest record, so a failed `hc label` loses no count; `seq` continues across sessions; Claude's `Stop` with `stop_hook_active` and Copilot's `sessionEnd` no longer count a turn; a hook call of an unknown agent exits 0 silently; hook calls end within 6 s, a hanging status line is ended (whole tree) after 10 s; on Linux the records live in `$XDG_RUNTIME_DIR` or `~/.cache`; sessions and models not id-shaped dropped. The archive keys entries by agent, session and start, so a session rebuilt after rotation sits beside its earlier copy. Not done: skipping when `HC_SESSION` is missing (whether a default-core terminal sets it is not documented, and the person's own core may not be used to find out). Tests: 30 new, 2 rewritten (the start's freshness moved from Claude's adapter to the reporter); 28 planted bugs each turned one red (three confirmed by hand after the batch harness, which read only failure lines, missed them; one first found a test that could not fail, strengthened). **Live** [V] on a scratch core: the NativeAOT reporter (6.4 MB, no trim or AOT warnings) as Claude's hooks in a terminal started with `PEGUWIRE_FROM`: label and history entry carried `origin: handoff`, `from`, `baseCtx` 18,000 against `firstCtx` 42,000, `active` 1,295 ms for a 1.2 s turn, one turn for two `Stop`s; all seven calls exited 0 and printed nothing, the unknown agent's included. Suite 1303 green. **Existing set-ups keep their old reporter** until removed and set up again | Owner's review |
| 22d step 3 **built** 2026-12-02 | An honest cue (review §1 #2–#4). **Fresh size** (`FreshSizes.Measure`): the median `baseCtx` (the first request's context) of an agent's 5 latest sessions once any has one, else `firstCtx` as before; never the two mixed (live, `firstCtx` was 2.3 times `baseCtx`). Sessions started from a handoff count: `baseCtx` is taken before the handoff's work. **Payback** (`FreshSizes.PaybackRequests`): a request costs (uncached + 0.1 × cache read) input, the fresh session's with the same share cached; switching costs one request at today's size (the handoff turn) and the fresh session's cache write (1.25 × its size); the cue is shown only when that pays back within `PaysBackWithin` (20) requests, still only from the owner's 50% or a compaction (D21). Unknown cache split (Gemini, Copilot): nothing counted as cached. Tooltip and confirmation add "Writing the handoff and starting a new cache pays back after about N requests." (four languages). `AgentReport` reads `ctx.cacheRead`. Demo: past sessions carry `baseCtx` (median 20.6k) and reports a 90% cache, so *build-watch* offers "↻ ≈ 20.6k" (a demo core that already has a history keeps it: `hc server stop` on it first). The weights are the providers' list prices [I], no agent reports its own. Not done: by folder (no paths in the history, D7) or by model; idle time past the cache's lifetime (review #5). Tests: 7 new cases, 3 expectations updated; 6 planted bugs each turned one red. Suite 1319 green | Owner's review |
| 22d step 4 **built** 2026-12-02 | Safety (review §4 #16, #17, #19). **What is typed is shown**: `StartFresh.Plan` (`PlanFor`) settles before the person is asked the handoff request, the fresh agent's command and how it starts (typed into the new terminal's shell as a line, or run as its program) and the read request typed later for an agent with no first prompt; the confirmation shows them word for word (`StartFresh.Shown`, four texts in four languages) under the old explanation, and `RunAsync(plan)` does exactly that, so a layout document changed meanwhile changes nothing. **Typed lines** (`MainViewModel.CommandLine`, now null when unsafe): an argument a shell would read as more than text is refused, never escaped by guess: a control character anywhere (it would end the line), and for cmd `"` (ends the quotes, so `& …` after it runs), `%` and `!` (expanded inside quotes); cmd's backslashes before a closing quote are doubled; PowerShell's typographic quotes `‘ ’ ‚ ‛` are doubled like `'` (found here: the French read request's "s’est" ended its argument). *Start again* and *Start fresh* check the line before anything starts, and say why (`Notice_UnsafeCommand`). The recorded program comes from core document `peguwire`, which any core client can write: the confirmation now shows such a command before it runs. **Backups** (`AgentSetupService`): on Unix the backup folder is made 700 before anything is written there (or nothing is changed) and each backup 600; only the newest `BackupsKept` (3) per agent stay, by Peguwire's own names, another agent's and other files left alone. Not done: a whole file setup owns is still written without checking it is unchanged since read. Tests: 7 new (12 cases), 1 view test strengthened (the dialog shows the plan); 11 planted bugs each turned one red. Suite 1331 green | Owner's review |
| 22d step 5 **built** 2026-12-02 | Notifications (review §5 #21, #22, #24). **One per alert** (`AgentAlertWatch.Route` gives a `SystemNote` each): keyed by terminal for needing the person and terminal + `#reset` for a usage limit's reset (`SystemKey`), so a later look's notification replaces only the last about the same thing, never another terminal's still unanswered (before, several at once were one notification under key `peguwire`, which the next replaced); a click opens that alert's own terminal, a reset's none. The combined notification and its "and N more" text are gone. **Withdrawn**: `AgentAlertWatch.Answered` lists the terminals a look saw go from needing the person to anything else (answered here or on another device); `AlertDesk` withdraws their notifications (`ISystemNotifications.Withdraw`): Windows takes the toast out of the notification centre by tag and group (`ToastNotificationManager.History.RemoveGroupedTagWithId` through COM, vtable slots proved first by a spike [V]: a scratch app id's history counted 1, then 0 after the call; the scratch id removed), Linux closes it (`CloseNotification` with the daemon's id), Android cancels its id. A terminal merely gone from view (its computer out of reach) keeps its notification. **Retry** (`RetryGate`): Windows and Linux no longer turn notifications off for the run after one failure while Settings shows them on; they try again after 5 minutes (Linux also drops the bus, which may be what broke). Not done: #23 and #25 ([I], not seen); Linux's `CloseNotification` and Android's cancel not tried live. Tests: 5 new, 3 rewritten; 8 planted bugs each turned one red. Suite 1334 green | Owner's review |
| 22d step 4, owned files, 2026-12-02 | Review §4 #19's second half. `AgentSetupService.ApplyAsync` wrote a file it owns whole (OpenCode's plugin, Copilot's hooks file) without checking it was unchanged since read; now every file that was there goes through the same edit with the whole text read as its old text, so a change made meanwhile is refused by the core and nothing is written. One missing or empty when read is read again just before writing, and refused (`Setup_ChangedWhileShown`, four languages) if it appeared or filled meanwhile; the core has no create-only write, so that narrows the race rather than closing it. **Found**: `file.edit` finds the old text anywhere in the file, so text only added before or after it is not refused but kept beside the new content (and *Remove* of an owned file would then delete it with the file); a change inside the text is refused. Tests: 2 new; 2 planted bugs each turned one red. Suite 1336 green | Owner's review |
| 22d step 6, D23 and D24 **built** 2026-12-02 | The owner's decisions before MVP+2 (D23–D25). **D23** `AgentSetupService.RefreshReporterAsync`: where any agent has a setup record and this app ships a reporter for that computer's system, the copy there is replaced when the stamp beside it (`bin/peguwire.sha256`, written by every install) differs from this app's, chmod 755 on Unix; nothing on a computer that never opted in. `ReporterRefresh` (started in `App` beside the archive, only where reporters ship) runs it on every connection; a failure (a copy in use on Windows) waits for the next. **D24** `project` on the record and the history entry (once per session, the first seen kept): `ProjectId.Of`, HMAC-SHA256 of the hook's working folder (one spelling: no trailing separator; on Windows one separator and no case) under `project.salt` beside the reporter (32 random bytes, made once, 600 on Unix, a race lost reads the winner's). Per computer, as the fresh size is. Tests: 2 for D23 (3 planted bugs red), 4 for D24 (5 planted bugs red; the Unix file mode only checked off Windows). **Live** [V]: the NativeAOT reporter (6.5 MB, no warnings) run from two scratch folders on a scratch core: one folder gave the same id twice, the other its own, all calls exit 0 and print nothing, one 32-byte salt made. Suite 1342 green | Owner's review |
| MVP+1 next (plan) | *Start fresh with handoff*, from the row menu and Agent details, for an agent that reports and is not working or blocked; confirmed (D11), saying it will type one request into the agent. 1) `SendAsync` the request naming a new file `.peguwire/handoff-<yyyyMMdd-HHmmss>.md` in the terminal's folder (a new name each time, so "there afterwards" means "written now"; nothing of the person's is ever deleted), `wait: true`, re-waiting through check-ins; 2) check the file as S4 does; absent: say the agent did not write it and stop; 3) start the same agent (its *Start again* command without `--resume`) in that folder, in the same workspace, and when it first reports idle `SendAsync` "Read <file> and continue from where it stopped". The old terminal is left as it is (ADR-0009). Uniform across agents: no per-agent prompt flags (as built: the read request is the fresh agent's first prompt on its command line, per agent, `StartFresh.WithFirstPrompt`; see the VM row above) | Live on Claude (Windows), then Codex on the VM |
| MVP+1 (plan) | Handoff at `PreCompact`, *Start fresh with handoff* (confirmed, D11), lineage | Owner's review |
| MVP+2 | *Agents* window: comparisons by agent, model and workflow from the history, outcomes from tests/commits, local only (D12) | **Built** 2026-12-03 as design 25 (D26); outcomes from tests/commits later |
| Later | Stuck detection (repeated failing tool calls, 22b) **built** as design 27 (D28), intervention log; burn rate **built** with step 4 (`AgentTexts.FullAt`, "full ≈ 15:40") | Per item |

## M. Decision register

| # | Decision | Basis | State |
|---|---|---|---|
| D1 | Status still only from reports; telemetry likewise only from what agents report | ADR-0007 | Repo evidence |
| D2 | No context-% restart threshold; facts plus explained cues | 22b §(a) | Recommended |
| D3 | Telemetry travels through the core as a label set by the reporter (`hc label`), not a 7501 record: Claude's hooks cannot reach the terminal (S1) | Experiments 1–3, spike S1 | Recommended |
| D4 | No background service, collector or ACP in the MVP | §I | Recommended |
| D5 | No automatic restart; any restart is a confirmed action | ADR-0009 | Repo evidence |
| D6 | No new page in the MVP | ADR-0018 | Recommended |
| D7 | Never store prompts, messages or summaries | Repo logging rule | Repo evidence |
| D8 | Agent settings changed only with consent, chained, reversible | Brief §15 | Recommended |
| D9 | Agent settings may be changed: opt-in per computer, change shown first, backup, *Remove* (Q3) | Owner, 2026-11-28 | **Decided** |
| D10 | Several agents from the start, not Claude alone; install what can be installed on a test VM to verify (Q2) | Owner, 2026-11-28 | **Decided** |
| D11 | Restarts: a confirmed *Start fresh with handoff* action; never automatic (Q5) | Owner, 2026-11-28 | **Decided** |
| D12 | Productivity analytics with full comparisons (agent, model, workflow) are a goal (Q6). Revisits the Pasture's "no comparisons" for a separate view, not the Pasture; still local only, outcomes from tests/commits, not counts | Owner, 2026-11-28 | **Decided**, details open |
| D13 | No separate specification: the brief's hints are the spec, §F stands (Q1) | Owner, 2026-11-28 | **Decided** |
| D14 | Session history for comparisons lives in a core document written by the reporter (compact summaries, rotated under 1 MiB), so it is kept with no viewer running; Peguwire archives older entries locally (Q7) | Owner, 2026-11-28 | **Decided** |
| D15 | Notifications: **desktop opt-in**; **phone opt-out**, with an option to keep running in the background while minimised (Q4). Android: a foreground service with its own ongoing notification [I]; iOS cannot hold the connection in the background, so it gets only what arrives while open [I, to verify] | Owner, 2026-11-28 | **Decided** |
| D16 | Verify Codex, Copilot CLI, Gemini, Qwen and OpenCode past sign-in on the Linux test machine; the owner signs them in | Owner, 2026-11-28 | **Decided**; Codex, Gemini, OpenCode, Copilot verified 2026-11-29; Qwen waits |
| D17 | MVP as in §L (S2, steps 1–5), MVP+1 and MVP+2 after it; build starts on the owner's request | Owner, 2026-11-29: "ok for now" | **Accepted** |
| D18 | The app carries the native reporter for each system (win-x64, linux-x64, linux-arm64) and *Set up reporting* copies it to the computer through that computer's core (`file.write`, then `chmod` there); the release builds each on a runner of its own system (NativeAOT does not cross-compile) | Owner, 2026-11-29, over "person installs it" and "this computer first" | **Decided** |
| D19 | The handoff is written **by the agent**, as a file in its own working folder; Peguwire records only its path and never reads, copies or keeps its text, so D7 holds. **Only on *Start fresh with handoff*** (revised the same day): after the person confirms, Peguwire types one request into the agent's terminal as the person would, waits for that turn to end, then starts the same agent fresh in that folder, told to read the file. Nothing at compaction: Claude's docs give the agent no turn between `PreCompact` and the compaction (the hook's stdout only becomes summary instructions, `PostCompact` has no decision control, `SessionStart` `compact` adds context only after it), and a hook still prints nothing | Owner, 2026-11-29, over "Peguwire keeps it", "agent's own resume only", "also steer compaction" and "agent writes after compacting" | **Decided** |
| D21 | **The goal is per session: tell when a session would be cheaper started fresh** (owner, 2026-11-30: "our goal is to determine when a session needs a fresh start to lower token consumption"). Each request re-sends the conversation, so a turn's cost grows with the context; a fresh start with handoff brings it back to about the system prompt and the handoff. Plan: (1) the reporter says each turn's cost (`turnCost`, the change in the agent's own cumulative cost since the turn's prompt) and the history keeps a session's context after its first turn (`firstCtx`, the measured "fresh" size) and at its end; (2) the pane header and *Agent details* say "each turn re-reads 171k tokens · last turn $0.09"; (3) from the owner's yellow band (context 50%) or after a compaction, the header offers *Start fresh with handoff* with the saving, "↻ ≈ 20k", from this agent's earlier first turns: an explained cue, never automatic (revises D2: the trigger is the owner's own band); (4) the account's usage line shows in the sidebar only at 80% or when rate-limited | Owner, 2026-11-30: "ok" | **Decided** |
| D22 | **A Claude's reported session is used, never used to hide a report.** The rule "ignore a report whose session differs from the recorded program's" (§I) is dropped: after `/clear` or a new conversation the report changes at once and the recorded command later, so it would hide the fresh report, and it did nothing for an agent that quit (same session). Instead the session Claude's hooks report (an id `--resume` takes) is recorded as `--resume <id>` when the processes here do not say (another computer's Claude), and a new reported session records the command again even with the state unchanged (`MainViewModel.ReportedConversation`). Live 2026-11-30 (a `--profile` run against a scratch core on this computer, which the app treats as another computer's: no processes read): the first try recorded `claude-code --resume <id>`, the reported app's name, as a terminal whose own program is the agent was read as a Windows shell, so *Start again* ran the old command and typed that into it; fixed (`AgentProgram` takes such a terminal's own command line, `AgentProgramTests`), and the second try ran `claude.EXE … --resume <id>` and the conversation came back. A starting prompt in the command was kept, so the resumed conversation got it again: `ClaudeSessions.Resuming` now drops it when it is all that follows the program (`claude "…"`, also after `--continue` or `--session-id <id>`); further along it may be an option's value (some take several) and stays (owner, 2026-11-30) | Owner, 2026-11-30 | **Decided**, built, live |
| D20 | MVP+1 order: lineage first, then the handoff and *Start fresh*; the Android check waits for a device | Owner, 2026-11-29 | **Decided** |
| D23 | **An installed reporter is refreshed silently**: on each connection Peguwire replaces its own reporter copy on a computer where an agent was set up when it differs from this app's (`ReporterRefresh`, a stamp of its SHA-256 beside it); only Peguwire's program file, never an agent's settings; a copy in use is tried again next time. Over "ask once" and "keep Remove + Set up" (22d step 6) | Owner, 2026-12-02 | **Decided**, built |
| D24 | **A workflow is a project, as an id per folder**: the reporter records `project`, 16 hex digits of an HMAC-SHA256 of the session's folder under a salt made once beside the reporter on that computer (never the path, and not guessable from it; the same folder gives the same id there). Over "how a session began", "agent and model only" and "decide later" (22d step 6) | Owner, 2026-12-02 | **Decided**, built |
| D25 | **The *Agents* window shows measured comparisons only**: numbers side by side with how many sessions they come from, never a saving or a cause claimed (nothing controls for task size). Over "also estimate savings" (22d step 6) | Owner, 2026-12-02 | **Decided**, built |
| D26 | **The *Agents* window's measures as design 25 proposed them**: projects named by matching this computer's folders against their ids with the local salt (the id is never reversed; elsewhere numbered, renamable per device); outcomes from tests and commits later (D12's outcomes deferred); a value needs 5 sessions, and a measure an agent does not report is an X, never 0; built at once, on demo history, before real history accumulates (design 25 Q1–Q5) | Owner, 2026-12-03 | **Decided**, built |
| D27 | **Conflicting agents means a shared working tree**, not "same repo and branch": the reporter records `tree` (the HMAC of the working tree's root, found by walking up to `.git`, no `git` run; older reporters fall back to `project`); every live pair on one computer is marked quietly, louder (warning colour, a notice) only while both work at once; no system notification; no fix offered yet (design 26 Q1–Q5) | Owner, 2026-12-03 | **Decided**, built |
| D28 | **"May be stuck" is the same tool call failing 3+ times in one turn**, counted by the reporter under a local key (an HMAC of the call, never on the label), shown as `sameFails`; a quiet mark and one window notice, no system notification; existing Claude set-ups are offered an *Update*; Claude, Codex and Gemini now, each only from a failure its own payload states (design 27 Q1–Q5); Codex's states none, so it counts nothing (design 27 §8) | Owner, 2026-12-03 | **Decided**, built |
| D29 | **A local log of Peguwire's own advice**, on by default (over G6's opt-in: an opt-in log stays empty), on this device only, numbers and ids only: each *start fresh*, *may be stuck* and *shared tree* cue as first shown, what the person did through Peguwire and what followed; outcomes joined from the history archive; shown as an *Advice* tab in the *Agents* window under D25's rule, acted and not acted never called comparable; no randomised experiment now (design 28 Q1–Q4) | Owner, 2026-12-03 | **Decided**, built |
| D30 | **A cold prompt cache is no reason by itself to start fresh** (22d #5): the handoff's own request writes the whole conversation into the cold cache too, so both paths pay that rewrite and the payback is the same. What the cache changes: the session's miss rate (Claude's `misses` of `requests`) counts as rewrites to come, each of the whole conversation, which a smaller fresh session pays on fewer tokens; a cache write is priced by the cache's lifetime (1.25× for five minutes, 2× for one hour); a cold cache is said in the cue's tooltip and the confirmation. Over "show the cue whenever the cache is cold" and "only say it" | Owner, 2026-12-04 | **Decided**, built |
| D31 | **Start fresh replaces the old agent**: the fresh terminal takes the old one's place in every pane that showed it, and once the fresh agent is ready (its handoff given as its first prompt, or typed once it came up) the old one is ended, kept listed as ended; anything short of ready leaves it running. The confirmation says so (and is destructive), which makes it the person's explicit action (ADR-0009). The offer's first appearance for a terminal is marked by a line running twice round it, motion allowing. Over "keep the old one running out of sight" and "reuse the same terminal by typing the agent's exit command" | Owner, 2026-12-04 | **Decided**, built |

## N. Feasibility validation

| Claim | How known |
|---|---|
| Claude Code 2.1.332 reports 7501 with no hooks | [V] `hc get` on the default core (read only) |
| Status-line JSON has `context_window.*`, `rate_limits.*`, `cost.*`, `session_id` | [V] the person's own status line reads them; [D] |
| A named 7501 record is stored beside the root status and carries JSON | [V] scratch core `pw-discovery`, stopped afterwards |
| A captured child can publish a record via the console device | [V] Windows; Linux [I] |
| Claude hook/status-line processes can write a record | [V] **no** on Windows (own console), S1 |
| Claude hook/status-line processes can set a label through hc | [V] **yes**, ~20 ms, S1 (scratch core `pw-spike`, scratch `--settings`; the person's settings untouched) |
| Status-line `rate_limits` | [V] absent on the first render, present after the first answer |
| Labels outlive the program | [V] S1 (still there after kill) |
| Codex reports 7501 (working, blocked/permission, done); hooks and `notify` set labels; rollout has context window and limits | [V] Linux VM, scratch core `pw-verify`, 2026-11-29 |
| Gemini hooks set labels and write records; no 7501 of its own | [V] same; no completed turn (503 upstream) |
| OpenCode plugin events give state, permission and tokens; plugin-written 7501 reaches the core | [V] same |
| Copilot reports 7501; hooks set labels and write records; `events.jsonl` has usage and cost | [V] same |
| Wrapping the status line costs +7 ms (NativeAOT) and leaves its output byte-identical | [V] S2, scratch core `pw-s2`, made-up input, stopped afterwards |
| Qwen past sign-in; Cursor, Aider | [D] only |
| Hooks events and fields across agents | [D] 22a |
