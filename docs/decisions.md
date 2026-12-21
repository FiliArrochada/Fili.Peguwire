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

From [design 35](design/35-lead-agent.md), a lead agent that coordinates other agents (raised
2026-12-19):

| # | Question | Why it matters | Options | Recommendation | Raised |
|---|---|---|---|---|---|
| Q1 | Who takes the lead role: the companion, or an ordinary coding agent in a Peguwire terminal? | The role writes files, runs commands and sends tasks; the companion reads and proposes only, contained by removal (29-D7, 29-D14), and its whole safety case rests on that. | (a) an ordinary agent leads; Peguwire carries its messages; the companion only reads and points; (b) the companion leads, reversing 29-D7 and 29-D14 for this role, with a new containment and threat model | (a) | 2026-12-19 |
| Q2 | May Peguwire hand a waiting message to a running agent through its turn-end hook (never by typing into its prompt)? | Without it, a task reaches only a new agent (design 33's starting task). Typing into a prompt is ruled out ([agents.md](agents.md) §3). | (a) yes, per agent, after a live spike shows the hook delivers and the agent treats the text as data; (b) no: tasks go to new agents only | (a), spike first; (b) meanwhile | 2026-12-19 |
| Q3 | May the companion read agents' words (reports, asks' notes)? | Its tool results hold numbers, ids and names only today ([08](design/29-companion/08-agentic-and-integrations.md) § Tools). | (a) yes, as a new data class, untrusted, asked each time as notes are (29-D28); (b) no: it counts and points ("3 reports, from t2 and t5"), the person reads them | (b) | 2026-12-19 |
| Q4 | May Peguwire run a command an agent hands the person (a commit script) in a new plain terminal, after a confirmation showing it word for word? | The person now copies each one into a prompt, one at a time. | (a) yes, one command per confirmation, never into an agent's prompt; (b) a list with a copy button only | (a) | 2026-12-19 |
| Q5 | How is the lead addressed so a restart does not lose its messages? | A session name changes when the session restarts. | (a) a role the person gives a terminal (label `peguwire.role`, unique per core, frozen once published), carried by *Start again*; (b) the terminal's name | (a) | 2026-12-19 |
| Q6 | Does the first step reach agents on other computers? | Messages live in a core document; another computer's agents need a link (`peguwire link`, unbuilt). | (a) this computer's core first, other computers once `peguwire link` is built; (b) both at once | (a) | 2026-12-19 |

## Choices made without the owner

None recorded yet.
