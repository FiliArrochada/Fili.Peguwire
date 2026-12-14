# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Agents can arrange your workspaces and ask you to look.** An agent in a Herdr Core terminal can
  run `peguwire ls`, `workspace new`, `move`, `place` and `name` to sort terminals into workspaces and
  panes, and `peguwire flag` to ask you to look at one: it shows as unread, with a notice (and the
  agent's short note) in every Peguwire viewing that computer, until you show or dismiss it. Nothing
  an agent does this way ends a program, types into a terminal or takes your focus. `peguwire --skill`
  is the manual agents read.
- **Linux on ARM.** Each release now has a `Peguwire-linux-arm64.AppImage` for 64-bit ARM computers,
  on its own update channel, so it updates itself as the x64 one does.

### Improved

### Fixed

## Before you update
