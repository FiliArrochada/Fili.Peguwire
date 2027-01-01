# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **The Pasture shows what is left to do**: while agents run on a computer, its farm shows the lead's
  queue from the Board as a row of plots per lane, under the rooms. Tall grass is ready, a grazing
  sheep is given to someone, a shut gate is blocked, and a haystack counts what is done. Click a plot
  to read it, see what it waits on, or start an agent on a ready one (New terminal opens filled in).
  On the Board, each item now shows its number, what holds it up and each lane's done count.
- **Agents keep the list**: a lead can say which item waits on which (`--needs`), and an agent given
  an item can mark it done or blocked itself. *Teach agents Peguwire* tells them how.

### Improved

### Fixed

## Before you update
