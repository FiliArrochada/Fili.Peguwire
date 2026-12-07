# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

### Improved

### Fixed

- **New terminal offers the workspaces of the computer you choose.** Picking another computer in the
  dialog used to keep listing the first computer's workspaces; now it lists that computer's own, and a
  terminal started into one of them joins it there and shows in it.
- **A computer that drops out leaves the workspaces in one list.** With the sidebar set to one list, a
  computer that is not connected no longer sits among the workspaces: it waits below them under
  *Computers*, with its Reconnect, and its workspaces come back when it does.
- **New terminal no longer offers templates, for now.** On Windows, Herdr Core cannot start a template
  without `sh` and fails with "cannot start sh"
  ([herdr-core#245](https://github.com/herdrdev/herdr-core/issues/245)). Until Herdr Core fixes it,
  start an agent with **Command** instead, for example `claude --model opus`, with its folder set.
  Templates come back once a Herdr Core release can start them.

## Before you update
