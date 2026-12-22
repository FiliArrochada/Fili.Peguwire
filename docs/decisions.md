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
| Q6 | Does the first step reach agents on other computers? | Messages live in a core document; another computer's agents need a link (`peguwire link`, built 2026-12-22 as a request the person confirms). | (a) this computer's core first, other computers once `peguwire link` is built; (b) both at once | (a) | 2026-12-19 |

From [design 36](design/36-agents-start-again.md), *Start again* for agents and after a restart
(raised 2026-12-21):

| # | Question | Why it matters | Options | Recommendation | Raised |
|---|---|---|---|---|---|
| Q7 | What happens to the ended record when an agent's call starts a terminal again? | The app removes it once the new one runs, allowed because the press is the person's (ADR-0009); the verbs never remove. | (a) left in place, marked as replaced, and the app offers one confirmation that removes every replaced record; (b) removed by the verb once the new one runs, as the app does; (c) left in place, unmarked | (a) | 2026-12-21 |
| Q8 | What may one call start? | After a restart a lead had 14 terminals to bring back. | (a) named terminals, a whole workspace, or every terminal a restart ended (`--restarted`), each by the same per-terminal rules; (b) named terminals only | (a) | 2026-12-21 |
| Q9 | A verb at all, or only the app's restart offer? | Starting a program on an agent's call is a new power for the verbs, which start nothing today. | (a) both: the verb (only what Peguwire recorded as resumable, in an ended terminal's place, never a caller's command) and the app's offer; (b) the app's offer only, so bringing terminals back stays the person's press | (a) | 2026-12-21 |
| Q10 | Should the app offer to start everything again after a restart? | Herdr Core marks terminals a restart ended (`stopped_by_restart`); today each workspace is restarted from its own menu. | (a) yes: a notice when two or more ended that way, then one confirmation listing each and why any cannot resume, the person's press removing records as today; (b) no | (a) | 2026-12-21 |
| Q11 | May a task ride along when an agent is started again? | Design 33 gives a new agent a task through its prompt argument or a task file, never typed; with a resume argument too it is proved for no agent. | (a) not in the first step; proved per agent later, as design 33 §8.1 did; (b) now, for agents whose prompt argument is proved | (a) | 2026-12-21 |
| Q12 | How does the verb run the agent, since it may not type? | The app types the line into a new shell, so quitting the agent leaves a shell; a verb may not type. | (a) the recorded line as the new terminal's own program: quitting the agent ends the terminal; agents the spike cannot start that way are refused; (b) the verb types into the new shell (a new exception to "never types") | (a) | 2026-12-21 |

## Choices made without the owner

| # | Choice | Made by, when | Status |
|---|---|---|---|
| C1 | `peguwire link`/`unlink` never link, from a script either: from a terminal they leave a request, and outside one they are refused, saying to link in Peguwire. Design 21 §9.1 had them "the same for agents and scripts", but the bridge carries only a link the person confirmed in the app (the mark in its settings), which the command cannot make, so a link it made alone would not work. | Agent session (link verbs), 2026-12-22 | open |
| C2 | A link request lives in `peguwire.asks`, under the asking terminal and replacing its last ask, as two added fields `link` and `unlink` (the computer, ≤ 64 characters). There is no new document, and an older build keeps the fields and shows a plain ask on that terminal. Names frozen once published. | Agent session (link verbs), 2026-12-22 | open |
| C3 | Only the window on the asking terminal's own computer, which joined that computer, offers *Review*: the same link line and confirmation as *Get access*. Every other window says why it cannot. The MCP tool is one, `peguwire_link`, with `stop` for unlink. | Agent session (link verbs), 2026-12-22 | open |
