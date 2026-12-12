# 0024 — The Pasture becomes a game

**Status:** accepted (2026-11-29); built in 0.3.0.

Decided by the owner. As built, grazing is the *working* fact,
the shepherd and the dog never walk, wildlife is not built, and the bleat sounds a needs-you fact
(design 24 PR-20). Amends [ADR-0021](0021-pixel-art-for-the-pasture.md) and design
`20` §3 (*Cut*) and §6. Design and decisions: `docs/design/23-living-pasture.md` (§M G8–G16).

**Context.** The Pasture (design 20) is an ambient window where every picture is a state. The owner
now wants it to be a full cozy game: a shepherd, a sheepdog, living sheep, buildings, quests, and
art from an asset pack. The 2026-11-26 cut list excluded all of these.

**Decision.**

- **Two layers.** A *fact* layer: poses, the gate, state bubbles, the dog's target, fleece (context),
  the trough (quota), the barn's sheep. Each comes from what agents or the core reported, as before
  (ADR-0007). A *life* layer: wandering, grazing between facts, the shepherd's walk, day/night,
  wildlife, sound. Life never uses a fact's picture, stops when motion is off, in *Quiet*, or when the
  window is hidden, and never stands in for a state (no rain for failure, no sleeping for no status).
- **Every action is instant.** The shepherd follows facts about the person (focused terminal,
  selection, window activation) and never gates an action. No manual steering.
- **Sheep are logical agents**: id in terminal label `peguwire.sheep`, what a sheep is in core
  document `peguwire.flock` (both names frozen once published). *Start again* carries the label over.
- **Art: only assets explicitly distributed for free** (owner, 2026-11-29: no name-your-own-price,
  pay-what-you-want, paid tiers, non-commercial or unclear licences; total cost €0), and no copyleft
  art (the app is all rights reserved). Primary pack: *Free 16x16 Mini World Sprites* (CC0), kept in
  the repo under `Assets/Pasture` and catalogued in `PastureSprites`, with Kenney's *Tiny Farm* and
  *Tiny Town* (CC0; an optional donation is fine, owner 2026-11-29) and the *monogram* pixel font
  (CC0); what they lack (sheepdog,
  fences, gates, trough, drystone walls) is drawn for Peguwire in its style. Every file is listed in
  `ASSET_CREDITS.md` (tested). The code-drawn art (ADR-0021) stays for HighContrast. State bubbles stay
  `StateArt` everywhere.
- **Working buildings:** the Barn (ended terminals and *Start again*) and the Shepherd's house
  (settings, looks). Others are decoration.
- **Quests** start as a local list in `peguwire.flock`; tracker sources later behind `IQuestSource`.
- **No XP or currency.** Later, cosmetic keepsakes only from verified tracker events, once per event id.
- Unchanged: nothing ends, removes or answers from the Pasture beyond the existing confirmed actions
  (ADR-0009); hovering never marks read (ADR-0017); every sheep is a named button.

**Consequences.** Sprite sheets beside the code-drawn art, one catalogue for both; the repo carries
CC0 PNGs (CI and releases build them as any resource). Pictures the pack lacks are ours to draw and
keep in its style. CPU budget for the life layer (design 23 §G).
2026-12-04: since 0.3.0 (owner, 2026-12-01) the Pasture is not a window: it shows in the main
window in place of the panes, on every head (design 20, D2). The "later" items came with it: a
workspace's quests can follow a tracker (GitHub, GitLab, Gitea, Jira or Azure DevOps, read with the person's own
command-line tool on that computer, `QuestSources`), and keepsakes are earned from GitHub's and
GitLab's verified events (`IKeepsakeSource`).
2026-12-12: the owner made the cutaway (design 31) the Pasture everywhere, release builds included, and
removed every other layout. The life layer, quests, keepsakes, trackers, bells, day and night and the
code-drawn art went with the scene that drew them; what stands from this decision is the sprite
sheets and their palette swaps, seasons, the shirt, the bleat, and the sheep as a logical agent in
`peguwire.flock`, whose fields (quests and looks included) stay frozen and are kept as they are.

**Alternatives.** Extend the Pasture inside the 2026-11-26 rules (recommended in discovery, not
chosen). Code-drawn art only (no licence risk, plainer look). A walkable, steerable shepherd (slows
actions, fights key bindings).
