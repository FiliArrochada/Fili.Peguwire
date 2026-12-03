# A log of Peguwire's own advice: a proposal

Date: 2026-12-03. Status: **decided** (2026-12-03, design 22 D29): every proposal in §7 accepted;
Q5 (keeping) taken as proposed. From design 22 §H's
*Later* row "Local intervention log: lets the app test its own advice" (brief §9; 22b §(c)), and
G6/D12: "a local, opt-in intervention log first, and no comparisons until it has data". Design 27 Q2
left its threshold to be "revisited with the intervention log's data".

## 1. Why

Peguwire now gives advice in three places, each from a heuristic nobody has checked here:

| Advice | Rule | Its open question |
|---|---|---|
| *Start fresh* cue (D21) | Context at 50 % or a compaction; a click asks, then hands off | Does a fresh start pay back what it costs? The *Agents* window's *Fresh starts* tab compares sessions after one with sessions before, but not *offered and taken* against *offered and not* |
| *May be stuck* (D28) | The same call failing 3+ times in a turn | Is 3 right? How often does the turn end soon after anyway? |
| *Shared tree* (D27) | Two live agents in one working tree | Do people separate them, or is the mark noise? |

22b §(c) says how to find out cheaply, in order: **log what was shown and what happened next, with no
change in behaviour**; only later fit anything or A/B a policy. This is that first step.

## 2. What is logged

One **entry each time a piece of advice is first shown on this device** for a terminal (the moment
`StuckWatch`, `SharedTreeWatch` or the fresh cue turns on), and what followed, filled in as it happens:

| Field | What | From |
|---|---|---|
| `advice` | `fresh`, `stuck`, `sharedTree` (frozen once published) | the cue |
| `at` | when it was first shown, Unix ms | this device's clock |
| `agent`, `session`, `model` | ids, as on the label | `AgentReport` |
| `facts` | the numbers it fired on: context %, compactions, `sameFails`, how many shared the tree, whether both worked | `AgentReport` |
| `acted` | what the person did through Peguwire, when: `startedFresh` (the handoff file arrived), `opened` (opened that terminal), or nothing | Peguwire's own actions |
| `after` | what followed, when: the turn ended, the state left *working*, the session ended, a new session in that terminal (and if it came `from` this one), the pair stopped sharing | label changes Peguwire already sees |
| `cleared` | when the advice stopped showing, and why (one of `after`'s) | the cue |

**Outcomes are joined later, not copied in**: the session's entry in the history archive (D14) already
holds its turns, cost, compactions and end; the entry keys on agent and session, so the session's
numbers *after* the advice are read from the archive when the log is looked at. Nothing about tests
or commits (design 25 left that for later; still not in scope).

**Numbers and ids only**, as everything else agent-side: never a prompt, a message, a path, a file
name, a title or the failing call (design 27 never sees it either). A terminal is kept by its address
only inside the entry's lifetime, for joining; the stored entry keeps agent and session ids, not the
terminal's name.

Not logged: advice that is only information (a usage limit's reset, "full ≈ 15:40", "rate limited
until"); there is nothing to follow or not.

## 3. Where it lives

On **this device**, beside the history archive: `advice/<core id>.json` under `SettingsStore.Folder`,
one array of entries, written whole through a temporary file like the archive. Each device logs what
*it* showed (two windows on two computers showing the same cue are two entries; the log is about what
a person saw). Never in a core document: other viewers have no reason to read it, and the core's
documents are capped.

Kept 180 days or 2 000 entries, whichever is less; older ones go first. *Settings › Agents › Clear the
advice log* deletes the file. A page in a browser keeps it only for the page's life, as its settings
folder is in memory (the same as its history archive).

## 4. Where it is shown

A fifth tab in the *Agents* window, **Advice**, under D25's rule (measured numbers, each with its
count, never a saving or a cause):

- Per advice: times shown; how often it was acted on; how long it showed; how the turn or session
  went *after* it (median turns, cost and compactions from the archive), **split by acted / not
  acted**, each split with its `n`, and "fewer than five" where it is.
- One plain line under the table: "Acted and not acted are not comparable groups: people choose when
  to act." (22b §(c) 3: only randomising separates the advice's effect from when it fires.)
- For *may be stuck*: how many shown turns ended within 5 minutes without the person acting (the
  false-alarm side of the threshold).

## 5. What it does not do

- No experiment: advice is never hidden at random to compare (§7 Q4). Without that, the log shows
  what happened, not what the advice caused, and the tab says so.
- Nothing leaves the device; nothing is sent, synced or uploaded.
- No change to any advice's behaviour: it only records.

## 6. Cost

App only, no reporter change: an `AdviceLog` store (load, append, update, prune, clear; tested on the
archive's pattern), three hooks where the cues already turn on and off, the *acted* hooks in
`StartFresh` and pane opening, the *Advice* tab (a table like the others), 6–8 texts in four
languages, view tests with captures. About the size of design 25's first tab.

## 7. Questions for the owner

Answered 2026-12-03 (design 22 D29).

| # | Question | Proposal | Owner |
|---|---|---|---|
| Q1 | On by default, or opt-in (G6 said opt-in)? | **On**, local only: it holds nothing the history archive does not already hold in kind, and an opt-in log stays empty. Settings › Agents says it exists, with *Clear* | As proposed |
| Q2 | Which advice? | The three in §1; information-only notices are left out | As proposed |
| Q3 | Shown where? | A tab in the *Agents* window (§4); nothing in the main window | As proposed |
| Q4 | A randomised experiment later (hide one piece of advice for some sessions)? | Not now: hiding advice from the person without asking is a choice of theirs to make; revisit once the log has months of data | Not now |
| Q5 | Keep how long? | 180 days or 2 000 entries | Not asked; as proposed |
