# Peguwire — decisions and questions

Every decision cites the owner's own words, with the date they said them. A recommendation the
owner has not confirmed is a question, never a decision. Numbers run across the whole repo and are
never reused; a decision is superseded, never edited away. Workspace-wide decisions are in the
workspace `AGENTS.md` and are linked here, not repeated.

This page starts at D78, and every new decision, question and choice is numbered here. Earlier
ones stay where they were made, numbered per design, and are cited with the design in front so that
no number is ambiguous:

| Cite as | Where | What |
|---|---|---|
| `20-D1` … `20-D4` | [design 20](design/20-pasture.md) | the Pasture |
| `22-D1` … `22-D31` | [design 22](design/22-agent-observability.md) | agent observability |
| `25-Q1` … `28-Q5` | designs [25](design/25-agents-window.md), [26](design/26-conflicting-agents.md), [27](design/27-may-be-stuck.md), [28](design/28-advice-log.md) | the questions each design asked |
| `29-D1` … `29-D77`, `29-Q13` … `29-Q33` | [design 29's register](design/29-companion/register.md) | the companion |

Design 23's register numbers its own `G1` … rows. Other designs record the owner's decisions in
their own sections, unnumbered (designs 16 and 17, 20 §2, 32 §6, 33 §6), and so do the ADRs. A bare `D14` inside a design means that design's own; a bare number
anywhere else means this page's. Gathering the earlier ones here is a change of its own.

## Decisions

| # | Decision | Owner's words | Date | Status |
|---|---|---|---|---|
| D78 | The Pasture's fleece, breed and grown-wool drawing goes (`PastureWool`, the fleece and breed dyes, `PastureScene`'s wool and curly). The cutaway never drew them. Their words stay in `peguwire.flock`, frozen as before, and a sheep keeps them. | "drop" (asked of the Pasture wool/fleece/breed drawing, test-only: "Keep or drop?") | 2026-12-19 | in force |
| D79 | `FlockDocument`'s quest and keepsake editing (`WithName`, `WithLook`, `QuestsOf` … `WithBreed`) stays for now, marked in the code and in `plan.md` as possible to delete. | "keep for now but mark it as possible to delete" | 2026-12-19 | in force |
| D80 | `Fili.Peguwire.GUI` references only what it uses itself: no package or project it already gets through `Fili.Peguwire`. | "no" (asked whether those references were explicit by choice) | 2026-12-19 | in force |
| D81 | A computer's row is written once: a machine a core added and a computer away in one list share one line (`ComputerLine`, over `IComputerLine`), and every computer row, the tree's included, reconnects with the same icon button (`ReconnectButton`), not a *Reconnect* word button. | "yes merge, why have so many rows?" (asked whether to merge the three rows with the tree's icon reconnect) | 2026-12-19 | in force |

## Open questions

None open here; the open work is in [plan.md](plan.md).

## Choices made without the owner

None recorded yet.
