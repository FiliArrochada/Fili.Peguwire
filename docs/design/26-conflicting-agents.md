# 26 — Two agents in one working tree

> **Status:** built (2026-12-03, design 22 D27; shipped in 0.5.0). §7 is the record of
> what was built; the owner's answers are in §5. *Show both* (§3.3) came later (2026-12-24,
> unreleased): for two agents, both shown loose, side by side, writing no layout (D103); three or more
> get no button. No live run is recorded. Open: a fix offered (§5 Q5, not now), in
> [plan.md](../plan.md#agents).

Written 2026-12-03, from design 22 §L's *Later* row
"Conflicting agents: two live agents in the same repo and branch" (silent edit collisions; `cwd` +
`git` on that machine; no study, clear harm).

## 1. What collides, and what does not

The harm is two agents **editing the same files**: one rewrites a file the other just read, a build
or a test run sees half of each, a `git add -A` takes the other's work into its commit. That happens
when two agents share a **working tree**, not a branch:

| Case | Same files on disk? | Collision |
|---|---|---|
| Two agents in one folder, or one in the repo's root and one in `src/` | Yes | **Yes**: the case to catch |
| Two worktrees of one repo (`git worktree`) | No | No: git refuses one branch in two worktrees, and each has its own files |
| Two clones of one repo on the same branch, or two computers | No | Only at push, where git already stops the second |
| An agent and the person editing by hand | Yes | Out of scope: the person knows |

So the proposal is **"same working tree"**, not "same repo and branch" as §L put it: the branch adds
nothing (one working tree has one branch) and would miss nothing that collides.

## 2. What is known today

- Each agent's live record (label `peguwire.agent`, `AgentRecord`) carries `project` (D24): 16 hex
  digits of an HMAC of **the folder the hook ran in** (the agent's own working folder), under that
  computer's salt. Two agents in the same folder already have equal ids, on every viewer, without the
  app knowing the folder.
- It misses an agent started in a subfolder (`repo/` and `repo/src/` give two ids), and an agent
  whose reporter is not set up reports nothing at all.
- The core's `cwd` is no help on Windows (the folder at the last prompt, not the agent's), and the app
  should not read paths from another computer anyway (design 22: numbers and ids only).

## 3. Proposal

### 3.1 Record the working tree's id (reporter)

A new field **`tree`** in `AgentRecord` (added, never renaming `project`, whose meaning D24 froze):
the same HMAC as `project`, of the **working tree's root** instead of the hook's folder. The reporter
finds the root by walking up from the folder to the first one holding `.git` (a folder in a clone, a
file in a worktree): a few `File`/`Directory.Exists` calls, **no `git` process** (a hook runs on
every turn, within `Program.HookDeadline`, and on a status line). No `.git` up to the root: no
`tree`. Computed once per session, as `project` is (`previous.Tree ?? …`).

Not in the history: it is for the live view. (The *Agents* window keeps grouping by `project`.)

### 3.2 Find the overlap (app)

On each computer, among its terminals that are **live** (not ended) and whose agent reported a
`tree` (else, for an older reporter, a `project`): two or more with the same id share a working tree.
Pure, in `Terminals/` (`SharedTrees.Find(items) → groups of addresses`), tested; ids compared only
within one core (salts differ per computer, and two computers never share a tree).

Not a warning when they merely coexist? Two agents in one tree, one idle, still collide on its next
turn (it works from files as it last read them). The proposal marks **every** live pair, and says
more when **both are working** at once (§4).

### 3.3 Show it

- **Sidebar rows and the pane header**: a small Material icon (`SourceBranchSync`? `CallSplit`? one
  shape, not a state picture: pixel art is for states only; as built, `FolderMultipleOutline`) beside each terminal in such a group, its
  tooltip and accessible name in words: "Shares its working tree with *api 2* (Codex)." Never a status
  colour; the warning colour only while both work at once (Q3).
- **Once, as a notice**, when it starts (seen happening, as `AgentAlertWatch` does: opening the app
  on an existing pair says nothing new beyond the marks): "*api* and *api 2* are working in the same
  folder: their edits can overwrite each other." With *Show both* (opens them side by side) and
  dismiss. No system notification (Q4). (As built: no *Show both*; the window's notices carry no
  buttons.)
- Nothing is stopped, paused or typed (ADR-0009, D11): the app only says it. What to do (a worktree,
  ending one) is the person's.

## 4. What it says, and does not

Says: these terminals' agents work in the same working tree; whether both are working now. Does not
say: which files, whether they actually touched the same ones (nothing records that), who is right.
"Can overwrite", never "overwrote".

## 5. Questions for the owner

Answered 2026-12-03 (design 22 D27): every proposal accepted.

| # | Question | Proposal | Owner |
|---|---|---|---|
| Q1 | "Same working tree" instead of "same repo and branch"? | Yes (§1): only a shared tree collides | As proposed |
| Q2 | New reporter field `tree`, from walking up to `.git`, no `git` run? | Yes; older reporters fall back to `project` (same folder only) | As proposed |
| Q3 | Mark every live pair, or only while both are working? | Every live pair, quietly (icon); the warning colour and the notice only while both work at once | As proposed |
| Q4 | A system notification when the window is out of sight? | No: it is not urgent the way *needs you* is, and two agents started together would notify at once | No |
| Q5 | Offer a fix (e.g. *Start in a new worktree*)? | Not now: it means running `git worktree add` on the person's repo, a separate design | Not now |

## 6. Cost

Reporter: one field, the walk-up, tests (a folder, a subfolder, a worktree's `.git` file, none).
App: `SharedTrees`, the icon on rows and header, one notice, 3–4 texts in four languages, view tests
with captures. About the size of the fresh-start cue.

## 7. As built

- Reporter: `AgentRecord.Tree` (label only, not the history), set once per session as `project` is;
  `WorkingTree.Root` (`SystemOutlets.cs`) walks up to the first folder holding `.git`, a folder or a
  file, with `Directory`/`File.Exists` alone. A session already running when its reporter is updated
  keeps no tree, and is compared by its `project`.
- App: `AgentReport.Workplace` is the tree's id, else the project's (16 lowercase hex digits, or
  nothing). `Terminals/SharedTrees`: `Of` groups live members by computer and workplace, `MemberOf`
  takes a row; `TerminalListViewModel.SayShared` runs after every sync (and on a title change), and
  `TerminalItemViewModel.SetSharedTree` gives the row `SharesTree`, `SharesTreeWorking` and
  `SharedTreeText`, which joins the row's tooltip and spoken name. `SharedTreeWatch` (from
  `MainViewModel.CheckAlerts`) says in the window's notice when a group begins working at once, seen
  happening, once per group.
- View: `PathIcon.sharedTree` (`FolderMultipleOutline`, `PeguStyles.axaml`), secondary text colour,
  `.working` the warning text colour; on the tree's row, the *Agents* list's row and the pane header
  (named there, as the header has no row name). Texts `Terminal_SharesTree`,
  `Terminal_SharesTreeWorking`, `Notice_SharedTree`.
- Known limits: a home folder that is itself a repository makes every folder under it one tree (it
  is one); agents without a set-up reporter are not seen. The notice has no *Show both* (§3.3): the
  window's notices carry no buttons.
