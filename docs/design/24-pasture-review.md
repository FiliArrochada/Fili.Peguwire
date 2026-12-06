# 24 — The Pasture under review (2026-12-02)

> **Status:** review, findings open (2026-12-05): 28 of 29. PR-01 is fixed (`FlockStore` never writes
> a flock it cannot read). Nothing else under `src/Fili.Peguwire/Pasture/` has changed since this
> review (commit `5d93cbf`); line numbers elsewhere may have moved. One test
> change touches PR-29: the sheep double-click test now skips only when its two presses are stamped
> 500 ms or more apart (`a473644`), so it still skips on a slow runner. The order to fix them in is
> in [plan.md](../plan.md#the-pasture-design-24-findings).

A critical review of the Pasture as released in 0.3.0 and unchanged in 0.3.1 (`20-pasture.md`, `23-living-pasture.md`,
ADR-0021, ADR-0024, `src/Fili.Peguwire/Pasture/`, the switch in `Shell/`), by four invented roles,
each reading the documents and the code on their own:

| Persona | Role | Asks |
|---|---|---|
| **Rui** | runs 8–20 coding agents across two computers and a phone, all day | Do I see a sheep that needs me at once, and reach its terminal in one action? |
| **Inês** | accessibility and inclusive UX (WCAG 2.2, NVDA/Narrator/Orca/TalkBack, four languages) | Can everyone use it: keyboard, screen reader, touch, reduced motion, high contrast? |
| **Marta** | the architect who maintains it for years | Will the data survive other versions and viewers; is the code shaped to last? |
| **Tomás** | designer of calm games and honest gamification | Does every game element mean what it seems; is it learnable; does anything bait? |

## Evidence and its limits

Read: designs `20`, `23`, ADRs 0007, 0009, 0017, 0021, 0024, every file under `Pasture/`, the
switch in `Shell/MainView.axaml(.cs)` and `MainViewModel.cs`, `Terminals/AgentAlerts.cs`,
`Desktop/DesktopPastureSound.cs`, the translations and the Pasture tests. **Nothing was run**: no
screen reader, no phone, no benchmark. Line numbers are as of commit `5d93cbf`. Findings marked
*(checked)* were confirmed again in the code while writing this page; the rest are each reviewer's
reading, with the reference to check.

## Verdicts

- **Rui:** usable as a second view, because the status bar, title, sidebar, Ctrl+Shift+N and
  notifications stay. Not yet the at-a-glance signal `20` §1 promises: past about three paddocks a
  sheep that needs you can be scrolled out of sight, and nothing in the scene points at it.
- **Inês:** the basics are right (every sheep is a named button that says its terminal, state and
  facts; Enter opens its card on *Open terminal*; decoration is hidden from screen readers; Motion
  and Quiet stop the wandering). Three promises in `20` §6 are broken: needs-you is never
  announced, touch targets are 24 px not 48, and two of three cards never take focus.
- **Marta:** the core holds (flock edits are pure and re-applied on a conflict, unknown fields kept,
  tracker input cannot reach the command line). But a flock this build cannot parse is silently
  overwritten, tracker I/O lives inside a view with no cancellation, and the Pasture keeps ticking
  behind the panes.
- **Tomás:** the fact layer is careful; the visual grammar runs against what farm-game players
  expect, there is no legend, keepsakes are a score in all but name, and the documents contradict
  one another because G8 was never written back into `20` and ADR-0021.

## Findings, most severe first

Severity: **major** (a broken promise, data at risk, or a misreading likely), **minor**, **note**.

### Major

| Id | Finding | Evidence | Raised by | Recommendation |
|---|---|---|---|---|
| PR-01 | **Fixed (2026-12-05):** a flock that fails the typed read is shown empty and marked read-only, never written; its `v` is read first only to name a newer format in the log (`FlockTests`: three shapes, and a mended flock written again). **A flock document this build cannot parse is overwritten.** A `JsonException` loads `FlockDocument.Empty` *(checked)*; the next sync reconciles and writes it back. The read-only guard (`V > SupportedVersion`) protects only a newer version of today's shape, so a v2 that reshapes `sheep` is destroyed by every v1 viewer | `FlockStore.cs:198-204`, `:118`; `FlockTests.cs:299` covers only same-shape newer `v` | Marta | Peek at `v` before the typed read; on any parse failure mark the store unreadable and never write. Test it |
| PR-02 | **Needs-you is never announced in the window.** `20` §6 promises it "through the existing polite notice region"; the router puts only usage-limit resets into the notice *(checked)*, and needs-you only into a system notification while the window is not in front. The Pasture has no live region | `20-pasture.md:146`; `AgentAlerts.cs:108-111` | Inês | Route needs-you lines into the polite notice (or a Pasture live region), once per change. Test it |
| PR-03 | **A sheep that needs you can be out of sight.** One ScrollViewer: house, paddocks in document order, barns. Nothing sorts or pins needs-you; the paddock sign ("2 need you") scrolls away with its paddock; the Pasture's own `NeedsYouCount` is bound by no view *(checked)*. `20` §4 says such a sheep is "never scrolled out of sight" | `PastureView.cs:474-500`; `PastureViewModel.cs:241-243, 350`; `20-pasture.md:92-93` | Rui | A fixed line atop the Pasture ("3 need you · go to the longest wait") or scroll to the dog when one starts needing you |
| PR-04 | **Touch targets are 24 px, not 48.** `SheepButton` sets 24 whatever the input *(checked)*; no `.touch` style reaches it, the quest board or the house | `PastureView.cs:114`; `MainView.axaml:51-86`; `PastureQuests.cs:31`; `20-pasture.md:144-145` | Inês, Rui | 48 px minimum under `MainView.touch` for the three buttons |
| PR-05 | **The house and quest cards never take keyboard focus.** The sheep card focuses itself on open; the other two leave focus on their button, and on the desktop the flyout is another popup Tab cannot reach | `PastureView.cs:192` vs `PastureBuildings.cs:132-139`, `PastureQuests.cs:68-75` | Inês | Focus the first control on open, return focus on close. Test both |
| PR-06 | **Escape or Back with a card open leaves the Pasture.** The window's tunnel handler closes a menu, then the drawer, then switches to the panes *(checked)*; it never closes a Pasture card first. On a phone the card lives in the same window, so Back switches views and the card may float over the panes. The view test presses Escape with no card open | `MainView.axaml.cs:283-299`; `ViewTests.cs:1560-1569` | Inês, Rui | Close an open Pasture flyout first; test with a card open (needs a live check on Android too) |
| PR-07 | **"The fun drowns the signal" is still open, and its mitigation is out of date.** `23` §G row 1 says dog and gate are the only new motion; since then up to six sheep amble, lambs follow, the shorn frame and the dog loop move. Working and needs-you sheep both animate on their state's beat; what singles out needs-you is a 12-px bubble at scale 1 and the dog beside one sheep. Neither dog nor gate is drawn in High Contrast. The owner's week of use is still "not yet" | `23-living-pasture.md:170, 557-558`; `PastureScene.cs:149, 180, 259-262, 357, 376-378` | Rui, Tomás | Decide after a measured week (see *Questions*); until then consider needs-you as the only animated fact while the Pasture shows |
| PR-08 | **Tracker reads live inside the view.** `QuestCard` runs the shell, parses, edits the flock and builds rows; two reads can overlap and both fill `_tracker.Children`; closing the card cancels nothing; each open makes up to four sequential 20 s calls with no cache; every failure (not installed, not signed in, rate limited, timeout) becomes "unread" and stderr is dropped | `PastureQuests.cs:161, 182, 190-240`; `QuestSources.cs:63, 113-117`; `IPastureHost.cs:96-101` | Marta | A board service: one read in flight, a cancellation token, a short cache, typed problems shown to the person |
| PR-09 | **Four of five trackers have never run.** GitLab, Gitea, Jira and Azure DevOps were written from their documentation and are offered as equals; Azure hard-codes `dev.azure.com` | `QuestSources.cs:264, 331, 361, 424, 450, 487`; `23-living-pasture.md:552-555` | Marta | Label them untested, or hide them, until one live check each |
| PR-10 | **Keepsakes are a score.** No object is drawn: a number that only rises, shown on every paddock side by side (the cross-workspace comparison D12 keeps out of the Pasture); "No keepsakes yet" nudges *(checked: the string)*; any merged PR counts, a person's or a self-merged one; counted only when the board opens, which teaches checking it | `PastureQuests.cs:42-45, 211, 226-240`; `English.P.cs:69-71`; `23-living-pasture.md:54`; G10 | Tomás | Individual dated keepsakes, never a total; drop "yet"; count in the background |
| PR-11 | **Grazing and walking read backwards.** In farm-game grammar a grazing sheep is at leisure and a walking one busy; here grazing is *working* and walking is *idle*. And since only idle or silent sheep amble, the life layer encodes a state after all, against ADR-0024's "life never stands in for a state" | `PastureScene.cs:149`; `20-pasture.md:100`; ADR-0024 | Tomás | A legend (PR-12) and a five-second test with newcomers: "which sheep is working?" |
| PR-12 | **No legend.** About twelve rules (pose, bubble, gate, dog, fleece, shorn, trough, lamb, ambling, shepherd, board, barn) are learnable only by hovering each sheep; context % is on the card but not in the tooltip | `PastureViewModel.cs:143-147`; no legend anywhere in `Pasture/` | Tomás | A "What you see" card in the house, split into *Facts* and *Looks* |
| PR-13 | **The Pasture has become a second source of truth.** `20` §1: every action exists in the sidebar too, "never a second source of truth". Quests, tracker follows, sheep names and looks exist only in the Pasture | `20-pasture.md:30, 43` | Tomás | Amend `20` §1 deliberately, or give quests a home outside the Pasture |

### Minor

| Id | Finding | Evidence | Raised by |
|---|---|---|---|
| PR-14 | One click opens the card, not the terminal (double-click does, G21); `20` §8 still says "a click opens the terminal … in one action" and §6 "Enter opens" | `20-pasture.md:143-144, 189`; `PastureView.cs:119-145` | Rui |
| PR-15 | The Pasture keeps ticking behind the panes: the switch only toggles `IsVisible`, the 140 ms motion timer stays registered, a sheep mid-walk stays a walker | `MainView.axaml.cs:602-605`; `PastureScene.cs:341-351, 374` | Marta |
| PR-16 | `Pasture.Sync` runs on every refresh even if the Pasture was never opened, and every flock write triggers a full refresh | `MainViewModel.cs:159, 741` | Marta, Rui |
| PR-17 | The benchmark (+0.9 % of a core at 100 agents) measured a 2-in-10 working mix in the old separate window; working and needs-you sheep redraw with no cap, and off-screen sheep count as visible | `PastureScene.cs:106-107, 343, 388-395`; `23-living-pasture.md:394-395` | Rui |
| PR-18 | The flock has no size budget: open quests unbounded, `WithName` uncapped (only the UI caps at 40), journal caps promised in `23` do not exist; past the core's 1 MiB every write fails, logged at Information | `FlockDocument.cs:139-145`; `SheepCard.cs:87`; `FlockStore.cs:178`; `23-living-pasture.md:173` | Marta |
| PR-19 | The Linux bleat writes a predictable file in shared `/tmp` (symlink risk), never deletes it, never reads the redirected stderr | `DesktopPastureSound.cs:60-67` | Marta |
| PR-20 | The bleat is a fact on the life switch: ADR-0024 files sound under life and *Quiet* mutes it; it plays while the Pasture is hidden and overlaps system notifications (rules differ); with notifications off it is the only background alert. No person has heard it | `PastureViewModel.cs:382-401`; ADR-0024; `23-living-pasture.md:507` | Tomás, Rui, Inês |
| PR-21 | "On a quest: …" reads as agent behaviour; it is the person's assignment, unknown to the agent | `PastureViewModel.cs:131-132, 153` | Tomás |
| PR-22 | Farm metaphors pull the wrong way: a full fleece is yield in farm games (here a crowded context), shearing a harvest (here a loss), a dry trough reads as neglect the person cannot fix (the guilt pitfall `23` §C rejects); `23` says "no threshold" yet fleece uses the sidebar's 50/80 bands | `PastureWool.cs:19-22`; `AgentTexts.cs:182-185`; `23-living-pasture.md:62, 171` | Tomás |
| PR-23 | Save and read failures on the cards (`_failed`, `_sourceProblem`, "Reading…") are silent to screen readers; the pairing dialog sets `LiveSetting` for the same kind of text | `SheepCard.cs:159`; `PastureQuests.cs:122, 142`; `PairingDialogs.cs:332` | Inês |
| PR-24 | Switching to the Pasture focuses the house, not the focused pane's sheep or the first needing you; no test checks focus after either switch | `MainView.axaml.cs:610-612`; `PastureView.cs:483` | Inês |
| PR-25 | The card's group captions are not headings; the house button's purpose is only in its tooltip | `SheepCard.cs:210-214`; `PastureBuildings.cs:98-99` | Inês |
| PR-26 | Translations: French breed adjectives should agree with *race* (feminine: "Frisée"); `Count()` treats 0 as plural, wrong in French | `French.P.cs:44`; `Texts.cs:25` | Inês |
| PR-27 | High Contrast still gets the season's 8 % wash behind the art | `PastureView.cs:350`; `PastureLooks.cs:159-163` | Inês |
| PR-28 | Structure: `PastureScene.cs` (650 lines, four classes) and `PastureView.cs` (six); mutable static globals (`PastureLooks`, `SpriteSheepView.Walkers`, never-freed bitmap caches); view models hold drawing types; `IPastureHost` has both typed edits and `EditFlockAsync` | `PastureScene.cs:26, 36, 359`; `PastureViewModel.cs:26-29`; `IPastureHost.cs:31-40` | Marta |
| PR-29 | The double-click test skips on slow CI (it does on the Linux runner), so G21 is checked only on Windows; some code reads the real clock; untested: a reshaped flock, overlapping tracker reads, idling while hidden | `ViewTests.cs:1049`; `PastureViewModel.cs:120`; `PastureQuests.cs:176, 277, 292` | Marta |

### Notes

- **Stale words from the removed window**: "keep on top" in the house card's comment
  (`PastureBuildings.cs:144`), "whether its window stays on top" and "shown without the main view"
  (`MainViewModel.cs:1868, 1873`); `MainPastureHost`'s `opened` callback is used only by a test.
  No `PastureWindow`, `PastureOnTop`, `PasturePlace` or `PastureWindowActive` symbol remains.
- **Documents disagree with each other or the code**: ADR-0021 does not point to 0024 and its
  "nothing that is only decoration" is now false; `20` still cuts wandering, shepherd, dog and
  day/night (`20-pasture.md:78, 140`); `23` §N and ADR-0024 list "grazing between facts" and
  wildlife as life, built neither way; §N says the shepherd walks, §Q says never
  (`23-living-pasture.md:251` vs `:429`); §O is still headed as open though G12–G16 answered it;
  the repo's `CLAUDE.md` says a retired sheep is "never deleted", the code drops past 100
  (`FlockDocument.cs:121-123`); `questSources.since` is written but missing from the frozen field list.
- **Possible relabelling loop**: an ended terminal whose label fails is labelled again on every
  mirror change (`FlockStore.cs:113-116`). Inferred.
- **The card is a snapshot**: built in its constructor, its words go stale if the state changes
  while open (`SheepCard.cs:56-65`).
- **Found right**: nothing is marked read while the Pasture shows (`MainViewModel.cs:410-414`);
  spots are stable; the dog and Ctrl+Shift+N share `NeedsYouOrder` (G20); the Pasture and the panes
  are never shown together; the night wash covers ground and fence only; decoration is hidden from
  the accessibility tree; fleece, trough and shearing come only from `peguwire.agent`; §F of `23`
  now matches the build.

## Element by element: fact or look (Tomás)

| On screen | Comes from |
|---|---|
| Grazing (head down) | working (7501 report) |
| Calling, bubble | needs you |
| Lying down | done, or ended (in the barn) |
| Gate | blocked, kind `permission` |
| Ambling | *only* idle or silent sheep, not rate limited, no shepherd beside it |
| Fleece stages | context ≥ 50 % / ≥ 80 % |
| Shorn frame | compactions rose |
| Dry trough | rate limited |
| Dog | the longest wait |
| Lambs | hc `parent` |
| Shepherd | your focus, or the open card |
| Bleat | a sheep came to need you |
| "On a quest" | the person's assignment, not an agent fact |
| Keepsakes | merged PRs/MRs and tags whose CI passed |
| Day/night, seasons, fleece colour, breed, shirt, bells, buildings | looks only |

## Questions a week of use must answer, and how to measure them

| Question | Measure |
|---|---|
| Does the Pasture surface needs-you sooner than the sidebar (`20` closing question)? | Time from a sheep needing you to its terminal opened, per view |
| Is grazing/walking misread? | Five-second "which sheep is working?" with three newcomers |
| Do keepsakes or the board pull the eye? | Board opens per day; whether they follow merges |
| Does ambling distract? | Share of the week with Quiet or Motion off |
| Is the bleat useful? | Bleats against system notifications; how soon it gets switched off |

## Suggested order

1. **Data safety**: PR-01, then PR-18.
2. **Broken promises in `20` §4 and §6**: PR-02, PR-03, PR-04, PR-05, PR-06 — each small, each
   testable, each a written promise not kept.
3. **Honesty and learnability**: PR-12 (legend) before PR-10, PR-11, PR-21, PR-22, since a legend
   changes how the others read.
4. **Trackers**: PR-09 (label untested) now; PR-08 when trackers get their next round.
5. **One documentation pass** for PR-13, PR-14 and the Notes: write G8 back into `20` and ADR-0021.
6. **The week of use**, measured as above, decides PR-07 and PR-20.
