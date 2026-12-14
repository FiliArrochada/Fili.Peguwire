# 34. Usage pace from recent use

Status: **proposal, for the owner to choose** (2026-12-14). Source: 22d #6, plan *Agents*.
Option C is built as recommended (`Terminals/UsagePace.cs`, `UsagePaceTests`), in its own commit, so
choosing another drops it.

## 1. The problem

The status bar warns "claude 7d 62% · full ≈ Thu 15:40" when a usage window would fill before it
resets (`AgentTexts.FullAt`). The pace is the window's **average since it opened**: its share now,
divided by the time since it opened. For the 5-hour window that is fine. For the 7-day window it is
poor:

- After a quiet weekend, a busy Monday morning still forecasts as slow as the weekend: the warning
  comes late.
- After a busy day, a night and a quiet day still forecast as fast as the busy day: the warning
  comes when nothing is being spent.

## 2. What is known today

A report carries, per window, its share, its length in minutes and its reset (`UsageLimit`: `Pct`,
`Minutes`, `ResetsAt`). Nothing keeps an earlier reading: each report replaces the last, and neither
`peguwire.history` nor the session archive holds limits. **Any pace other than the average needs
earlier readings kept somewhere.** That is the decision.

## 3. Options

| | Pace from | Kept where | Good | Bad |
|---|---|---|---|---|
| A | The average since the window opened (today) | Nothing | No storage; never wild | §1 |
| B | The last *N* hours of this run | Memory | No storage; follows a busy hour | Gone at each start; a busy hour forecasts "full tomorrow" |
| C | The last 24 h (a day, its night included) | Settings on this device, a few readings per window | Nights and quiet hours count; survives restarts | A first day falls back to A; per device, so two devices may differ |
| D | The last 24 h | A core document beside `peguwire.history` | Every device agrees | A new frozen document; the reporter or the app writes usage to the core |
| E | Never forecast the 7-day window; keep "84% · 2d left" from 80% | Nothing | Never wrong | Loses the early warning the 7-day window most needs |

## 4. Recommendation

**C**, with A as its fallback:

- Keep, per agent, window and reset, one reading per hour (share and time) for the last 25 hours, in
  settings (`AppSettings`, a small list; readings of a window that has reset are dropped). Per
  reset, because two accounts of one agent report the same window with different resets: keyed by
  agent and window alone, each wiped the other's day and rewrote the settings at every report
  (review, 2026-12-14).
- Pace = (share now − share 24 h ago) / 24 h when a reading at least 20 h old exists in the same
  window; else the average since the window opened, as today.
- The 5-hour window keeps today's rule: its own length is already "recent".
- Nothing else changes: still only from 50%, only before the reset, never a time already passed.

The rule a unit test would pin: with a window at 40% a day ago and 62% now, resetting in 3 days,
"full" is about 1.7 days away (38 points at 22 points a day). With no reading 20 h old, the
forecast is today's.

## 5. Questions for the owner

1. A, B, C, D or E?
2. If C or D: how far back counts as recent (24 h proposed)?
3. May the app keep usage readings (numbers and times only) in settings on this device?
