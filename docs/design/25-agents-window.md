# The *Agents* window: measures for the owner's review

Date: 2026-12-02. Status: **proposal**, for the owner's review of the measures before MVP+2 is built
(design 22 §L, "Owner's review of the measures first"). Builds on D12 (comparisons by agent, model
and workflow, in a separate view, local only), D24 (workflow = project, as an id per folder) and D25
(measured comparisons only, each with how many sessions it comes from; never a saving or a cause).

Nothing here is built. Each measure says which history fields it reads (`HistoryEntry`,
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
| Tokens per request, the replaced session's last turns | `lastCtx` | Claude, Codex, OpenCode (Gemini, Copilot: no context) |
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
  command palette. Tabs: *Fresh starts* (A, first), *Agents*, *Models*, *Projects*.
- Filters: computer, period (7 / 30 / 90 days, all), agent.
- A table, one row per group and one column per measure, each cell `median (IQR) · n`. No bars that
  rank, no colours that say better or worse, no sort by "best"; sorted by name, the person can sort
  any column.
- Each heading has a note on what the number is and where it comes from, as the *Details* dialog does.
- Numbers and ids only, as everywhere in design 22; nothing an agent said.

## 4. Open questions for the owner

| # | Question | Proposal |
|---|---|---|
| Q1 | How is a project named, when only its id is recorded? | The app works out the id of every folder it has seen a terminal in on **this** computer (the salt sits beside the reporter here) and shows that folder's last name; elsewhere "Project 1, 2 …", which the person can rename (kept per device, as display names are). The id is never reversed, only matched |
| Q2 | `MinSessions`: 5? | 5, as the fresh-size median |
| Q3 | Outcomes from tests and commits (D12) | **Later**: nothing records them. Recording a commit count needs the reporter to run `git` in the project folder (numbers only, at session end); tests have no common signal across agents. Ship A–D first |
| Q4 | Gemini and Copilot report no context: leave them out of A and of token columns, or show "not reported"? | Show them, "not reported" |
| Q5 | Before data: how long to wait? | Build when the archive holds ≥ 20 fresh-start pairs with `from` and `baseCtx` on this computer; until then the *Fresh starts* tab says how many it has |

## 5. Not in this window

Savings or "you would have saved"; causes ("this model is cheaper"); rankings or a "best" agent;
anything in the Pasture; anything sent off the device; prompts, titles or paths.
