# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Phones, pages and iPhones look for updates too.** Before, only the desktop app ever looked. The
  Android app now finds a new release by itself, downloads it, and *Install update* hands it to
  Android, which asks you before installing. Your paired computers and settings are kept; open
  Peguwire again afterwards. A page served by your computer or relay offers *Reload to update* once
  that server has a newer Peguwire. On iOS, *Open the store* takes you to the update. Like the
  desktop, nothing is installed until you ask, and Settings › *Check for updates* turns the check off.

### Improved

### Fixed

- **The Pasture no longer wipes a flock it cannot read.** If the flock on a computer was written by a
  newer Peguwire in a shape this version does not know, it used to start an empty flock and save it
  over the old one, losing every sheep's name and look and the workspace's quests. Now it shows an
  empty Pasture and leaves the stored flock as it is, for the version that wrote it.

## Before you update
