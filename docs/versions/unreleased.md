# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

### Improved

### Fixed

- **Updates no longer fail on a folder left locked.** Every program Peguwire starts now works in your
  home folder, never in Peguwire's own, so a Herdr Core or a terminal started from Peguwire cannot
  keep the install folder locked. If something still works there, *Restart to update* names it
  instead of starting an update that would fail, and uninstalling says which programs are keeping
  the folder.

## Before you update
