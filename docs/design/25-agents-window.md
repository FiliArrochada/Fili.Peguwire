# 25 — The *Agents* window

> **Status:** built (2026-12-03, design 22 D26; on `master`, in the next release). §6 is the record of
> what was built; the owner's answers are in §4. Since then design 28 added a fifth tab, *Advice*.
> It was checked on demo history only, and it shows the archive as it was when opened. Open: outcomes
> from tests and commits (§4 Q3), in [plan.md](../plan.md#agents).

Written 2026-12-02. Builds on D12 (comparisons by agent, model
and workflow, in a separate view, local only), D24 (workflow = project, as an id per folder) and D25
(measured comparisons only, each with how many sessions it comes from; never a saving or a cause).

Each measure says which history fields it reads (`HistoryEntry`,
`src/Fili.Peguwire.Agents/HistoryDocument.cs`) and which agents report them.

## 1. What the window answers

The owner's goal since D21: **per session, start fresh when it costs fewer tokens**, and afterwards
see whether it did. The window answers that first; the other comparisons come after it.

| # | Question | Answered by |
|---|---|---|
| A | Did starting fresh lower what each request carried? | §2.1, sessions linked by `from` |
| B | How do my agents' sessions compare? | §2.2, by `agent` |
| C | How do models compare, within one agent? | §2.3, by `models` |
| D | How do my projects compare? | §2.4, by `project` |
| E | Did the work succeed (tests, commits)? | **Not answerable**: nothing recorded (§4, Q3) |

## 2. The measures

Every number is a **median with its interquartile range** (not a mean: one session that ran all day
would decide a mean) and the **count of sessions** it comes from. A value with fewer than
`MinSessions` (proposed 5, as `FreshSizes.Sample`) is shown as "too few sessions (n)", not as a
number. Only sessions that ended (no turn for the prompt-cache lifetime, or a later `end`) count.

### 2.1 Before and after a fresh start (A)

Pairs: an entry whose `origin` is a fresh start and whose `from` names an entry in the archive.

| Measure | From | Agents |
|---|---|---|
| Tokens per request, the replaced session's last turns | `lastCtx` | Claude, Codex, OpenCode (Gemini, Copilot: tokens per request, no window size) |
| Tokens per request, the fresh session's average | `ctxSum / ctxTurns` | as above |
| Turns the fresh session ran | `turns` | all |
| Its first request's size | `baseCtx` | Claude (`fromStart`) |

Shown as two numbers side by side, per agent: "before 84k, after 31k per request (12 pairs)". Not a
difference, not a percentage saved (D25): the fresh session did other work than the old one would have.

### 2.2 By agent (B)

| Measure | From | Comparable across agents? |
|---|---|---|
| Turns per session | `turns` | Yes |
| Active time per turn | `active / turns` | Yes, where the agent says its prompt |
| Tokens per request, session average | `ctxSum / ctxTurns` | **No**: Codex's context includes output, Claude has no cache split (22d #10). Shown per agent, never in one column |
| Compactions per 100 turns | `compactions`, `turns` | Yes, where reported |
| Usage-limit stops per 100 turns | `limitHits`, `turns` | Yes |
| Cost per turn, US dollars | `cost / turns` | Only Claude and OpenCode say a cost |
| Premium requests per turn | `premium / turns` | Copilot only |

A measure an agent does not report is "not reported", never 0.

### 2.3 By model (C)

Within one agent only (the totals mean different things across agents). A session counts for a model
when every turn in `models` was that model; sessions that changed model are counted apart, as
"mixed (n)", and never split by share. Same measures as §2.2.

### 2.4 By project (D)

Grouped by `project` (an HMAC of the folder under that computer's salt, D24). Same measures as §2.2,
one row per agent in each project. **The id names no folder**, so the window needs a name for it
(Q1).

## 3. How it looks

- A window of its own (D12: never the Pasture), opened from the sidebar's *Agents* heading and the
  command palette. Tabs: *Fresh starts* (A, first), *Agents*, *Models*, *Projects*. (As built: also
  *Advice*, design 28; opened by a chart button beside *Agents* and the palette's *Compare agents*.)
- Filters: computer, period (7 / 30 / 90 days, all). No agent filter: every table is already one row per agent.
- A table, one row per group and one column per measure, each cell `median (IQR) · n`. No bars that
  rank, no colours that say better or worse, no sort by "best"; sorted by name, the person can sort
  any column.
- Each heading has a note on what the number is and where it comes from, as the *Details* dialog does.
- Numbers and ids only, as everywhere in design 22; nothing an agent said.

## 4. Questions, and the owner's answers (2026-12-03)

| # | Question | Proposal | Owner |
|---|---|---|---|
| Q1 | How is a project named, when only its id is recorded? | The app works out the id of every folder it has seen a terminal in on **this** computer (the salt sits beside the reporter here) and shows that folder's last name; elsewhere "Project 1, 2 …", which the person can rename (kept per device, as display names are). The id is never reversed, only matched | As proposed |
| Q2 | `MinSessions`: 5? | 5, as the fresh-size median | 5 |
| Q3 | Outcomes from tests and commits (D12) | **Later**: nothing records them. Recording a commit count needs the reporter to run `git` in the project folder (numbers only, at session end); tests have no common signal across agents. Ship A–D first | Later, as proposed |
| Q4 | Gemini and Copilot report no context: leave them out of A and of token columns, or show "not reported"? | Show them, "not reported" | Show them, as an X icon (named "Not reported" for a screen reader) |
| Q5 | Before data: how long to wait? | Build when the archive holds ≥ 20 fresh-start pairs with `from` and `baseCtx` on this computer; until then the *Fresh starts* tab says how many it has | Build now, on demo history; the *Fresh starts* tab says how many it has |

## 5. Not in this window

Savings or "you would have saved"; causes ("this model is cheaper"); rankings or a "best" agent;
anything in the Pasture; anything sent off the device; prompts, titles or paths.

## 6. As built

- `Sessions/AgentStats.cs`: the measures, pure (a session's archived entries added up first; a session
  counts once no turn has ended for an hour). `Sessions/CompareViewModel.cs`, `CompareView.axaml`:
  the window, opened by `MainViewModel.OpenCompare` (palette *Compare agents*, the chart button beside
  the sidebar's *Agents* heading). It reads the archive when opened (`HistoryArchive.ReadAll`) and
  shows it as it was then.
- Project names (Q1): `ProjectId` moved to `Fili.Peguwire.Agents`, so the app computes the reporter's
  id byte for byte; the app only reads `project.salt` (`ProjectId.ReadSalt`), never makes one. Each
  time the window opens, the folders of this computer's terminals and recorded programs name their
  projects (`ProjectNames.Learn`), kept per device in settings `ProjectNames` by `<core id>/<id>`, only
  the folder's last name; a name the person gave is never replaced. Unnamed projects are numbered by
  when their first session began.
- Cells: the median, with the middle half and the session count in the tooltip and the accessible
  name; "too few (n)" below 5; an X where the agent does not report the measure. Compactions count as
  reported for Claude, Codex, Copilot and OpenCode, limit stops for Claude and Codex: elsewhere the
  history's 0 means "not counted".
- Rows are in name order; a heading sorts its column (ascending, descending, back), with cells that
  have no value always last.
- Each agent's name has a dot in its own identity colour (owner, 2026-12-03), the same in every tab:
  the workspace and computer palette, which holds no status colour, so it tells agents apart and
  never says better or worse; no value is ever coloured. Claude, Codex and Gemini take its hues
  furthest apart in both themes; the dot is drawn only, the name says who it is.
