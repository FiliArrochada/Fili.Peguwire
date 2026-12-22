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
| D82 | The lead is an ordinary coding agent in a Peguwire terminal. Peguwire carries its messages; the companion only reads and points, and 29-D7 and 29-D14 stand (design 35 §2). Closes Q1. | "Ordinary agent leads (Recommended)" (asked: who takes the lead role, the companion or an ordinary coding agent in a Peguwire terminal?) | 2026-12-22 | in force |
| D83 | Peguwire may hand a waiting message to a running agent through the agent's turn-end hook, never by typing into its prompt: per agent, once a live spike shows the hook delivers and the agent treats the text as data. Until then, a task goes to a new agent only (design 33's starting task). Closes Q2. | "Yes, after a spike (Recommended)" (asked: may Peguwire hand a waiting message to a running agent through the agent's turn-end hook?) | 2026-12-22 | in force |
| D84 | The companion never reads agents' words (reports, asks' notes). It counts and points ("3 reports, from t2 and t5"); the person reads them. Closes Q3. | "No, it counts and points (Recommended)" (asked: may the companion read agents' words?) | 2026-12-22 | in force |
| D85 | Peguwire never runs a command an agent hands the person. The person's commands are a list, each shown word for word with a copy button; the person pastes them. Closes Q4. | "Copy button only" (asked: may Peguwire run a command an agent hands you in a new plain terminal, after a confirmation showing it word for word? The recommendation was yes) | 2026-12-22 | in force |
| D86 | The lead, like any terminal a message is addressed to, is named by a role the person gives it: label `peguwire.role`, unique per core, frozen once published, carried to the new terminal by *Start again*. Closes Q5. | "A role label (Recommended)" (asked: how is the lead agent addressed so a restart doesn't lose its messages?) | 2026-12-22 | in force |
| D87 | The first step of the lead's messages reaches both this computer's core and computers linked to it (`peguwire link`), from the start. Closes Q6. | "Both at once" (asked: does the first step reach agents on other computers? The recommendation was this computer's core first) | 2026-12-22 | in force |
| D88 | When an agent's call starts an ended terminal again, the call removes the ended record once the new terminal runs, as the app's *Start again* does: a second exception to ADR-0009's person's-press rule (rm only, never kill; a failed start leaves it). Closes Q7. | "Removed by the call" (asked: when an agent's call starts a terminal again, what happens to the ended record? The recommendation was to leave it marked for the person to remove) | 2026-12-22 | in force |
| D89 | One call may start named terminals, a whole workspace, or every terminal a restart ended (`--restarted`), each by the same per-terminal rules. Closes Q8. | "Names, workspace or all (Recommended)" (asked: what may one restart call start?) | 2026-12-22 | in force |
| D90 | Both: a `peguwire` verb and MCP tool start ended terminals again (only what Peguwire recorded as resumable, in an ended terminal's place, never a caller's command), and the app offers it too. Closes Q9. | "Both (Recommended)" (asked: may agents bring terminals back with a command, or only through the app's restart offer?) | 2026-12-22 | in force |
| D91 | After a restart the app offers to start everything again: a notice when two or more terminals ended that way, then one confirmation listing each and why any cannot resume; the person's press runs *Start again* for each. Closes Q10. | "Yes (Recommended)" (asked: after a reboot, should the app offer to start everything again?) | 2026-12-22 | in force |
| D92 | No task rides along when an agent is started again, in the first step; a task with a resume argument is proved per agent later, as design 33 §8.1 did. Closes Q11. | "Not in the first step (Recommended)" (asked: may a task ride along when an agent is started again?) | 2026-12-22 | in force |
| D93 | The verb runs the recorded line as the new terminal's own program, never typed: quitting the agent ends the terminal. Agents that cannot be started that way are refused. Closes Q12. | "Agent is the terminal's program (Recommended)" (asked, after "i dont understand the flow" and an explanation of the two ways: when an agent's command brings another agent back, how is it started?) | 2026-12-22 | in force |
| D94 | The turn-end hook spike (D83) runs with real Claude Code and Copilot sessions on the owner's account: a few short ones, on a scratch Herdr Core and in scratch folders, touching no real repository, each stopped afterwards. | "Yes, run it" (asked: may the agent run the turn-end hook spike with real Claude Code (and Copilot) sessions on your account, a few short ones on a scratch core in scratch folders, every one stopped?) | 2026-12-22 | in force |
| D95 | For the lead's messages to reach linked computers (D87), HerdrNet's document calls gain an optional `on` (another computer), which Herdr Core has taken since 0.1.18, tested live against a scratch core on a Linux test machine before the mailbox is built on it. Nothing is published until the owner runs the release. | "Yes (Recommended)" (asked: may the agent add an optional `on` to HerdrNet's document calls and test it against a scratch core on the Linux test machine, nothing published?) | 2026-12-22 | in force |
| D96 | Buttons lead with an icon: a common action is an icon button, a named action an icon beside its label; words alone only for a choice no icon says. Every icon button has a translated tooltip and screen-reader name, from the one icon set. Applied to every view and dialog at once (design 14 row 188). | "the agents also prefer to create buttons text only instead of focusing on icons for ux, lets make that preference known" (said for every app, recorded in the workspace rules) | 2026-12-22 | in force |

## Open questions

None open. Q1–Q6 ([design 35](design/35-lead-agent.md)) and Q7–Q12 ([design 36](design/36-agents-start-again.md)) were answered on 2026-12-22: D82–D93.

## Choices made without the owner

| # | Choice | Made by, when | Status |
|---|---|---|---|
| C1 | `peguwire link`/`unlink` never link, from a script either: from a terminal they leave a request, and outside one they are refused, saying to link in Peguwire. Design 21 §9.1 had them "the same for agents and scripts", but the bridge carries only a link the person confirmed in the app (the mark in its settings), which the command cannot make, so a link it made alone would not work. | Agent session (link verbs), 2026-12-22 | open |
| C2 | A link request lives in `peguwire.asks`, under the asking terminal and replacing its last ask, as two added fields `link` and `unlink` (the computer, ≤ 64 characters). There is no new document, and an older build keeps the fields and shows a plain ask on that terminal. Names frozen once published. | Agent session (link verbs), 2026-12-22 | open |
| C3 | Only the window on the asking terminal's own computer, which joined that computer, offers *Review*: the same link line and confirmation as *Get access*. Every other window says why it cannot. The MCP tool is one, `peguwire_link`, with `stop` for unlink. | Agent session (link verbs), 2026-12-22 | open |
| C4 | Publishing comes last in plan.md: *Release and packaging* (Windows code signing, notes seen on a real update) moved to the end of *Planned work*. The releases, feed and remote already out stay. This follows the workspace rule of 2026-12-22, from the owner's words: "local first, production ready but local running, only remote git when required not until app is production ready deploy". | Agent session (role label), 2026-12-22 | open |
