# Agents and their states

An **agent** in Peguwire is any terminal whose program reports its state to Herdr Core, such as a
coding agent. Peguwire shows only what the program reports. It never guesses from what is on the
screen, so a program that does not report has no state.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/main-tabs-light.png">
  <img alt="The sidebar's Agents list grouped by state, and each pane's state in its title" src="images/main-tabs-dark.png">
</picture>

| State | Means |
|---|---|
| **Needs action** `!` | The agent waits for you: a question, a permission, a login. |
| **Working** | It is busy. A percentage shows when it reports progress. |
| **Done** `✓` | It finished its turn. |
| **Idle** | It is waiting, with nothing asked of you. |

A dot after a terminal means **unread**: it changed since you last looked.

## Start an agent

In *New terminal*, choose **Agent**, then:

1. **The agent.** Peguwire knows 21 agents. Those found on the chosen computer come first; the rest
   say *(not found on this computer)*.
2. **Options**, if you want them: added after the agent's program as you type them, such as
   `--model opus`.
3. **A task**, for most agents: the agent starts with it as its first message and stays open. Kimi
   Code, Reasonix, Goose, Junie, Hermes and Cline start without one (the task box is off
   and says why); type the task in their terminal.
4. Choose a **Folder**, and *Start*.

*It runs:* shows the exact line that computer's shell will run. A task with more than one line, or
with characters that shell would read (on Windows `"`, `%` and `!`), is first written to
`.peguwire/task-<date>-<time>.md` in the folder, and the agent is asked to read that file.
*Edit as a command* turns the line into a command you can change by hand.

In a folder it has not seen before, an agent may first ask whether to trust it. Answer that in its
terminal; Peguwire never answers for you.

The next time, *New terminal* opens on the agent, options and folder you last used on that computer.

### Templates

A **template** is a start you use often: a name, the agent, its options and standing
**instructions**. Choose **+** beside the template list to make one (it starts from the agent and
options already chosen), or the pencil to edit the one chosen. Choosing a template fills in its agent and options; its instructions are sent before your task.

Templates are kept on every computer you connect to, so each of your devices sees them. A template
saved while a computer was away reaches it the next time Peguwire connects to both, and a deleted
one stays deleted.

## Where states show

- **The *Agents* list** at the foot of the sidebar groups every agent, from every computer, by state.
  *Needs action* comes first.
- **Each pane's title** shows its terminal's state.
- **The status bar** counts terminals, working agents and those that need action.
- **Every paired device** shows the same states, so your phone shows which agent needs you.

## Get to the one that needs you

`Ctrl+Shift+N` (*Jump to next that needs action*) shows the agent that has waited for you longest. If none is,
Peguwire says *Nothing needs action*. `Ctrl+Shift+R` (*Mark read*) clears the unread dot.

Working agents circle and the ones that need action hop. To keep every icon still, set
*Settings › General › Motion* to *Off*. *As the system says* follows your system's animation setting.

## Set up reporting: context, tokens and cost

Claude Code, Codex, Gemini CLI, Copilot CLI and OpenCode can tell Peguwire more than their state: how
full their context is, the tokens and cost of each turn, and their usage limits. For that, Peguwire
adds a few hooks to the agent's own settings. Do it once per computer, on a computer (not a phone):

1. Open *Settings › Agents*. Each computer lists the agents it found, with *not reporting*,
   *reporting* or *not found on this computer*.
2. Choose *Set up…* beside an agent. Peguwire shows the exact change it will make to that file, and
   where it keeps a copy of the file as it is now. Confirm with *Set up*.
3. Start that agent again: agents read their settings when they start.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-agents-light.png">
  <img alt="Settings, Agents: a computer's agents, each with its settings file, Claude Code not reporting yet with Set up beside it" src="images/settings-agents-dark.png">
</picture>

*Remove* puts the file back exactly as it was. These buttons act at once, not on *Save*. Codex asks
you to review the new hooks the next time it starts: accept them there. If a file is in a shape
Peguwire would have to rewrite, it refuses and says so; set the hooks up by hand then.

An agent set up by an older Peguwire shows *reporting; an update adds more* and an
*Update…* button. It shows the change first, as setting up does, and *Remove* still gives the file
back exactly as it was. After updating, choose *Update…* for Claude Code and Gemini CLI, then start
them again, to see when one [may be stuck](#may-be-stuck).

## What an agent reports

Once an agent reports, you see:

- **In the *Agents* list**, a thin bar under it shows how full its context is.
- **In its pane's title**, a line such as *context 42% · 84k tokens per request · last turn US$0.09 ·
  compacted 2 times*. Every request sends the whole conversation again, so *tokens per request*
  grows as the session goes on.
- **Agent details**: click that line, or choose *Agent details* in the terminal's menu. It lists the
  model, context, tokens, cost, compactions, each usage limit with when it resets, and the last
  report.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-details-light.png">
  <img alt="Agent details over the panes: model, context, tokens, cost, turns, compactions and two usage limits as bars" src="images/agent-details-dark.png">
</picture>

Not every agent reports everything: only Claude Code and Codex report usage limits, for example.
Something not reported is left out, never shown as zero.

### Usage limits

The status bar warns about an agent's usage limit only when it matters:

- a limit window is 80 % used or more, such as *claude 5h 84% · 1h12m left*;
- at its pace so far a window will fill before it resets, such as *claude 5h 62% · full ≈ 15:40*;
- the agent has stopped on its limit, such as *claude limited · until 15:00*.

Click the warning for that agent's details. When a limit resets, the window says so in a notice.

## Notifications

Peguwire can tell you through the system when an agent comes to need you, or a usage limit resets,
while its window is not in front. Turn it on in *Settings › General › Notifications*: *When an agent
needs me or a usage limit resets*. It is off at first on a computer (Windows and Linux) and on at
first on a phone.

Each agent gets a notification of its own. Clicking it opens that agent's terminal, and it goes away
once you answer the agent, here or on another device.

On Android, *Keep running in the background* keeps the connection open while Peguwire is out of
sight, so notifications still arrive. Android then shows a notice of its own, and asks once to leave
Peguwire out of battery optimisation. Some phones (Honor, Huawei, Xiaomi) also need Peguwire allowed
to run in the background in their own battery or app launch settings.

## Start fresh

A long session costs more with each request, as every request sends the whole conversation again.
*Start fresh with handoff…*, in the terminal's menu, starts the same agent again with a short summary
instead. It is offered for a reporting agent between turns.

1. Peguwire shows, word for word, what it will type: a request to the agent to write a handoff file
   (`.peguwire/handoff-<date>-<time>.md`, in its folder), the command that starts the agent in a new
   terminal, and the request to read the handoff. Choose *Start fresh*.
2. Once the agent has written the file, a new terminal starts the same agent in that folder and asks
   it to read the file.

The new terminal takes the old one's place in its pane. Once the fresh agent is up and has been asked
to read the file, the old agent is ended; it stays in the list, ended, until you remove it. If the
fresh agent does not come up in time, the old one keeps running and the new one asks you to point it
at the file. Peguwire never reads the handoff. If the agent did not write the file, nothing is
started, and its answer is in its terminal.

From 50 % context, or after a compaction, the pane's title may offer the same as a button, such as
*↻ ≈ 20.6k*: about what a fresh session's first request would send. It shows only when starting fresh
pays back within about 20 requests; its tooltip says after how many.

## Agent comparisons

The chart button beside the sidebar's *Agents* heading, or *Compare agents* in the command palette,
opens **Agent comparisons**. It compares the agent sessions this device has seen, over the last 7, 30
or 90 days or all time, for one computer or all of them. Its tabs:

- **Fresh starts**: what each request carried before and after a fresh start.
- **Agents**, **Models** and **Projects**: turns per session, time per turn, tokens per request,
  compactions and limit stops per 100 turns, and cost per turn.
- **Advice**: how Peguwire's own advice went (below).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-comparisons-light.png">
  <img alt="Agent comparisons on its Agents tab: three agents with their sessions, turns, time per turn, tokens per request, compactions and cost per turn, one with too few sessions" src="images/agent-comparisons-dark.png">
</picture>

Each number is the median of the sessions it counts. With fewer than five it says *too few*, and an X
marks something an agent does not report. Projects on this computer take their folder's name; rename
any project on this device with its pencil. The numbers say what was measured, never why. A browser
page keeps no history between visits, so open it on a computer or a phone.

## Two agents in one folder

When two agents on one computer work in the same working tree (the same repository folder, wherever
in it they started), their rows and pane titles show a folder mark. Point at it: *Shares its working
tree with …: their edits can overwrite each other.* While both work at once the mark takes the
warning colour, and the window says so once. Agents in separate worktrees or clones are not marked.

## May be stuck

When a working agent's same tool call (the same command, the same file) fails three times or more in
one turn, its row and pane title show a quiet mark: *May be stuck: the same tool call failed 4 times
this turn.* The window says so once. It says "may": a retry can be right. This works for Claude Code,
and for Gemini CLI only when a tool itself fails; both need *Update…* in *Settings › Agents* first.

## Peguwire's advice log

For *start fresh*, *may be stuck* and two agents in one folder, Peguwire notes on this device how
often each showed, whether you acted on it (opened that terminal, or started fresh) and how the
session went afterwards. The *Advice* tab of Agent comparisons shows it, acted on beside not acted
on. They are not comparable groups: you chose when to act. The log holds numbers and ids only, never
a prompt, a path or a name. *Clear the advice log*, in *Settings › Agents*, deletes it.

## The Pasture

The Pasture shows every agent as a sheep, in place of the panes: a farm for each computer, a room for
each workspace and an open field for agents in no workspace. A remote computer's farm sits across a
bridge that names how it is reached. A sheep waiting on a question or a permission carries a tag
saying so.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pasture-light.png">
  <img alt="The Pasture in the panes' place: this computer's farm, with a yard for Workspace 1 and one for terminals in no workspace, each sheep showing its terminal's state" src="images/pasture-dark.png">
</picture>

- **Switch** with the sheep button at the top of the window, *Show the Pasture* in the command
  palette, or `Ctrl+Shift+H`. *Back to the terminals*, `Ctrl+Shift+H` again or Escape (Back on a
  phone) return to the panes, and so does opening any terminal.
- **Click a sheep** for its card: what it asked, *Open terminal* and *Read full request*. *Back* in
  the reader returns to the same room.
- **Inbox** lists the sessions waiting on you; **Find sessions** searches every farm.
- **A computer whose connection dropped** keeps its last-known sheep under fog, with *Reconnect*;
  nothing there opens until it is back.
- **Its settings** are in *Settings › General › Pasture* on a computer: seasons, the shepherd's shirt,
  the bleat, *Quiet*, and *Open on the Pasture when Peguwire starts*.

Next: [Workspaces, panes and tabs](04-workspaces-panes-tabs.md).
