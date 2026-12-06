# 23 — The living Pasture

> **Status:** built (2026-12-04; shipped in 0.3.0). It extends design 20 (ADR-0021) into a game, by
> ADR-0024; §Q is the record of what was built. Built differently from the text: the art is CC0
> sprite sheets, not code (G17, G18, so §E's recommendation was overtaken); the dog and the shepherd
> never walk; there is no journal, wildlife or weather; a sheep's card cannot rename its terminal.
> Since 2026-12-01 the Pasture shows in place of the panes, not in a window: read "the Pasture's
> window" below as that view. Reviewed in [24](24-pasture-review.md), whose findings PR-02…PR-29 are
> open (PR-01 is fixed); those and the rest left (Gitea keepsakes, weather, a week of use, a listen to the bleat) are
> in [plan.md](../plan.md#the-pasture).

## As built

- **Sheep identity** (§P): label `peguwire.sheep` on the terminal, core document `peguwire.flock`
  (`Pasture/FlockDocument.cs`, `FlockStore.cs`, one per computer, `Machine.Flock`); *Start again*
  carries the label; retired sheep kept, at most 100.
- **Scene** (§Q): `Pasture/PastureScene.cs` (`SpriteSheepView`, `PaddockField`, `BuildingPicture`;
  at most six walkers at once), sheets catalogued in `PastureSprites.cs` and credited in
  `ASSET_CREDITS.md`; looks and fleece by palette swap (`PastureDyes.cs`, `PastureWool.cs`); life in
  `SheepLife.cs`; High Contrast keeps the code-drawn art (`PastureArt.cs`).
- **Dog, gate, shepherd, lambs:** the dog sits by the sheep that has needed you longest
  (`Terminals/NeedsYouOrder.cs`, shared with *Next needing you*); a sheep asking permission stands
  behind a shut gate; the shepherd is drawn where the person's focus is
  (`PastureViewModel.PlaceShepherd`); lambs are terminals a sheep's terminal started.
- **Card and buildings:** `Pasture/SheepCard.cs` (click or Enter; double-click opens the terminal,
  G21); a barn per computer for ended agents; the Shepherd's house for the Pasture's settings
  (`PastureBuildings.cs`).
- **Quests and keepsakes:** `Pasture/PastureQuests.cs`, `QuestSources.cs` (`IQuestSource`: GitHub,
  GitLab, Gitea, Jira, Azure DevOps; `IKeepsakeSource`: GitHub and GitLab); only GitHub was run for
  real.
- **Sound:** `PastureBleat.cs`; Desktop `DesktopPastureSound.cs` (`WindowsPastureSound`,
  `LinuxPastureSound`).
- **Tests:** `FlockTests`, `SheepLifeTests`, `PastureWoolTests`, `PastureLooksTests`,
  `PastureBleatTests`, `QuestSourcesTests`, `PastureSpritesTests`, view tests.

The brief ("HERDR — Living Game World") asks for a cozy shepherding game in which real coding agents
are sheep. It is treated as a hypothesis: much of it is already built, some of it contradicts owner
decisions made on 2026-11-26, and some of it has no data to stand on yet.

Tags: **[V]** verified in the repo or on a page today, **[D]** documented, **[I]** inferred.

---

## A. What already exists (the brief assumed less)

| Brief asks for | In Peguwire today | Source |
|---|---|---|
| A game world over real agents | **The Pasture**: its own window (in place of the panes since 2026-12-01), a paddock per workspace, a 16-px sheep per reporting terminal, posed by its 7501 state; drag to another paddock; bells and seasons looks; phone/page overlay | `20`, `Pasture/` (1,213 lines) [V] |
| Pixel art | Drawn in C# (`PastureArt`, `StateArt`), recoloured by theme, whole-pixel scale, `PixelMotion` ≤ 3 changes/s | ADR-0021 [V] |
| Sheep = agent, pasture = project | Sheep = terminal whose program reported; paddock = workspace; hillside = no workspace; computer = badge on the paddock sign | `20` §4–5 [V] |
| Session continuity, lineage | *Start again* (same command, folder, Claude `--resume <id>`); `WorkspaceDocument.Programs`; hc `parent` | `CLAUDE.md`, `22` §A [V] |
| Context %, quotas, compactions | Designed: reporter → label `peguwire.agent` → mirror; Claude, Codex, Gemini, OpenCode, Copilot adapters | `22` §I, §L (D17 accepted) |
| Attention queue | Sidebar *agents* grouped by need, *Next needing you*, taskbar badge, notice history; OS notifications decided (D15), not built | [V] |
| Shepherd's Whistle | **Command palette exists** (Ctrl+Shift+P style, chords in `ChordMap`) | [V] |
| Agents asking for attention | `peguwire flag` (design 21, proposed) | ADR-0023 |
| Technical mode | The main window *is* the technical mode; the Pasture is optional and off by default | `20` §6 |
| Companion mode | The Pasture window with *keep on top* and *open at start* (both window-only; since 2026-12-01 only *open on the Pasture* remains) | [V] |
| Persistence | Core documents (shared, ≤1 MiB, versioned), labels, local `settings.json` | ADR-0006 [V] |

**Stack consequence:** the client is **Avalonia 12 / .NET 10**, desktop + Android + iOS + browser
(WASM) heads. The brief's web candidates (SVG/CSS, Canvas, PixiJS, Phaser, Excalibur, Three.js) do
not apply; Godot embedded beside Avalonia would add a second runtime, a second input/accessibility
stack and nothing a `Control.Render` cannot do at this scale. **Recommendation: keep the Pasture's
own renderer** (`PaddockCanvas`-style controls, aliased drawing, buttons overlaid for focus and
screen readers). Add `Bitmap` sprite drawing with nearest-neighbour only if a pack is adopted (§E).

## B. Conflicts with recorded owner decisions

The brief re-opens items the owner cut three days ago (`20` §3 *Cut*, §6). They need an explicit
answer, not a silent override:

| Brief | Recorded decision | Note |
|---|---|---|
| Shepherd and sheepdog sprites | Cut: "a shepherd or dog sprite" | A dog that *points at the sheep that needs you* is honest and useful (§D); a walkable shepherd is not (§C) |
| Wandering, idle life, ear flicks | Cut: "sheep wandering about"; D3: done doesn't move; "poses only from reports; no invented behaviour" | Idle life on a still flock costs CPU and risks reading as state |
| XP, currency, unlocks, monuments | Cut: "unlocks or a growing flock earned by turns" | The brief's *verified-outcome* rewards are different in kind, but nothing verifies outcomes yet |
| Day/night, weather, sound | Cut (sound: opt-in bleat only) | Weather that means failure is ambiguous by the brief's own rule |
| Sprite-sheet asset packs | ADR-0021 rejected PNG sheets (fixed colours per theme, blur, pipeline) | §E |
| Analytics in the world | D12 allows comparisons only in a separate view, never the Pasture | Holds |

## C. Game research — what transfers

| Reference | Take | Leave |
|---|---|---|
| Rusty's Retirement | Ambient window that sits beside work; low interruption; state readable at a glance | Idle-farming resource loops |
| RimWorld | Each inhabitant has a name and history; colonist bar = always-visible "who needs me"; alerts with a *jump to* | Needs/mood simulation, emergent disasters |
| Neko Atsume / Tamagotchi | Attachment through naming and a few looks; optional interaction | Care that decays; guilt |
| Stardew Valley | Place that slowly becomes *yours* through layout and keepsakes | Daily chores, energy, calendar pressure |
| Factorio | Bottleneck visibility: the stuck belt is obvious | Production chains (nothing to produce) |
| Desktop pets (Shimeji-likes, Bongo Cat) | Tiny presence; click-through; zero setup | Pets roaming across other windows (distraction) |
| Herding games (*Flock!*, *Lonely Mountains*-style dogs) | A dog moving to the stray is the clearest "look here" there is | Real-time herding control |

**Interaction model:** direct selection (click/keys on a sheep → card with actions), **no walking
shepherd**. Walking to a sheep to approve a permission is exactly the friction the brief forbids;
a shepherd avatar either walks (slow) or teleports (pointless). The person *is* the shepherd.

## D. Proposed design ("The Good Shepherd")

**Principle kept from `20`:** every moving or changing picture is a fact; decoration stays still.
The brief's "the game is driven by real development" is the same rule in other words.

**Vocabulary (revised):**

| Game | Means | Change from the brief |
|---|---|---|
| Sheep | A **logical agent**: survives *Start again*, a new session id, a core restart | Brief: same |
| Paddock | Workspace | Brief: "pasture"; *paddock* is already in the UI and four languages |
| Hillside | Terminals in no workspace | New in the brief's terms |
| Farm | A computer (badge on the sign; one farm per core shown) | Brief left it open |
| Sheepdog | *Next needing you*, embodied: one dog per window, moves to the longest-waiting sheep | Deterministic, never an AI |
| Fleece | **Context fill** (when a `peguwire.agent` record exists) | Fleece = context; therefore **no wool currency** (the brief's own worry) |
| Shearing | Compaction **seen** (record's `compactions` rises), not requested | Peguwire cannot request compaction: no agent exposes it externally |
| Trough | Quota; dry = rate-limited until HH:MM | From `22` |
| Bell | Already a look (workspace bell); stays cosmetic | Not a notification |
| Gate | Permission request (`blocked`/`permission`) | Sheep stands at the paddock gate |
| Barn | Ended terminals kept for *Start again* | Brief: archive |
| Journal | The sheep's history: sessions, models, starts again | Numbers and ids only (D7) |

Dropped from the vocabulary: market, harvest, expedition, campaign, guild, workshop as places
(no data behind them yet, §F).

**Sheep identity.** A sheep is created automatically when a terminal first reports (as today) and
keeps a stable id in a new core document **`peguwire.flock`** (frozen once published): id, name,
look, birth time, current terminal address, past addresses (from *Start again* and hc `parent`).
Shared by every viewer, phone included. A terminal that ends leaves its sheep in the barn; *Start
again* brings the same sheep back; *Remove* (confirmed, existing) retires it to the journal, never
"dies". Subagents started with `hc run` show as **lambs** beside their parent while they run, then
go; they are not persisted.

**Poses (added to `20` §4's table, each from a fact):**

| Fact | Picture | Moves? |
|---|---|---|
| Needs you, kind = permission | Sheep at the gate, `!` bubble | as today |
| Context fill 0–100 % (record) | Fleece grows in 4 steps; **never** labelled "tired" or "degraded" (22b) | no |
| Compaction count rose | One shorn frame, then short fleece | once, ≤ 1 s |
| Rate-limited until T | Dry trough beside it; tooltip says the time | no |
| Record missing / stale | Fleece at default, no trough; never zero | no |
| Longest-waiting needs-you | Sheepdog sits beside it (motion off: appears there) | one walk per change |

(As built: the dog never walks, it is drawn at once beside that sheep; fleece has three stages, not
four (§I step 4); there is no journal.)

**Sheep card** (click or Enter): name, agent app, model, state word and since, context, compactions,
limits, workspace, computer. Actions: *Open terminal* (one action, as today), *Start again* (existing
confirmation), *Rename*, *Looks*. Live-development actions and cosmetic ones are in separate groups,
labelled as such ("Start again — runs `claude --resume …` in a new terminal"). Not offered:
compaction, prompts, end, remove (stay in the sidebar, ADR-0009).

**Customisation (cosmetic, stored in `peguwire.flock`):** name, fleece colour from a fixed
theme-safe set, one accessory (collar, bell, scarf), breed silhouette (3: plain, curly, black-faced).
Each must keep the pose silhouettes distinct (logged in `14`).

**Progression:** none in the MVP. If wanted later, only from **verified** outcomes (a merged PR, a
green CI run on a tagged commit), once per stable event id, kept in `peguwire.flock`; never turns,
tokens, prompts or time. See §H Q3.

## E. Art and assets

| Pack | Licence [V] | Fit | Blocker |
|---|---|---|---|
| **Fellwatch** (Whitecoat Pixels) | Custom: commercial OK, modify OK; **no redistribution**; **no use to train or evaluate AI models**; credit offered | Best subject match: shepherd, dog, sheep (3 facings, graze, alarm), lambs, fold gate, drystone walls, bothy; 16×16 top-down, 32×32 characters | Raw PNGs can't live in a public repo; fixed colours (no theme recolour); its AI clause makes AI-assisted review of the art unsafe |
| Woolly Meadows (qinling-p) | Custom: commercial OK, modify OK, no redistribution | Sheep idle/walk, terrain | Same redistribution limit; no fences/dog |
| Pixel Farm Tileset (reodesuxz) | Custom: commercial OK, no redistribution of the pack | Fences, gates, props | Licence file not read; mixed style |
| Kenney Tiny Town (+ library) | **CC0** | Buildings, paths, trees | No sheep confirmed; Kenney's look is generic |
| Cozy Farm (shubibubi) | Free tier **non-commercial**; paid $3.99 commercial | Nice sheep, fences, barn | Free tier unusable (the app is sold); no redistribution either way |

Findings: no free pack is CC0 *and* has sheep. Every sheep pack forbids redistributing files, which
for a repo on GitHub means keeping them out of git and fetching them at build time (itch has no
stable download URL: not workable in CI without a manual step). And sprite sheets can't follow
Dark/Light/HighContrast the way the code-drawn art does.

**Recommendation:** keep drawing the world in code (ADR-0021), extended to the dog, gate, trough,
fleece stages, lambs and accessories, about 15 more drawings, same palette roles. Use the packs as
*references for proportions only*, never traced. Optional later: commission a paid sprite set with a
licence that allows a public repo, if the code-drawn art plateaus. Any third-party art goes in
`THIRD-PARTY-NOTICES.md` through `build/notices.cs`, not a second registry.

(As built: overtaken by G17 and G18. The scene draws CC0 sheets (Mini World, Kenney, monogram) kept
in `Assets/Pasture` and listed in `ASSET_CREDITS.md`, with what they lack drawn for Peguwire; the
code-drawn art stays for High Contrast.)

## F. Rejected or deferred

| Idea | Verdict | Why |
|---|---|---|
| Walkable shepherd avatar | Not recommended | Slows every action; the person is the shepherd |
| Buildings as menus (watchtower, library, workshop) | Not recommended | Duplicates the main window (ADR-0018); "important functions stay directly accessible" makes them decoration |
| Quests and campaigns | Built (quests); campaigns not | First judged a project tool nobody asked for; the owner asked for them, and the local quest list and tracker sources are built (§Q *The local quest list* and *Tracker quests*, G16, G13). Campaigns, chains of quests, are not |
| Currency, shop, loot | Not recommended | Nothing honest to earn it from yet; invites farming |
| Weather/day-night | Day/night built as a look; weather not built | Only as a clearly cosmetic look, like seasons, never meaning failure. Day and night follows the clock, off by default (§Q, G8) |
| Sound | Built: opt-in bleat for needs-you, silent with focus | §Q *Quiet and the bleat* (G8, `20` §3) |
| Shared team farms | Future | Every viewer of a core already shares the flock through `peguwire.flock` |
| Worktree conflict fences | High value, later | `22` §H "two agents in one repo and branch" drawn as two sheep in one paddock corner with a broken fence; needs that detector first |
| Lineage as lambs | MVP | Free from hc `parent` |
| Photo mode | Experimental | Cheap (`RenderTargetBitmap`), but nothing shows names unless asked |

## G. Risks

| Risk | Mitigation |
|---|---|
| The fun drowns the needs-you signal (`20` §1's failure test) | Dog and gate are the only new motion; motion setting respected; a week's trial decides, as before |
| Fleece read as "agent is getting dumb" | Words say "context 78 % full"; no threshold, no warning colour (22 D2) |
| Identity drift: wrong terminal reattached to a sheep | Link only by *Start again* (known) or hc `parent`; anything else is a new sheep the person can merge by hand |
| `peguwire.flock` growing past 1 MiB | Journal entries capped per sheep; old ones archived locally (as 22 D14) |
| "Herdr" as a product name | Licence grants no trademark: Herdr may appear only descriptively. The brand stays **Peguwire** (tagline suggestion: *Peguwire — build software, tend your flock*) |
| Pack licences changing | Not adopted (§E) |
| CPU on laptops | Budgets: 30 still sheep < 1 % CPU (existing); 100 sheep < 2 %; hidden window draws nothing; benchmark at 5/20/50/100 with `UiLagMonitor` |

## H. Open questions

Asked in chat 2026-11-29; answers recorded in §M.

1. Does this brief replace the 2026-11-26 cut list, or extend the Pasture within it?
2. Art: code-drawn (recommended) or a sprite pack?
3. Rewards/progression: none, cosmetic-only from verified outcomes later, or the brief's full set?
4. Should the MVP wait for `22`'s reporter (fleece, trough, shearing need it), or ship identity, dog and card first?

## I. MVP — vertical slice

Riskiest part first: **sheep identity across *Start again* and core restarts** (`peguwire.flock`,
conflict-safe edits like the layout document). If identity cannot stay stable, the attachment the
brief wants is lost, and that is worth knowing before any art.

| Step | What | Acceptance |
|---|---|---|
| 0 | Spike: `peguwire.flock` written by two viewers at once; sheep kept over *Start again*, core restart, terminal rename | No lost or doubled sheep in 50 scripted runs |
| 1 | Flock store + identity; lambs from `parent` (**built** 2026-11-29; lambs built in the scene 2026-12-01, §Q) | Unit tests, each red on a planted bug |
| 2 | Sheepdog (*Next needing you*), gate pose for permission (**built** 2026-11-29: the dog sits by the sheep that has needed you **longest** across every paddock, a wait of unknown length counting as the shortest; a sheep blocked with kind `permission` gets a gate before its nose and keeps its spot; both said in words: "waited longest, the sheepdog is with it", and the state word's kind. Code-drawn for now; the sprites come with the renderer step) | Unit and view tests, each red on a planted bug; captures in three themes (`14` Pass 32). *Next needing you* (Ctrl+Shift+N) now visits the longest wait first (G20, `NeedsYouOrder`), so the first press goes where the dog sits |
| 3 | Sheep card with grouped actions; rename; looks (**built** 2026-11-29: a click or Enter on a sheep opens its card, a flyout, instead of its terminal; *Open terminal* first and focused, so Enter twice opens it. The card says its name, its terminal's name when it has its own, state and how long, what runs, what its agent reported, its paddock and the dog. Groups "On its terminal" (*Open terminal*, *Start again* once ended) and "Only in the Pasture" (the sheep's name, in `peguwire.flock`; its terminal keeps its own). *Looks* moved to the Shepherd's house (G12); nothing ends, removes or answers from the card) | View tests in three themes, each red on a planted bug but one: focus on *Open terminal* comes from the flyout itself on the headless platform too, so that line cannot fail there |
| 4 | Fleece, shearing, trough from `peguwire.agent` (after 22 step 2) (**built** 2026-12-01 in the scene, §Q: three fleeces rather than four, as a fourth could only be drawn as wings) | Scripted records; no record → default fleece |
| 5 | Benchmarks 5/20/50/100; motion off; four languages | Budgets in §G |

Then the owner's week using it, as `20` §8.

## J. Interaction mapping

| Game interaction | Real operation | Kind |
|---|---|---|
| Click sheep / Enter | Open card | UI |
| *Open terminal* | `OpenAgentCommand` (existing) | Live, non-destructive |
| *Start again* | `StartAgainCoreAsync` behind the existing confirmation | Live |
| Drag sheep to paddock | `MoveToWorkspaceAsync` (existing, v2) | Live |
| Rename sheep | `peguwire.flock` name; terminal name unchanged unless *also rename terminal* is ticked (`WithName`) | Cosmetic / live |
| Looks | `peguwire.flock` | Cosmetic |
| Click dog | Open the sheep it sits by | UI |
| Hover | Tooltip; never marks read (ADR-0017) | UI |

(As built: renaming a sheep never renames its terminal, as there is no *also rename the terminal*
option; double-clicking a sheep opens its terminal (G21); the dog is drawn inside its sheep's spot,
so clicking it is clicking that sheep.)

## M. Decision register

| # | Decision | Basis | State |
|---|---|---|---|
| G1 | Renderer stays Avalonia `Control.Render`; no web or game engine | §A | Recommended |
| G2 | No walkable shepherd; direct selection | §C | Recommended |
| G3 | Fleece = context; no wool currency | §D | Recommended |
| G4 | Sheepdog = *Next needing you*, deterministic | §D | Recommended |
| G5 | Logical sheep in core document `peguwire.flock` | §D | Recommended |
| G6 | Brand stays Peguwire; Herdr only descriptively | Herdr licence | Repo evidence |
| G7 | ~~Art stays code-drawn~~ | §E | Superseded by G9 |
| G8 | **Full game per the brief**: the 2026-11-26 cut list (`20` §3 *Cut*: shepherd/dog sprites, wandering, day/night, sound) no longer binds the Pasture. Honesty rules stay (the brief's own §12, §21, §33): facts and decoration told apart, nothing speculative shown as fact | Owner, 2026-11-29 (Q1) | **Decided**; ADR-0024 written; `20` §3/§6 carry "as built" notes |
| G9 | ~~Fellwatch, kept out of git~~ | Owner, 2026-11-29 (Q2) | **Superseded by G17** |
| G17 | **Only assets explicitly distributed for free**: no name-your-own-price, pay-what-you-want, paid tiers, trials, non-commercial or unclear licences; €0 in total; and no copyleft (app is all rights reserved). Where nothing eligible exists, draw it in the chosen style. Credits and the verification report in `ASSET_CREDITS.md` | Owner, 2026-11-29 ("non-negotiable") | **Decided** |
| G18 | Primary pack: **Free 16x16 Mini World Sprites** (CC0, plain download): sheep, ram, shepherd, ground, water, trees, rocks, huts/houses, well, bridge, signs, quest board, selector. Drawn for Peguwire: sheepdog, fences, gates, trough, drystone walls (a wolf, drawn too, was removed 2026-12-01: no fact for it to show, owner). All in `Assets/Pasture`, catalogued in `PastureSprites` (tested). §N's G9 consequences no longer apply | Asset search, 2026-11-29 | **Done**; drawn by the Pasture since §Q |
| G10 | No XP or currency in the MVP; later only cosmetic keepsakes from verified events (merged PR, green CI on a tag), once per event id; never turns, tokens or time | Owner, 2026-11-29 (Q3) | **Decided** |
| G11 | Order: `peguwire.flock` identity spike, then dog and card; fleece, shearing and trough after `22` step 2 | Owner, 2026-11-29 (Q4) | **Decided** |
| G19 | Scene layout: **a fenced paddock per workspace**, its sheep ambling inside it, rather than one open field grouped by signs: which workspace a sheep belongs to stays readable at a glance | Owner, 2026-11-29 (batch 3) | **Decided**; built (§Q) |
| G20 | *Next needing you* follows the dog: longest wait first, then the next longest | Owner, 2026-11-29 (batch 3) | **Decided**; built (`NeedsYouOrder`, shared by both) |
| G21 | A double-click on a sheep opens its terminal straight away; a single click still opens the card | Owner, 2026-11-29 (batch 3) | **Decided**; built |

## N. Consequences of the answers

**G8, full game.** Wandering, idle life, a shepherd, a dog, day/night and sound come back. What
keeps the Pasture honest under that:

- **Two layers, never mixed:** *fact* layer (pose, gate, bubble, dog's target, fleece, trough) and
  *life* layer (wandering, grazing between facts, ear flicks, day/night, wildlife). Life never uses
  a fact's picture: a wandering sheep keeps its state bubble and pose class; a sheep that needs you
  stops wandering and goes to the gate.
- **Life is the first thing to go:** motion off or *Quiet* stops it; a hidden window draws nothing;
  life ticks at ≤ 10 fps against facts' event-driven redraws.
- **Day/night follows the clock only** (like seasons), labelled as a look; **weather is cosmetic
  only and never rain-on-failure** (§21 of the brief forbids the ambiguity).
- **Shepherd:** hybrid: shown, walks to what you pick, but every action happens at once (the brief's
  §13 rule); keyboard and the card never wait for the walk.
- **Buildings and quests** are now in scope by the brief; which buildings do real work is the next
  question batch (§O).

**G9, Fellwatch out of git** (superseded by G17/G18; kept for the record). [V] licence page: commercial use and modification allowed; no
redistribution "alone or inside another pack"; no use "to train or evaluate AI models".

- **Read the full `LICENSE.txt` first** (only the page summary was read). Owner downloads the pack;
  its licence text is the gate for everything below.
- **Repo:** `src/Fili.Peguwire/Pasture/Art/` gitignored except a `README.md` saying where it comes
  from and which version; `build/` checks the pack's file list and hash. The build **must work
  without it**: the code-drawn art stays as the fallback (contributors, CI unit tests, a fresh clone).
- **Shipping:** inside the app (an embedded resource) is "use in a game"; a loose folder of PNGs
  next to the executable is closer to redistribution, so embed. **Release CI** packs on GitHub
  runners, which won't have the art: either pack releases locally, or keep the pack in a private
  store the release job reads (an Actions secret holding an archive, or a private repo). Whether
  a private copy counts as redistribution is a licence question: ask Whitecoat Pixels before
  choosing that route.
- **Themes:** sprites have fixed colours. Dark and Light take the art as is with a theme-tinted
  ground; **HighContrast keeps the code-drawn art** (accessibility outranks the look). State
  bubbles stay `StateArt` everywhere, so the same state looks the same as in the sidebar.
- **AI clause:** no Fellwatch file or capture goes into any dataset, benchmark or model test.
  Claude reading a capture to check layout is not training or evaluating a model, but if the full
  licence is stricter, art review falls to the owner.
- **Gaps to fill in Fellwatch's style** (to verify against the pack): trough, barn interior, fleece
  stages, shearing, lambs (present), accessories, the raddle mark in workspace colour (palette swap
  of one ramp), buildings beyond the bothy.
- **Credit:** in `THIRD-PARTY-NOTICES.md` via `build/notices.cs` and *About*, using the creator's
  line "Art: Whitecoat Pixels, Fellwatch".

### Batch 2 answers (2026-11-29)

| # | Decision | State |
|---|---|---|
| G12 | Working buildings in the first release: **Barn** (ended terminals kept for *Start again*; resting sheep) and **Shepherd's house** (Pasture settings, looks, customisation). Every other building is decoration | **Decided**; **built** 2026-11-29: a barn per computer after the paddocks holds its ended agents' sheep, lying down, their spots freed, each opening its card (*Start again*); the house at the top opens the Pasture's settings (open at start, on top, bells, seasons; day and night since 2026-12-01), applied as they change. Each sheep's looks wait for the sprite renderer, which they need |
| G13 | Quests are **tracker-neutral**: GitHub, GitLab, Gitea, Jira, Azure DevOps and others. An `IQuestSource` per tracker, chosen per workspace; a local list in `peguwire.flock` as the baseline that works everywhere. Verified completion = the tracker's own closed/merged/done state, mapped per source (Jira's "done" is a status category, not a name) | **Decided**; built 2026-12-01 (§Q *Tracker quests*: five sources, only GitHub run for real) |
| G14 | Repo **public later**: treat it as public now; Fellwatch files never reach git or any public store | **Decided** |

### What the shepherd does (asked in batch 2)

With every action instant, the shepherd earns its place only by showing **facts about you**:

| Shepherd does | Fact behind it |
|---|---|
| Stands beside the sheep whose terminal has keyboard focus in the main window | Focused pane (`SeenTracker` already knows it) |
| Walks to a sheep when you open its card or terminal from the Pasture | Your selection |
| Waits at the house while no Peguwire window is active | Window activation |
| Leans on the gate while you read a permission prompt's terminal | Focused terminal is `blocked`/`permission` |
| Wears what you pick | Cosmetic (house) |

It never gates an action, never walks for its own sake while a sheep needs you, and is drawn on this
device only (another viewer's shepherd is not shown; "who is looking" is not a fact Peguwire has).

| # | Decision | State |
|---|---|---|
| G15 | Shepherd as above: follows facts about the person, no manual steering, no WASD | **Decided** (owner, 2026-11-29: "shepherd is fine") |
| G16 | Quests start with the **local list only** (in `peguwire.flock`); tracker adapters later behind `IQuestSource`. A local quest is completed by the person, so it earns no keepsake (G10) | **Decided** (owner, 2026-11-29); **built** 2026-12-01 (§Q) |

## P. Spike 0 — sheep identity (2026-11-29, hc 0.1.21, scratch core `pw-flock-spike`, stopped after)

Concurrent writes to a core document are already solved (`WorkspaceStore`: versioned
read-modify-write, pure edits re-applied on conflict), so the real risk was **what key ties a sheep
to a terminal**. An address alone is unsafe: the app's own code assumes the core may reuse a removed
terminal's address (`WorkspaceStore.ForgetGoneAsync`).

**Proposal tested:** the sheep id rides on the terminal as label `peguwire.sheep=<id>`, as membership
rides on `peguwire.workspace` (ADR-0006). `peguwire.flock` keeps only what a sheep *is* (name, looks,
journal) by that id.

| Check | Result |
|---|---|
| Label survives `hc server restart` (program adopted, same pid) | **[V] yes** |
| Label stays on an ended terminal (`kill` → `finished`) — the Barn can find the sheep | **[V] yes** |
| Label survives `server stop` + `start` on a terminal ended by the stop (`reason: server_stop`) | **[V] yes** |
| A new terminal starts with no labels, so it inherits no sheep | **[V] yes** |
| Address reuse after `rm`, `rm` + restart, `rm` + stop/start | **Not seen**: t1…t5 stayed monotonic. The label makes reuse harmless either way |

**Rules that follow** (built in step 1, below):
- A terminal that has reported and carries no `peguwire.sheep` gets an id **derived from the terminal
  itself**: 12 hex digits of SHA-256 over its address and start time (`FlockDocument.NewId`). Every
  viewer computes the same id, so two viewers racing write the same label and the same entry: no race,
  no orphans, no grace period (this replaced "first writer wins"). The start time makes a reused
  address a different sheep. The label wins over the derived id once set.
- *Start again* copies `peguwire.sheep` to the new terminal before removing the old (the sheep walks
  out of the barn); the journal gains one line (old address → new, time).
- A sheep whose terminals are all removed is **retired**, not deleted: its entry stays in the journal
  part of `peguwire.flock` (capped), its looks recoverable.
- An agent can overwrite its own label (`hc label $HC_TERMINAL_ID …`). That only borrows a look; nothing
  operational keys on the sheep id. Accepted.
- A terminal on another computer carries its own core's label; that core's `peguwire.flock` holds
  its sheep. Each farm (core) owns its flock.

### Step 1 built (2026-11-29)

`FlockDocument` (core document `peguwire.flock`: `v`, `sheep` by id: `born`, `address`, `past`, `name`,
`retired`; unknown fields kept) and `FlockStore`, one per computer (`Machine.Flock`), versioned
read-modify-write as the layout's. On every mirror change it labels each terminal that has a sheep but
no label, then reconciles (`FlockDocument.Reconcile`, a pure function returning the same instance when
nothing changed, so nothing is written): a sheep per id, its terminal now (live first, then newest),
the ones before (at most 20), retired when no terminal carries it (kept, at most 100; back when one
does). *Start again* already carried every label but the read mark (`AgainOptions`). Nothing on screen
changes yet. Tests: `FlockTests`, each red on a planted bug.

Live on scratch core `pw-flock-live` (hc 0.1.21): the reporting terminal got its label within a
second and the silent one none; a scripted *Start again* (kill, `hc run --label`, `rm`) moved the sheep
to the new terminal with the old in `past` and the same `born`; removing it retired it. The live run
caught one bug the fakes could not: a mirror is handed over already holding its first snapshot, so the
store syncs when it starts following one rather than waiting for a `Reset` it will never see.

## Q. The sprite scene (built 2026-11-29)

Steps 2–5 had first been drawn into the code-drawn beta Pasture; the owner stopped that ("stop adding
to the proto"), and its dog, gate, barn and house pictures and its wider spots were taken out again.
The scene replaces the drawing, not the structure: paddocks, spots and sheep stay real buttons with
the same names, so the spoken tree, the card, dragging and the view tests are unchanged.

| Piece | What | Where |
|---|---|---|
| Renderer | Avalonia `Control.Render` (G1). Sheets loaded once as `Bitmap`s and drawn cell by cell with `BitmapInterpolationMode.None` under a whole-pixel scale: each art pixel 3, 2 or 1 screen pixels by how many sheep share the paddock (`PastureLayout.ScaleFor`, room for four spots and the fence) | `PastureScene` |
| Themes | Sprites in every theme but High Contrast, which keeps the code-drawn Pasture of the beta (no dog or gate picture there: both are said in the sheep's name and tooltip). Swapped live when the theme changes | `PastureScene.UsesSprites`, `SheepButton`, `PaddockView` |
| Ground | Mini World grass with a tuft here and there (the same every time); with seasons on, spring's lusher grass, summer's straw, autumn's bracken or winter's snow. A workspace's paddock is fenced round (`FencesGatesTrough`), a gate mid-way along its bottom, the gate post flying the workspace's colour; the hillside is open grass. A paddock collapsed to state pictures (over 40) keeps the plain page inside its fence | `PaddockField` |
| Sheep | A 48 × 32 art-pixel spot: the dog's room on the left, the gate's before the nose. Facts at the middle of the spot, at once: working grazes, needs-you calls (both on their state picture's beat), done and ended lie down. Poses Mini World lacks were made from its own sheep (`SheepPoses.png`, CC0 allows it). The workspace's colour as a 2 × 2 mark on the fleece; bells under the chin | `SpriteSheepView` |
| State picture | `StateArt`, as everywhere, on a small speech bubble of the theme's background with the sheets' outline: the same contrast as in the sidebar, whatever grass is under it | `SpriteSheepView.Plate` |
| Life | Idle and no status amble inside their own spot, never in a fact's pose; a fact sends the sheep home at once. Deterministic per sheep (seeded from its sheep id), on `PixelMotion`'s clock (about 7 steps a second), so motion off stops it, and nothing steps or redraws in a minimised window. A sheep standing still between walks asks for no redraw | `SheepLife` |
| Buildings | The house a Mini World cottage, the barn a thatched hut, each with a tree; words alone in High Contrast | `BuildingPicture` |
| Credits | Mini World, Kenney's two packs and monogram in every head's `THIRD-PARTY-NOTICES.md` (so in *About*), from `build/notices.cs` | `ASSET_CREDITS.md` |

**Riskiest part first:** the hit targets. A sheep that walks would make a moving target; instead the
button is the whole spot and the sheep ambles inside it, so the target never moves, focus never jumps,
and people still learn where a sheep stands (`20` §4). The same choice keeps a fact's picture at a
fixed place beside its dog and gate.

**Double-click (G21):** the card's flyout takes every press outside it while it is open, so the second
press of a double-click never reached the sheep. The flyout names the sheep as its pass-through element
(`OverlayInputPassThroughElement`): the second press reaches it with a click count of 2 and opens the
terminal; a single click on the sheep while its card is open closes the card.

**Measured** (headless, Skia in software, Release; each tick steps every sheep and renders the whole
1280 × 2400 window, so an upper bound: the real compositor redraws only what changed): 5 sheep 4.7 ms,
20 sheep 5.5 ms, 50 sheep 7.5 ms, 100 sheep (25 to a paddock, drawn smaller) 4.4 ms a tick. The cost
is the window's surface, barely the sheep (about 0.06 ms each).

**Live** (2026-11-30, Release desktop on a 12-thread Windows machine, scratch core of N terminals
reporting a busy day's mix: 6 in 10 idle, so ambling, 2 working, 1 blocked, 1 done, a tenth with no
status; 10 to a workspace; panes left empty; 20 s warm-up, then CPU over 40 s and `UiLagMonitor`):

| Agents | App without the Pasture | With it | The Pasture's share | UI lag max (p95) |
|---|---|---|---|---|
| 5 | 3.1 % of a core | 3.5 % | +0.4 % of a core | 1 ms (0) |
| 20 | 2.2 % | 3.1 % | +0.8 % | 12 ms (0) |
| 50 | 3.6 % | 4.9 % | +1.3 % | 1 ms (0) |
| 100 | 3.6 % | 8.2 % | +4.6 % | 14 ms (4) |

Against the whole machine every run is under 0.7 %, but against one core 100 sheep (+4.6 %) was over
its 2 %. The cost was the walkers: every walking sheep is redrawn on every step, and at 100 about a
dozen of 60 amblers walk at any moment. **So at most six sheep walk at once in the whole Pasture**
(`SpriteSheepView.MostWalking`); the others stand a little longer and take turns, and a walk under way
always finishes. Measured again with the cap:

| Agents | Without | With | The Pasture's share | UI lag max (p95) |
|---|---|---|---|---|
| 50 | 3.3 % | 4.1 % | +0.8 % of a core | 0 ms (0) |
| 100 | 3.2 % | 4.1 % | +0.9 % | 1 ms (0) |

Both budgets now hold whichever they mean. The baseline itself swings by about 1 % between runs, and
input lag stayed under 15 ms in every run. The working set grows by 10 to 32 MiB with the Pasture open.

**The shepherd (G15)** is Mini World's farmer, its rows mapped like every walker's (standing, walking,
a tool's swing; each Down, Up, Right, Left). It stands where the person is, from facts Peguwire already
has, and is never steered:

| Where | When |
|---|---|
| Beside a sheep, facing it, the sheep standing at home instead of ambling | That sheep's card is open in the Pasture; else its terminal is in the main window's focused pane |
| Leaning on the gate, head and shoulders over it | The same, for a sheep waiting to be allowed something |
| At the house door | No Peguwire window is active, or the focused pane holds no sheep |

It never walks: it is drawn at once where the fact puts it (`PastureViewModel.PlaceShepherd`), still,
so it costs no steps. It is about the person, not the agents, so it adds nothing to what a screen reader
hears (the person knows where their focus is), and High Contrast leaves it out. The house's picture
keeps a cell by the door for it, so nothing moves when it comes and goes.

**Lambs** (built 2026-12-01): a terminal that a sheep's terminal started (Herdr Core's `parent`, the same
fact as the sidebar's "started by") is a lamb at that sheep's feet while it runs and reports nothing of
its own; one that reports is a sheep in its own right, as its facts must be seen, and an ended one is
gone (lambs are never kept). A lamb is drawn small in the sheep's palette (`SheepPoses.png`, row 4), at
most two at a sheep's feet, facing its way and following it as it ambles, so lambs cost no steps. The
sheep's name and tooltip count every one with their names ("2 lambs running: tests, lint"). A sheep
resting in the barn has none. High Contrast says them in words only.

**Day and night** (built 2026-12-01, G8): a look, off by default, chosen in the house or Settings ›
Pasture (`PastureDayNight`). It follows this device's clock by whole hours (`PastureLooks.LightAt`: dawn
5–7, day 7–18, dusk 18–20, night from 20), never the sky or anything about the agents. Dawn, dusk and
night lay a wash over the ground and fence only (`PaddockField`); the sheep, their state pictures, the
dog, the gate and the buildings are drawn over it unchanged, so a fact reads the same at midnight as at
noon. A minute timer, started by the first field shown, redraws once when the hour's light changes and
costs nothing in between. Nothing is said: a look adds no information. High Contrast has none.

**Looks picked by the person** (built 2026-12-01, G12): a sheep's fleece (white, brown, black) on its
card, kept in its computer's flock as `look` on the sheep (`Sheep.Look`, words frozen once published; a
word a build does not know is drawn white and kept), so every viewer sees it and *Start again* keeps it;
and the shepherd's shirt (undyed, blue, red, green, brown) in the house and Settings › Pasture, kept on
this device (`PastureShirt`), as the shepherd is drawn on this device only. Both are palette swaps of
the CC0 sheets made once per sheet and dye (`PastureDyes`, `PastureScene.Sheet(sheet, dye)`): five
listed colours each (the fleece's whites and greys, the template's undyed greys), every other pixel left
as drawn, so the outline, faces and eyes never change, and the workspace's mark and the state picture
stay as they were. Looks only: nothing is said, and High Contrast keeps its own drawing. Lambs stay
white: they are not sheep of the flock.

A sheep's breed (§D's three: plain, curly, black-faced) is picked on its card the same way and kept as
`breed` on the sheep (`curly`, `blackface`; frozen once published). Black-faced is one more dye, of the
face's tan and pale yellows (legs too, as a Suffolk's), combined with the fleece's (`PastureDyes.Both`,
one instance per pair, so its sheet is made once); curly takes every fourth of the wool's whites, along
a slant, to the wool's own grey (`PastureWool.Curl`), so a dyed fleece still curls. §D's accessory stays
the bell, for every sheep or none (the house).

**Fleece, shearing and trough** (built 2026-12-01, step 4), each from the agent's own record
(`peguwire.agent`), never from the screen:

| Fact | Picture |
|---|---|
| Context under half full, or nothing reported | The fleece as drawn (never a "zero" look for a missing record) |
| Context from half full | Fuller: the wool pushed out one pixel all round (`PastureWool`) |
| Context from four fifths | Fullest: one more row along the back |
| Compactions rose (seen happening) | One shorn frame (`PastureDyes.Shorn`, six steps, under a second), then the short fleece its emptied context gives; none for compactions it had when first seen, none with motion off |
| Stopped on a usage limit that has not reset | A dry trough beside it, before its nose (behind it at a gate), and it stands at home; its words say until when |

Four steps were asked; the third growth could only be drawn as wings, so three fleeces show it (the
share is in words: "context 90 % full", never "tired"). The wool grows from the sheet's own pixels,
never beside the face (eyes and nose keep their outline) or under the belly (the legs show), and its
outline is always closed (tested on a sheep drawn in the test). Grown sheets are made once per look and
dye and kept, so a fact's change costs one redraw.

**The local quest list** (built 2026-12-01, G16): each workspace's paddock has the pack's quest board on
its sign (bare, one note pinned, several), saying "2 quests open". Its card lists the workspace's quests,
open first, then done: add one (Enter or *Add*), tick it done or open again, take it off. A sheep's card
gives it one of its workspace's open quests, or none; a sheep is on one at a time, and its name, tooltip
and card say "on a quest: …". Quests live in the computer's flock (`peguwire.flock`, field `quests` by
id: `workspace`, `text`, `created`, `sheep`, `done`; frozen once published), so every viewer of that core
shares them; at most 200 characters each, and the 100 done longest ago go first (open ones never). Only
the person ticks one done, so it earns nothing (G10). The hillside, belonging to no workspace, has no
board. Tracker sources (G13) are behind `IQuestSource`: *Tracker quests* below.

**The gate** (refined 2026-12-01): the shut gate gained a farm gate's diagonal brace, so in the paddock's
rail and before a waiting sheep it reads as a gate, not a stretch of fence (`14` row 162).

**Quiet and the bleat** (built 2026-12-01, G8 and `20` §3): two of the Pasture's own settings, in the
house and Settings › Pasture, both off by default. *Quiet* stops the life layer: no sheep ambles (one
out on a walk goes home at once) and nothing bleats; every fact still shows and changes at once. The
app has no Quiet mode of its own, so the Pasture's is its own switch. The bleat is the Pasture's one
sound, opt-in: when a sheep comes to need you (seen happening: none for one already needing you when the
Pasture first sees it), while no Peguwire window is active, at most once in ten seconds. It is made in
code (`PastureBleat`: a falling, trembling buzz of seven harmonics, 0.65 s, half scale, soft at both
ends), so it needs no sound file or licence; the desktop plays it (`WindowsPastureSound`, winmm from
memory; `LinuxPastureSound`, `paplay` or `aplay`), and the phone and browser heads have none. Not heard
yet by a person: its sound is checked by its numbers only.

**Tracker quests** (built 2026-12-01, G13's first source): the board's card can follow a GitHub
repository (`owner/name`), kept per workspace in the flock (`questSources`: `kind`, `where`; frozen
once published; a kind this build does not know is kept, not read). Its issues are read each time the
card opens, never kept: Peguwire asks the workspace's own computer to run `gh issue list --repo … --state
all --limit 30 --json number,title,state` through its core (`machine.exec`, `IPastureHost.ShellAsync`),
so it keeps no token, makes no internet call of its own, and a private repository reads as the person's
own `gh` may read it. A repository name passes only in GitHub's own letters (`GitHubQuestSource.IsValid`,
tested against shell metacharacters), as it goes into a command line. Open issues first, newest first;
a closed one is done, as GitHub says (G13: the tracker's own state, never Peguwire's guess), and nothing
is written back. The board counts the open ones until the Pasture closes. No `gh`, not signed in, or no
such repository: the card says the tracker could not be read there, naming its tool.

The card offers three trackers, each its tool on the workspace's computer and one `IQuestSource`
(`QuestSources.cs`, one shared reading: a bad place never runs, a failed run is a problem, never an
empty list):

| Tracker | Kind | Place | Read with | Checked against |
|---|---|---|---|---|
| GitHub | `github` | `owner/name` | `gh issue list --json number,title,state` (`CLOSED` is done) | the real `gh` 2.x, 2026-12-01 (its output is a test fixture) |
| GitLab | `gitlab` | `group/project`, subgroups allowed | `glab issue list --all --output json` (`iid`; `closed` is done) | its documentation only: no `glab` here |
| Gitea, Forgejo | `gitea` | `owner/name` | `tea issues list --fields index,title,state --output json` (`closed` is done; an index as text reads) | its documentation only: no `tea` here |
| Jira | `jira` | the project key (`PEG`) | `jira issue list --project PEG --paginate 0:30 --raw` (jira-cli; done is `fields.status.statusCategory.key` `done`, G13's category, never a status name) | its documentation and Jira's search API only: no `jira` here |
| Azure DevOps | `azuredevops` | `organization/project` (no spaces) | `az boards query --wiql "SELECT TOP 30 …"` (done: Done, Closed or Removed, the standard processes' completed states, as the output carries no category; Resolved is not done) | its documentation only: no `az` here |

Keepsakes come from GitHub (merged pull requests, green CI on a released tag) and GitLab (merged merge
requests, `glab mr list --merged`, by `gitlab:group/project!iid`), each source's own (`IKeepsakeSource`).
Gitea's are not read: how `tea` marks a merged pull request could not be checked, and a guess would only
fail quietly.

**Keepsakes** (built 2026-12-01, G10): cosmetic only, each from one verified event: a pull request merged
on the GitHub repository a workspace follows, after it began following (`QuestSource.Since`), so
following a repository earns nothing from its history. Read with `gh pr list --state merged --json
number,title,mergedAt` (checked against the real `gh`) when the board's card reads the tracker. Kept once
ever, by the event's id (`github:owner/name#pr12`), in the flock (`keepsakes`: `workspace`, `at`; the
newest 500); no title is kept, as an agent may have written it. The board says "2 quests open · 3
keepsakes", and the card says what earns one. Nothing else follows from a keepsake: no points, no
level, no turns, tokens or time (G10). G10's other example, green CI on a tag, is read too: a release's
tag (`gh release list --json tagName,publishedAt`, newest first; the tags API sorts by name, which
loses a project's newest tags among its others) with a successful push run on it (`gh run list --event
push --status success --json databaseId,headBranch,createdAt`; a tag's push runs with the tag's name as
its branch, seen on a public project's release), started after following: one keepsake per tag
(`github:owner/name#tag:v2.0`), however many workflows passed. A tag pushed with no release is not seen.

**Owner, 2026-12-01:** the wolf sprite is removed (no fact for it to show); `glab`, `tea`, `jira` and `az`
are not installed to check those sources, which stay as their documentation has them, for the owner
to try with the trackers they use. So Gitea's keepsakes stay unbuilt (how `tea` marks a merged pull
request is unknown here).

**Not yet:** Gitea's keepsakes; the owner's look in the real app, a listen to the bleat, and the week
using it (`20` §8).

## O. Next questions (batch 2)

(Answered by G12–G16 in §M: no steering, the barn and the house do real work, a local list first and
tracker sources after, the repo treated as public.)

1. Shepherd control: click-to-walk only, or also keyboard (WASD) movement?
2. Buildings: which do real work (proposed: Barn = ended terminals; Watchtower = agent observability
   from `22`; Quest board = quests) and which are decoration?
3. Quest source: GitHub issues/PRs of the workspace's repo, a local list in `peguwire.flock`, or both?
4. Is the repo public on GitHub? (Decides how strict the art handling must be.)
