# Discovery (web), 2026-12-05

## Method

Web searches (standard mode):

1. `dashboard to monitor multiple Claude Code Codex agents notifications open source 2026`
2. `voice interface for Claude Code agents talk to coding agent open source`
3. `mobile app supervise Claude Code sessions remotely approve permissions phone`
4. `open source AI desktop companion proactive agent memory voice 2026 github`

GitHub repository search (`gh api "search/repositories?q=..."`, sorted by stars, 5 to 8 results each):

- `claude+code+codex+gemini+dashboard+agents+in:readme+pushed:>2026-06-01`
- `coding+agents+supervisor+notify+claude+codex+pushed:>2026-06-01` (no results)
- `agent+client+protocol+client+multi-agent+pushed:>2026-06-01`
- `voice+claude+code+agents+pushed:>2026-06-01`
- `multiple+coding+agents+terminal+manager+pushed:>2026-06-01`
- `taskcue`, `agent+cockpit+claude`, `agent+inbox+coding+agents`, `codeisland+notch`, `companion+coding+agents+voice`

For each candidate I read the repository metadata (`gh api repos/<o>/<r>`), the top of the README and the licence
(`gh api repos/<o>/<r>/license`; where GitHub said NOASSERTION, the first lines of the licence file).
Nothing was cloned, installed or run. Star counts are as found and are not evidence of quality.
Search also turned up app-store-only products (Forge Remote, MobileCLI, Sessix, CodeVibe, VibeTerm, Notchcode).
I noted them but didn't catalogue them, because they have no source to read.

## Candidates

| Name | URL | Group | Licence | Last push | Stars (not evidence) | Decision | Reason |
|---|---|---|---|---|---|---|---|
| TapQ | https://github.com/spaceamoeba-t/tapq | coding-agent supervisor | Apache-2.0 | 2026-10-30 | 646 | include | A voice layer over Claude Code and Codex. You address an agent by name, and a small model routes the sentence to one agent. It asks "Claude Code or Codex?" when a bare "yes" is ambiguous, reads approvals aloud and summarises long replies. It answers "what is Codex doing?", and a journal kept per folder means a restart resends nothing. This is the closest thing found to Peguwire's spoken companion. |
| Heard | https://github.com/heardlabs/heard | coding-agent supervisor | Apache-2.0 (the engine; the Mac app is a product) | 2026-12-03 | 1124 | include | Speaks summaries of what Claude Code and Codex did, across sessions. Its Focus mode speaks only questions, approvals, results and failures, and the voice (Kokoro) runs locally. It gives a ready-made answer to "when should the companion talk". |
| Happy | https://github.com/slopus/happy | coding-agent supervisor | MIT | 2026-12-05 | 24971 | include | Mobile (iOS, Android, web) and desktop apps over Claude, Codex, Grok, Gemini and any ACP agent. Sessions sync through an end-to-end encrypted relay, with push notifications. It reuses the subscriptions people already pay for, and several people can share a session. The largest open competitor for the "my phone supervises my agents" half. |
| amux | https://github.com/mixpeek/amux | coding-agent supervisor | MIT + Commons Clause | 2026-12-05 | 582 | include | Runs Claude Code, Codex and Gemini CLI workers from a dashboard and from Mac and iPhone apps. Its plugins let you ask "which of my agents need me" and delegate a task from inside the agent you are already using. Workers share a task board and wait out usage limits. The Commons Clause means ideas only. |
| CodeIsland | https://github.com/wxtsky/CodeIsland | coding-agent supervisor | MIT | 2026-12-03 | 2611 | include | Shows the status of 30+ coding tools in the macOS notch, with approve/deny and answers to an agent's questions. One click jumps to the exact terminal, tmux, zellij or Herdr pane. It shows Claude Code's "while you were away" recap and animates a mascot per tool by activity, with iPhone and Watch apps. A strong reference for a glanceable "who needs me". |
| Hermes IDE | https://github.com/hermes-hq/hermes-ide | coding-agent supervisor | BUSL-1.1 | 2026-11-30 | 363 | include | A desktop console that runs Claude Code, Codex, Copilot and OpenCode in real terminals. Each session shows one status (working, needs approval, asked you, done, error or idle) and says when that status is a guess. Adds an attention inbox and review by turn. The licence is source-available, so ideas only. |
| AgentPulse | https://github.com/jstuart0/agentpulse | coding-agent supervisor | MIT | 2026-11-23 | 35 | include | Watches Claude Code, Codex, Copilot CLI and OpenCode across machines, and can launch and control the sessions it starts. It ships an MCP server so one agent can list, launch and steer the others. That is the "your own coding agent is the brain" pattern Peguwire plans. |
| vibebuddy | https://github.com/semantic-craft/iOS-vibebuddy | coding-agent supervisor | MIT | 2026-10-14 | 92 | include | Calls itself a "companion" for Claude Code, Codex, Grok and Cursor. It has a task inbox and approvals on Mac, iPhone and Watch, plus summaries and voice through your own provider key. Monitoring works without any AI key. |
| Claw Fleet | https://github.com/hoveychen/claw-fleet | coding-agent supervisor | AGPL-3.0 | 2026-12-02 | 14 | include | One coordinating agent (Claude Code, Codex or DeepSeek) handles each idea. It proposes a split before fanning out sub-tasks and "only calls you when needed", which is the confirm-before-delegate flow. AGPL, so ideas only. |
| CliDeck | https://github.com/rustykuntz/clideck | coding-agent supervisor | MIT | 2026-11-25 | 162 | include | A browser workspace for Claude Code, Codex, Gemini and OpenCode, laid out as a chat list with unread counts and previews. You can talk to Claude and Codex sessions by voice, with a cost dashboard, or continue them in Telegram or WhatsApp. Agents can also set "monitors" that tell you when something changes. |
| Jarvis (isair) | https://github.com/isair/jarvis | companion | custom "Jarvis AI Assistant License" (opens like MIT; read it in full before any use) | 2026-11-19 | 2467 | include | A local, voice-first desktop assistant for Windows, macOS and Linux. You address it by name anywhere in a sentence, and a short rolling transcript lets it join a conversation already under way. It keeps memory as a diary plus a knowledge graph, redacts sensitive text before the model sees it, and uses MCP tools. |
| Claude Code Agent Monitor | https://github.com/hoangsonww/Claude-Code-Agent-Monitor | coding-agent supervisor | MIT | 2026-11-29 | 1231 | skip | A telemetry dashboard fed by hooks; adds nothing that AgentPulse and CodeIsland don't already show. |
| Pane | https://github.com/greenfield-inc/Pane | coding-agent supervisor | AGPL-3.0 | 2026-12-05 | 710 | skip | An agent-agnostic terminal development environment that overlaps Hermes IDE, with no companion layer. |
| Claude Squad | https://github.com/smtg-ai/claude-squad | coding-agent supervisor | AGPL-3.0 | 2026-11-13 | 8924 | skip | A tmux and worktree session manager with no attention or briefing layer. |
| Vibe Kanban | https://github.com/BloopAI/vibe-kanban | coding-agent supervisor | Apache-2.0 | 2026-12-01 | 28910 | skip | A kanban board that runs agent tasks; well known, and it starts its own agents rather than supervising existing terminals. |
| Crystal / Nimbalyst | https://github.com/stravu/crystal | coding-agent supervisor | MIT | 2026-02-26 | 3129 | skip | No pushes since February 2026; the project moved on as Nimbalyst. |
| cmux | https://github.com/manaflow-ai/cmux | coding-agent supervisor | GPL-3.0-or-later, server under BUSL-1.1 | 2026-12-05 | 29085 | skip | A terminal with agent notifications: a substrate, not a companion. The licence mixes copyleft and BUSL. |
| TUIOS | https://github.com/Gaurav-Gosain/tuios | coding-agent supervisor | MIT | 2026-12-05 | 6898 | skip | A terminal multiplexer with an agent inbox, approvals and MCP. It competes with the terminal layer under Peguwire, not with the companion (see below). |
| agentapi | https://github.com/coder/agentapi | coding-agent supervisor | MIT | 2026-09-13 | 1491 | skip | An HTTP wrapper around agent CLIs: plumbing with no supervision features. |
| Omnara | https://github.com/omnara-ai/omnara | coding-agent supervisor | Apache-2.0 | 2026-12-05 | 3480 | skip | Has pivoted to a self-hosted managed-agent platform and no longer supervises local agents. |
| Mjolnir | https://github.com/BrokkAi/mjolnir | coding-agent supervisor | GPL-3.0 | 2026-12-05 | 132 | skip | Manages sessions, quotas and environments: infrastructure with no companion. |
| agent-dashboard | https://github.com/bjornjee/agent-dashboard | coding-agent supervisor | MIT | 2026-07-12 | 27 | skip | A small tmux dashboard with no pushes since July. |
| code-by-wire | https://github.com/luojiahai/code-by-wire | coding-agent supervisor | MIT | 2026-11-14 | 74 | skip | A telemetry cockpit (context pressure, spend). The metrics are useful, but it has no triage or voice. |
| Taskcue | https://github.com/taskcue/taskcue | coding-agent supervisor | AGPL-3.0 | 2026-11-23 | 2 | skip | A canvas of sessions; too early to judge. |
| VoiceMode | https://github.com/mbailey/voicemode | coding-agent supervisor | MIT | 2026-12-02 | 1497 | skip | Adds voice inside one agent's session through MCP, not across agents. At most a reference for voice plumbing. |
| mcp-voice-hooks | https://github.com/johnmatthewtennant/mcp-voice-hooks | coding-agent supervisor | none stated | 2026-07-31 | 130 | skip | Voice for a single agent, and no licence. |
| peon-ping | https://github.com/PeonPing/peon-ping | coding-agent supervisor | MIT | 2026-11-06 | 5124 | skip | Plays sound effects only, with no content. It does show demand for audible "agent needs you" cues. |
| Nerve (OpenClaw) | https://github.com/daggerhashimoto/openclaw-nerve | companion | MIT | 2026-12-05 | 872 | skip | A cockpit for OpenClaw only. Its voice design deserves one look for the four-language requirement: explicit language selection, stop and cancel phrases in several languages, local Whisper. |
| herm | https://github.com/chryzxc/herm | companion | MIT | 2026-12-04 | 62 | skip | A notch companion for one agent (Nous Research's Hermes Agent), not for coding agents. |
| Linger | https://github.com/simplexai-labs/linger | companion | modified Apache-2.0 with extra conditions | 2026-12-04 | 6115 | skip | A general local PC agent with a proactive mode. It doesn't know about coding agents, and the licence is non-standard. |
| OpenHuman | https://github.com/tinyhumansai/openhuman | companion | GPL-3.0 | 2026-12-01 | 43027 | skip | Now describes itself as an agent harness; GPL. |
| Myo | https://github.com/mrjeeves/Myo | companion | MIT | 2026-06-04 | 1 | skip | Its "dream-mode" memory consolidation is an interesting idea, but it is a one-person experiment with no pushes since June. |
| Norma AI OS | https://github.com/multisoul-ai/Norma-AI-OS | companion | AGPL-3.0 | 2026-12-01 | 6 | skip | A very early macOS companion; AGPL. |
| cc-switch / EchoBird | https://github.com/farion1231/cc-switch | coding-agent supervisor | MIT | 2026-12-04 | 159180 | skip | Account and provider switchers and installers for agent CLIs, not supervisors. |

Considered: 34. Included: 11 (10 coding-agent supervisors, 1 companion).

## What this changes

- **Parts of Peguwire's companion idea already exist, and one project covers most of it.** TapQ gives
  spoken, name-addressed control of several coding agents. It routes a sentence to one agent,
  disambiguates a bare "yes", reads approvals aloud, gives spoken status and summarises long replies.
  It is limited to macOS, English, the OpenAI Realtime API, and Claude Code and Codex. The study has to
  state Peguwire's difference against TapQ: desktop and phone, five agents, four languages (European
  Portuguese included), and a brain that is the person's own agent or key rather than a fixed provider.
- **Many tools already answer "which agent needs me".** CodeIsland, Hermes IDE, vibebuddy, CliDeck,
  AgentPulse, amux and Happy all show per-session state and an attention inbox, and most allow approval
  from a phone. The study should treat the inbox as table stakes and weigh what none of them do well:
  a briefing that spans agents (Claude Code's own "while you were away" covers one session), and
  delegation with confirmation.
- **Letting the user's own agent manage the others is already a known pattern.** In AgentPulse it is an
  MCP server; in amux, plugins with `delegate` and `status`; in Claw Fleet, a coordinator that proposes a
  split before it starts. This supports Peguwire's "your own agent is the brain" assumption and gives three
  designs to compare. Claw Fleet's propose-then-confirm step is the closest to Peguwire's confirmation.
- **There is prior art for when to interrupt.** Heard's Focus mode speaks only questions, approvals,
  results and failures. Hermes IDE says when a status is a guess. Both are concrete rules to adopt or argue
  against.
- **Anthropic's own Remote Control and `/voice` cover the single-agent, Claude-only case.** Remote
  Control lets the Claude app drive a local Claude Code session, and `/voice` adds voice inside Claude
  Code. Peguwire's value is the layer above them, across vendors and sessions.
- **For several of these, licences limit reuse to ideas.** That covers Hermes IDE (BUSL), amux (Commons
  Clause), Claw Fleet (AGPL) and the cmux server (BUSL). Peguwire is all rights reserved, so no copyleft
  code may be copied from them. TapQ, Heard and CodeIsland are permissive.
- **CodeIsland already jumps to Herdr panes**, so the terminal layer under Peguwire is visible to
  competitors too.
