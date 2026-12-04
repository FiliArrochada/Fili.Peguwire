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

Next: [Workspaces, panes and tabs](04-workspaces-panes-tabs.md).
