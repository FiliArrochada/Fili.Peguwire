# 0021 — Pixel art for the Pasture

**Status:** accepted, amended by [0024](0024-the-pasture-becomes-a-game.md) (2026-11-26); built in 0.2.0.

Decided by the owner. [0024](0024-the-pasture-becomes-a-game.md) (2026-11-29) brings sprite sheets,
buildings, a life layer, day and night. Amends the 2026-11-16 rule "pixel art is for states only"
(`14`, pass 25). Since 2026-12-01 (owner) the Pasture is no window of its own but shown in the main
window in place of the panes (`docs/design/20`, D2); the decision below is unchanged by that.

**Context.** Pixel art was limited to the state pictures (`StateArt` in a `PixelIcon`) after
decorative pixel icons made the window busy; every other icon is a Material `PathIcon`. The owner
wants supervising agents to feel like herding: a window of its own, the Pasture (`docs/design/20`),
where each agent is a sheep in a field posed by its reported state. That needs pixel pictures that
are not the 12-pixel state icons: sheep, grass, fences.

**Decision.** Pixel art is for states and for the Pasture. In the Pasture every picture shows a
state or where a terminal belongs: a sheep's pose is its state (only working and needs-you move,
through `PixelMotion`), the existing `StateArt` rides above it unchanged, a paddock is its workspace
and its mark is the workspace's `IdentityPalette` colour. The scene carries nothing that is only
decoration beyond the field it stands in. Outside the Pasture the rule is unchanged: pixel art for
states only, Material icons for everything else. The Pasture's art is drawn in code like `StateArt`,
recoloured by the theme, scaled in whole screen pixels.

**Consequences.** A new body of art to keep (about a dozen drawings) and silhouette passes logged in
`14`. The state rules hold inside it: no status is never drawn as idle or asleep, colour is never the
only cue, motion follows the system and Settings › Motion. Every sheep is a named button, so the
scene reads to a screen reader as the sidebar does.
2026-12-04: since 0.3.0 the code-drawn art is drawn only in the High Contrast theme; every other
theme draws CC0 sprite sheets (ADR-0024, `PastureScene`). The Pasture shows in the main window in
place of the panes, not in a window of its own.

**Alternatives.** A sprite-sheet PNG (fixed colours per theme, blurs at fractional scaling, an asset
pipeline). Keep the rule and build the view from 12-pixel state icons only (honest but not the game
the owner asked for). Pixel art across the whole app (the busyness pass 25 removed).
