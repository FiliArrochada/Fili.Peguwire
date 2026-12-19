# Peguwire — decisions and questions

Every decision cites the owner's own words, with the date they said them. A recommendation the
owner has not confirmed is a question, never a decision. Numbers run across the whole repo and are
never reused; a decision is superseded, never edited away. Workspace-wide decisions are in the
workspace `AGENTS.md` and are linked here, not repeated.

Earlier decisions (D1 to D77) are recorded where they were made: the design pages (`design/`) and the
ADRs (`adr/`). This page starts at D78; gathering the earlier ones here is a change of its own.

## Decisions

| # | Decision | Owner's words | Date | Status |
|---|---|---|---|---|
| D78 | The Pasture's fleece, breed and grown-wool drawing goes (`PastureWool`, the fleece and breed dyes, `PastureScene`'s wool and curly). The cutaway never drew them. Their words stay in `peguwire.flock`, frozen as before, and a sheep keeps them. | "drop" (on the plan's line *Pasture wool/fleece/breed: no caller in the app*) | 2026-12-19 | in force |
| D79 | `FlockDocument`'s quest and keepsake editing (`WithName`, `WithLook`, `QuestsOf` … `WithBreed`) stays for now, marked in the code and in `plan.md` as possible to delete. | "keep for now but mark it as possible to delete" | 2026-12-19 | in force |
| D80 | `Fili.Peguwire.GUI` references only what it uses itself: no package or project it already gets through `Fili.Peguwire`. | "no" (asked whether those references were explicit by choice) | 2026-12-19 | in force |
| D81 | A computer's row is written once: a machine a core added and a computer away in one list share one line (`ComputerLine`, over `IComputerLine`), and every computer row, the tree's included, reconnects with the same icon button (`ReconnectButton`), not a *Reconnect* word button. | "yes merge, why have so many rows?" (asked whether to merge the three rows with the tree's icon reconnect) | 2026-12-19 | in force |

## Open questions

None open here; the open work is in [plan.md](plan.md).

## Choices made without the owner

None recorded yet.
