# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Start an agent from New terminal.** Choose Agent, pick one of the 21 agents Peguwire knows (those
  found on that computer come first), add its options and, for 15 of them, a first task. The dialog shows the exact line that will run. A task too long
  or awkward for that computer's shell is first written to a file in `.peguwire/` in the folder, and
  the agent is asked to read it. The agent, options and folder you used last on each computer are
  filled in next time.
- **Templates for the agents you start often.** Save an agent with its options and standing
  instructions as a template (**+** beside the template list in New terminal › Agent). Templates are
  kept on every computer you connect to, so each of your devices sees them; the instructions are sent
  before your task.

### Improved

- **A command is typed under Shell in New terminal.** The separate Command choice is gone: type a
  command line in the box under Shell to run it, or leave the box empty for the shell itself.

- **A new Pasture.** It shows each computer as a farm, with a room for each workspace and a bridge to
  each remote computer. A sheep waiting on a question or a permission carries a tag saying so; click it
  to read what it asked and open its terminal. *Inbox* lists what waits on you, *Find sessions*
  searches every farm, and a computer that lost its connection keeps its last-known sheep under fog
  until it is back. With one computer, its farm takes the whole width.

- **Herdr Core's templates are gone from New terminal.** They could not start on Windows and had
  been hidden since 0.5.2; Peguwire's own templates replace them. Templates you made in Herdr Core
  stay in its folder, untouched.

### Fixed

- **Peguwire no longer closes when a computer reached over SSH drops the connection.** That
  computer now shows as disconnected, with *Reconnect*, like any other lost connection.

## Before you update

- The old Pasture is gone, and with it the sheep's cards (names, fleece and breed), the barn, the
  Shepherd's house, quest boards and keepsakes, and the *Bells* and *Day and night* settings. What
  you saved there (names, looks, quests) stays on your computers, untouched, though nothing shows it now.
