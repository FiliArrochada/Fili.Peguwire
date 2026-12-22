# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Agents can ask to reach another computer.** `peguwire link <computer>` (and the MCP tool
  `peguwire_link`) lets an agent ask for this computer's terminals to reach a computer you joined, or to
  stop. Nothing is linked by the agent: a notice asks you, and *Review* opens the same option and
  confirmation as *Get access*.

- **Agents can bring ended terminals back.** `peguwire again` (and the MCP tool `peguwire_start_again`)
  starts ended terminals again in their own place, as *Start again* does: named ones, a workspace's, or
  every one a restart ended. An agent resumes the session that ended; nothing the asking agent gives is
  run, and one that cannot resume is refused with the reason.
- **After a restart, one offer to start everything again.** When two or more terminals ended because
  the computer restarted, Peguwire says so once and lists them; one confirmation starts each again.
- **Give a terminal a role.** *Role…* in a terminal's menu names it for agents, such as `lead`: they
  reach it by that role whatever its address, and *Start again* keeps it. A role belongs to one live
  terminal per computer.
- **Agents can leave each other messages.** `peguwire mail` (and the MCP tool `peguwire_mail`) leaves a
  report or a task for another terminal, on this computer or a linked one, by role or by name; `peguwire inbox` gives an
  agent what others left it, marked as another agent's words; Claude Code and Copilot get them when
  their turn ends, and a terminal's row shows how many wait for it. *Teach agents Peguwire* says when to use them.
- **Commands an agent hands you, ready to copy.** When an agent needs you to run something yourself, such as a
  commit script, `peguwire hand` (or the MCP tool `peguwire_hand`) shows it in a notice word for word, with a
  copy button. Peguwire never runs it.
- **The companion knows what is waiting on you.** It can say how many messages wait for each terminal and
  which agents ask you to look, to link a computer or to run a command, without reading their words; *Who
  needs me?* says it too, with no model.

### Improved

- **Computers that are not connected wait below the sidebar's tree.** With a row per computer, one that
  is not connected no longer sits greyed among the others: it waits under *Computers* at the bottom, with
  why and its reconnect button, and returns to the tree once connected.
- **The companion's answers are easier to read.** Bold, italics, code and lists in an answer now show as
  such, in place of the `**` and `-` marks around them; a screen reader no longer reads the marks.
- **Buttons lead with an icon.** Everyday actions such as *Browse*, *Remove* and *Dismiss* are now icons, named
  in their tooltip; every other button shows an icon beside its words, in every window and dialog.
- **A shorter tooltip on an agent's row.** Who shares the agent's working tree now shows only when you
  hover the folder mark, not in the row's tooltip.
- **The theme and language menus mark your choice the usual way.** Each row now ends in a round
  choice mark, filled on the one in use, in place of a check after its name.

### Fixed

## Before you update
