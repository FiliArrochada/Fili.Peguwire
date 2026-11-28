# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

### Improved

### Fixed

- **A phone connecting first no longer locks this computer's window out.** On Windows, when a phone
  paired with an administrator account connected before anyone had logged in (after a restart),
  Herdr Core started as administrator and Peguwire on the desktop could not reach it until it was
  stopped by hand. A phone paired from now on starts it as you. If it happens anyway (a core started
  from an elevated terminal, or a phone paired before this version), the window says so and offers
  *Restart Herdr Core here*: Windows asks for permission, its programs end, and phones paired
  earlier start it as you from then on.
- **Starting Peguwire again brings its window forward.** Opening Peguwire while it already runs
  (the shortcut clicked twice, the installer starting it) opened a second whole app on the same
  computers; now the open window comes back, restored if it was minimized. A window opened for one
  more computer still opens on its own.

## Before you update
