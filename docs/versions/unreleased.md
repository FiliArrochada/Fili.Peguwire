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

### Improved

- **Buttons lead with an icon.** Everyday actions such as *Browse*, *Remove* and *Dismiss* are now icons, named
  in their tooltip; every other button shows an icon beside its words, in every window and dialog.
- **A shorter tooltip on an agent's row.** Who shares the agent's working tree now shows only when you
  hover the folder mark, not in the row's tooltip.
- **The theme and language menus mark your choice the usual way.** Each row now ends in a round
  choice mark, filled on the one in use, in place of a check after its name.

### Fixed

## Before you update
