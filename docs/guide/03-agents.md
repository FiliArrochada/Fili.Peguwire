# Agents and their states

An **agent** in Peguwire is any terminal whose program reports its state to Herdr Core, such as a
coding agent. Peguwire shows only what the program reports. It never guesses from what is on the
screen, so a program that does not report has no state.

![The sidebar's Agents list grouped by state, and each pane's state in its title](images/main-tabs-dark.png)

| State | Means |
|---|---|
| **Needs action** `!` | The agent waits for you: a question, a permission, a login. |
| **Working** | It is busy. A percentage shows when it reports progress. |
| **Done** `✓` | It finished its turn. |
| **Idle** | It is waiting, with nothing asked of you. |

A dot after a terminal means **unread**: it changed since you last looked.

Items marked *(next release)* are in Peguwire's next version, not yet in the one you can download.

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

*Remove* puts the file back exactly as it was. These buttons act at once, not on *Save*. Codex asks
you to review the new hooks the next time it starts: accept them there. If a file is in a shape
Peguwire would have to rewrite, it refuses and says so; set the hooks up by hand then.

*(next release)* An agent set up by an older Peguwire shows *reporting; an update adds more* and an
*Update…* button. It shows the change first, as setting up does, and *Remove* still gives the file
back exactly as it was. After updating, choose *Update…* for Claude Code and Gemini CLI, then start
them again, to see when one [may be stuck](#may-be-stuck-next-release).

## What an agent reports

Once an agent reports, you see:

- **In the *Agents* list**, a thin bar under it shows how full its context is.
- **In its pane's title**, a line such as *context 42% · 84k tokens per request · last turn US$0.09 ·
  compacted 2 times*. Every request sends the whole conversation again, so *tokens per request*
  grows as the session goes on.
- **Agent details**: click that line, or choose *Agent details* in the terminal's menu. It lists the
  model, context, tokens, cost, compactions, each usage limit with when it resets, and the last
  report.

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

## Agent comparisons (next release)

The chart button beside the sidebar's *Agents* heading, or *Compare agents* in the command palette,
opens **Agent comparisons**. It compares the agent sessions this device has seen, over the last 7, 30
or 90 days or all time, for one computer or all of them. Its tabs:

- **Fresh starts**: what each request carried before and after a fresh start.
- **Agents**, **Models** and **Projects**: turns per session, time per turn, tokens per request,
  compactions and limit stops per 100 turns, and cost per turn.
- **Advice**: how Peguwire's own advice went (below).

Each number is the median of the sessions it counts. With fewer than five it says *too few*, and an X
marks something an agent does not report. Projects on this computer take their folder's name; rename
any project on this device with its pencil. The numbers say what was measured, never why. A browser
page keeps no history between visits, so open it on a computer or a phone.

## Two agents in one folder (next release)

When two agents on one computer work in the same working tree (the same repository folder, wherever
in it they started), their rows and pane titles show a folder mark. Point at it: *Shares its working
tree with …: their edits can overwrite each other.* While both work at once the mark takes the
warning colour, and the window says so once. Agents in separate worktrees or clones are not marked.

## May be stuck (next release)

When a working agent's same tool call (the same command, the same file) fails three times or more in
one turn, its row and pane title show a quiet mark: *May be stuck: the same tool call failed 4 times
this turn.* The window says so once. It says "may": a retry can be right. This works for Claude Code,
and for Gemini CLI only when a tool itself fails; both need *Update…* in *Settings › Agents* first.

## Peguwire's advice log (next release)

For *start fresh*, *may be stuck* and two agents in one folder, Peguwire notes on this device how
often each showed, whether you acted on it (opened that terminal, or started fresh) and how the
session went afterwards. The *Advice* tab of Agent comparisons shows it, acted on beside not acted
on. They are not comparable groups: you chose when to act. The log holds numbers and ids only, never
a prompt, a path or a name. *Clear the advice log*, in *Settings › Agents*, deletes it.

## The Pasture

The Pasture shows every agent as a sheep on a pixel farm, in place of the panes: a paddock per
workspace, a barn for ended agents. A working sheep grazes, one that needs you calls, a done one lies
down, each with its state picture above it, and the sheepdog sits by the one that has waited longest.

- **Switch** with the sheep button at the top of the window, *Show the Pasture* in the command
  palette, or `Ctrl+Shift+H`. *Back to the terminals*, `Ctrl+Shift+H` again or Escape (Back on a
  phone) return to the panes, and so does opening any terminal.
- **Click a sheep** for its card, with *Open terminal* and its name and looks. Double-click opens its
  terminal. Drag a sheep to another paddock to move its terminal to that workspace.
- **Its settings** are in *Settings › General › Pasture* on a computer, and in the *Shepherd's house*
  in the Pasture itself. *Open on the Pasture when Peguwire starts* opens it first.

Next: [Workspaces, panes and tabs](04-workspaces-panes-tabs.md).
