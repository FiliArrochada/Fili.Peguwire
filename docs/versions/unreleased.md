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

- **Herdr Core's templates are gone from New terminal.** They could not start on Windows and had
  been hidden since 0.5.2; Peguwire's own templates replace them. Templates you made in Herdr Core
  stay in its folder, untouched.

### Fixed

## Before you update
