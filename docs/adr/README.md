# Architecture decision records

One file per decision: context, decision, consequences, alternatives. A superseded record stays,
marked with what replaced it.

| # | Decision | Status |
|---|---|---|
| [0001](0001-native-protocol-client.md) | Speak herdr-core's own protocol; no HTTP, Refit or StreamJsonRpc | accepted |
| [0002](0002-one-sdk-package-hand-written-models.md) | One SDK package, hand-written models checked against the schema | accepted |
| [0003](0003-external-core.md) | Use the installed `hc`; never bundle a core in the MVP | accepted |
| [0004](0004-terminal-control-devolutions.md) | Devolutions.Terminal.Control with an input-source patch | accepted; hands-on check passed with the upstream PR's fixes |
| [0005](0005-input-routed-by-source.md) | Route input by source: keys, engine replies, focus, size | accepted |
| [0006](0006-workspaces-in-core-document.md) | Workspaces in core document `peguwire`, membership by label | accepted |
| [0007](0007-status-only-from-reports.md) | Show status only from what programs report; never infer | accepted; when a view marks read made precise by [0017](0017-unread-clears-on-focus.md) |
| [0008](0008-attach-visible-at-real-size.md) | Attach only visible panes, at their real size | accepted |
| [0009](0009-viewers-never-end-programs.md) | The app never ends programs or the core on its own | accepted |
| [0010](0010-app-updates-ask-first.md) | The app updates itself only when the person restarts or closes it | accepted |
| [0011](0011-remote-cores-one-per-window.md) | Remote cores: one per window, reached by a command, reconnected only on request | accepted; one per window replaced by [0015](0015-every-computer-in-one-window.md) |
| [0012](0012-free-layout-split-tree.md) | Free layouts are a split tree beside the pane list, at most eight panes | accepted |
| [0013](0013-platform-heads-gated.md) | One shared app, a head per platform; heads that cannot reach a core say so | accepted |
| [0014](0014-phones-pair-over-ssh.md) | A phone pairs with a computer and reaches its core over SSH (amended: any device) | accepted; an administrator's key line amended by [0022](0022-cores-started-over-ssh-run-unelevated.md) |
| [0015](0015-every-computer-in-one-window.md) | The desktop window shows every computer: one sidebar, panes from any computer | accepted |
| [0016](0016-ssh-asks-through-the-app.md) | ssh asks its questions (host key, password) through the app | accepted |
| [0017](0017-unread-clears-on-focus.md) | Unread clears on a second of keyboard focus, not on attach | accepted |
| [0018](0018-a-workspace-is-one-layout.md) | A workspace is one layout: no tabs | accepted |
| [0019](0019-pairing-transports.md) | Pairing offers several ways in, each a transport project of its own | accepted |
| [0020](0020-terminal-tabs-in-a-pane.md) | Terminal tabs in a pane | accepted |
| [0021](0021-pixel-art-for-the-pasture.md) | Pixel art for the Pasture | accepted |
| [0022](0022-cores-started-over-ssh-run-unelevated.md) | A core started over SSH runs without the administrator's rights; a locked-out core is offered a restart | accepted; amended 2026-11-29: `hc connect` unelevated too |
| [0023](0023-agents-reach-peguwire-through-a-command.md) | Agents reach Peguwire through a command and its skill, which also links computers over any transport; MCP later, as a wrapper | accepted for the program (built, 0.3.0, `report` only); verbs, skill and linking proposed; amended 2026-11-30: command `peguwire`, skills installed by *Teach agents Peguwire* |
| [0024](0024-the-pasture-becomes-a-game.md) | The Pasture becomes a game: a fact layer and a life layer, sheep as logical agents, free (CC0) art only, Barn and Shepherd's house, local quests, no XP | accepted |
