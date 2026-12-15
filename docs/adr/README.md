# Architecture decision records

One file per decision: context, decision, consequences, alternatives. A superseded record stays,
marked with what replaced it. *Built* names the first release that carried the decision's code;
a consequence no longer true carries a dated note under it. What each feature does today is
[`../built.md`](../built.md).

| # | Decision | Status |
|---|---|---|
| [0001](0001-native-protocol-client.md) | Speak herdr-core's own protocol; no HTTP, Refit or StreamJsonRpc | accepted; built 0.1.0 |
| [0002](0002-one-sdk-package-hand-written-models.md) | One SDK package, hand-written models checked against the schema | accepted; built 0.1.0 |
| [0003](0003-external-core.md) | Use the installed `hc`; never bundle a core in the MVP | accepted; built 0.1.0 |
| [0004](0004-terminal-control-devolutions.md) | Devolutions.Terminal.Control with an input-source patch | accepted; built 0.1.0 |
| [0005](0005-input-routed-by-source.md) | Route input by source: keys, engine replies, focus, size | accepted; built 0.1.0 |
| [0006](0006-workspaces-in-core-document.md) | Workspaces in core document `peguwire`, membership by label | accepted, amended by 0018; built 0.1.0 |
| [0007](0007-status-only-from-reports.md) | Show status only from what programs report; never infer | accepted, amended by 0017; built 0.1.0 |
| [0008](0008-attach-visible-at-real-size.md) | Attach only visible panes, at their real size | accepted, amended by 0018, 0020; built 0.1.0 |
| [0009](0009-viewers-never-end-programs.md) | The app never ends programs or the core on its own | accepted; built 0.1.0 |
| [0010](0010-app-updates-ask-first.md) | The app updates itself only when the person restarts or closes it | accepted; built 0.1.0 |
| [0011](0011-remote-cores-one-per-window.md) | Remote cores: one per window, reached by a command, reconnected only on request | accepted, amended by 0015, 0016; built 0.1.0 |
| [0012](0012-free-layout-split-tree.md) | Free layouts are a split tree beside the pane list, at most eight panes | accepted, amended by 0018, 0020; built 0.1.0 |
| [0013](0013-platform-heads-gated.md) | One shared app, a head per platform; heads that cannot reach a core say so | accepted, amended by 0014, 0019; built 0.1.0 |
| [0014](0014-phones-pair-over-ssh.md) | A phone pairs with a computer and reaches its core over SSH (amended: any device) | accepted, amended by 0019, 0022; built 0.1.0 |
| [0015](0015-every-computer-in-one-window.md) | The desktop window shows every computer: one sidebar, panes from any computer | accepted; built 0.1.0 |
| [0016](0016-ssh-asks-through-the-app.md) | ssh asks its questions (host key, password) through the app | accepted; built 0.1.0 |
| [0017](0017-unread-clears-on-focus.md) | Unread clears on a second of keyboard focus, not on attach | accepted; built 0.1.0 |
| [0018](0018-a-workspace-is-one-layout.md) | A workspace is one layout: no tabs | accepted, amended by 0020; built 0.1.0 |
| [0019](0019-pairing-transports.md) | Pairing offers several ways in, each a transport project of its own | accepted; built 0.1.2 |
| [0020](0020-terminal-tabs-in-a-pane.md) | Terminal tabs in a pane | accepted; built 0.1.2 |
| [0021](0021-pixel-art-for-the-pasture.md) | Pixel art for the Pasture | accepted, amended by 0024; built 0.2.0 |
| [0022](0022-cores-started-over-ssh-run-unelevated.md) | A core started over SSH runs without the administrator's rights; a locked-out core is offered a restart | accepted; built 0.3.0 |
| [0023](0023-agents-reach-peguwire-through-a-command.md) | Agents reach Peguwire through a command and its skill, which also links computers over any transport; MCP later, as a wrapper | accepted; built 0.3.0 (`report` only) |
| [0024](0024-the-pasture-becomes-a-game.md) | The Pasture becomes a game: a fact layer and a life layer, sheep as logical agents, free (CC0) art only, Barn and Shepherd's house, local quests, no XP | accepted; built 0.3.0 |
| [0025](0025-companion-in-its-own-projects.md) | The companion lives in projects of its own: a core with no UI or brain, one project per brain kind, views in the app | proposed |
| [0026](0026-companion-words-store.md) | The companion's words are kept on the device, apart from settings and logs; only the person writes notes | proposed |
| [0027](0027-companion-brain-contract.md) | One brain contract, and BR5 (code, no brain) is always there; no silent failover | proposed |
| [0028](0028-companion-agent-containment.md) | A coding agent used as the brain is contained, its offered tools checked every turn, and self-tested per version | proposed |
| [0029](0029-companion-tool-bridge.md) | Agents reach the companion's tools through `peguwire mcp --pipe`; tools read or propose, never act | proposed |
| [0030](0030-companion-proposals-and-consent.md) | The companion proposes and the person confirms; consent per path and per data class | proposed |
| [0031](0031-companion-speech.md) | Speech through one interface per direction; local by default, cloud input by opt-in | proposed |
| [0032](0032-companion-on-device-brain.md) | An on-device brain: a private `llama-server` on a Unix socket, `ModelBrain` over it, every answer fact-checked | on hold (D70: no model within 2.5 GB passed S1) |
